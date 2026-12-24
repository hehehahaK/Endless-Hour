[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$OutputFile,

    [Parameter(Mandatory = $false)]
    [string]$ProjectRoot
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$Invariant = [System.Globalization.CultureInfo]::InvariantCulture
$NumStyle  = [System.Globalization.NumberStyles]::Float

if ([string]::IsNullOrWhiteSpace($ProjectRoot)) {
    $ProjectRoot = Split-Path -Parent $PSScriptRoot
}
$ProjectRoot = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($ProjectRoot)
$OutputPath  = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputFile)

$AnimDir   = Join-Path $ProjectRoot 'Assets/Animations/LV5/Reforged'
$SpriteDir = Join-Path $ProjectRoot 'Assets/PlayerSprites/LV5/Reforged'

$ExpectedClipCount   = 7
$ExpectedSpriteCount = 126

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

    $guid            = $null
    $spriteMode      = -1
    $ppu             = 0.0
    $defaultPivot    = @{ x = 0.5; y = 0.5 }
    $defaultAlign    = 9
    $idToName        = @{} # fileID string -> sprite name
    $sheetSprites    = New-Object System.Collections.Generic.List[hashtable]

    $section         = '' # '', 'TextureImporter', 'internalIDToNameTable', 'fileIDToRecycleName', 'spriteSheet', 'sprites'
    $pendingId       = $null
    $curSprite       = $null
    $inRect          = $false
    $inPivot         = $false
    $inTopPivot      = $false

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

        # Top-level key exits TextureImporter
        if ($line -match '^[A-Za-z]') {
            if ($section -eq 'sprites') { & $flushSprite; $curSprite = $null }
            $section = ''
            continue
        }

        # Direct children of TextureImporter (indent 2)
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
            # Detect start of a new sprite item inside spriteSheet.sprites
            if ($line -match '^    - (?:serializedVersion|name):\s*(.*)$' -or $line -match '^      - (?:serializedVersion|name):\s*(.*)$') {
                & $flushSprite
                $inRect  = $false
                $inPivot = $false
                $curSprite = @{
                    name      = ''
                    rect      = @{ x = 0.0; y = 0.0; width = 0.0; height = 0.0 }
                    alignment = 9
                    pivot     = @{ x = 0.5; y = 0.5 }
                    internalID = ''
                }
                if ($line -match '-\s+name:\s*(.+)$') {
                    $curSprite.name = Unquote-Yaml $matches[1]
                }
                continue
            }

            if ($null -eq $curSprite) {
                # Exit sprites if we hit another spriteSheet property (e.g. outline, physicsShape, nameFileIdTable)
                continue
            }

            # End of sprites list if we hit another indent-4 key under spriteSheet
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
                    $numText = $matches[2]
                    $curSprite.rect[$axis] = Parse-Double $numText "$metaPath rect.$axis"
                    continue
                }
                $inRect = $false
            }

            if ($inPivot) {
                if ($line -match '^\s+(x|y):\s*([^\s]+)') {
                    $axis = $matches[1]
                    $numText = $matches[2]
                    $curSprite.pivot[$axis] = Parse-Double $numText "$metaPath pivot.$axis"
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

# 1. Validate directories and file counts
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

# 2. Parse all PNGs and metas, build GUID:fileID lookup
$texturesByGuid = @{}
$spriteByLookup = @{}
$allSprites     = @{} # canonical key -> sprite hashtable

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

# 3. Parse all 7 clips and resolve every keyframe
$referencedSpriteKeys = New-Object 'System.Collections.Generic.HashSet[string]'
$referencedGuids      = New-Object 'System.Collections.Generic.HashSet[string]'
$outputClips          = New-Object System.Collections.Generic.List[hashtable]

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
            time   = [Math]::Round([double]$k.time, 6)
            sprite = $sp.key
        })
    }

    $outputClips.Add(@{
        name       = $clip.name
        file       = $clip.file
        sampleRate = [Math]::Round([double]$clip.sampleRate, 4)
        startTime  = [Math]::Round([double]$clip.startTime, 6)
        stopTime   = [Math]::Round([double]$clip.stopTime, 6)
        duration   = [Math]::Round([double]$clip.duration, 6)
        loopTime   = [bool]$clip.loopTime
        frames     = @($resolvedFrames)
    })
}

