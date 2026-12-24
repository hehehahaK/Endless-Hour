#Requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$OutputDir,

    [Parameter(Mandatory = $false)]
    [string]$ProjectRoot
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

Add-Type -AssemblyName System.Drawing

$Invariant = [System.Globalization.CultureInfo]::InvariantCulture
$NumStyle  = [System.Globalization.NumberStyles]::Float

if ([string]::IsNullOrWhiteSpace($ProjectRoot)) {
    $ProjectRoot = Split-Path -Parent $PSScriptRoot
}
$ProjectRoot = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($ProjectRoot)
$OutputPath  = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDir)

$AnimDir   = Join-Path $ProjectRoot 'Assets/Animations/LV5/Reforged'
$SpriteDir = Join-Path $ProjectRoot 'Assets/PlayerSprites/LV5/Reforged'

$ExpectedClipCount   = 7
$ExpectedSpriteCount = 126

# Contact sheet layout constants
$CellWidth  = 220
$CellHeight = 184
$GridCols   = 6
$GridRows   = 4
$PxPerUnit  = 45.0
$RootX      = 110.0
$RootY      = 166.0

# ---------------------------------------------------------------------------
# Parsing helpers (mirrored from Tools/PreviewAtreus.ps1 so that script is
# never executed or modified as a side effect)
# ---------------------------------------------------------------------------

function Parse-Double([string]$Text, [string]$Context) {
    $trimmed = $Text.Trim()
    $val = 0.0
    if (-not [double]::TryParse($trimmed, $NumStyle, $Invariant, [ref]$val)) {
        throw "Failed to parse float '$Text' ($Context)."
    }
    return $val
}

function Unquote-Yaml([string]$Text) {
    $s = $Text.Trim()
    if ($s.Length -ge 2) {
        if (($s.StartsWith("'") -and $s.EndsWith("'")) -or ($s.StartsWith('"') -and $s.EndsWith('"'))) {
            return $s.Substring(1, $s.Length - 2)
        }
    }
    return $s
}

function Get-PngDimensions([string]$Path) {
    $fs = [System.IO.File]::OpenRead($Path)
    try {
        $header = New-Object byte[] 24
        $read = $fs.Read($header, 0, 24)
        if ($read -lt 24) {
            throw "PNG file is too small (< 24 bytes): $Path"
        }
        $sig = [byte[]](0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A)
        for ($i = 0; $i -lt 8; $i++) {
            if ($header[$i] -ne $sig[$i]) {
                throw "Invalid PNG signature: $Path"
            }
        }
        $chunkType = [System.Text.Encoding]::ASCII.GetString($header, 12, 4)
        if ($chunkType -ne 'IHDR') {
            throw "Expected IHDR chunk in PNG, got '$chunkType': $Path"
        }
        $w = ([uint32]$header[16] -shl 24) -bor ([uint32]$header[17] -shl 16) -bor ([uint32]$header[18] -shl 8) -bor [uint32]$header[19]
        $h = ([uint32]$header[20] -shl 24) -bor ([uint32]$header[21] -shl 16) -bor ([uint32]$header[22] -shl 8) -bor [uint32]$header[23]
        if ($w -eq 0 -or $h -eq 0) {
            throw "Invalid PNG dimensions (${w}x${h}): $Path"
        }
        return @{ width = [int]$w; height = [int]$h }
    }
    finally {
        $fs.Dispose()
    }
}

function Resolve-Pivot([int]$Alignment, [double]$PivotX, [double]$PivotY) {
    switch ($Alignment) {
        0 { return @{ x = 0.5; y = 0.5 } } # Center
        1 { return @{ x = 0.0; y = 1.0 } } # TopLeft
        2 { return @{ x = 0.5; y = 1.0 } } # Top
        3 { return @{ x = 1.0; y = 1.0 } } # TopRight
        4 { return @{ x = 0.0; y = 0.5 } } # Left
        5 { return @{ x = 1.0; y = 0.5 } } # Right
        6 { return @{ x = 0.0; y = 0.0 } } # BottomLeft
        7 { return @{ x = 0.5; y = 0.0 } } # Bottom
        8 { return @{ x = 1.0; y = 0.0 } } # BottomRight
        default { return @{ x = $PivotX; y = $PivotY } } # Custom (9) or fallback
    }
}

