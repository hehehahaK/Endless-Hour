<#
.SYNOPSIS
    Temporary, independent local verification script for Endless Hour (Unity batch mode blocked).
    Compiles Assembly-CSharp and EndlessHour.Level5.Tests into a temp directory using existing
    Library/Bee/artifacts .rsp files and Unity's Roslyn csc.dll, then performs read-only sprite
    checks (alpha, pixel size, Unity .meta pivot/PPU) via System.Drawing.

    No writes to Library/ or Assets/. No installs, no deletions.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File .\VerifyAtreusLocal.ps1
#>
[CmdletBinding()]
param(
    [string]$ProjectRoot = $PSScriptRoot,
    [string]$CscPath = 'C:/Program Files/Unity/Hub/Editor/2021.3.10f1-x86_64/Editor/Data/DotNetSdkRoslyn/csc.dll',
    [string]$DotnetPath = '',
    [string]$TempDir = '',
    [string[]]$SpritePaths = @()
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Resolve-FullPath([string]$PathValue) {
    return [System.IO.Path]::GetFullPath($PathValue)
}

function To-NormalizedRelative([string]$FullPath, [string]$RootWithSlash) {
    $normFull = [System.IO.Path]::GetFullPath($FullPath)
    if ($normFull.StartsWith($RootWithSlash, [System.StringComparison]::OrdinalIgnoreCase)) {
        return $normFull.Substring($RootWithSlash.Length).Replace('\', '/')
    }
    return $normFull.Replace('\', '/')
}

function Find-RspFile([string]$ArtifactsDir, [string]$FileName) {
    $matches = @(Get-ChildItem -LiteralPath $ArtifactsDir -Filter $FileName -Recurse -File |
        Sort-Object LastWriteTimeUtc -Descending)
    if ($matches.Count -eq 0) {
        throw "Could not find '$FileName' under '$ArtifactsDir'."
    }
    if ($matches.Count -gt 1) {
        Write-Warning "Found $($matches.Count) copies of '$FileName'; using newest: $($matches[0].FullName)"
    }
    return $matches[0].FullName
}

function Find-Dotnet([string]$CscDllPath, [string]$RequestedDotnet) {
    if (-not [string]::IsNullOrWhiteSpace($RequestedDotnet)) {
        if (-not (Test-Path -LiteralPath $RequestedDotnet -PathType Leaf)) {
            throw "Requested dotnet executable not found: $RequestedDotnet"
        }
        return (Resolve-FullPath $RequestedDotnet)
    }

    $cscDir = Split-Path -Parent $CscDllPath
    $editorDataDir = Split-Path -Parent $cscDir
    $candidates = @(
        (Join-Path $editorDataDir 'NetCoreRuntime/dotnet.exe'),
        (Join-Path $editorDataDir 'DotNetSdk/dotnet.exe'),
        (Join-Path $editorDataDir 'Tools/dotnet/dotnet.exe')
    )
    foreach ($candidate in $candidates) {
        if (Test-Path -LiteralPath $candidate -PathType Leaf) {
            return (Resolve-FullPath $candidate)
        }
    }

    $bundled = @(Get-ChildItem -LiteralPath $editorDataDir -Filter 'dotnet.exe' -Recurse -File -ErrorAction SilentlyContinue)
    if ($bundled.Count -gt 0) {
        return $bundled[0].FullName
    }

    $sysDotnet = Get-Command dotnet -ErrorAction SilentlyContinue
    if ($null -ne $sysDotnet) {
        return $sysDotnet.Source
    }

    throw "Could not locate editor-bundled dotnet.exe under '$editorDataDir' or system 'dotnet' on PATH."
}

function Has-IgnoredSegment([string]$RelativePath) {
    foreach ($seg in $RelativePath.Split('/')) {
        if ($seg.StartsWith('.') -or $seg.EndsWith('~')) {
            return $true
        }
    }
    return $false
}

function Get-AsmDefDirs([string]$AssetsDir, [string]$RootWithSlash) {
    $dirs = [System.Collections.Generic.List[string]]::new()
    $files = @(Get-ChildItem -LiteralPath $AssetsDir -Recurse -File |
        Where-Object { $_.Extension -eq '.asmdef' -or $_.Extension -eq '.asmref' })
    foreach ($file in $files) {
        $relDir = (To-NormalizedRelative $file.DirectoryName $RootWithSlash).TrimEnd('/') + '/'
        $dirs.Add($relDir)
    }
    return $dirs
}

function Is-UnderAnyPrefix([string]$RelativePath, [string[]]$Prefixes) {
    foreach ($prefix in $Prefixes) {
        if ($RelativePath.StartsWith($prefix, [System.StringComparison]::OrdinalIgnoreCase)) {
            return $true
        }
    }
    return $false
}

function Build-TempRsp {
    param(
        [string]$SourceRspPath,
        [string]$OutputRspPath,
        [string]$AssemblyName,
        [string]$OutputDir,
        [string]$RootDir,
        [string]$RootWithSlash,
        [string[]]$CandidateSources,
        [string]$RewriteAssemblyCSharpRef = ''
    )

    $outDll = Join-Path $OutputDir ($AssemblyName + '.dll')
    $outRefDll = Join-Path $OutputDir ($AssemblyName + '.ref.dll')
    $outPdb = Join-Path $OutputDir ($AssemblyName + '.pdb')
    $outDoc = Join-Path $OutputDir ($AssemblyName + '.xml')
    $outErrLog = Join-Path $OutputDir ($AssemblyName + '.errorlog.json')
    $outGenDir = Join-Path $OutputDir ($AssemblyName + '.generated')

    $lines = [System.IO.File]::ReadAllLines($SourceRspPath)
    $outLines = [System.Collections.Generic.List[string]]::new()
    $seenSources = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
    $removedStale = [System.Collections.Generic.List[string]]::new()
    $addedNew = [System.Collections.Generic.List[string]]::new()
    $sawOut = $false

    foreach ($line in $lines) {
        $trimmed = $line.Trim()
        if ($trimmed.Length -eq 0) {
            continue
        }

        $outMatch = [regex]::Match(
            $trimmed,
            '^"?([-/])(out|refout|pdb|doc|errorlog|generatedfilesout):(.*)$',
            [System.Text.RegularExpressions.RegexOptions]::IgnoreCase
        )
        if ($outMatch.Success) {
            $switch = $outMatch.Groups[2].Value.ToLowerInvariant()
            switch ($switch) {
                'out'               { $target = $outDll; $sawOut = $true }
                'refout'            { $target = $outRefDll }
                'pdb'               { $target = $outPdb }
                'doc'               { $target = $outDoc }
                'errorlog'          { $target = $outErrLog }
                'generatedfilesout' {
                    $target = $outGenDir
                    New-Item -ItemType Directory -Path $outGenDir -Force | Out-Null
                }
            }
            $outLines.Add(('-{0}:"{1}"' -f $switch, $target))
            continue
        }

        if (-not [string]::IsNullOrWhiteSpace($RewriteAssemblyCSharpRef)) {
            $refMatch = [regex]::Match(
                $trimmed,
                '^"?([-/])(r|reference):"?([^"]+)"?$',
                [System.Text.RegularExpressions.RegexOptions]::IgnoreCase
            )
            if ($refMatch.Success -and $refMatch.Groups[3].Value -match '(^|[/\\])Assembly-CSharp(\.ref)?\.dll$') {
                $outLines.Add(('-r:"{0}"' -f $RewriteAssemblyCSharpRef))
                continue
            }
        }

        $unquoted = if ($trimmed.StartsWith('"') -and $trimmed.EndsWith('"') -and $trimmed.Length -ge 2) {
            $trimmed.Substring(1, $trimmed.Length - 2)
        } else {
            $trimmed
        }

        $isSource = (-not $unquoted.StartsWith('-')) -and
                    (-not $unquoted.StartsWith('/')) -and
                    (-not $unquoted.StartsWith('@')) -and
                    $unquoted.EndsWith('.cs', [System.StringComparison]::OrdinalIgnoreCase)

        if ($isSource) {
            $fullSrc = if ([System.IO.Path]::IsPathRooted($unquoted)) {
                Resolve-FullPath $unquoted
            } else {
                Resolve-FullPath (Join-Path $RootDir $unquoted)
            }
            $normRel = To-NormalizedRelative $fullSrc $RootWithSlash
            if (Test-Path -LiteralPath $fullSrc -PathType Leaf) {
                if ($seenSources.Add($normRel)) {
                    $outLines.Add(('"{0}"' -f $normRel))
                }
            } else {
                $removedStale.Add($unquoted)
            }
            continue
        }

        $outLines.Add($line)
    }

    if (-not $sawOut) {
        $outLines.Add(('-out:"{0}"' -f $outDll))
    }

    foreach ($cand in @($CandidateSources | Sort-Object)) {
        if ($seenSources.Add($cand)) {
            $outLines.Add(('"{0}"' -f $cand))
            $addedNew.Add($cand)
        }
    }

    $utf8NoBom = [System.Text.UTF8Encoding]::new($false)
    [System.IO.File]::WriteAllLines($OutputRspPath, $outLines, $utf8NoBom)

    return [pscustomobject]@{
        OutDll       = $outDll
        TempRsp      = $OutputRspPath
        SourceCount  = $seenSources.Count
        Sources      = $seenSources
        RemovedStale = $removedStale.ToArray()
        AddedNew     = $addedNew.ToArray()
    }
}

function Invoke-RoslynCompile([string]$DotnetExe, [string]$CscDllPath, [string]$Label, [object]$Plan) {
    Write-Host ""
    Write-Host "=== Compiling $Label ==="
    Write-Host "  Sources: $($Plan.SourceCount) (removed stale: $($Plan.RemovedStale.Count), added new: $($Plan.AddedNew.Count))"
    foreach ($stale in $Plan.RemovedStale) {
        Write-Host "  [stale dropped] $stale"
    }
    foreach ($added in $Plan.AddedNew) {
        Write-Host "  [new added]     $added"
    }

    & $DotnetExe $CscDllPath "@$($Plan.TempRsp)"
    $code = $LASTEXITCODE
    if ($code -ne 0) {
        throw "$Label compilation failed with exit code $code."
    }
    if (-not (Test-Path -LiteralPath $Plan.OutDll -PathType Leaf)) {
        throw "$Label compilation returned 0 but output DLL was not created: $($Plan.OutDll)"
    }
    $size = (Get-Item -LiteralPath $Plan.OutDll).Length
    Write-Host "  [OK] $($Plan.OutDll) ($size bytes)"
}

function Test-SpriteReadOnly([string]$PngPath, [string]$RootWithSlash) {
    $rel = To-NormalizedRelative $PngPath $RootWithSlash
    $metaPath = $PngPath + '.meta'
    $issues = [System.Collections.Generic.List[string]]::new()

    if (-not (Test-Path -LiteralPath $PngPath -PathType Leaf)) {
        return [pscustomobject]@{ Path = $rel; Ok = $false; Summary = "missing PNG file" }
    }
    if (-not (Test-Path -LiteralPath $metaPath -PathType Leaf)) {
        $issues.Add('missing .meta file')
    }

    $width = 0
    $height = 0
    $pixelFormatName = ''
    $hasAlphaFormat = $false
    $alphaSummary = 'unknown'

    $stream = [System.IO.File]::Open($PngPath, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, [System.IO.FileShare]::ReadWrite)
    try {
        $bmp = [System.Drawing.Bitmap]::new($stream)
        try {
            $width = $bmp.Width
            $height = $bmp.Height
            $pixelFormatName = $bmp.PixelFormat.ToString()
            $hasAlphaFormat = [System.Drawing.Image]::IsAlphaPixelFormat($bmp.PixelFormat)

            if ($width -le 0 -or $height -le 0) {
                $issues.Add("invalid dimensions ${width}x${height}")
            }

            if ($bmp.PixelFormat -eq [System.Drawing.Imaging.PixelFormat]::Format32bppArgb -or
                $bmp.PixelFormat -eq [System.Drawing.Imaging.PixelFormat]::Format32bppPArgb) {
                $rect = New-Object System.Drawing.Rectangle 0, 0, $width, $height
                $bmpData = $bmp.LockBits($rect, [System.Drawing.Imaging.ImageLockMode]::ReadOnly, $bmp.PixelFormat)
                try {
                    $stride = $bmpData.Stride
                    $scanPtr = $bmpData.Scan0
                    if ($stride -lt 0) {
                        $scanPtr = [IntPtr]::Add($scanPtr, $stride * ($height - 1))
                        $stride = -$stride
                    }
                    $bytes = New-Object byte[] ($stride * $height)
                    [System.Runtime.InteropServices.Marshal]::Copy($scanPtr, $bytes, 0, $bytes.Length)
                } finally {
                    $bmp.UnlockBits($bmpData)
                }

                $minAlpha = 255
                $maxAlpha = 0
                $rowBytes = $width * 4
                for ($y = 0; $y -lt $height; $y++) {
                    $rowStart = $y * $stride
                    for ($i = $rowStart + 3; $i -lt ($rowStart + $rowBytes); $i += 4) {
                        $a = $bytes[$i]
                        if ($a -lt $minAlpha) { $minAlpha = $a }
                        if ($a -gt $maxAlpha) { $maxAlpha = $a }
                        if ($minAlpha -eq 0 -and $maxAlpha -gt 0) { break }
                    }
                    if ($minAlpha -eq 0 -and $maxAlpha -gt 0) { break }
                }

                $alphaSummary = "alpha min=$minAlpha max=$maxAlpha"
                if ($minAlpha -ge 255) {
                    $issues.Add('no transparent pixels found (all alpha=255)')
                }
                if ($maxAlpha -le 0) {
                    $issues.Add('image is completely transparent (all alpha=0)')
                }
            } elseif ($bmp.PixelFormat -eq [System.Drawing.Imaging.PixelFormat]::Format8bppIndexed -or
                      $bmp.PixelFormat -eq [System.Drawing.Imaging.PixelFormat]::Format4bppIndexed -or
                      $bmp.PixelFormat -eq [System.Drawing.Imaging.PixelFormat]::Format1bppIndexed) {
                $transparentPalette = @($bmp.Palette.Entries | Where-Object { $_.A -lt 255 })
                $alphaSummary = "indexed palette transparentEntries=$($transparentPalette.Count)"
                if ($transparentPalette.Count -eq 0) {
                    $issues.Add("indexed image has no transparent palette entries ($pixelFormatName)")
                }
            } elseif (-not $hasAlphaFormat) {
                $alphaSummary = "no alpha channel"
                $issues.Add("no alpha channel ($pixelFormatName)")
            } else {
                $alphaSummary = "alpha format present ($pixelFormatName, pixel scan skipped)"
            }
        } finally {
            $bmp.Dispose()
        }
    } finally {
        $stream.Dispose()
    }

    $pivotText = 'missing'
    $ppuText = 'missing'
    if (Test-Path -LiteralPath $metaPath -PathType Leaf) {
        $metaText = [System.IO.File]::ReadAllText($metaPath)
        $inv = [System.Globalization.CultureInfo]::InvariantCulture

        $typeMatch = [regex]::Match($metaText, '(?m)^\s*textureType:\s*(\d+)\s*$')
        if (-not $typeMatch.Success -or $typeMatch.Groups[1].Value -ne '8') {
            $foundType = if ($typeMatch.Success) { $typeMatch.Groups[1].Value } else { 'missing' }
            $issues.Add("textureType is '$foundType' (expected 8 for Sprite)")
        }

        $pivotMatch = [regex]::Match(
            $metaText,
            'spritePivot:\s*\{\s*x:\s*([+-]?\d+(?:\.\d+)?(?:[eE][+-]?\d+)?)\s*,\s*y:\s*([+-]?\d+(?:\.\d+)?(?:[eE][+-]?\d+)?)\s*\}'
        )
        if ($pivotMatch.Success) {
            $px = 0.0
            $py = 0.0
            $okX = [double]::TryParse($pivotMatch.Groups[1].Value, [System.Globalization.NumberStyles]::Float, $inv, [ref]$px)
            $okY = [double]::TryParse($pivotMatch.Groups[2].Value, [System.Globalization.NumberStyles]::Float, $inv, [ref]$py)
            if ($okX -and $okY -and -not [double]::IsNaN($px) -and -not [double]::IsInfinity($px) -and -not [double]::IsNaN($py) -and -not [double]::IsInfinity($py)) {
                $pivotText = "($($pivotMatch.Groups[1].Value), $($pivotMatch.Groups[2].Value))"
            } else {
                $issues.Add('spritePivot values are not finite numbers')
            }
        } else {
            $issues.Add('missing spritePivot in .meta')
        }

        $ppuMatch = [regex]::Match($metaText, '(?m)^\s*spritePixelsToUnits:\s*([+-]?\d+(?:\.\d+)?(?:[eE][+-]?\d+)?)\s*$')
        if ($ppuMatch.Success) {
            $ppuText = $ppuMatch.Groups[1].Value
        } else {
            $issues.Add('missing spritePixelsToUnits in .meta')
        }

        $alphaMetaMatch = [regex]::Match($metaText, '(?m)^\s*alphaIsTransparency:\s*(\d+)\s*$')
        if ($alphaMetaMatch.Success -and $alphaMetaMatch.Groups[1].Value -ne '1') {
            $issues.Add("alphaIsTransparency is $($alphaMetaMatch.Groups[1].Value) (expected 1)")
        }
    }

    $ok = ($issues.Count -eq 0)
    $detail = "${width}x${height} | $pixelFormatName | $alphaSummary | pivot=$pivotText | ppu=$ppuText"
    if (-not $ok) {
        $detail = "$detail | ISSUES: $($issues -join '; ')"
    }
    return [pscustomobject]@{ Path = $rel; Ok = $ok; Summary = $detail }
}

# --- Main ---
$ProjectRoot = (Resolve-FullPath $ProjectRoot).TrimEnd('\', '/')
$RootWithSlash = $ProjectRoot + '\'
$AssetsDir = Join-Path $ProjectRoot 'Assets'
$ArtifactsDir = Join-Path $ProjectRoot 'Library/Bee/artifacts'

if (-not (Test-Path -LiteralPath $AssetsDir -PathType Container)) {
    throw "Assets directory not found: $AssetsDir"
}
if (-not (Test-Path -LiteralPath $ArtifactsDir -PathType Container)) {
    throw "Bee artifacts directory not found: $ArtifactsDir"
}
if (-not (Test-Path -LiteralPath $CscPath -PathType Leaf)) {
    throw "Roslyn csc.dll not found: $CscPath"
}

if ([string]::IsNullOrWhiteSpace($TempDir)) {
    $stamp = [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss')
    $TempDir = Join-Path ([System.IO.Path]::GetTempPath()) ("EndlessHour-VerifyAtreus-" + $stamp + "-" + [Guid]::NewGuid().ToString('N').Substring(0, 6))
}
$TempDir = (Resolve-FullPath $TempDir).TrimEnd('\', '/')

$LibraryDir = (Resolve-FullPath (Join-Path $ProjectRoot 'Library')).TrimEnd('\', '/')
$AssetsFull = (Resolve-FullPath $AssetsDir).TrimEnd('\', '/')
if ($TempDir.Equals($LibraryDir, [System.StringComparison]::OrdinalIgnoreCase) -or
    $TempDir.StartsWith($LibraryDir + '\', [System.StringComparison]::OrdinalIgnoreCase) -or
    $TempDir.Equals($AssetsFull, [System.StringComparison]::OrdinalIgnoreCase) -or
    $TempDir.StartsWith($AssetsFull + '\', [System.StringComparison]::OrdinalIgnoreCase)) {
    throw "TempDir must not be inside Library/ or Assets/: $TempDir"
}
New-Item -ItemType Directory -Path $TempDir -Force | Out-Null

$dotnetExe = Find-Dotnet -CscDllPath $CscPath -RequestedDotnet $DotnetPath
$gameRsp = Find-RspFile -ArtifactsDir $ArtifactsDir -FileName 'Assembly-CSharp.rsp'
$testRsp = Find-RspFile -ArtifactsDir $ArtifactsDir -FileName 'EndlessHour.Level5.Tests.rsp'

Write-Host "ProjectRoot : $ProjectRoot"
Write-Host "Dotnet      : $dotnetExe"
Write-Host "CscPath     : $CscPath"
Write-Host "Game RSP    : $gameRsp"
Write-Host "Test RSP    : $testRsp"
Write-Host "TempDir     : $TempDir"

# Discover current gameplay .cs files belonging to Assembly-CSharp.
$asmDefDirs = @(Get-AsmDefDirs -AssetsDir $AssetsDir -RootWithSlash $RootWithSlash)
$excludedSegments = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
foreach ($seg in @('Editor', 'Plugins', 'Standard Assets', 'Pro Standard Assets', 'Editor Default Resources', 'Tests', 'StreamingAssets')) {
    [void]$excludedSegments.Add($seg)
}

$gameCandidates = [System.Collections.Generic.List[string]]::new()
foreach ($file in @(Get-ChildItem -LiteralPath $AssetsDir -Filter '*.cs' -Recurse -File)) {
    $rel = To-NormalizedRelative $file.FullName $RootWithSlash
    if (Has-IgnoredSegment $rel) { continue }
    if (Is-UnderAnyPrefix $rel $asmDefDirs) { continue }
    $parts = $rel.Split('/')
    $skip = $false
    for ($i = 0; $i -lt ($parts.Length - 1); $i++) {
        if ($excludedSegments.Contains($parts[$i])) {
            $skip = $true
            break
        }
    }
    if (-not $skip) {
        $gameCandidates.Add($rel)
    }
}

# Discover current test .cs files under EndlessHour.Level5.Tests.asmdef.
$testAsmDefs = @(Get-ChildItem -LiteralPath $AssetsDir -Filter 'EndlessHour.Level5.Tests.asmdef' -Recurse -File)
if ($testAsmDefs.Count -eq 0) {
    throw "Could not find EndlessHour.Level5.Tests.asmdef under '$AssetsDir'."
}
$testAsmDir = $testAsmDefs[0].DirectoryName
$testAsmPrefix = (To-NormalizedRelative $testAsmDir $RootWithSlash).TrimEnd('/') + '/'
$nestedAsmPrefixes = @($asmDefDirs | Where-Object {
    $_.StartsWith($testAsmPrefix, [System.StringComparison]::OrdinalIgnoreCase) -and
    (-not $_.Equals($testAsmPrefix, [System.StringComparison]::OrdinalIgnoreCase))
})

$testCandidates = [System.Collections.Generic.List[string]]::new()
foreach ($file in @(Get-ChildItem -LiteralPath $testAsmDir -Filter '*.cs' -Recurse -File)) {
    $rel = To-NormalizedRelative $file.FullName $RootWithSlash
    if (Has-IgnoredSegment $rel) { continue }
    if (Is-UnderAnyPrefix $rel $nestedAsmPrefixes) { continue }
    $testCandidates.Add($rel)
}

$gamePlan = Build-TempRsp `
    -SourceRspPath $gameRsp `
    -OutputRspPath (Join-Path $TempDir 'Assembly-CSharp.verify.rsp') `
    -AssemblyName 'Assembly-CSharp' `
    -OutputDir $TempDir `
    -RootDir $ProjectRoot `
    -RootWithSlash $RootWithSlash `
    -CandidateSources $gameCandidates.ToArray()

$testPlan = Build-TempRsp `
    -SourceRspPath $testRsp `
    -OutputRspPath (Join-Path $TempDir 'EndlessHour.Level5.Tests.verify.rsp') `
    -AssemblyName 'EndlessHour.Level5.Tests' `
    -OutputDir $TempDir `
    -RootDir $ProjectRoot `
    -RootWithSlash $RootWithSlash `
    -CandidateSources $testCandidates.ToArray() `
    -RewriteAssemblyCSharpRef $gamePlan.OutDll

$hasNewDodgeTest = $false
foreach ($src in $testPlan.Sources) {
    if ($src.EndsWith('/Atreus5ShiftDodgeTests.cs', [System.StringComparison]::OrdinalIgnoreCase) -or
        $src.Equals('Atreus5ShiftDodgeTests.cs', [System.StringComparison]::OrdinalIgnoreCase)) {
        $hasNewDodgeTest = $true
        break
    }
}
if (-not $hasNewDodgeTest) {
    throw "Atreus5ShiftDodgeTests.cs was not found in EndlessHour.Level5.Tests compilation sources."
}

Push-Location -LiteralPath $ProjectRoot
try {
    Invoke-RoslynCompile -DotnetExe $dotnetExe -CscDllPath $CscPath -Label 'Assembly-CSharp' -Plan $gamePlan
    Invoke-RoslynCompile -DotnetExe $dotnetExe -CscDllPath $CscPath -Label 'EndlessHour.Level5.Tests' -Plan $testPlan
} finally {
    Pop-Location
}

# Read-only sprite verification via System.Drawing.
Add-Type -AssemblyName System.Drawing
$targets = [System.Collections.Generic.List[string]]::new()
if ($SpritePaths.Count -gt 0) {
    foreach ($sp in $SpritePaths) {
        $resolved = if ([System.IO.Path]::IsPathRooted($sp)) {
            Resolve-FullPath $sp
        } else {
            Resolve-FullPath (Join-Path $ProjectRoot $sp)
        }
        $targets.Add($resolved)
    }
} else {
    $defaultSpriteDir = Join-Path $AssetsDir 'Resources/Level5Art'
    if (-not (Test-Path -LiteralPath $defaultSpriteDir -PathType Container)) {
        throw "Default sprite folder not found: $defaultSpriteDir (pass -SpritePaths to specify sprites)."
    }
    foreach ($png in @(Get-ChildItem -LiteralPath $defaultSpriteDir -Filter '*.png' -Recurse -File | Sort-Object FullName)) {
        $targets.Add($png.FullName)
    }
}

Write-Host ""
Write-Host "=== Read-only Sprite Check ($($targets.Count) file(s)) ==="
if ($targets.Count -eq 0) {
    throw "No PNG sprites found to check."
}

$spriteFailures = 0
foreach ($pngPath in $targets) {
    $result = Test-SpriteReadOnly -PngPath $pngPath -RootWithSlash $RootWithSlash
    $tag = if ($result.Ok) { '[OK]' } else { '[FAIL]'; $spriteFailures++ }
    Write-Host "  $tag $($result.Path) | $($result.Summary)"
}

if ($spriteFailures -gt 0) {
    throw "$spriteFailures sprite check(s) failed."
}

Write-Host ""
Write-Host "DONE: Both assemblies compiled to '$TempDir' and all sprite checks passed."
Write-Host "Note: compile-only + static sprite check (Unity PlayMode/EditMode tests were NOT executed; no writes to Library/ or Assets/)."
