param(
    [string]$UnityEditor = 'C:\Program Files\Unity\Hub\Editor\2021.3.10f1-x86_64\Editor\Unity.exe',
    [int]$TimeoutSeconds = 600
)

$ErrorActionPreference = 'Stop'
$project = Split-Path $PSScriptRoot -Parent
if (!(Test-Path -LiteralPath $UnityEditor)) { throw "Unity editor not found: $UnityEditor" }
if (Get-Process Unity -ErrorAction SilentlyContinue) {
    throw 'Close Unity before batch validation, or run the suite through Tools > Level 5 in the open editor.'
}
$resultDirectory = Join-Path $project 'Documentation/TestResults'
New-Item -ItemType Directory -Path $resultDirectory -Force | Out-Null
$runId = Get-Date -Format 'yyyyMMdd-HHmmss'
$resultPath = Join-Path $resultDirectory "level5-$runId.xml"
$logPath = Join-Path $resultDirectory "level5-$runId.log"
# Every run has a new result path, so a failed launch cannot reuse an old pass.
$arguments = '-batchmode -projectPath "{0}" -runTests -testPlatform PlayMode -assemblyNames EndlessHour.Level5.Tests -testResults "{1}" -logFile "{2}"' -f $project, $resultPath, $logPath
$process = Start-Process -FilePath $UnityEditor -ArgumentList $arguments -WindowStyle Hidden -PassThru
$deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds)
while (!$process.WaitForExit(5000)) {
    if ([DateTime]::UtcNow -ge $deadline) {
        Stop-Process -Id $process.Id -ErrorAction SilentlyContinue
        throw "Unity validation timed out. Inspect $logPath"
    }
}
if ($process.ExitCode -ne 0 -or !(Test-Path -LiteralPath $resultPath)) {
    throw "Unity exited without successful validation (exit $($process.ExitCode)). Inspect $logPath"
}
[xml]$results = Get-Content -LiteralPath $resultPath -Raw
$run = $results.'test-run'
$expected = 0
$testDirectory = Join-Path $project 'Assets/Tests/PlayMode'
foreach ($source in Get-ChildItem -LiteralPath $testDirectory -Filter '*Tests.cs' -File) {
    $expected += [regex]::Matches((Get-Content -LiteralPath $source.FullName -Raw), '(?m)^\s*\[(?:UnityTest|Test)\]').Count
}
if ($expected -eq 0) { throw "No PlayMode tests found in $testDirectory" }
if ($null -eq $run -or $run.result -ne 'Passed' -or [int]$run.failed -ne 0 -or
    [int]$run.skipped -ne 0 -or [int]$run.passed -ne $expected) {
    throw "Incomplete or failing suite; expected $expected passing tests. Inspect $resultPath"
}
Write-Output "Validated $expected/$expected PlayMode tests. Results: $resultPath"