function Parse-InlineVec2([string]$Line, [string]$Context) {
    if ($Line -match 'x:\s*([^,\}\s]+).*?y:\s*([^,\}\s]+)') {
        return @{
            x = Parse-Double $matches[1] "$Context.x"
            y = Parse-Double $matches[2] "$Context.y"
        }
    }
    return $null
}

function Parse-SpriteMeta([string]$PngPath) {
    $metaPath = "$PngPath.meta"
    if (-not (Test-Path -LiteralPath $metaPath)) {
        throw "Missing .meta file for PNG: $PngPath"
    }

    $dims  = Get-PngDimensions $PngPath
    $lines = [System.IO.File]::ReadAllLines($metaPath)

    $guid         = $null
    $spriteMode   = -1
    $ppu          = 0.0
    $defaultPivot = @{ x = 0.5; y = 0.5 }
    $defaultAlign = 9
    $idToName     = @{}
    $sheetSprites = New-Object System.Collections.Generic.List[hashtable]

    $section    = ''
    $pendingId  = $null
    $curSprite  = $null
    $inRect     = $false
    $inPivot    = $false
    $inTopPivot = $false

    $flushSprite = {
        if ($null -ne $curSprite) {
            if ([string]::IsNullOrWhiteSpace($curSprite.name)) {
                throw "Sprite entry without name in $metaPath"
            }
            if ($curSprite.rect.width -le 0 -or $curSprite.rect.height -le 0) {
                throw "Sprite '$($curSprite.name)' has invalid rect in $metaPath"
            }
            $piv = Resolve-Pivot $curSprite.alignment $curSprite.pivot.x $curSprite.pivot.y
            $curSprite.pivot = $piv
            $sheetSprites.Add($curSprite)
        }
    }

    for ($i = 0; $i -lt $lines.Count; $i++) {
        $line = $lines[$i]

        if ($line -match '^guid:\s*([0-9a-fA-F]{32})\s*$') {
            $guid = $matches[1].ToLowerInvariant()
            continue
        }

        if ($line -match '^TextureImporter:\s*$') {
            $section = 'TextureImporter'
            continue
        }

        if ($section -eq '') { continue }

        if ($line -match '^[A-Za-z]') {
            if ($section -eq 'sprites') { & $flushSprite; $curSprite = $null }
            $section = ''
            continue
        }

        if ($line -match '^  ([A-Za-z0-9_]+):\s*(.*)$') {
            $k = $matches[1]
            $v = $matches[2].Trim()

            if ($section -eq 'sprites') {
                & $flushSprite
                $curSprite = $null
                $inRect = $false
                $inPivot = $false
            }
            $inTopPivot = $false

            switch ($k) {
                'spriteMode' {
                    $spriteMode = [int]$v
                    $section = 'TextureImporter'
                }
                'spritePixelsToUnits' {
                    $ppu = Parse-Double $v "$metaPath spritePixelsToUnits"
                    $section = 'TextureImporter'
                }
                'alignment' {
                    $defaultAlign = [int]$v
                    $section = 'TextureImporter'
                }
                'spritePivot' {
                    $section = 'TextureImporter'
                    $vec = Parse-InlineVec2 $v "$metaPath spritePivot"
                    if ($null -ne $vec) {
                        $defaultPivot = $vec
                    } else {
                        $inTopPivot = $true
                    }
                }
                'internalIDToNameTable' {
                    $section = 'internalIDToNameTable'
                    $pendingId = $null
                }
                'fileIDToRecycleName' {
                    $section = 'fileIDToRecycleName'
                }
                'spriteSheet' {
                    $section = 'spriteSheet'
                }
                default {
                    $section = 'TextureImporter'
                }
            }
            continue
        }

        if ($inTopPivot) {
            if ($line -match '^\s+x:\s*([^\s]+)') { $defaultPivot.x = Parse-Double $matches[1] "$metaPath spritePivot.x"; continue }
            if ($line -match '^\s+y:\s*([^\s]+)') { $defaultPivot.y = Parse-Double $matches[1] "$metaPath spritePivot.y"; continue }
        }

        if ($section -eq 'internalIDToNameTable') {
            if ($line -match '^\s+213:\s*(-?\d+)\s*$') {
                $pendingId = $matches[1]
            } elseif ($line -match '^\s+second:\s*(.+)$' -and $null -ne $pendingId) {
                $idToName[$pendingId] = Unquote-Yaml $matches[1]
                $pendingId = $null
            }
            continue
        }

        if ($section -eq 'fileIDToRecycleName') {
            if ($line -match '^\s+(-?\d+):\s*(.+)$') {
                $idToName[$matches[1]] = Unquote-Yaml $matches[2]
            }
            continue
        }

        if ($section -eq 'spriteSheet') {
            if ($line -match '^\s+sprites:\s*(.*)$') {
                if ($matches[1].Trim() -ne '[]') {
                    $section = 'sprites'
                }
            }
            continue
        }

        if ($section -eq 'sprites') {
            if ($line -match '^    - (?:serializedVersion|name):\s*(.*)$' -or $line -match '^      - (?:serializedVersion|name):\s*(.*)$') {
                & $flushSprite
                $inRect  = $false
                $inPivot = $false
                $curSprite = @{
                    name       = ''
                    rect       = @{ x = 0.0; y = 0.0; width = 0.0; height = 0.0 }
                    alignment  = 9
                    pivot      = @{ x = 0.5; y = 0.5 }
                    internalID = ''
                }
                if ($line -match '-\s+name:\s*(.+)$') {
                    $curSprite.name = Unquote-Yaml $matches[1]
                }
                continue
            }

            if ($null -eq $curSprite) { continue }

            if ($line -match '^    ([A-Za-z0-9_]+):') {
                & $flushSprite
                $curSprite = $null
                $inRect  = $false
                $inPivot = $false
                $section = 'spriteSheet'
                continue
            }

            if ($inRect) {
                if ($line -match '^\s+serializedVersion:\s*\d+\s*$') {
                    continue
                }
                if ($line -match '^\s+(x|y|width|height):\s*([^\s]+)') {
                    $axis = $matches[1]
                    $curSprite.rect[$axis] = Parse-Double $matches[2] "$metaPath rect.$axis"
                    continue
                }
                $inRect = $false
            }

            if ($inPivot) {
                if ($line -match '^\s+(x|y):\s*([^\s]+)') {
                    $axis = $matches[1]
                    $curSprite.pivot[$axis] = Parse-Double $matches[2] "$metaPath pivot.$axis"
                    continue
                }
                $inPivot = $false
            }

            if ($line -match '^\s+name:\s*(.+)$') {
                $curSprite.name = Unquote-Yaml $matches[1]
            } elseif ($line -match '^\s+rect:\s*(.*)$') {
                $rText = $matches[1].Trim()
                if ($rText -match 'x:\s*([^,\}\s]+).*?y:\s*([^,\}\s]+).*?width:\s*([^,\}\s]+).*?height:\s*([^,\}\s]+)') {
                    $curSprite.rect = @{
                        x      = Parse-Double $matches[1] "$metaPath rect.x"
                        y      = Parse-Double $matches[2] "$metaPath rect.y"
                        width  = Parse-Double $matches[3] "$metaPath rect.width"
                        height = Parse-Double $matches[4] "$metaPath rect.height"
                    }
                } else {
                    $inRect = $true
                }
            } elseif ($line -match '^\s+alignment:\s*(-?\d+)\s*$') {
                $curSprite.alignment = [int]$matches[1]
            } elseif ($line -match '^\s+pivot:\s*(.*)$') {
                $pText = $matches[1].Trim()
                $vec = Parse-InlineVec2 $pText "$metaPath pivot"
                if ($null -ne $vec) {
                    $curSprite.pivot = $vec
                } else {
                    $inPivot = $true
                }
            } elseif ($line -match '^\s+internalID:\s*(-?\d+)\s*$') {
                $curSprite.internalID = $matches[1]
            }
        }
    }

    if ($section -eq 'sprites') {
        & $flushSprite
    }

    if ([string]::IsNullOrWhiteSpace($guid)) {
        throw "Could not find GUID in $metaPath"
    }
    if ($ppu -le 0) {
        throw "Invalid or missing spritePixelsToUnits ($ppu) in $metaPath"
    }

    $resultSprites = New-Object System.Collections.Generic.List[hashtable]

    if ($spriteMode -eq 2) {
        if ($sheetSprites.Count -eq 0) {
            throw "spriteMode is 2 (Multiple) but no sprites were parsed from $metaPath"
        }
        $nameToIds = @{}
        foreach ($kv in $idToName.GetEnumerator()) {
            $n = $kv.Value
            if (-not $nameToIds.ContainsKey($n)) {
                $nameToIds[$n] = New-Object System.Collections.Generic.List[string]
            }
            $nameToIds[$n].Add($kv.Key)
        }

        foreach ($sp in $sheetSprites) {
            $ids = New-Object System.Collections.Generic.List[string]
            if (-not [string]::IsNullOrWhiteSpace($sp.internalID) -and $sp.internalID -ne '0') {
                $ids.Add($sp.internalID)
            }
            if ($nameToIds.ContainsKey($sp.name)) {
                foreach ($mappedId in $nameToIds[$sp.name]) {
                    if (-not $ids.Contains($mappedId)) {
                        $ids.Add($mappedId)
                    }
                }
            }
            if ($ids.Count -eq 0) {
                throw "Sprite '$($sp.name)' in $metaPath has no resolvable fileID/internalID."
            }

            $srcX = $sp.rect.x
            $srcY = $dims.height - $sp.rect.y - $sp.rect.height
            $resultSprites.Add(@{
                key     = "${guid}:$($ids[0])"
                fileIDs = @($ids)
                guid    = $guid
                name    = $sp.name
                file    = [System.IO.Path]::GetFileName($PngPath)
                srcX    = $srcX
                srcY    = $srcY
                srcW    = $sp.rect.width
                srcH    = $sp.rect.height
                pivotX  = $sp.pivot.x
                pivotY  = $sp.pivot.y
                ppu     = $ppu
            })
        }
    } elseif ($spriteMode -eq 1 -or $spriteMode -eq -1) {
        $piv = Resolve-Pivot $defaultAlign $defaultPivot.x $defaultPivot.y
        $ids = New-Object System.Collections.Generic.List[string]
        $ids.Add('21300000')
        foreach ($kv in $idToName.GetEnumerator()) {
            if (-not $ids.Contains($kv.Key)) {
                $ids.Add($kv.Key)
            }
        }
        $resultSprites.Add(@{
            key     = "${guid}:21300000"
            fileIDs = @($ids)
            guid    = $guid
            name    = [System.IO.Path]::GetFileNameWithoutExtension($PngPath)
            file    = [System.IO.Path]::GetFileName($PngPath)
            srcX    = 0.0
            srcY    = 0.0
            srcW    = [double]$dims.width
            srcH    = [double]$dims.height
            pivotX  = $piv.x
            pivotY  = $piv.y
            ppu     = $ppu
        })
    } else {
        throw "Unsupported spriteMode ($spriteMode) in $metaPath"
    }

    return @{
        guid    = $guid
        path    = $PngPath
        file    = [System.IO.Path]::GetFileName($PngPath)
        width   = $dims.width
        height  = $dims.height
        ppu     = $ppu
        sprites = $resultSprites
    }
}