# 4. Ensure every one of the 126 sprites is referenced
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

# 5. Embed base64 PNGs once per texture GUID
$outputTextures = @{}
foreach ($guid in ($referencedGuids | Sort-Object)) {
    $tex = $texturesByGuid[$guid]
    $bytes = [System.IO.File]::ReadAllBytes($tex.path)
    $b64 = [Convert]::ToBase64String($bytes)
    $outputTextures[$guid] = @{
        file   = $tex.file
        width  = $tex.width
        height = $tex.height
        data   = "data:image/png;base64,$b64"
    }
}

$outputSprites = @{}
foreach ($spKey in ($allSprites.Keys | Sort-Object)) {
    $sp = $allSprites[$spKey]
    $outputSprites[$spKey] = @{
        name   = $sp.name
        guid   = $sp.guid
        srcX   = [Math]::Round([double]$sp.srcX, 4)
        srcY   = [Math]::Round([double]$sp.srcY, 4)
        srcW   = [Math]::Round([double]$sp.srcW, 4)
        srcH   = [Math]::Round([double]$sp.srcH, 4)
        pivotX = [Math]::Round([double]$sp.pivotX, 6)
        pivotY = [Math]::Round([double]$sp.pivotY, 6)
        ppu    = [Math]::Round([double]$sp.ppu, 4)
    }
}

$payload = @{
    title          = 'Atreus / Level V'
    spriteCount    = $allSprites.Count
    referencedCount = $referencedSpriteKeys.Count
    clipCount      = $outputClips.Count
    textures       = $outputTextures
    sprites        = $outputSprites
    clips          = @($outputClips)
}

$json = ($payload | ConvertTo-Json -Depth 10 -Compress).Replace('</', '<\/')

