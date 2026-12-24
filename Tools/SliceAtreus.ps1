[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$SourceDir,

    [Parameter(Mandatory = $true)]
    [string]$Manifest
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

Add-Type -AssemblyName System.Drawing

$ValidNames = @('Idle', 'Run', 'Walk', 'Jump', 'Fall', 'Attack', 'Air')
$ProjectRoot = Split-Path -Parent $PSScriptRoot
$OutputRelDir = 'Assets/PlayerSprites/LV5/Reforged'
$OutputDir = Join-Path $ProjectRoot ($OutputRelDir -replace '/', [IO.Path]::DirectorySeparatorChar)
$Utf8NoBom = New-Object System.Text.UTF8Encoding($false)
$Invariant = [System.Globalization.CultureInfo]::InvariantCulture

function Get-StableHexId {
    param([Parameter(Mandatory = $true)][string]$Key)

    $md5 = [System.Security.Cryptography.MD5]::Create()
    try {
        $bytes = [System.Text.Encoding]::UTF8.GetBytes($Key)
        $hash = $md5.ComputeHash($bytes)
        return -join ($hash | ForEach-Object { $_.ToString('x2', $Invariant) })
    }
    finally {
        $md5.Dispose()
    }
}

function Format-YamlFloat {
    param([Parameter(Mandatory = $true)][double]$Value)
    return $Value.ToString('0.######', $Invariant)
}

function Get-MaxTextureSize {
    param(
        [Parameter(Mandatory = $true)][int]$Width,
        [Parameter(Mandatory = $true)][int]$Height
    )

    $maxDim = [Math]::Max($Width, $Height)
    $size = 2048
    while ($size -lt $maxDim -and $size -lt 16384) {
        $size *= 2
    }
    return $size
}

function Ensure-FolderWithMeta {
    param(
        [Parameter(Mandatory = $true)][string]$ProjectRootPath,
        [Parameter(Mandatory = $true)][string]$RelativeFolderPath
    )

    $normRel = ($RelativeFolderPath -replace '\\', '/').Trim('/')
    $fullPath = Join-Path $ProjectRootPath ($normRel -replace '/', [IO.Path]::DirectorySeparatorChar)
    if (-not (Test-Path -LiteralPath $fullPath -PathType Container)) {
        New-Item -ItemType Directory -Path $fullPath -Force | Out-Null
    }

    $metaPath = "$fullPath.meta"
    if (-not (Test-Path -LiteralPath $metaPath -PathType Leaf)) {
        $guid = Get-StableHexId -Key "endless-hour:folder:$($normRel.ToLowerInvariant())"
        $metaContent = @"
fileFormatVersion: 2
guid: $guid
folderAsset: yes
DefaultImporter:
  externalObjects: {}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"@ -replace "`r`n", "`n"
        [System.IO.File]::WriteAllText($metaPath, $metaContent + "`n", $Utf8NoBom)
        Write-Host "Created folder meta: $normRel.meta ($guid)"
    }
}

function Write-SpriteMeta {
    param(
        [Parameter(Mandatory = $true)][string]$MetaPath,
        [Parameter(Mandatory = $true)][string]$AssetRelPath,
        [Parameter(Mandatory = $true)][double]$PivotX,
        [Parameter(Mandatory = $true)][double]$PivotY,
        [Parameter(Mandatory = $true)][double]$Ppu,
        [Parameter(Mandatory = $true)][int]$Width,
        [Parameter(Mandatory = $true)][int]$Height
    )

    $normRel = ($AssetRelPath -replace '\\', '/').ToLowerInvariant()
    $guid = Get-StableHexId -Key "endless-hour:asset:$normRel"
    $spriteId = Get-StableHexId -Key "endless-hour:sprite:$normRel"
    $maxTexSize = Get-MaxTextureSize -Width $Width -Height $Height

    $pxStr = Format-YamlFloat -Value $PivotX
    $pyStr = Format-YamlFloat -Value $PivotY
    $ppuStr = Format-YamlFloat -Value $Ppu

    $metaContent = @"
fileFormatVersion: 2
guid: $guid
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {}
  serializedVersion: 12
  mipmaps:
    mipMapMode: 0
    enableMipMap: 0
    sRGBTexture: 1
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMasterTextureLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: $maxTexSize
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 1
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  lightmap: 0
  compressionQuality: 50
  spriteMode: 1
  spriteExtrude: 1
  spriteMeshType: 0
  alignment: 9
  spritePivot: {x: $pxStr, y: $pyStr}
  spritePixelsToUnits: $ppuStr
  spriteBorder: {x: 0, y: 0, z: 0, w: 0}
  spriteGenerateFallbackPhysicsShape: 1
  alphaUsage: 1
  alphaIsTransparency: 1
  spriteTessellationDetail: -1
  textureType: 8
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 0
  applyGammaDecoding: 0
  cookieLightType: 0
  platformSettings:
  - serializedVersion: 3
    buildTarget: DefaultTexturePlatform
    maxTextureSize: $maxTexSize
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 0
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQualityCompression: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    physicsShape: []
    bones: []
    spriteID: $spriteId
    internalID: 21300000
    vertices: []
    indices: 
    edges: []
    weights: []
  spritePackingTag: 
  pSDRemoveMatte: 0
  pSDShowRemoveMatteOption: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"@ -replace "`r`n", "`n"

    [System.IO.File]::WriteAllText($MetaPath, $metaContent + "`n", $Utf8NoBom)
    return $guid
}

if (-not (Test-Path -LiteralPath $SourceDir -PathType Container)) {
    throw "SourceDir not found: $SourceDir"
}
if (-not (Test-Path -LiteralPath $Manifest -PathType Leaf)) {
    throw "Manifest not found: $Manifest"
}

$rawJson = [System.IO.File]::ReadAllText($Manifest, [System.Text.Encoding]::UTF8)
$entries = $rawJson | ConvertFrom-Json
if ($null -eq $entries) {
    throw "Manifest is empty: $Manifest"
}
# Ensure single-element JSON objects are still iterated as an array.
$entries = @($entries)

# Ensure output folder hierarchy and missing .meta files exist.
$folderSteps = @('Assets/PlayerSprites', 'Assets/PlayerSprites/LV5', 'Assets/PlayerSprites/LV5/Reforged')
foreach ($relFolder in $folderSteps) {
    Ensure-FolderWithMeta -ProjectRootPath $ProjectRoot -RelativeFolderPath $relFolder
}

$totalFrames = 0
$totalEdgeWarnings = 0
$writtenFiles = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::OrdinalIgnoreCase)