function Parse-AnimClip([string]$AnimPath) {
    $lines = [System.IO.File]::ReadAllLines($AnimPath)

    $clipName   = ''
    $sampleRate = 0.0
    $startTime  = 0.0
    $stopTime   = 0.0
    $loopTime   = $true
    $inSettings = $false
    $inPPtr     = $false

    $pptrCurves   = New-Object System.Collections.Generic.List[hashtable]
    $curCurve     = $null
    $pendingTime  = $null
    $pendingValue = $false

    $flushCurve = {
        if ($null -ne $curCurve) {
            $pptrCurves.Add($curCurve)
            $curCurve = $null
        }
    }

    for ($i = 0; $i -lt $lines.Count; $i++) {
        $line = $lines[$i]

        if ($line -match '^  m_Name:\s*(.+)$') {
            $clipName = Unquote-Yaml $matches[1]
            continue
        }
        if ($line -match '^  m_SampleRate:\s*([^\s]+)\s*$') {
            $sampleRate = Parse-Double $matches[1] "$AnimPath m_SampleRate"
            continue
        }

        if ($line -match '^  m_AnimationClipSettings:\s*$') {
            if ($inPPtr) { & $flushCurve; $inPPtr = $false }
            $inSettings = $true
            continue
        }
        if ($line -match '^  m_PPtrCurves:\s*$') {
            $inSettings = $false
            $inPPtr = $true
            continue
        }
        if ($line -match '^  [A-Za-z]') {
            if ($inPPtr) { & $flushCurve; $inPPtr = $false }
            $inSettings = $false
            continue
        }

        if ($inSettings) {
            if ($line -match '^\s+m_StartTime:\s*([^\s]+)\s*$') {
                $startTime = Parse-Double $matches[1] "$AnimPath m_StartTime"
            } elseif ($line -match '^\s+m_StopTime:\s*([^\s]+)\s*$') {
                $stopTime = Parse-Double $matches[1] "$AnimPath m_StopTime"
            } elseif ($line -match '^\s+m_LoopTime:\s*(\d+)\s*$') {
                $loopTime = ([int]$matches[1] -ne 0)
            }
            continue
        }

        if ($inPPtr) {
            if ($line -match '^  - (?:serializedVersion|curve):') {
                & $flushCurve
                $curCurve = @{
                    attribute = ''
                    classID   = ''
                    keys      = New-Object System.Collections.Generic.List[hashtable]
                }
                $pendingTime  = $null
                $pendingValue = $false
                continue
            }
            if ($null -eq $curCurve) { continue }

            if ($line -match '^\s+- time:\s*([^\s]+)\s*$') {
                $pendingTime  = Parse-Double $matches[1] "$AnimPath key.time"
                $pendingValue = $false
                continue
            }
            if ($line -match '^\s+value:\s*\{([^}]*)\}\s*$') {
                $valBody = $matches[1]
                $fid  = ''
                $guid = ''
                if ($valBody -match 'fileID:\s*(-?\d+)') { $fid = $matches[1] }
                if ($valBody -match 'guid:\s*([0-9a-fA-F]{32})') { $guid = $matches[1].ToLowerInvariant() }
                if ($null -eq $pendingTime) {
                    throw "Keyframe value without time in $AnimPath (line $($i + 1))"
                }
                $curCurve.keys.Add(@{
                    time   = $pendingTime
                    fileID = $fid
                    guid   = $guid
                })
                $pendingTime  = $null
                $pendingValue = $false
                continue
            }
            if ($line -match '^\s+value:\s*$') {
                $pendingValue = $true
                continue
            }
            if ($pendingValue) {
                if ($line -match 'fileID:\s*(-?\d+)') {
                    $curFid = $matches[1]
                    if ($null -ne $pendingTime) {
                        $curCurve.keys.Add(@{ time = $pendingTime; fileID = $curFid; guid = '' })
                        $pendingTime = $null
                    }
                    continue
                }
                if ($line -match 'guid:\s*([0-9a-fA-F]{32})' -and $curCurve.keys.Count -gt 0) {
                    $curCurve.keys[$curCurve.keys.Count - 1].guid = $matches[1].ToLowerInvariant()
                    $pendingValue = $false
                    continue
                }
            }
            if ($line -match '^\s+attribute:\s*(.+)$') {
                $curCurve.attribute = Unquote-Yaml $matches[1]
                continue
            }
            if ($line -match '^\s+classID:\s*(\d+)\s*$') {
                $curCurve.classID = $matches[1]
                continue
            }
        }
    }

    if ($inPPtr) { & $flushCurve }

    if ([string]::IsNullOrWhiteSpace($clipName)) {
        $clipName = [System.IO.Path]::GetFileNameWithoutExtension($AnimPath)
    }

    $spriteCurve = $null
    foreach ($c in $pptrCurves) {
        if ($c.attribute -eq 'm_Sprite') {
            $spriteCurve = $c
            break
        }
    }
    if ($null -eq $spriteCurve) {
        throw "No m_Sprite PPtr curve found in animation clip: $AnimPath"
    }
    if ($spriteCurve.keys.Count -eq 0) {
        throw "m_Sprite curve has 0 keyframes in animation clip: $AnimPath"
    }

    $duration = $stopTime - $startTime
    if ($duration -le 0) {
        throw "Invalid clip duration ($duration s; start=$startTime, stop=$stopTime) in: $AnimPath"
    }

    $sortedKeys = @($spriteCurve.keys | Sort-Object { [double]$_.time })

    return @{
        name       = $clipName
        file       = [System.IO.Path]::GetFileName($AnimPath)
        sampleRate = $sampleRate
        startTime  = $startTime
        stopTime   = $stopTime
        duration   = $duration
        loopTime   = $loopTime
        keys       = $sortedKeys
    }
}

