[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$Source
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# Expected sprite counts at the root of -Source (142 animation frames + Atreus-hero.png).
$ReforgedSequences = @(
    @{ Name = 'Idle';   Count = 16 },
    @{ Name = 'Walk';   Count = 16 },
    @{ Name = 'Run';    Count = 16 },
    @{ Name = 'Jump';   Count = 18 },
    @{ Name = 'Fall';   Count = 16 },
    @{ Name = 'Air';    Count = 22 },
    @{ Name = 'Attack'; Count = 22 }
)
$DodgeCount = 16
$ExpectedWidth = 192
$ExpectedHeight = 160

$Utf8NoBom = New-Object System.Text.UTF8Encoding($false)

function Get-DeterministicGuid {
    param([Parameter(Mandatory = $true)][string]$Seed)
    $sha = [System.Security.Cryptography.SHA256]::Create()
    try {
        $bytes = $sha.ComputeHash([System.Text.Encoding]::UTF8.GetBytes($Seed))
    }
    finally {
        $sha.Dispose()
    }
    $sb = New-Object System.Text.StringBuilder 32
    for ($i = 0; $i -lt 16; $i++) {
        [void]$sb.Append($bytes[$i].ToString('x2'))
    }
    return $sb.ToString()
}

function Get-FileSha256 {
    param([Parameter(Mandatory = $true)][string]$Path)
    $sha = [System.Security.Cryptography.SHA256]::Create()
    $stream = [System.IO.File]::OpenRead($Path)
    try {
        $hash = $sha.ComputeHash($stream)
    }
    finally {
        $stream.Dispose()
        $sha.Dispose()
    }
    return [System.BitConverter]::ToString($hash).Replace('-', '').ToLowerInvariant()
}

function Get-PngDimensions {
    param([Parameter(Mandatory = $true)][string]$Path)
    $stream = [System.IO.File]::OpenRead($Path)
    try {
        $header = New-Object byte[] 24
        $read = $stream.Read($header, 0, 24)
        if ($read -lt 24) {
            return $null
        }
        $sig = @(0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A)
        for ($i = 0; $i -lt 8; $i++) {
            if ($header[$i] -ne $sig[$i]) {
                return $null
            }
        }
        # IHDR chunk type at offset 12..15.
        if ($header[12] -ne 0x49 -or $header[13] -ne 0x48 -or $header[14] -ne 0x44 -or $header[15] -ne 0x52) {
            return $null
        }
        $width = (([uint32]$header[16] -shl 24) -bor ([uint32]$header[17] -shl 16) -bor ([uint32]$header[18] -shl 8) -bor [uint32]$header[19])
        $height = (([uint32]$header[20] -shl 24) -bor ([uint32]$header[21] -shl 16) -bor ([uint32]$header[22] -shl 8) -bor [uint32]$header[23])
        return @{ Width = [int]$width; Height = [int]$height }
    }
    finally {
        $stream.Dispose()
    }
}

function Get-MetaGuid {
    param([Parameter(Mandatory = $true)][string]$Content)
    $m = [regex]::Match($Content, '(?m)^guid:\s*([0-9a-fA-F]{32})\s*$')
    if (-not $m.Success) {
        return $null
    }
    return $m.Groups[1].Value.ToLowerInvariant()
}

function Update-SpriteMetaContent {
    param(
        [Parameter(Mandatory = $true)][string]$Content,
        [Parameter(Mandatory = $true)][string]$MetaPath
    )

    $originalGuid = Get-MetaGuid -Content $Content
    if (-not $originalGuid) {
        throw "Could not locate valid 32-hex guid in meta file: $MetaPath"
    }

    $updated = $Content

    $replacements = @(
        @{ Name = 'enableMipMap';        Pattern = '(?m)^(    enableMipMap:\s*)\d+';                           Value = '${1}0' },
        @{ Name = 'filterMode';          Pattern = '(?m)^(    filterMode:\s*)\d+';                             Value = '${1}0' },
        @{ Name = 'spriteMeshType';      Pattern = '(?m)^(  spriteMeshType:\s*)\d+';                           Value = '${1}0' },
        @{ Name = 'alignment';           Pattern = '(?m)^(  alignment:\s*)\d+';                                Value = '${1}9' },
        @{ Name = 'spritePivot';         Pattern = '(?m)^(  spritePivot:\s*)\{[^\}]*\}';                       Value = '${1}{x: 0.5, y: 0.2}' },
        @{ Name = 'spritePixelsToUnits'; Pattern = '(?m)^(  spritePixelsToUnits:\s*)[0-9.eE+-]+';              Value = '${1}36' },
        @{ Name = 'textureCompression';  Pattern = '(?m)^(    textureCompression:\s*)\d+';                     Value = '${1}0' }
    )

    foreach ($rule in $replacements) {
        if (-not [regex]::IsMatch($updated, $rule.Pattern)) {
            throw "Required TextureImporter field '$($rule.Name)' not found in meta file: $MetaPath"
        }
        $updated = [regex]::Replace($updated, $rule.Pattern, $rule.Value)
    }

    $newGuid = Get-MetaGuid -Content $updated
    if ($newGuid -ne $originalGuid) {
        throw "GUID preservation check failed for $MetaPath (expected $originalGuid, got $newGuid)."
    }

    return $updated
}

function New-SpriteMetaContent {
    param(
        [Parameter(Mandatory = $true)][string]$Guid,
        [Parameter(Mandatory = $true)][string]$SpriteId
    )
    $lines = @(
        'fileFormatVersion: 2',
        "guid: $Guid",
        'TextureImporter:',
        '  internalIDToNameTable: []',
        '  externalObjects: {}',
        '  serializedVersion: 12',
        '  mipmaps:',
        '    mipMapMode: 0',
        '    enableMipMap: 0',
        '    sRGBTexture: 1',
        '    linearTexture: 0',
        '    fadeOut: 0',
        '    borderMipMap: 0',
        '    mipMapsPreserveCoverage: 0',
        '    alphaTestReferenceValue: 0.5',
        '    mipMapFadeDistanceStart: 1',
        '    mipMapFadeDistanceEnd: 3',
        '  bumpmap:',
        '    convertToNormalMap: 0',
        '    externalNormalMap: 0',
        '    heightScale: 0.25',
        '    normalMapFilter: 0',
        '  isReadable: 0',
        '  streamingMipmaps: 0',
        '  streamingMipmapsPriority: 0',
        '  vTOnly: 0',
        '  ignoreMasterTextureLimit: 0',
        '  grayScaleToAlpha: 0',
        '  generateCubemap: 6',
        '  cubemapConvolution: 0',
        '  seamlessCubemap: 0',
        '  textureFormat: 1',
        '  maxTextureSize: 2048',
        '  textureSettings:',
        '    serializedVersion: 2',
        '    filterMode: 0',
        '    aniso: 1',
        '    mipBias: 0',
        '    wrapU: 1',
        '    wrapV: 1',
        '    wrapW: 1',
        '  nPOTScale: 0',
        '  lightmap: 0',
        '  compressionQuality: 50',
        '  spriteMode: 1',
        '  spriteExtrude: 1',
        '  spriteMeshType: 0',
        '  alignment: 9',
        '  spritePivot: {x: 0.5, y: 0.2}',
        '  spritePixelsToUnits: 36',
        '  spriteBorder: {x: 0, y: 0, z: 0, w: 0}',
        '  spriteGenerateFallbackPhysicsShape: 1',
        '  alphaUsage: 1',
        '  alphaIsTransparency: 1',
        '  spriteTessellationDetail: -1',
        '  textureType: 8',
        '  textureShape: 1',
        '  singleChannelComponent: 0',
        '  flipbookRows: 1',
        '  flipbookColumns: 1',
        '  maxTextureSizeSet: 0',
        '  compressionQualitySet: 0',
        '  textureFormatSet: 0',
        '  ignorePngGamma: 0',
        '  applyGammaDecoding: 0',
        '  cookieLightType: 0',
        '  platformSettings:',
        '  - serializedVersion: 3',
        '    buildTarget: DefaultTexturePlatform',
        '    maxTextureSize: 2048',
        '    resizeAlgorithm: 0',
        '    textureFormat: -1',
        '    textureCompression: 0',
        '    compressionQuality: 50',
        '    crunchedCompression: 0',
        '    allowsAlphaSplitting: 0',
        '    overridden: 0',
        '    androidETC2FallbackOverride: 0',
        '    forceMaximumCompressionQualityCompression: 0',
        '  spriteSheet:',
        '    serializedVersion: 2',
        '    sprites: []',
        '    outline: []',
        '    physicsShape: []',
        '    bones: []',
        "    spriteID: $SpriteId",
        '    internalID: 21300000',
        '    vertices: []',
        '    indices: ',
        '    edges: []',
        '    weights: []',
        '  spritePackingTag: ',
        '  pSDRemoveMatte: 0',
        '  pSDShowRemoveMatteOption: 0',
        '  userData: ',
        '  assetBundleName: ',
        '  assetBundleVariant: '
    )
    return ($lines -join "`n") + "`n"
}

function New-FolderMetaContent {
    param([Parameter(Mandatory = $true)][string]$Guid)
    $lines = @(
        'fileFormatVersion: 2',
        "guid: $Guid",
        'folderAsset: yes',
        'DefaultImporter:',
        '  externalObjects: {}',
        '  userData: ',
        '  assetBundleName: ',
        '  assetBundleVariant: '
    )
    return ($lines -join "`n") + "`n"
}

function Copy-FileIfChanged {
    param(
        [Parameter(Mandatory = $true)][string]$SourcePath,
        [Parameter(Mandatory = $true)][string]$DestPath
    )
    if ((Test-Path -LiteralPath $DestPath -PathType Leaf)) {
        if ((Get-FileSha256 -Path $SourcePath) -eq (Get-FileSha256 -Path $DestPath)) {
            return $false
        }
    }
    Copy-Item -LiteralPath $SourcePath -Destination $DestPath -Force
    return $true
}

function Write-TextIfChanged {
    param(
        [Parameter(Mandatory = $true)][string]$Path,
        [Parameter(Mandatory = $true)][string]$Content
    )
    if (Test-Path -LiteralPath $Path -PathType Leaf) {
        $existing = [System.IO.File]::ReadAllText($Path, $Utf8NoBom)
        if ($existing -ceq $Content) {
            return $false
        }
    }
    [System.IO.File]::WriteAllText($Path, $Content, $Utf8NoBom)
    return $true
}

# --- Validate paths ---
if (-not [System.IO.Path]::IsPathRooted($Source)) {
    throw "-Source must be an absolute path. Got: $Source"
}
$SourcePath = [System.IO.Path]::GetFullPath($Source)
if (-not (Test-Path -LiteralPath $SourcePath -PathType Container)) {
    throw "Source folder does not exist: $SourcePath"
}

$ProjectRoot = Split-Path -Parent $PSScriptRoot
if (-not (Test-Path -LiteralPath (Join-Path $ProjectRoot 'Assets') -PathType Container)) {
    throw "Could not locate Unity Assets directory under project root: $ProjectRoot"
}

$ReforgedDir = Join-Path $ProjectRoot 'Assets\PlayerSprites\LV5\Reforged'
$Level5ArtDir = Join-Path $ProjectRoot 'Assets\Resources\Level5Art'
$VeilDodgeDir = Join-Path $Level5ArtDir 'VeilDodge'
$VeilDodgeFolderMeta = "$VeilDodgeDir.meta"
$AtreusDodgePath = Join-Path $Level5ArtDir 'Atreus-dodge.png'
$AtreusDodgeMetaPath = "$AtreusDodgePath.meta"
$AtreusHeroPath = Join-Path $Level5ArtDir 'Atreus-hero.png'
$AtreusHeroMetaPath = "$AtreusHeroPath.meta"

# --- Phase 1: Validate ALL inputs and required existing metas before any writes ---
$errors = New-Object System.Collections.Generic.List[string]
$reforgedFiles = New-Object System.Collections.Generic.List[string]

foreach ($seq in $ReforgedSequences) {
    for ($i = 1; $i -le $seq.Count; $i++) {
        $name = ('{0}{1:D2}.png' -f $seq.Name, $i)
        $reforgedFiles.Add($name)
    }
}

$dodgeFiles = New-Object System.Collections.Generic.List[string]
for ($i = 1; $i -le $DodgeCount; $i++) {
    $dodgeFiles.Add(('Dodge{0:D2}.png' -f $i))
}

$totalFrames = $reforgedFiles.Count + $dodgeFiles.Count
if ($totalFrames -ne 142) {
    throw "Internal manifest error: expected 142 animation frames, got $totalFrames."
}

if (-not (Test-Path -LiteralPath $ReforgedDir -PathType Container)) {
    $errors.Add("Missing destination folder: $ReforgedDir")
}
if (-not (Test-Path -LiteralPath $Level5ArtDir -PathType Container)) {
    $errors.Add("Missing destination folder: $Level5ArtDir")
}

# Validate 126 Reforged frames (source PNG, 192x160, and existing destination .meta).
foreach ($fileName in $reforgedFiles) {
    $src = Join-Path $SourcePath $fileName
    if (-not (Test-Path -LiteralPath $src -PathType Leaf)) {
        $errors.Add("Missing source file: $fileName")
        continue
    }
    $dims = Get-PngDimensions -Path $src
    if ($null -eq $dims) {
        $errors.Add("Invalid PNG file: $fileName")
    }
    elseif ($dims.Width -ne $ExpectedWidth -or $dims.Height -ne $ExpectedHeight) {
        $errors.Add("Invalid dimensions for ${fileName}: $($dims.Width)x$($dims.Height) (expected ${ExpectedWidth}x${ExpectedHeight})")
    }

    $dstMeta = Join-Path $ReforgedDir "$fileName.meta"
    if (-not (Test-Path -LiteralPath $dstMeta -PathType Leaf)) {
        $errors.Add("Missing existing destination meta to preserve GUID: Assets/PlayerSprites/LV5/Reforged/$fileName.meta")
    }
}

# Validate 16 Dodge frames (source PNG, 192x160).
foreach ($fileName in $dodgeFiles) {
    $src = Join-Path $SourcePath $fileName
    if (-not (Test-Path -LiteralPath $src -PathType Leaf)) {
        $errors.Add("Missing source file: $fileName")
        continue
    }
    $dims = Get-PngDimensions -Path $src
    if ($null -eq $dims) {
        $errors.Add("Invalid PNG file: $fileName")
    }
    elseif ($dims.Width -ne $ExpectedWidth -or $dims.Height -ne $ExpectedHeight) {
        $errors.Add("Invalid dimensions for ${fileName}: $($dims.Width)x$($dims.Height) (expected ${ExpectedWidth}x${ExpectedHeight})")
    }
}

# Validate Atreus-hero.png (valid PNG; portrait dimensions not constrained to 192x160).
$heroSrc = Join-Path $SourcePath 'Atreus-hero.png'
if (-not (Test-Path -LiteralPath $heroSrc -PathType Leaf)) {
    $errors.Add('Missing source file: Atreus-hero.png')
}
elseif ($null -eq (Get-PngDimensions -Path $heroSrc)) {
    $errors.Add('Invalid PNG file: Atreus-hero.png')
}

# Validate existing Level5Art metas whose GUIDs/contents must be preserved.
if (-not (Test-Path -LiteralPath $AtreusDodgeMetaPath -PathType Leaf)) {
    $errors.Add('Missing existing destination meta to preserve GUID: Assets/Resources/Level5Art/Atreus-dodge.png.meta')
}
if (-not (Test-Path -LiteralPath $AtreusHeroMetaPath -PathType Leaf)) {
    $errors.Add('Missing existing destination meta to preserve as-is: Assets/Resources/Level5Art/Atreus-hero.png.meta')
}

# Verify deterministic GUIDs for VeilDodge frames are unique.
$dodgeGuids = @{}
$seenGuids = @{}
foreach ($fileName in $dodgeFiles) {
    $dstMeta = Join-Path $VeilDodgeDir "$fileName.meta"
    if (Test-Path -LiteralPath $dstMeta -PathType Leaf) {
        $existingText = [System.IO.File]::ReadAllText($dstMeta, $Utf8NoBom)
        $guid = Get-MetaGuid -Content $existingText
        if (-not $guid) {
            $errors.Add("Existing VeilDodge meta has invalid guid: $fileName.meta")
            continue
        }
    }
    else {
        $guid = Get-DeterministicGuid -Seed "EndlessHour:LV5:Assets/Resources/Level5Art/VeilDodge/$fileName"
    }
    if ($seenGuids.ContainsKey($guid)) {
        $errors.Add("Duplicate GUID $guid detected between $($seenGuids[$guid]) and $fileName")
    }
    else {
        $seenGuids[$guid] = $fileName
        $dodgeGuids[$fileName] = $guid
    }
}

if ($errors.Count -gt 0) {
    $message = "Validation failed with $($errors.Count) error(s). No files were modified.`n" + ($errors -join "`n")
    throw $message
}

# --- Phase 2: Copy PNGs and update/create .meta files (idempotent, no deletions) ---
$pngCopied = 0
$pngUnchanged = 0
$metaUpdated = 0
$metaCreated = 0
$metaUnchanged = 0

# 1. Reforged animation frames (126 PNGs, preserve existing GUIDs).
foreach ($fileName in $reforgedFiles) {
    $src = Join-Path $SourcePath $fileName
    $dst = Join-Path $ReforgedDir $fileName
    $dstMeta = "$dst.meta"

    if (Copy-FileIfChanged -SourcePath $src -DestPath $dst) { $pngCopied++ } else { $pngUnchanged++ }

    $metaText = [System.IO.File]::ReadAllText($dstMeta, $Utf8NoBom)
    $updatedMeta = Update-SpriteMetaContent -Content $metaText -MetaPath $dstMeta
    if (Write-TextIfChanged -Path $dstMeta -Content $updatedMeta) { $metaUpdated++ } else { $metaUnchanged++ }
}

# 2. VeilDodge folder and 16 Dodge frames (unique deterministic GUIDs on create; preserved if already present).
if (-not (Test-Path -LiteralPath $VeilDodgeDir -PathType Container)) {
    [void](New-Item -ItemType Directory -Path $VeilDodgeDir -Force)
}
if (-not (Test-Path -LiteralPath $VeilDodgeFolderMeta -PathType Leaf)) {
    $folderGuid = Get-DeterministicGuid -Seed 'EndlessHour:LV5:Assets/Resources/Level5Art/VeilDodge'
    [void](Write-TextIfChanged -Path $VeilDodgeFolderMeta -Content (New-FolderMetaContent -Guid $folderGuid))
    $metaCreated++
}

foreach ($fileName in $dodgeFiles) {
    $src = Join-Path $SourcePath $fileName
    $dst = Join-Path $VeilDodgeDir $fileName
    $dstMeta = "$dst.meta"

    if (Copy-FileIfChanged -SourcePath $src -DestPath $dst) { $pngCopied++ } else { $pngUnchanged++ }

    if (Test-Path -LiteralPath $dstMeta -PathType Leaf) {
        $metaText = [System.IO.File]::ReadAllText($dstMeta, $Utf8NoBom)
        $updatedMeta = Update-SpriteMetaContent -Content $metaText -MetaPath $dstMeta
        if (Write-TextIfChanged -Path $dstMeta -Content $updatedMeta) { $metaUpdated++ } else { $metaUnchanged++ }
    }
    else {
        $guid = $dodgeGuids[$fileName]
        $spriteId = Get-DeterministicGuid -Seed "EndlessHour:LV5:Assets/Resources/Level5Art/VeilDodge/$fileName`:spriteID"
        $newMeta = New-SpriteMetaContent -Guid $guid -SpriteId $spriteId
        [void](Write-TextIfChanged -Path $dstMeta -Content $newMeta)
        $metaCreated++
    }
}

# 3. Atreus-dodge.png replaced with Dodge01.png and identical import settings, preserving existing GUID.
$dodge01Src = Join-Path $SourcePath 'Dodge01.png'
if (Copy-FileIfChanged -SourcePath $dodge01Src -DestPath $AtreusDodgePath) { $pngCopied++ } else { $pngUnchanged++ }

$atreusDodgeMetaText = [System.IO.File]::ReadAllText($AtreusDodgeMetaPath, $Utf8NoBom)
$updatedAtreusDodgeMeta = Update-SpriteMetaContent -Content $atreusDodgeMetaText -MetaPath $AtreusDodgeMetaPath
if (Write-TextIfChanged -Path $AtreusDodgeMetaPath -Content $updatedAtreusDodgeMeta) { $metaUpdated++ } else { $metaUnchanged++ }

# 4. Atreus-hero.png portrait replaced; preserve original Atreus-hero.png.meta as-is.
if (Copy-FileIfChanged -SourcePath $heroSrc -DestPath $AtreusHeroPath) { $pngCopied++ } else { $pngUnchanged++ }

Write-Output ("InstallVeilSprites completed. PNGs copied: {0}, unchanged: {1}. Metas updated: {2}, created: {3}, unchanged: {4}. Atreus-hero.png.meta preserved untouched." -f `
    $pngCopied, $pngUnchanged, $metaUpdated, $metaCreated, $metaUnchanged)