foreach ($entry in $entries) {
    $name = [string]$entry.name
    if ([string]::IsNullOrWhiteSpace($name) -or ($ValidNames -cnotcontains $name)) {
        throw "Invalid or missing sheet name '$name'. Expected one of: $($ValidNames -join ', ')"
    }

    $offset = 0
    $offsetProp = $entry.PSObject.Properties['offset']
    if ($null -ne $offsetProp -and $null -ne $offsetProp.Value) {
        $rawOffset = $offsetProp.Value
        if ($rawOffset -is [bool]) {
            throw "Invalid offset for '$name': expected non-negative integer, got boolean '$rawOffset'."
        }
        $parsedOffset = 0
        if (-not [int]::TryParse([string]$rawOffset, [System.Globalization.NumberStyles]::Integer, $Invariant, [ref]$parsedOffset) -or $parsedOffset -lt 0) {
            throw "Invalid offset for '$name': expected non-negative integer, got '$rawOffset'."
        }
        $offset = $parsedOffset
    }

    $source = $name
    $sourceProp = $entry.PSObject.Properties['source']
    if ($null -ne $sourceProp -and $null -ne $sourceProp.Value) {
        $source = [string]$sourceProp.Value
        if ([string]::IsNullOrWhiteSpace($source)) {
            throw "Invalid empty source for '$name'."
        }
    }

    $previewW = [double]$entry.width
    $previewH = [double]$entry.height
    if ($previewW -le 0 -or $previewH -le 0) {
        throw "Invalid preview dimensions for '$name': width=$previewW, height=$previewH"
    }

    $frames = @($entry.frames)
    if ($frames.Count -eq 0) {
        throw "No frames defined for '$name'."
    }

    $srcPath = Join-Path $SourceDir "Atreus-$source.png"
    if (-not (Test-Path -LiteralPath $srcPath -PathType Leaf)) {
        throw "Source PNG not found: $srcPath"
    }

    # Load from bytes so reruns never hit GDI+ file locks.
    $srcBytes = [System.IO.File]::ReadAllBytes($srcPath)
    $ms = New-Object System.IO.MemoryStream(,$srcBytes)
    $srcBmp = $null
    $srcData = $null

    try {
        $srcBmp = New-Object System.Drawing.Bitmap($ms)
        $actualW = $srcBmp.Width
        $actualH = $srcBmp.Height

        $scaleX = $actualW / $previewW
        $scaleY = $actualH / $previewH
        $maxScale = [Math]::Max($scaleX, $scaleY)
        if ($maxScale -gt 0 -and ([Math]::Abs($scaleX - $scaleY) / $maxScale) -gt 0.01) {
            Write-Warning ("Non-uniform scale for '{0}': preview={1}x{2}, actual={3}x{4}, scaleX={5:F4}, scaleY={6:F4}" -f `
                $name, $previewW, $previewH, $actualW, $actualH, $scaleX, $scaleY)
        }
        $scalePpu = ($scaleX + $scaleY) / 2.0

        Write-Host ("Sheet {0} (source=Atreus-{1}.png, offset={2}): actual={3}x{4}, preview={5}x{6}, scale=({7:F4},{8:F4}), frames={9}" -f `
            $name, $source, $offset, $actualW, $actualH, $previewW, $previewH, $scaleX, $scaleY, $frames.Count)

        $fullRect = New-Object System.Drawing.Rectangle(0, 0, $actualW, $actualH)
        # Lock as non-premultiplied 32bppArgb for bit-exact lossless pixel copies and alpha checks.
        $srcData = $srcBmp.LockBits($fullRect, [System.Drawing.Imaging.ImageLockMode]::ReadOnly, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $srcStride = $srcData.Stride
        $srcBase = $srcData.Scan0.ToInt64()

        for ($i = 0; $i -lt $frames.Count; $i++) {
            $f = @($frames[$i])
            if ($f.Count -ne 7) {
                throw "Frame $($i + 1) for '$name' must have 7 numbers [left,top,right,bottom,pivotX,baselineY,ppu], got $($f.Count)."
            }

            $rawLeft = [double]$f[0]
            $rawTop = [double]$f[1]
            $rawRight = [double]$f[2]
            $rawBottom = [double]$f[3]
            $rawPivotX = [double]$f[4]
            $rawBaselineY = [double]$f[5]
            $rawPpu = [double]$f[6]

            if ($rawPpu -le 0) {
                throw "Frame $($i + 1) for '$name' has non-positive ppu: $rawPpu"
            }

            $sLeft = $rawLeft * $scaleX
            $sTop = $rawTop * $scaleY
            $sRight = $rawRight * $scaleX
            $sBottom = $rawBottom * $scaleY
            $sPivotX = $rawPivotX * $scaleX
            $sBaselineY = $rawBaselineY * $scaleY
            $sPpu = $rawPpu * $scalePpu

            $cropLeft = [int][Math]::Floor($sLeft)
            $cropTop = [int][Math]::Floor($sTop)
            $cropRight = [int][Math]::Ceiling($sRight)
            $cropBottom = [int][Math]::Ceiling($sBottom)

            $frameNumber = $offset + $i + 1
            $frameBaseName = ('{0}{1:D2}' -f $name, $frameNumber)

            if ($cropLeft -lt 0 -or $cropTop -lt 0 -or $cropRight -gt $actualW -or $cropBottom -gt $actualH) {
                Write-Warning ("{0}: scaled crop [{1},{2},{3},{4}] exceeds source {5}x{6}; clamping." -f `
                    $frameBaseName, $cropLeft, $cropTop, $cropRight, $cropBottom, $actualW, $actualH)
                $cropLeft = [Math]::Max(0, $cropLeft)
                $cropTop = [Math]::Max(0, $cropTop)
                $cropRight = [Math]::Min($actualW, $cropRight)
                $cropBottom = [Math]::Min($actualH, $cropBottom)
            }

            $cropW = $cropRight - $cropLeft
            $cropH = $cropBottom - $cropTop
            if ($cropW -le 0 -or $cropH -le 0) {
                throw "Frame $($i + 1) for '$name' produced empty crop: [$cropLeft,$cropTop,$cropRight,$cropBottom]."
            }
            $cropMidX = ($cropLeft + $cropRight) / 2.0
            $cropMidY = ($cropTop + $cropBottom) / 2.0
            $clearStrayLowAlpha = ($offset -gt 0 -or $name -ceq 'Fall')
            $isHazySheet = ($source -ceq 'Stride' -or $source -ceq 'Sprint')
            $isStillSheet = ($source -ceq 'Still')

            # Pad transparently when pivot/baseline falls outside the crop so Unity's normalized pivot stays in [0,1].
            $outLeft = [int][Math]::Min($cropLeft, [Math]::Floor($sPivotX))
            $outRight = [int][Math]::Max($cropRight, [Math]::Ceiling($sPivotX))
            $outTop = [int][Math]::Min($cropTop, [Math]::Floor($sBaselineY))
            $outBottom = [int][Math]::Max($cropBottom, [Math]::Ceiling($sBaselineY))

            $outW = $outRight - $outLeft
            $outH = $outBottom - $outTop
            $padLeft = $cropLeft - $outLeft
            $padTop = $cropTop - $outTop
            $padRight = $outRight - $cropRight
            $padBottom = $outBottom - $cropBottom

            $pivotXNorm = ($sPivotX - $outLeft) / [double]$outW
            $pivotYNorm = ($outBottom - $sBaselineY) / [double]$outH

            $outPngName = "$frameBaseName.png"
            if (-not $writtenFiles.Add($outPngName)) {
                throw "Duplicate output filename '$outPngName' from manifest entry '$name' (source='$source', offset=$offset)."
            }
            $outPngPath = Join-Path $OutputDir $outPngName
            $outMetaPath = "$outPngPath.meta"
            $outRelPath = "$OutputRelDir/$outPngName"

            $dstBmp = $null
            $dstData = $null
            $rowBytes = New-Object byte[] ($cropW * 4)

            $edgeTop = 0
            $edgeBottom = 0
            $edgeLeft = 0
            $edgeRight = 0

            try {
                $dstBmp = New-Object System.Drawing.Bitmap($outW, $outH, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
                $dstRect = New-Object System.Drawing.Rectangle(0, 0, $outW, $outH)
                $dstData = $dstBmp.LockBits($dstRect, [System.Drawing.Imaging.ImageLockMode]::WriteOnly, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
                $dstStride = $dstData.Stride
                $dstBase = $dstData.Scan0.ToInt64()

                for ($y = 0; $y -lt $cropH; $y++) {
                    $srcY = $cropTop + $y
                    $srcRowPtr = New-Object IntPtr ($srcBase + ($srcY * $srcStride) + ($cropLeft * 4))
                    $dstRowPtr = New-Object IntPtr ($dstBase + (($padTop + $y) * $dstStride) + ($padLeft * 4))

                    [System.Runtime.InteropServices.Marshal]::Copy($srcRowPtr, $rowBytes, 0, $rowBytes.Length)

                    # Stepped source-coordinate cuts for original (offset 0) Attack04/05/06, Windup/Lift bottom rows, and Recovery first two cells.
                    $keepMinX = $null
                    $keepMaxX = $null
                    if ($offset -eq 0 -and $source -ceq $name) {
                        switch -CaseSensitive ($frameBaseName) {
                            'Attack04' {
                                $keepMaxX = if ($srcY -lt 615) { 505 } else { 478 }
                            }
                            'Attack05' {
                                $keepMinX = if ($srcY -lt 615) { 505 } else { 478 }
                                $keepMaxX = if ($srcY -lt 735) { 1031 } else { 1008 }
                            }
                            'Attack06' {
                                $keepMinX = if ($srcY -lt 735) { 1031 } else { 1008 }
                            }
                        }
                    }
                    elseif ($source -ceq 'Recovery') {
                        switch -CaseSensitive ($frameBaseName) {
                            'Attack19' {
                                $keepMaxX = if ($srcY -lt 322) { 470 } else { 523 }
                            }
                            'Attack20' {
                                $keepMinX = if ($srcY -lt 322) { 470 } else { 523 }
                            }
                            'Air19' {
                                $keepMaxX = if ($srcY -lt 740) { 460 } else { 552 }
                            }
                            'Air20' {
                                $keepMinX = if ($srcY -lt 740) { 460 } else { 552 }
                            }
                        }
                    }
                    elseif ($srcY -ge 510 -and $cropMidY -ge 510) {
                        switch -CaseSensitive ($source) {
                            'Windup' {
                                $leftCenterCut = if ($srcY -lt 650) { 500 } else { 465 }
                                if ($cropMidX -lt 512) {
                                    $keepMaxX = $leftCenterCut
                                }
                                elseif ($cropMidX -lt 1024) {
                                    $keepMinX = $leftCenterCut
                                    $keepMaxX = 1022
                                }
                                else {
                                    $keepMinX = 1022
                                }
                            }
                            'Lift' {
                                $firstTwoCut = if ($srcY -lt 750) { 508 } else { 559 }
                                if ($cropMidX -lt 512) {
                                    $keepMaxX = $firstTwoCut
                                }
                                elseif ($cropMidX -lt 1024) {
                                    $keepMinX = $firstTwoCut
                                }
                            }
                        }
                    }
                    if ($null -ne $keepMinX) {
                        $zeroLeftEnd = [Math]::Min($cropW, $keepMinX - $cropLeft)
                        if ($zeroLeftEnd -gt 0) {
                            [Array]::Clear($rowBytes, 0, $zeroLeftEnd * 4)
                        }
                    }
                    if ($null -ne $keepMaxX) {
                        $zeroRightStart = [Math]::Max(0, $keepMaxX - $cropLeft)
                        if ($zeroRightStart -lt $cropW) {
                            [Array]::Clear($rowBytes, $zeroRightStart * 4, ($cropW - $zeroRightStart) * 4)
                        }
                    }

                    # Strip stray near-zero background alpha (1..15/255) on new sheets only to avoid faint packing boxes.
                    # Still carries a white matte near outlines (alpha <= 210, character 240+); clear alpha <= 214, remap 215..239 linearly to 0..239.
                    # Stride/Sprint carry a bright hazy matte (alpha <= 108); remap 109..215 linearly to 0..215 to preserve edges.
                    if ($isStillSheet) {
                        for ($x = 0; $x -lt $cropW; $x++) {
                            $aIdx = ($x * 4) + 3
                            $a = $rowBytes[$aIdx]
                            if ($a -le 214) {
                                [Array]::Clear($rowBytes, $x * 4, 4)
                            }
                            elseif ($a -lt 240) {
                                $newA = [byte][Math]::Round((($a - 215) * 239.0) / 24.0)
                                if ($newA -eq 0) {
                                    [Array]::Clear($rowBytes, $x * 4, 4)
                                }
                                else {
                                    $rowBytes[$aIdx] = $newA
                                }
                            }
                        }
                    }
                    elseif ($isHazySheet) {
                        for ($x = 0; $x -lt $cropW; $x++) {
                            $aIdx = ($x * 4) + 3
                            $a = $rowBytes[$aIdx]
                            if ($a -le 108) {
                                [Array]::Clear($rowBytes, $x * 4, 4)
                            }
                            elseif ($a -lt 216) {
                                $newA = [byte][Math]::Round((($a - 109) * 215.0) / 106.0)
                                if ($newA -eq 0) {
                                    [Array]::Clear($rowBytes, $x * 4, 4)
                                }
                                else {
                                    $rowBytes[$aIdx] = $newA
                                }
                            }
                        }
                    }
                    elseif ($clearStrayLowAlpha) {
                        for ($x = 0; $x -lt $cropW; $x++) {
                            $aIdx = ($x * 4) + 3
                            $a = $rowBytes[$aIdx]
                            if ($a -gt 0 -and $a -lt 16) {
                                [Array]::Clear($rowBytes, $x * 4, 4)
                            }
                        }
                    }

                    [System.Runtime.InteropServices.Marshal]::Copy($rowBytes, 0, $dstRowPtr, $rowBytes.Length)

                    # Inspect the 4 unpadded crop edges for opaque/semi-opaque pixels (alpha > 128).
                    if ($y -eq 0) {
                        for ($x = 0; $x -lt $cropW; $x++) {
                            if ($rowBytes[($x * 4) + 3] -gt 128) { $edgeTop++ }
                        }
                    }
                    if ($y -eq ($cropH - 1)) {
                        for ($x = 0; $x -lt $cropW; $x++) {
                            if ($rowBytes[($x * 4) + 3] -gt 128) { $edgeBottom++ }
                        }
                    }
                    if ($rowBytes[3] -gt 128) { $edgeLeft++ }
                    if ($rowBytes[(($cropW - 1) * 4) + 3] -gt 128) { $edgeRight++ }
                }

                $dstBmp.UnlockBits($dstData)
                $dstData = $null

                $dstBmp.Save($outPngPath, [System.Drawing.Imaging.ImageFormat]::Png)
            }
            finally {
                if ($null -ne $dstData -and $null -ne $dstBmp) {
                    $dstBmp.UnlockBits($dstData)
                }
                if ($null -ne $dstBmp) {
                    $dstBmp.Dispose()
                }
            }

            $guid = Write-SpriteMeta -MetaPath $outMetaPath -AssetRelPath $outRelPath -PivotX $pivotXNorm -PivotY $pivotYNorm -Ppu $sPpu -Width $outW -Height $outH

            $padNote = if ($padLeft -gt 0 -or $padTop -gt 0 -or $padRight -gt 0 -or $padBottom -gt 0) {
                " pad(L=$padLeft,T=$padTop,R=$padRight,B=$padBottom)"
            } else {
                ""
            }
            Write-Host ("  {0}: crop={1}x{2} out={3}x{4}{5} pivot=({6:F4},{7:F4}) ppu={8:F4} guid={9}" -f `
                $outPngName, $cropW, $cropH, $outW, $outH, $padNote, $pivotXNorm, $pivotYNorm, $sPpu, $guid)

            $edgeHits = @()
            if ($edgeTop -gt 0) { $edgeHits += "Top=$edgeTop" }
            if ($edgeBottom -gt 0) { $edgeHits += "Bottom=$edgeBottom" }
            if ($edgeLeft -gt 0) { $edgeHits += "Left=$edgeLeft" }
            if ($edgeRight -gt 0) { $edgeHits += "Right=$edgeRight" }
            if ($edgeHits.Count -gt 0) {
                $totalEdgeWarnings++
                Write-Warning ("  {0}: alpha>128 on cropped edge(s): {1}" -f $outPngName, ($edgeHits -join ', '))
            }

            $totalFrames++
        }
    }
    finally {
        if ($null -ne $srcData -and $null -ne $srcBmp) {
            $srcBmp.UnlockBits($srcData)
        }
        if ($null -ne $srcBmp) {
            $srcBmp.Dispose()
        }
        $ms.Dispose()
    }
}

Write-Host "Done. Wrote $totalFrames frame(s) to $OutputRelDir ($totalEdgeWarnings edge warning(s))."
