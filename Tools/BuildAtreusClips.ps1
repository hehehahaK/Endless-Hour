<#
.SYNOPSIS
  Rewrites the sprite timelines of the seven LV5 Reforged Atreus clips in place.

.DESCRIPTION
  Only the sprite curve, its PPtr mapping, m_SampleRate and m_StopTime change.
  Events, loop settings and .meta GUIDs are kept. Sprites are always used in
  filename order. The controller is hand-authored; it is checked, never written.
  All inputs are validated before the first file is written.

.PARAMETER WhatIfOnly
  Reports which clips differ from the generated timelines without writing.
#>
[CmdletBinding()]
param(
    [string]$ProjectRoot = (Split-Path -Parent $PSScriptRoot),
    [switch]$WhatIfOnly
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$SpriteDir = Join-Path $ProjectRoot 'Assets/PlayerSprites/LV5/Reforged'
$ClipDir   = Join-Path $ProjectRoot 'Assets/Animations/LV5/Reforged'
$Invariant = [System.Globalization.CultureInfo]::InvariantCulture
$Utf8      = New-Object System.Text.UTF8Encoding($false)

function Format-Time([double]$Value) {
    [Math]::Round($Value, 7).ToString('0.#######', $Invariant)
}

function Read-Guid([string]$MetaPath) {
    $m = [regex]::Match([System.IO.File]::ReadAllText($MetaPath), '(?m)^guid:\s*([0-9a-f]{32})\s*$')
    if (-not $m.Success) { throw "No GUID in $MetaPath" }
    $m.Groups[1].Value
}

# Idle: five breaths of different length. Offsets are in tenths of a breath unit;
# longer holds sit on the rest (01/16) and peak (09) poses.
$breathOffsets = @(0, 16, 27, 37, 46, 55, 64, 74, 86, 100, 111, 121, 130, 139, 149, 159)
$idleFrames = @()
$idleTimes = @()
$startMs = 0
foreach ($unit in @(21, 25, 20, 27, 23)) {
    for ($i = 0; $i -lt 16; $i++) {
        $idleFrames += $i + 1
        $idleTimes += ($startMs + $breathOffsets[$i] * $unit) / 1000.0
    }
    $startMs += 170 * $unit
}

# Hold the extended tenth pose for 30 ms without changing the strike windows.
$swingTimes = @(0..21 | ForEach-Object { [Math]::Round($_ * 70 / 22.0) / 200.0 })
$swingTimes[9] = 0.14
$swingTimes[10] = 0.17
$swingTimes[11] = 0.18

$clips = @(
    @{ Name = 'Atreusidle6';      Prefix = 'Idle';   Rate = 1000; Stop = $startMs / 1000.0; Frames = $idleFrames; Times = $idleTimes }
    @{ Name = 'Atreuswalking6';   Prefix = 'Walk';   Rate = 18;   Stop = 16 / 18.0; Frames = @(1..16); Times = @(0..15 | ForEach-Object { $_ / 18.0 }) }
    @{ Name = 'Atreusrunning6';   Prefix = 'Run';    Rate = 20;   Stop = 0.8;       Frames = @(1..16); Times = @(0..15 | ForEach-Object { $_ / 20.0 }) }
    # Launch to apex: jump velocity 8 / gravity 9.81 = 0.815s.
    @{ Name = 'Atreusjumping6';   Prefix = 'Jump';   Rate = 200;  Stop = 0.81;      Frames = @(1..18); Times = @(0..17 | ForEach-Object { $_ * 9 / 200.0 }) }
    @{ Name = 'Atreusfalling6';   Prefix = 'Fall';   Rate = 24;   Stop = 16 / 24.0; Frames = @(1..16); Times = @(0..15 | ForEach-Object { $_ / 24.0 }) }
    @{ Name = 'AtreusAttacks16';  Prefix = 'Attack'; Rate = 200;  Stop = 0.35;      Frames = @(1..22); Times = $swingTimes }
    @{ Name = 'Atreusairattack6'; Prefix = 'Air';    Rate = 200;  Stop = 0.35;      Frames = @(1..22); Times = $swingTimes }
)

$controllerPath = Join-Path $ClipDir 'Atreus5Reforged.controller'
$controller = [System.IO.File]::ReadAllText($controllerPath)
$outputs = @()

foreach ($clip in $clips) {
    $name = $clip.Name
    $path = Join-Path $ClipDir "$name.anim"
    if (-not $controller.Contains((Read-Guid "$path.meta"))) { throw "[$name] Controller does not reference this clip." }

    $text = [System.IO.File]::ReadAllText($path)
    $nl = if ($text.Contains("`r`n")) { "`r`n" } else { "`n" }

    $keys = New-Object System.Collections.Generic.List[string]
    $map = New-Object System.Collections.Generic.List[string]
    for ($i = 0; $i -lt $clip.Frames.Count; $i++) {
        $png = Join-Path $SpriteDir ('{0}{1:D2}.png' -f $clip.Prefix, $clip.Frames[$i])
        if (-not (Test-Path -LiteralPath $png -PathType Leaf)) { throw "[$name] Missing sprite $png" }
        if ([System.IO.File]::ReadAllText("$png.meta") -notmatch '(?m)^\s*spriteMode:\s*1\s*$') { throw "[$name] $png is not a Single sprite." }
        $token = "{fileID: 21300000, guid: $(Read-Guid "$png.meta"), type: 3}"
        $keys.Add("    - time: $(Format-Time $clip.Times[$i])")
        $keys.Add("      value: $token")
        $map.Add("    - $token")
    }

    $replacements = @(
        @{ Pattern = '(?s)(?<=  m_PPtrCurves:\r?\n  - curve:\r?\n).*?(?=\r?\n    attribute:\s*m_Sprite)'; Value = $keys -join $nl }
        @{ Pattern = '(?<=\n  m_SampleRate: )[0-9.eE+-]+'; Value = "$($clip.Rate)" }
        @{ Pattern = '(?s)(?<=    pptrCurveMapping:\r?\n).*?(?=\r?\n  m_AnimationClipSettings:)'; Value = $map -join $nl }
        @{ Pattern = '(?<=\n    m_StopTime: )[0-9.eE+-]+'; Value = Format-Time $clip.Stop }
    )
    $result = $text
    foreach ($r in $replacements) {
        $regex = New-Object System.Text.RegularExpressions.Regex($r.Pattern)
        if ($regex.Matches($result).Count -ne 1) { throw "[$name] Expected exactly one match for $($r.Pattern)" }
        $result = $regex.Replace($result, [string]$r.Value)
    }
    $outputs += @{ Name = $name; Path = $path; Text = $result; Changed = ($result -cne $text); Keys = $clip.Frames.Count }
}

foreach ($o in $outputs) {
    $state = if (-not $o.Changed) { 'up to date' } elseif ($WhatIfOnly) { 'would change' } else { 'written' }
    if ($o.Changed -and -not $WhatIfOnly) { [System.IO.File]::WriteAllText($o.Path, $o.Text, $Utf8) }
    Write-Host ("{0,-18} {1,2} keys  {2}" -f $o.Name, $o.Keys, $state)
}
