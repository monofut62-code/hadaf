<#
.SYNOPSIS
  M5 player check: title, main menu, team select, match, pause, results and back, driven by keyboard, gamepad, generic
  controller and mouse in the real Windows player (ShellTest), with pictures and a layout audit of every screen in
  both languages, then a whole tournament. Then the first match's recording and a cup match's are replayed headless and every tick's hash must match.
  Writes captures/m5/shell/. Exits non-zero on any failure.
.PARAMETER SkipBuild    Reuse game/Builds/Match.
.PARAMETER Part         "pens": only the penalty shootout, with a picture every few ticks, into captures/m5/pens; "training": only the drills;
                        "settings": only the settings, then a second start of the game that must find them as they were left.
                        "credits"; "menus": frame rates of the menus, load times and memory.
                        "saves": a tournament, a league and a drill, then two more starts; before the last one the files are damaged.
.PARAMETER HalfSeconds  Half length of the test matches. Default 30.
#>
param([switch]$SkipBuild, [string]$Part = "", [int]$HalfSeconds = 30, [int]$Width = 1920, [int]$Height = 1080)
$ErrorActionPreference = "Stop"
$root  = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$ver   = (Get-Content "$root\game\ProjectSettings\ProjectVersion.txt" | Select-String 'm_EditorVersion: (.+)').Matches[0].Groups[1].Value
$unity = "C:\Program Files\Unity\Hub\Editor\$ver\Editor\Unity.exe"
$exe   = "$root\game\Builds\Match\Hadaf.exe"
$log   = "$root\captures\tests"; New-Item -ItemType Directory -Force $log | Out-Null
$out   = "$root\captures\m5\$(if ($Part) { $Part } else { 'shell' })"; New-Item -ItemType Directory -Force $out | Out-Null
$fail  = 0
if (-not $SkipBuild) {
  $p = Start-Process -FilePath $unity -Wait -PassThru -ArgumentList @("-batchmode", "-quit", "-projectPath", "`"$root\game`"",
    "-executeMethod", "Hadaf.EditorTools.PlayerBuild.BuildMatch", "-logFile", "`"$log\build-match.log`"")
  if ($p.ExitCode -ne 0) {
    Write-Host "Build FAILED (exit $($p.ExitCode)); see captures/tests/build-match.log"
    Select-String -Path "$log\build-match.log" -Pattern "error CS|Exception:" | Select-Object -First 20 -Unique | ForEach-Object { Write-Host $_.Line }
    exit 1
  }
}
Get-ChildItem $out -File | ForEach-Object { $_.IsReadOnly = $false; Remove-Item $_.FullName }       # this script's own output
$p = Start-Process -FilePath $exe -PassThru -ArgumentList @("-shelltest", "`"$out`"", "-part", "$(if ($Part) { $Part } else { 'all' })", "-halfseconds", $HalfSeconds, "-lang", "en", "-audio", "off",
  "-screen-width", $Width, "-screen-height", $Height, "-screen-fullscreen", "0", "-logFile", "`"$log\shelltest.log`"")
$null = $p.Handle
if (-not $p.WaitForExit(900000)) { $p.Kill(); Write-Host "Shell test timed out; see captures/tests/shelltest.log"; exit 1 }
if (Test-Path "$out\report.txt") { Get-Content "$out\report.txt" | ForEach-Object { Write-Host $_ } } else { Write-Host "No report; see captures/tests/shelltest.log"; exit 1 }
if ($p.ExitCode -ne 0) { $fail++ }
$bad = Select-String -Path "$log\shelltest.log" -Pattern "Exception|NullReference|\[Error\]"
if ($bad) { Write-Host "Errors in the player log:"; $bad | Select-Object -First 10 | ForEach-Object { Write-Host "  $($_.Line)" }; $fail++ }

# Starts the game again on what the last start left in $out.
function Again([string]$again, [string[]]$more = @()) {
  $p = Start-Process -FilePath $exe -PassThru -ArgumentList (@("-shelltest", "`"$out`"", "-part", $again, "-audio", "off", "-logFile", "`"$log\shelltest-$again.log`"") + $more)
  $null = $p.Handle
  if (-not $p.WaitForExit(240000)) { $p.Kill(); Write-Host "The start '$again' timed out"; return 1 }
  $bad = Select-String -Path "$log\shelltest-$again.log" -Pattern "Exception|NullReference|\[Error\]"
  if ($bad) { Write-Host "Errors in the log of '$again':"; $bad | Select-Object -First 10 | ForEach-Object { Write-Host "  $($_.Line)" } }
  if (Test-Path "$out\report_$again.txt") { Get-Content "$out\report_$again.txt" | ForEach-Object { Write-Host $_ } } else { Write-Host "No report of '$again'"; return 1 }
  if ($p.ExitCode -ne 0 -or $bad) { return 1 }
  return 0
}
if ($Part -eq "settings") {
  if ($fail -eq 0) { $fail += Again "restart" }       # no -lang and no size: they must come from the saved settings
  if ($fail -eq 0) { Write-Host "SETTINGS: PASS" } else { Write-Host "SETTINGS: FAIL ($fail)" }
  exit $fail
}
if ($Part -eq "saves") {
  $size = @("-lang", "en", "-screen-width", "$Width", "-screen-height", "$Height", "-screen-fullscreen", "0")
  if ($fail -eq 0) { $fail += Again "saves2" $size }
  if ($fail -eq 0) {                                   # damage, as a crash or a bad disk would do it
    $t = [IO.File]::ReadAllText("$out\tournament.json"); [IO.File]::WriteAllText("$out\tournament.json", $t.Substring(0, [int]($t.Length / 2)))
    foreach ($f in "league.json", "league.json.bak") { $t = [IO.File]::ReadAllText("$out\$f"); [IO.File]::WriteAllText("$out\$f", $t.Replace('"twice":true', '"twice":false')) }
    $fail += Again "saves3" $size
  }
  if ($fail -eq 0) { Write-Host "SAVES: PASS" } else { Write-Host "SAVES: FAIL ($fail)" }
  exit $fail
}
if ($Part -eq "menus" -or $Part -eq "credits") { if ($fail -eq 0) { Write-Host "$($Part.ToUpper()): PASS" } else { Write-Host "$($Part.ToUpper()): FAIL ($fail)" }; exit $fail }
$drills = "passing", "shooting", "dribbling", "defending"
$recs = @(if ($Part -eq "training") { $drills } elseif ($Part) { $Part } else { @("first", "cup", "pens") + $drills })
if (-not (Test-Path "$out\$($recs[0]).hadafreplay")) { Write-Host "SHELL: FAIL (no recording to replay)"; exit 1 }
foreach ($rec in $recs) {              # a friendly, a knockout match (extra time and shootout when it was level), the shootout mode
  if (-not (Test-Path "$out\$rec.hadafreplay")) { Write-Host "No $rec recording"; $fail++; continue }
  $p = Start-Process -FilePath $exe -Wait -PassThru -ArgumentList @("-batchmode", "-nographics", "-replay", "`"$out\$rec.hadafreplay`"", "-verify", "-logFile", "`"$log\shell-replay.log`"")
  $line = Select-String -Path "$log\shell-replay.log" -Pattern "HADAF_REPLAY ticks" | Select-Object -Last 1
  Write-Host "Replay of the $rec match: $($line.Line)"
  if ($p.ExitCode -ne 0 -or -not $line -or $line.Line -notmatch "result=MATCH") { $fail++ }
}
if ($fail -eq 0) { Write-Host "SHELL: PASS" } else { Write-Host "SHELL: FAIL ($fail)" }
exit $fail
