<#
.SYNOPSIS
  Evidence for the debug overlays (M1 criterion 8): builds the benchmark player, runs it with all
  overlays on, captures one frame while the ball is in flight, and checks that the run's headless
  replay still matches (the overlays only read the simulation). Output in captures/debug/.
#>
param([switch]$SkipBuild)
$ErrorActionPreference = "Stop"
$root  = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$ver   = (Get-Content "$root\game\ProjectSettings\ProjectVersion.txt" | Select-String 'm_EditorVersion: (.+)').Matches[0].Groups[1].Value
$unity = "C:\Program Files\Unity\Hub\Editor\$ver\Editor\Unity.exe"
$exe   = "$root\game\Builds\Benchmark\Hadaf.exe"
$log   = "$root\captures\tests"; New-Item -ItemType Directory -Force $log | Out-Null
$out   = "$root\captures\debug"; New-Item -ItemType Directory -Force $out | Out-Null
Remove-Item "$out\overlays.png", "$out\overlays.png.txt", "$out\overlay-run.json" -ErrorAction SilentlyContinue
if (-not $SkipBuild) {
  $p = Start-Process -FilePath $unity -Wait -PassThru -ArgumentList @("-batchmode", "-quit", "-projectPath", "`"$root\game`"",
    "-executeMethod", "Hadaf.EditorTools.PlayerBuild.BuildBenchmark", "-logFile", "`"$log\build-bench.log`"")
  if ($p.ExitCode -ne 0) {
    Write-Host "Build FAILED (exit $($p.ExitCode)); see captures/tests/build-bench.log"
    Select-String -Path "$log\build-bench.log" -Pattern "error CS|Exception:|No valid Unity" | Select-Object -First 20 | ForEach-Object { Write-Host $_.Line }
    exit 1
  }
}
$p = Start-Process -FilePath $exe -PassThru -ArgumentList @("-bench", "20", "-warmup", "3", "-seed", "2026", "-overlays",
  "-overlayshot", "`"$out\overlays.png`"", "-out", "`"$out\overlay-run.json`"",
  "-screen-width", "1920", "-screen-height", "1080", "-screen-fullscreen", "0", "-logFile", "`"$log\overlay-run.log`"")
if (-not $p.WaitForExit(180000)) { $p.Kill(); Write-Host "Overlay run timed out"; exit 1 }
$fail = @()
if (-not (Test-Path "$out\overlays.png")) { $fail += "no screenshot (ball never in flight with events logged?)" }
if (-not (Test-Path "$out\overlay-run.json")) { $fail += "no run JSON" }
else {
  $j = Get-Content "$out\overlay-run.json" -Raw | ConvertFrom-Json
  if ($j.headless_replay_matches -ne $true) { $fail += "headless replay does not match with overlays on" }
  Write-Host "exit=$($p.ExitCode) replay_matches=$($j.headless_replay_matches) avg_fps=$($j.avg_fps) (overlays on, not a benchmark)"
}
if (Test-Path "$out\overlays.png.txt") { Get-Content "$out\overlays.png.txt" | ForEach-Object { Write-Host $_ } }
if ($fail) { $fail | ForEach-Object { Write-Host "FAIL: $_" }; exit 1 }
exit 0
