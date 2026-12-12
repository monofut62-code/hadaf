<#
.SYNOPSIS
  M2 P8 player checks: builds the playable match (game/Builds/Match/Hadaf.exe) and runs, in the real
  Windows player through the Input System:
    1. -functest   scripted-key scenario checks (sprint time, response, pass, switch, shot, tackle, pause, goal)
    2. -autoplay   a keyboard bot plays a whole graybox match (short halves) and records it
    3. -replay -verify in -batchmode -nographics (headless): every tick's state hash must equal the recording's
    4. -padtest    a virtual generic (HID) controller is mapped through the setup screen and plays
  Reports and logs go to captures/match/. Exits non-zero on any failure.
.PARAMETER HalfSeconds  Half length for the autoplay match. Default 60.
.PARAMETER Seed         Autoplay match seed. Default 7.
.PARAMETER SkipBuild    Reuse the existing player.
#>
param([int]$HalfSeconds = 60, [int]$Seed = 7, [switch]$SkipBuild)
$ErrorActionPreference = "Stop"
$root  = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$ver   = (Get-Content "$root\game\ProjectSettings\ProjectVersion.txt" | Select-String 'm_EditorVersion: (.+)').Matches[0].Groups[1].Value
$unity = "C:\Program Files\Unity\Hub\Editor\$ver\Editor\Unity.exe"
$exe   = "$root\game\Builds\Match\Hadaf.exe"
$out   = "$root\captures\match"; New-Item -ItemType Directory -Force $out | Out-Null
$fail  = 0

if (-not $SkipBuild) {
  Write-Host "Building match player (Unity $ver)..."
  $p = Start-Process -FilePath $unity -Wait -PassThru -ArgumentList @(
    "-batchmode", "-quit", "-projectPath", "`"$root\game`"",
    "-executeMethod", "Hadaf.EditorTools.PlayerBuild.BuildMatch", "-logFile", "`"$out\build-match.log`"")
  if ($p.ExitCode -ne 0 -or -not (Test-Path $exe)) {
    Write-Host "Build FAILED (exit $($p.ExitCode)); see captures/match/build-match.log"
    Select-String -Path "$out\build-match.log" -Pattern "error CS" | Select-Object -First 20 | ForEach-Object { Write-Host $_.Line }
    exit 1
  }
  Write-Host (Select-String -Path "$out\build-match.log" -Pattern "HADAF_BUILD" | Select-Object -Last 1).Line
}

function Run-Player([string]$name, [string[]]$playerArgs) {
  $sw = [Diagnostics.Stopwatch]::StartNew()
  $p = Start-Process -FilePath $exe -Wait -PassThru -ArgumentList ($playerArgs + @("-logFile", "`"$out\$name.log`""))
  Write-Host ("{0}: exit {1}, {2:0} s" -f $name, $p.ExitCode, $sw.Elapsed.TotalSeconds)
  return $p.ExitCode
}

# 1. Scenario checks
Remove-Item -ErrorAction SilentlyContinue "$out\functest.txt"
$c = Run-Player "functest" @("-functest", "`"$out\functest.txt`"", "-seed", "11", "-record", "`"$out\functest.hadafreplay`"", "-screen-width", "1280", "-screen-height", "720")
if (Test-Path "$out\functest.txt") { Get-Content "$out\functest.txt" | ForEach-Object { Write-Host "  $_" } } else { Write-Host "  no report" }
if ($c -ne 0 -or -not (Select-String -Quiet -Path "$out\functest.txt" -Pattern "RESULT PASS")) { $fail++ }

# 2. Whole match played by key presses only, recorded
Remove-Item -ErrorAction SilentlyContinue "$out\autoplay.txt", "$out\autoplay.hadafreplay"
$c = Run-Player "autoplay" @("-autoplay", "`"$out\autoplay.txt`"", "-seed", "$Seed", "-halfseconds", "$HalfSeconds", "-record", "`"$out\autoplay.hadafreplay`"", "-screen-width", "1280", "-screen-height", "720")
if (Test-Path "$out\autoplay.txt") { Get-Content "$out\autoplay.txt" | ForEach-Object { Write-Host "  $_" } }
if ($c -ne 0 -or -not (Test-Path "$out\autoplay.hadafreplay")) { $fail++ }

# 3. Headless replay of the recording: hash at every tick
if (Test-Path "$out\autoplay.hadafreplay") {
  $c = Run-Player "replay" @("-batchmode", "-nographics", "-replay", "`"$out\autoplay.hadafreplay`"", "-verify")
  $line = Select-String -Path "$out\replay.log" -Pattern "HADAF_REPLAY ticks" | Select-Object -Last 1
  Write-Host "  $($line.Line)"
  if ($c -ne 0 -or -not $line -or $line.Line -notmatch "result=MATCH") { $fail++ }
}

# 4. Generic controller: setup screen and play
Remove-Item -ErrorAction SilentlyContinue "$out\padtest.txt"
$c = Run-Player "padtest" @("-padtest", "`"$out\padtest.txt`"", "-seed", "11", "-record", "`"$out\padtest.hadafreplay`"", "-screen-width", "1280", "-screen-height", "720")
if (Test-Path "$out\padtest.txt") { Get-Content "$out\padtest.txt" | ForEach-Object { Write-Host "  $_" } } else { Write-Host "  no report" }
if ($c -ne 0 -or -not (Select-String -Quiet -Path "$out\padtest.txt" -Pattern "RESULT PASS")) { $fail++ }

if ($fail -eq 0) { Write-Host "MATCH PLAYER CHECKS: PASS" } else { Write-Host "MATCH PLAYER CHECKS: FAIL ($fail)" }
exit $fail
