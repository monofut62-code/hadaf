<#
.SYNOPSIS
  M4 T7: the match with the reference character (-characters ref).
    1. builds the match player (the local CharacterSet in Assets/HadafLocal/.../Resources is included when present;
       run tools/ci/run-characterlab.ps1 first to create it)
    2. -autoplay with -characters ref: a keyboard bot plays a whole match, recorded; in-match foot check
       (-charcheck), side close-ups (-charshot) and a broadcast screenshot (-shot)
    3. headless replay of that recording, with capsules and with characters: every tick's hash must match
  Outputs go to captures/m4/match/. Exits non-zero on any failure.
#>
param([int]$HalfSeconds = 60, [int]$Seed = 7, [switch]$SkipBuild)
$ErrorActionPreference = "Stop"
$root  = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$ver   = (Get-Content "$root\game\ProjectSettings\ProjectVersion.txt" | Select-String 'm_EditorVersion: (.+)').Matches[0].Groups[1].Value
$unity = "C:\Program Files\Unity\Hub\Editor\$ver\Editor\Unity.exe"
$exe   = "$root\game\Builds\Match\Hadaf.exe"
$out   = "$root\captures\m4\match"; New-Item -ItemType Directory -Force $out | Out-Null
$fail  = 0

if (-not $SkipBuild) {
  $p = Start-Process -FilePath $unity -Wait -PassThru -ArgumentList @(
    "-batchmode", "-quit", "-projectPath", "`"$root\game`"", "-executeMethod", "Hadaf.EditorTools.PlayerBuild.BuildMatch", "-logFile", "`"$out\build-match.log`"")
  if ($p.ExitCode -ne 0) { Write-Host "Build FAILED; see captures/m4/match/build-match.log"; exit 1 }
}

Remove-Item -ErrorAction SilentlyContinue "$out\autoplay_ref.txt", "$out\charcheck.txt", "$out\charshot.png", "$out\match_ref.png"
$line = @("-characters", "ref", "-autoplay", "`"$out\autoplay_ref.txt`"",
  "-seed", "$Seed", "-halfseconds", "$HalfSeconds", "-record", "`"$out\autoplay_ref.hadafreplay`"", "-shot", "`"$out\match_ref.png`"",
  "-charcheck", "`"$out\charcheck.txt`"", "-charshot", "`"$out\charshot.png`"", "-screen-width", "1280", "-screen-height", "720",
  "-logFile", "`"$out\autoplay_ref.log`"") -join " "
& "$PSScriptRoot\hidden.ps1" -Exe $exe -Line $line -Seconds 420   # out of sight: no window on the user's screen
$code = $LASTEXITCODE
Get-Content "$out\autoplay_ref.txt", "$out\charcheck.txt" -ErrorAction SilentlyContinue | ForEach-Object { Write-Host "  $_" }
if ($code -ne 0 -or -not (Select-String -Quiet -Path "$out\autoplay_ref.log" -Pattern "HADAF_CHARACTERS mode=ref model=")) {
  Write-Host "autoplay with characters FAILED (or the CharacterSet is missing)"; $fail++
}
foreach ($mode in @("capsules", "ref")) {
  $extra = if ($mode -eq "ref") { @("-characters", "ref") } else { @() }
  $p = Start-Process -FilePath $exe -Wait -PassThru -ArgumentList (@("-batchmode", "-nographics", "-replay", "`"$out\autoplay_ref.hadafreplay`"", "-verify") + $extra + @("-logFile", "`"$out\replay_$mode.log`""))
  $line = Select-String -Path "$out\replay_$mode.log" -Pattern "HADAF_REPLAY ticks" | Select-Object -Last 1
  Write-Host "  replay ($mode): $($line.Line)"
  if ($p.ExitCode -ne 0 -or -not $line -or $line.Line -notmatch "result=MATCH") { $fail++ }
}
if ($fail -eq 0) { Write-Host "MATCH WITH CHARACTERS: PASS" } else { Write-Host "MATCH WITH CHARACTERS: FAIL ($fail)" }
exit $fail