function Get-SpriteSuffix([string]$SpriteName) {
    if ($SpriteName -match '(\d+)$') {
        return $matches[1]
    }
    return $SpriteName
}

function Get-SafeFileName([string]$Name) {
    $invalid = [System.IO.Path]::GetInvalidFileNameChars()
    $sb = [System.Text.StringBuilder]::new($Name.Length)
    foreach ($ch in $Name.ToCharArray()) {
        if ($invalid -contains $ch) {
            [void]$sb.Append('_')
        } else {
            [void]$sb.Append($ch)
        }
    }
    return $sb.ToString()
}

# ---------------------------------------------------------------------------
# 1. Validate directories and file counts
# ---------------------------------------------------------------------------
if (-not (Test-Path -LiteralPath $AnimDir -PathType Container)) {
    throw "Animations directory not found: $AnimDir"
}
if (-not (Test-Path -LiteralPath $SpriteDir -PathType Container)) {
    throw "Sprites directory not found: $SpriteDir"
}

$animFiles = @(Get-ChildItem -LiteralPath $AnimDir -Filter '*.anim' -File | Sort-Object Name)
$pngFiles  = @(Get-ChildItem -LiteralPath $SpriteDir -Filter '*.png' -File | Sort-Object Name)

if ($animFiles.Count -ne $ExpectedClipCount) {
    throw "Expected $ExpectedClipCount .anim clips in '$AnimDir', found $($animFiles.Count)."
}
if ($pngFiles.Count -eq 0) {
    throw "No .png files found in '$SpriteDir'."
}

