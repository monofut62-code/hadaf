<#
.SYNOPSIS
  Local CI: runs the engine-free simulation tests (dotnet test) and the Unity EditMode tests
  (batch mode), writes a summary to docs/metrics/tests-latest.md and exits non-zero on failure.
.PARAMETER SkipUnity
  Run only the fast .NET suite (about 10 s) - for the inner development loop.
#>
param([switch]$SkipUnity)
$ErrorActionPreference = "Stop"
$root   = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
# Prefer the user-level SDK install (the machine-wide dotnet on PATH has no SDK).
$localDotnet = Join-Path $env:USERPROFILE "Tools\dotnet\dotnet.exe"
$dotnet = if (Test-Path $localDotnet) { $localDotnet } else { "dotnet" }
$unity  = Get-ChildItem "C:\Program Files\Unity\Hub\Editor\*\Editor\Unity.exe" -ErrorAction SilentlyContinue |
          Where-Object { $_.FullName -match (Get-Content "$root\game\ProjectSettings\ProjectVersion.txt" | Select-String 'm_EditorVersion: (.+)').Matches[0].Groups[1].Value } |
          Select-Object -First 1
$out = Join-Path $root "captures\tests"; New-Item -ItemType Directory -Force $out | Out-Null
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"; $env:DOTNET_NOLOGO = "1"
$failed = $false; $lines = @()

# 1. .NET simulation suite
$sw = [Diagnostics.Stopwatch]::StartNew()
# Delete the previous result first, so a build failure is never reported with stale counts.
Remove-Item "$out\sim.trx" -ErrorAction SilentlyContinue
& $dotnet test "$root\sim\Hadaf.Simulation.Tests" -c Release --logger "trx;LogFileName=$out\sim.trx" | Tee-Object -Variable dotOut | Out-Null
$dotOk = $LASTEXITCODE -eq 0
if (Test-Path "$out\sim.trx") {
    [xml]$trx = Get-Content "$out\sim.trx"
    $c = $trx.TestRun.ResultSummary.Counters
    $dotSummary = "$($c.passed) passed, $($c.failed) failed, $([int]$c.total - [int]$c.executed) skipped (explicit diagnostics)"
} else { $dotSummary = "no results (build failed)"; $dotOk = $false }
$lines += "| Simulation (.NET $(& $dotnet --version)) | $dotSummary | $([int]$sw.Elapsed.TotalSeconds) s | $(if ($dotOk) {'PASS'} else {'FAIL'}) |"
if (-not $dotOk) { $failed = $true; $dotOut | Select-String "Failed|Error" | Select-Object -First 20 | ForEach-Object { Write-Host $_ } }

# 2. Unity EditMode suite
if (-not $SkipUnity) {
  if (-not $unity) { Write-Host "Unity editor not found"; $failed = $true }
  else {
    $sw.Restart()
    Remove-Item "$out\editmode.xml" -ErrorAction SilentlyContinue   # never report a stale result
    $p = Start-Process -FilePath $unity.FullName -Wait -PassThru -ArgumentList @(
      "-batchmode", "-nographics", "-projectPath", "`"$root\game`"", "-runTests", "-testPlatform", "EditMode",
      "-testResults", "`"$out\editmode.xml`"", "-logFile", "`"$out\editmode.log`"")
    if (Test-Path "$out\editmode.xml") {
      [xml]$nx = Get-Content "$out\editmode.xml"
      $r = $nx.'test-run'
      $ok = $r.result -like "Passed*"
      $lines += "| Unity EditMode ($($unity.Directory.Parent.Name)) | $($r.passed) passed, $($r.failed) failed, $($r.skipped) skipped (explicit diagnostics) | $([int]$sw.Elapsed.TotalSeconds) s | $(if ($ok) {'PASS'} else {'FAIL'}) |"
      if (-not $ok) { $failed = $true }
    } else {
      $lines += "| Unity EditMode | no results (compile error?) - see captures/tests/editmode.log | $([int]$sw.Elapsed.TotalSeconds) s | FAIL |"
      Select-String -Path "$out\editmode.log" -Pattern "error CS" | Select-Object -First 20 | ForEach-Object { Write-Host $_.Line }
      $failed = $true
    }
  }
}

$commit = (git -C $root rev-parse --short HEAD) 2>$null
$md = @("# Latest test run", "", "$(Get-Date -Format 'yyyy-MM-dd HH:mm') - commit $commit", "",
        "| Suite | Result | Time | Status |", "|---|---|---|---|") + $lines
$md | Set-Content -Encoding utf8 "$root\docs\metrics\tests-latest.md"
$md | ForEach-Object { Write-Host $_ }
if ($failed) { exit 1 } else { exit 0 }
