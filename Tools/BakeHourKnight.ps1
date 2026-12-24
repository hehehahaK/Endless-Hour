#Requires -Version 7.5
# Render the Level 5 owl knight with hand-authored ink paths.
# Output is staged outside Assets so a preview never changes the game.
param([string]$OutputDir = "$PSScriptRoot/../Library/HourKnight", [switch]$Install)
$ErrorActionPreference = 'Stop'
$code = Get-Content "$PSScriptRoot/HourKnightBake.cs" -Raw
Add-Type -AssemblyName System.Drawing
Add-Type -TypeDefinition $code -ReferencedAssemblies System.Drawing.Common,System.Drawing.Primitives,System.Numerics.Vectors,System.Private.Windows.Core,System.Private.Windows.GdiPlus,System.ComponentModel.Primitives
$null = New-Item -ItemType Directory -Force -Path $OutputDir
$baker = [HourKnightBake]::new()
foreach ($state in 'Idle','Walk','Run','Jump','Fall','Attack','Air','Dodge','Hero') {
    $count = switch ($state) { 'Jump' {18} 'Attack' {22} 'Air' {22} 'Hero' {1} 'Dodge' {17} default {16} }
    $baker.Render($OutputDir,$state,$count)
}

if (!$Install) { return }
$root = (Resolve-Path "$PSScriptRoot/..").Path
$art = 'Assets/Resources/Level5Art'
$targets = @{'Dodge01'="$art/Atreus-dodge.png"; 'Hero01'="$art/Atreus-hero.png"}
1..16 | ForEach-Object { $targets[('Dodge{0:00}' -f ($_+1))] = "$art/VeilDodge/Dodge{0:00}.png" -f $_ }
Get-ChildItem "$root/Assets/PlayerSprites/LV5/Reforged/*.png" | ForEach-Object {
    $targets[$_.BaseName] = "Assets/PlayerSprites/LV5/Reforged/$($_.Name)"
}
if ($targets.Count -ne 144) { throw 'Unexpected frame count' }
$backup = "$root/Library/Atreus-before-OwlKnight-$(Get-Date -Format yyyyMMdd-HHmmssfff).zip"
$zip = [IO.Compression.ZipFile]::Open($backup, 'Create')
try {
    foreach ($key in $targets.Keys) {
        if (!(Test-Path "$OutputDir/$key.png")) { throw "Missing $key" }
        foreach ($path in $targets[$key], ($targets[$key]+'.meta')) {
            $null = [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, "$root/$path", $path)
        }
    }
} finally { $zip.Dispose() }
foreach ($key in $targets.Keys) {
    $path = "$root/$($targets[$key])"
    Copy-Item -LiteralPath "$OutputDir/$key.png" -Destination $path
    if ($key -eq 'Hero01') { continue }
    $meta = [IO.File]::ReadAllText("$path.meta")
    $meta = $meta.Replace('spritePixelsToUnits: 36','spritePixelsToUnits: 72').Replace('filterMode: 0','filterMode: 1')
    [IO.File]::WriteAllText("$path.meta", $meta)
}