# ---------------------------------------------------------------------------
# 2. Parse all PNGs and metas, build GUID:fileID lookup
# ---------------------------------------------------------------------------
$texturesByGuid = @{}
$spriteByLookup = @{}
$allSprites     = @{}

foreach ($png in $pngFiles) {
    $parsed = Parse-SpriteMeta $png.FullName
    if ($texturesByGuid.ContainsKey($parsed.guid)) {
        throw "Duplicate texture GUID '$($parsed.guid)' in $($parsed.file) and $($texturesByGuid[$parsed.guid].file)."
    }
    $texturesByGuid[$parsed.guid] = $parsed

    foreach ($sp in $parsed.sprites) {
        $allSprites[$sp.key] = $sp
        foreach ($fid in $sp.fileIDs) {
            $lookupKey = "$($sp.guid):$fid"
            if ($spriteByLookup.ContainsKey($lookupKey)) {
                throw "Duplicate sprite lookup key '$lookupKey' ($($sp.name) vs $($spriteByLookup[$lookupKey].name))."
            }
            $spriteByLookup[$lookupKey] = $sp
        }
    }
}

if ($allSprites.Count -ne $ExpectedSpriteCount) {
    throw "Expected $ExpectedSpriteCount sprites in '$SpriteDir', found $($allSprites.Count)."
}