$htmlTemplate = @'
<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>Atreus / Level V</title>
<style>
  :root {
    --bg: #0f172a;
    --surface: #1e293b;
    --panel: #162032;
    --border: #2c3b52;
    --text: #e2e8f0;
    --muted: #94a3b8;
    --accent: #38bdf8;
    --accent-dim: rgba(56, 189, 248, 0.16);
  }
  * { box-sizing: border-box; }
  html, body {
    margin: 0;
    padding: 0;
    background: var(--bg);
    color: var(--text);
    font-family: -apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, Helvetica, Arial, sans-serif;
    -webkit-font-smoothing: antialiased;
  }
  .wrap {
    max-width: 1180px;
    margin: 0 auto;
    padding: 20px 20px 28px;
  }
  header {
    display: flex;
    flex-wrap: wrap;
    align-items: baseline;
    justify-content: space-between;
    gap: 10px 20px;
    margin-bottom: 14px;
  }
  h1 {
    margin: 0;
    font-size: 1.25rem;
    font-weight: 650;
    letter-spacing: 0.02em;
    color: #f8fafc;
  }
  .meta {
    font-size: 0.78rem;
    color: var(--muted);
    font-variant-numeric: tabular-nums;
  }
  .controls {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    gap: 8px;
    padding: 8px 10px;
    background: var(--panel);
    border: 1px solid var(--border);
    border-radius: 8px;
    margin-bottom: 16px;
  }
  .group {
    display: flex;
    align-items: center;
    gap: 4px;
  }
  .sep {
    width: 1px;
    height: 20px;
    background: var(--border);
    margin: 0 4px;
  }
  .speed-label {
    font-size: 0.72rem;
    color: var(--muted);
    margin-right: 4px;
    text-transform: uppercase;
    letter-spacing: 0.06em;
  }
  button {
    appearance: none;
    border: 1px solid var(--border);
    background: var(--surface);
    color: var(--text);
    font-size: 0.78rem;
    font-weight: 500;
    padding: 5px 10px;
    border-radius: 6px;
    cursor: pointer;
    line-height: 1.2;
    font-variant-numeric: tabular-nums;
    transition: border-color 0.12s, background 0.12s, color 0.12s;
  }
  button:hover {
    border-color: #475569;
    background: #253349;
  }
  button.active {
    border-color: var(--accent);
    background: var(--accent-dim);
    color: #e0f2fe;
  }
  #btn-pause {
    min-width: 72px;
  }
  .grid {
    display: grid;
    grid-template-columns: repeat(auto-fill, minmax(230px, 1fr));
    gap: 12px;
  }
  .tile {
    background: var(--panel);
    border: 1px solid var(--border);
    border-radius: 8px;
    overflow: hidden;
    display: flex;
    flex-direction: column;
  }
  .canvas-box {
    background: var(--surface);
    aspect-ratio: 4 / 3;
    width: 100%;
    position: relative;
  }
  canvas {
    display: block;
    width: 100%;
    height: 100%;
  }
  .tile-info {
    display: flex;
    align-items: baseline;
    justify-content: space-between;
    gap: 8px;
    padding: 7px 10px;
    border-top: 1px solid var(--border);
    font-size: 0.76rem;
  }
  .clip-name {
    font-weight: 600;
    color: #f1f5f9;
    white-space: nowrap;
    overflow: hidden;
    text-overflow: ellipsis;
  }
  .clip-stats {
    color: var(--muted);
    font-variant-numeric: tabular-nums;
    white-space: nowrap;
    font-size: 0.72rem;
  }
  .hint {
    margin-left: auto;
    font-size: 0.72rem;
    color: #64748b;
  }
  @media (max-width: 680px) {
    .hint { display: none; }
  }
</style>
</head>
<body>
<div class="wrap">
  <header>
    <h1>Atreus / Level V</h1>
    <div class="meta" id="summary"></div>
  </header>

  <div class="controls" role="toolbar" aria-label="Playback controls">
    <div class="group">
      <button id="btn-pause" type="button" title="Pause / Play (Space)">Pause</button>
      <button id="btn-prev" type="button" title="Previous frame (Left Arrow)">&#9664;</button>
      <button id="btn-next" type="button" title="Next frame (Right Arrow)">&#9654;</button>
    </div>
    <div class="sep"></div>
    <div class="group" id="speed-group" aria-label="Playback speed">
      <span class="speed-label">Speed</span>
      <button type="button" data-speed="0.1">0.1&times;</button>
      <button type="button" data-speed="0.25">0.25&times;</button>
      <button type="button" data-speed="0.5">0.5&times;</button>
      <button type="button" data-speed="1" class="active">1&times;</button>
      <button type="button" data-speed="1.5">1.5&times;</button>
      <button type="button" data-speed="2">2&times;</button>
    </div>
    <div class="sep"></div>
    <div class="group">
      <button id="btn-mirror" type="button" title="Mirror horizontally (M)">Mirror</button>
    </div>
    <span class="hint">Space: pause &middot; &larr;/&rarr;: step &middot; M: mirror</span>
  </div>

  <main class="grid" id="grid"></main>
</div>

