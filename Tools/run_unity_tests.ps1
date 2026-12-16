# Runs the Unity edit-mode and/or play-mode tests from the command line and prints a summary.
# The Unity Editor must not have the project open. Usage:
#   powershell -File Tools\run_unity_tests.ps1 [-Platform EditMode|PlayMode|Both] [-Filter <regex>]
param(
    [ValidateSet("EditMode", "PlayMode", "Both")][string]$Platform = "Both",
    [string]$Filter = "",
    [string]$Unity = "C:\Program Files\Unity\Hub\Editor\6000.7.0f1\Editor\Unity.exe"
)
$root = Resolve-Path (Join-Path $PSScriptRoot "..")
$logs = Join-Path $root "Build\Logs"
New-Item -ItemType Directory -Force $logs | Out-Null
$platforms = if ($Platform -eq "Both") { @("EditMode", "PlayMode") } else { @($Platform) }
function Quote([string]$s) { '"' + $s.Replace('"', '\"') + '"' }
$failed = 0
foreach ($p in $platforms) {
    $xml = Join-Path $logs "results_$p.xml"
    $log = Join-Path $logs "tests_$p.log"
    Remove-Item $xml -ErrorAction SilentlyContinue
    # Start-Process joins its arguments with spaces, so quote every value that may contain one.
    $unityArgs = @("-batchmode", "-projectPath", (Quote (Join-Path $root "Game")), "-runTests", "-testPlatform", $p,
                   "-testResults", (Quote $xml), "-logFile", (Quote $log))
    if ($Filter) { $unityArgs += @("-testFilter", (Quote $Filter)) }
    $proc = Start-Process -FilePath $Unity -ArgumentList ($unityArgs -join " ") -PassThru -Wait
    if (-not (Test-Path $xml)) {
        "$p : no results (Unity exit $($proc.ExitCode)); see $log"
        Select-String -Path $log -Pattern "error CS|Exception" | Select-Object -First 15 | ForEach-Object { "  " + $_.Line }
        $failed++
        continue
    }
    $r = [xml](Get-Content $xml)
    $run = $r.'test-run'
    "$p : $($run.passed) passed, $($run.failed) failed, $($run.skipped) skipped of $($run.total)"
    foreach ($tc in $r.SelectNodes("//test-case[@result='Failed']")) {
        "  FAIL $($tc.fullname)"
        "       " + (($tc.failure.message.'#cdata-section' -replace "\s+", " ").Trim())
    }
    foreach ($tc in $r.SelectNodes("//test-case")) {
        $out = $tc.output.'#cdata-section'
        if ($out) { ($out -split "`n") | Where-Object { $_ -match "km/h|turned|braked" } | ForEach-Object { "  LOG " + $_.Trim() } }
    }
    if ([int]$run.failed -gt 0) { $failed++ }
}
if ($failed -eq 0) { "TESTS_OK"; exit 0 } else { "TESTS_FAILED"; exit 1 }