# ---------------------------------------------------------------------------
# 3. Parse all 7 clips and resolve every keyframe in playback order
# ---------------------------------------------------------------------------
$referencedSpriteKeys = New-Object 'System.Collections.Generic.HashSet[string]'
$referencedGuids      = New-Object 'System.Collections.Generic.HashSet[string]'
$clips                = New-Object System.Collections.Generic.List[hashtable]

foreach ($af in $animFiles) {
    $clip = Parse-AnimClip $af.FullName
    $resolvedFrames = New-Object System.Collections.Generic.List[hashtable]

    foreach ($k in $clip.keys) {
        if ([string]::IsNullOrWhiteSpace($k.guid)) {
            throw "Unresolved keyframe (missing GUID, fileID='$($k.fileID)', time=$($k.time)) in $($clip.file)."
        }
        $lookupKey = "$($k.guid):$($k.fileID)"
        if (-not $spriteByLookup.ContainsKey($lookupKey)) {
            throw "Unresolved sprite reference '$lookupKey' at time $($k.time)s in $($clip.file)."
        }
        $sp = $spriteByLookup[$lookupKey]
        [void]$referencedSpriteKeys.Add($sp.key)
        [void]$referencedGuids.Add($sp.guid)

        $resolvedFrames.Add(@{
            time   = [double]$k.time
            sprite = $sp
        })
    }

    $clips.Add(@{
        name       = $clip.name
        file       = $clip.file
        sampleRate = [double]$clip.sampleRate
        startTime  = [double]$clip.startTime
        stopTime   = [double]$clip.stopTime
        duration   = [double]$clip.duration
        loopTime   = [bool]$clip.loopTime
        frames     = @($resolvedFrames)
    })
}