<script>
(function () {
  "use strict";

  var DATA = __PREVIEW_DATA_JSON__;

  var state = {
    paused: false,
    speed: 1,
    mirror: false
  };

  function toArray(v) {
    return Array.isArray(v) ? v : (v == null ? [] : [v]);
  }

  var EXACT_LABEL_MAP = {
    Atreusairattack6: "Air",
    AtreusAttacks16: "Attack",
    Atreusfalling6: "Fall",
    Atreusidle6: "Idle",
    Atreusjumping6: "Jump",
    Atreusrunning6: "Run",
    Atreuswalking6: "Walk"
  };

  var LABEL_MAP = {
    idle: "Idle",
    walk: "Walk",
    run: "Run",
    jump: "Jump",
    fall: "Fall",
    air: "Air",
    attack: "Attack",
    slash: "Attack",
    dash: "Dash",
    hurt: "Hurt",
    hit: "Hurt",
    death: "Death",
    die: "Death",
    land: "Land"
  };

  function cleanLabel(name) {
    var raw = String(name || "");
    if (Object.prototype.hasOwnProperty.call(EXACT_LABEL_MAP, raw)) {
      return EXACT_LABEL_MAP[raw];
    }
    var spaced = raw
      .replace(/[_-]+/g, " ")
      .replace(/([a-z0-9])([A-Z])/g, "$1 $2")
      .replace(/([A-Z]+)([A-Z][a-z])/g, "$1 $2")
      .replace(/\s+/g, " ")
      .trim();
    var tokens = spaced ? spaced.split(" ") : [];
    var filtered = tokens.filter(function (t) {
      return !/^(atreus|player|lv\d+|reforged|anim|animation|clip)$/i.test(t);
    });
    var cleaned = (filtered.length > 0 ? filtered : tokens).join(" ").trim();
    var key = cleaned.toLowerCase();
    return Object.prototype.hasOwnProperty.call(LABEL_MAP, key) ? LABEL_MAP[key] : cleaned;
  }

  var clips = toArray(DATA.clips);
  clips.forEach(function (c) {
    c.frames = toArray(c.frames);
  });

  // Compute shared world-space bounds relative to each frame's pivot
  var minL = Infinity, maxR = -Infinity, minB = Infinity, maxT = -Infinity;
  Object.keys(DATA.sprites).forEach(function (key) {
    var s = DATA.sprites[key];
    var w = s.srcW / s.ppu;
    var h = s.srcH / s.ppu;
    var l = -s.pivotX * w;
    var r = (1 - s.pivotX) * w;
    var b = -s.pivotY * h;
    var t = (1 - s.pivotY) * h;
    if (l < minL) minL = l;
    if (r > maxR) maxR = r;
    if (b < minB) minB = b;
    if (t > maxT) maxT = t;
  });

  var padX = Math.max((maxR - minL) * 0.14, 0.08);
  var padY = Math.max((maxT - minB) * 0.14, 0.08);
  var worldW = (maxR - minL) + padX * 2;
  var worldH = (maxT - minB) + padY * 2;
  var worldMidX = (minL + maxR) * 0.5;
  var worldMidY = (minB + maxT) * 0.5;

  document.getElementById("summary").textContent =
    clips.length + " clips \u00b7 " + DATA.referencedCount + "/" + DATA.spriteCount + " sprites";

  // Load embedded base64 images
  var images = {};
  var texGuids = Object.keys(DATA.textures);
  var remaining = texGuids.length;

  function frameIndexAt(clip, t) {
    var frames = clip.frames;
    var idx = 0;
    for (var i = 0; i < frames.length; i++) {
      if (frames[i].time <= t + 1e-6) {
        idx = i;
      } else {
        break;
      }
    }
    return idx;
  }

  // Build tile DOM
  var grid = document.getElementById("grid");
  var tiles = clips.map(function (clip) {
    var el = document.createElement("section");
    el.className = "tile";

    var box = document.createElement("div");
    box.className = "canvas-box";

    var canvas = document.createElement("canvas");
    box.appendChild(canvas);

    var info = document.createElement("div");
    info.className = "tile-info";

    var nameEl = document.createElement("div");
    nameEl.className = "clip-name";
    nameEl.textContent = cleanLabel(clip.name);
    nameEl.title = clip.name + " (" + clip.file + ")";

    var statsEl = document.createElement("div");
    statsEl.className = "clip-stats";

    info.appendChild(nameEl);
    info.appendChild(statsEl);
    el.appendChild(box);
    el.appendChild(info);
    grid.appendChild(el);

    return {
      clip: clip,
      canvas: canvas,
      ctx: canvas.getContext("2d"),
      statsEl: statsEl,
      time: 0,
      lastIdx: -1,
      width: 0,
      height: 0,
      dpr: 1
    };
  });

  function resizeTiles() {
    var dpr = Math.min(window.devicePixelRatio || 1, 2);
    tiles.forEach(function (tile) {
      var rect = tile.canvas.getBoundingClientRect();
      var w = Math.max(1, Math.round(rect.width));
      var h = Math.max(1, Math.round(rect.height));
      if (w !== tile.width || h !== tile.height || dpr !== tile.dpr) {
        tile.width = w;
        tile.height = h;
        tile.dpr = dpr;
        tile.canvas.width = Math.round(w * dpr);
        tile.canvas.height = Math.round(h * dpr);
      }
    });
  }

  function renderTile(tile) {
    var ctx = tile.ctx;
    var w = tile.width;
    var h = tile.height;
    if (w <= 0 || h <= 0) return;

    ctx.save();
    ctx.setTransform(tile.dpr, 0, 0, tile.dpr, 0, 0);

    // Solid dark slate backdrop
    ctx.fillStyle = "#1e293b";
    ctx.fillRect(0, 0, w, h);

    // Shared world-to-canvas transform across all tiles
    var pxPerUnit = Math.min(w / worldW, h / worldH);
    var originX = w * 0.5 - worldMidX * pxPerUnit;
    var originY = h * 0.5 + worldMidY * pxPerUnit;

    // Subtle ground line (world y = 0) and pivot tick (world x = 0)
    var groundY = Math.round(originY) + 0.5;
    ctx.strokeStyle = "rgba(148, 163, 184, 0.28)";
    ctx.lineWidth = 1;
    ctx.beginPath();
    ctx.moveTo(10, groundY);
    ctx.lineTo(w - 10, groundY);
    ctx.stroke();

    ctx.strokeStyle = "rgba(148, 163, 184, 0.40)";
    ctx.beginPath();
    ctx.moveTo(Math.round(originX) + 0.5, groundY - 4);
    ctx.lineTo(Math.round(originX) + 0.5, groundY + 4);
    ctx.stroke();

    var idx = frameIndexAt(tile.clip, tile.time);
    var kf = tile.clip.frames[idx];
    var sp = DATA.sprites[kf.sprite];
    var img = images[sp.guid];

    if (img && img.complete && img.naturalWidth > 0) {
      var drawW = (sp.srcW / sp.ppu) * pxPerUnit;
      var drawH = (sp.srcH / sp.ppu) * pxPerUnit;
      var drawX = -sp.pivotX * drawW;
      var drawY = -(1 - sp.pivotY) * drawH;

      var upscaling = drawH >= sp.srcH * 0.99;
      ctx.imageSmoothingEnabled = !upscaling;
      if (!upscaling) ctx.imageSmoothingQuality = "high";

      ctx.translate(originX, originY);
      if (state.mirror) ctx.scale(-1, 1);

      ctx.drawImage(
        img,
        sp.srcX, sp.srcY, sp.srcW, sp.srcH,
        drawX, drawY, drawW, drawH
      );
    }

    ctx.restore();

    if (idx !== tile.lastIdx) {
      tile.lastIdx = idx;
      tile.statsEl.textContent =
        (idx + 1) + "/" + tile.clip.frames.length + " \u00b7 " + tile.clip.duration.toFixed(2) + "s";
    }
  }

  function renderAll() {
    for (var i = 0; i < tiles.length; i++) {
      renderTile(tiles[i]);
    }
  }

  var btnPause  = document.getElementById("btn-pause");
  var btnPrev   = document.getElementById("btn-prev");
  var btnNext   = document.getElementById("btn-next");
  var btnMirror = document.getElementById("btn-mirror");
  var speedBtns = Array.prototype.slice.call(document.querySelectorAll("#speed-group button[data-speed]"));

  function setPaused(p) {
    state.paused = !!p;
    btnPause.textContent = state.paused ? "Play" : "Pause";
    btnPause.classList.toggle("active", state.paused);
  }

  function stepFrames(delta) {
    setPaused(true);
    tiles.forEach(function (tile) {
      var n = tile.clip.frames.length;
      if (n === 0) return;
      var cur = frameIndexAt(tile.clip, tile.time);
      var next = (cur + delta + n) % n;
      tile.time = tile.clip.frames[next].time;
    });
    renderAll();
  }

  function setSpeed(s) {
    state.speed = s;
    speedBtns.forEach(function (b) {
      b.classList.toggle("active", Math.abs(parseFloat(b.getAttribute("data-speed")) - s) < 1e-9);
    });
  }

  function toggleMirror() {
    state.mirror = !state.mirror;
    btnMirror.classList.toggle("active", state.mirror);
    renderAll();
  }

  btnPause.addEventListener("click", function () { setPaused(!state.paused); });
  btnPrev.addEventListener("click", function () { stepFrames(-1); });
  btnNext.addEventListener("click", function () { stepFrames(1); });
  btnMirror.addEventListener("click", toggleMirror);

  speedBtns.forEach(function (b) {
    b.addEventListener("click", function () {
      setSpeed(parseFloat(b.getAttribute("data-speed")));
    });
  });

  window.addEventListener("keydown", function (e) {
    if (e.target && (e.target.tagName === "INPUT" || e.target.tagName === "TEXTAREA")) return;
    if (e.code === "Space") {
      e.preventDefault();
      setPaused(!state.paused);
    } else if (e.code === "ArrowLeft") {
      e.preventDefault();
      stepFrames(-1);
    } else if (e.code === "ArrowRight") {
      e.preventDefault();
      stepFrames(1);
    } else if (e.key === "m" || e.key === "M") {
      toggleMirror();
    }
  });

  window.addEventListener("resize", function () {
    resizeTiles();
    renderAll();
  });

  var lastNow = performance.now();
  function tick(now) {
    var dt = Math.min((now - lastNow) * 0.001, 0.1);
    lastNow = now;

    if (!state.paused) {
      tiles.forEach(function (tile) {
        var dur = tile.clip.duration;
        if (dur > 0) {
          tile.time = (tile.time + dt * state.speed) % dur;
        }
      });
    }
    renderAll();
    requestAnimationFrame(tick);
  }

  function start() {
    resizeTiles();
    renderAll();
    lastNow = performance.now();
    requestAnimationFrame(tick);
  }

  if (remaining === 0) {
    start();
  } else {
    texGuids.forEach(function (guid) {
      var img = new Image();
      img.onload = img.onerror = function () {
        remaining--;
        if (remaining === 0) start();
      };
      img.src = DATA.textures[guid].data;
      images[guid] = img;
    });
  }
})();
</script>
</body>
</html>
'@

$html = $htmlTemplate.Replace('__PREVIEW_DATA_JSON__', $json)

$outDir = Split-Path -Parent $OutputPath
if (-not [string]::IsNullOrWhiteSpace($outDir) -and -not (Test-Path -LiteralPath $outDir)) {
    [void](New-Item -ItemType Directory -Path $outDir -Force)
}

[System.IO.File]::WriteAllText($OutputPath, $html, [System.Text.UTF8Encoding]::new($false))

Write-Host "Generated: $OutputPath"
Write-Host ("Clips: {0} | Sprites referenced: {1}/{2} | Textures embedded: {3} | Size: {4:N1} KB" -f `
    $outputClips.Count, $referencedSpriteKeys.Count, $allSprites.Count, $outputTextures.Count, ($html.Length / 1024.0))