$unreferenced = New-Object System.Collections.Generic.List[string]
foreach ($spKey in ($allSprites.Keys | Sort-Object)) {
    if (-not $referencedSpriteKeys.Contains($spKey)) {
        $sp = $allSprites[$spKey]
        $unreferenced.Add("$($sp.file) :: $($sp.name) [$spKey]")
    }
}
if ($unreferenced.Count -gt 0) {
    $detail = ($unreferenced | ForEach-Object { "  - $_" }) -join [Environment]::NewLine
    throw "$($unreferenced.Count) of $ExpectedSpriteCount sprites are not referenced by any clip:`n$detail"
}

# ---------------------------------------------------------------------------
# 4. Ensure output directory exists and load referenced PNG textures
# ---------------------------------------------------------------------------
if (-not (Test-Path -LiteralPath $OutputPath -PathType Container)) {
    [void](New-Item -ItemType Directory -Path $OutputPath -Force)
}

$bitmapsByGuid = @{}
$bgColor       = [System.Drawing.Color]::FromArgb(255, 30, 41, 59)       # #1e293b slate gray
$basePen       = [System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(72, 148, 163, 184), 1.0)
$tickPen       = [System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(108, 148, 163, 184), 1.0)
$borderPen     = [System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(40, 148, 163, 184), 1.0)
$labelBrush    = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(220, 226, 232, 240))
$labelFont     = [System.Drawing.Font]::new('Segoe UI', 8.0, [System.Drawing.FontStyle]::Regular, [System.Drawing.GraphicsUnit]::Point)
$imgAttrs      = [System.Drawing.Imaging.ImageAttributes]::new()
$imgAttrs.SetWrapMode([System.Drawing.Drawing2D.WrapMode]::TileFlipXY)

try {
    foreach ($guid in ($referencedGuids | Sort-Object)) {
        $tex = $texturesByGuid[$guid]
        $bitmapsByGuid[$guid] = [System.Drawing.Bitmap]::FromFile($tex.path)
    }

    # -----------------------------------------------------------------------
    # 5. Render one compact contact sheet PNG per clip & print sequence info
    # -----------------------------------------------------------------------
    foreach ($clip in $clips) {
        $frameCount = $clip.frames.Count
        $cols = $GridCols
        $rows = $GridRows
        if ($frameCount -gt ($cols * $rows)) {
            $rows = [int][Math]::Ceiling($frameCount / [double]$cols)
            Write-Warning "Clip '$($clip.name)' has $frameCount frames (> $($cols * $GridRows)); expanding grid to ${cols}x${rows} so no frames are dropped."
        }

        $sheetW = $cols * $CellWidth
        $sheetH = $rows * $CellHeight
        $outFileName = "$(Get-SafeFileName $clip.name).png"
        $outFilePath = Join-Path $OutputPath $outFileName

        $sheet = [System.Drawing.Bitmap]::new($sheetW, $sheetH, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $g = [System.Drawing.Graphics]::FromImage($sheet)
        try {
            $g.Clear($bgColor)
            $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::Half

            for ($idx = 0; $idx -lt $frameCount; $idx++) {
                $col = $idx % $cols
                $row = [int][Math]::Floor($idx / $cols)
                $cellX = $col * $CellWidth
                $cellY = $row * $CellHeight

                $originX = $cellX + $RootX
                $originY = $cellY + $RootY

                # Subtle cell border
                $g.DrawRectangle($borderPen, $cellX, $cellY, $CellWidth - 1, $CellHeight - 1)

                # Faint foot baseline (world y = 0) and center tick (world x = 0)
                $g.DrawLine($basePen, [float]($cellX + 8), [float]$originY, [float]($cellX + $CellWidth - 8), [float]$originY)
                $g.DrawLine($tickPen, [float]$originX, [float]($originY - 4), [float]$originX, [float]($originY + 4))

                $kf = $clip.frames[$idx]
                $sp = $kf.sprite
                $texBmp = $bitmapsByGuid[$sp.guid]

                $drawW = ($sp.srcW / $sp.ppu) * $PxPerUnit
                $drawH = ($sp.srcH / $sp.ppu) * $PxPerUnit
                $drawX = $originX - ($sp.pivotX * $drawW)
                $drawY = $originY - ((1.0 - $sp.pivotY) * $drawH)

                # Nearest-neighbor when upscaling, high-quality bicubic when downscaling (matches PreviewAtreus.ps1)
                if ($drawH -ge ($sp.srcH * 0.99)) {
                    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::NearestNeighbor
                } else {
                    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
                }

                $destPoints = [System.Drawing.PointF[]]@(
                    [System.Drawing.PointF]::new([float]$drawX, [float]$drawY),
                    [System.Drawing.PointF]::new([float]($drawX + $drawW), [float]$drawY),
                    [System.Drawing.PointF]::new([float]$drawX, [float]($drawY + $drawH))
                )
                $srcRect = [System.Drawing.RectangleF]::new(
                    [float]$sp.srcX,
                    [float]$sp.srcY,
                    [float]$sp.srcW,
                    [float]$sp.srcH
                )
                $g.DrawImage($texBmp, $destPoints, $srcRect, [System.Drawing.GraphicsUnit]::Pixel, $imgAttrs)

                # Small numeric sprite suffix in top-left corner
                $suffix = Get-SpriteSuffix $sp.name
                $g.DrawString($suffix, $labelFont, $labelBrush, [float]($cellX + 5), [float]($cellY + 4))
            }

            $sheet.Save($outFilePath, [System.Drawing.Imaging.ImageFormat]::Png)
        }
        finally {
            $g.Dispose()
            $sheet.Dispose()
        }

        # Print timings and actual sprite names in playback order
        Write-Host ""
        Write-Host ("=== {0} ({1}) ===" -f $clip.name, $clip.file)
        Write-Host ("Frames: {0} | Grid: {1}x{2} ({3}x{4}px) | SampleRate: {5:0.##} | Range: {6:0.0000}s..{7:0.0000}s | Duration: {8:0.0000}s | Loop: {9}" -f `
            $frameCount, $cols, $rows, $sheetW, $sheetH, $clip.sampleRate, $clip.startTime, $clip.stopTime, $clip.duration, $clip.loopTime)
        Write-Host "Saved: $outFilePath"

        for ($idx = 0; $idx -lt $frameCount; $idx++) {
            $kf = $clip.frames[$idx]
            $sp = $kf.sprite
            $nextTime = if ($idx -lt ($frameCount - 1)) { [double]$clip.frames[$idx + 1].time } else { $clip.stopTime }
            $dt = $nextTime - [double]$kf.time
            $suffix = Get-SpriteSuffix $sp.name
            Write-Host ("  [{0,2}] t={1,7:0.0000}s (dt={2,6:0.0000}s)  #{3,-4} {4}  pivot=({5:0.####}, {6:0.####})  rect={7:0.##}x{8:0.##}" -f `
                ($idx + 1), [double]$kf.time, $dt, $suffix, $sp.name, $sp.pivotX, $sp.pivotY, $sp.srcW, $sp.srcH)
        }
    }

    Write-Host ""
    Write-Host ("Done: {0} clips rendered | {1}/{2} sprites referenced | OutputDir: {3}" -f `
        $clips.Count, $referencedSpriteKeys.Count, $allSprites.Count, $OutputPath)
}
finally {
    foreach ($bmp in $bitmapsByGuid.Values) {
        $bmp.Dispose()
    }
    $imgAttrs.Dispose()
    $labelFont.Dispose()
    $labelBrush.Dispose()
    $borderPen.Dispose()
    $tickPen.Dispose()
    $basePen.Dispose()
}
