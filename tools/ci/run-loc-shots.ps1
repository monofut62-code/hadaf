<#
.SYNOPSIS
  Builds the localisation test player and writes the three M1 screenshots
  (English, Arabic, Arabic with Eastern digits) to captures/loc/. Exits non-zero on failure.
#>
$ErrorActionPreference = "Stop"
$root  = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$ver   = (Get-Content "$root\game\ProjectSettings\ProjectVersion.txt" | Select-String 'm_EditorVersion: (.+)').Matches[0].Groups[1].Value
$unity = "C:\Program Files\Unity\Hub\Editor\$ver\Editor\Unity.exe"
$exe   = "$root\game\Builds\LocShots\Hadaf-Loc.exe"
$log   = "$root\captures\tests"; New-Item -ItemType Directory -Force $log | Out-Null
$out   = "$root\captures\loc"; New-Item -ItemType Directory -Force $out | Out-Null
Remove-Item "$out\*.png" -ErrorAction SilentlyContinue
$p = Start-Process -FilePath $unity -Wait -PassThru -ArgumentList @("-batchmode", "-quit", "-projectPath", "`"$root\game`"",
  "-executeMethod", "Hadaf.EditorTools.PlayerBuild.BuildLocalisationShots", "-logFile", "`"$log\build-loc.log`"")
if ($p.ExitCode -ne 0 -or -not (Test-Path $exe)) {
  Write-Host "Build FAILED (exit $($p.ExitCode)); see captures/tests/build-loc.log"
  Select-String -Path "$log\build-loc.log" -Pattern "error CS|No valid Unity" | Select-Object -First 20 | ForEach-Object { Write-Host $_.Line }
  exit 1
}
$p = Start-Process -FilePath $exe -PassThru -ArgumentList @("-locshots", "`"$out`"", "-screen-width", "1920", "-screen-height", "1080",
  "-screen-fullscreen", "0", "-logFile", "`"$log\loc-shots.log`"")
if (-not $p.WaitForExit(120000)) { $p.Kill(); Write-Host "Screenshot run timed out"; exit 1 }
$missing = @("en.png", "ar.png", "ar_eastern.png") | Where-Object { -not (Test-Path "$out\$_") }
if ($missing) { Write-Host "Missing screenshots: $($missing -join ', ')"; exit 1 }
Get-ChildItem "$out\*.png" | ForEach-Object { Write-Host "$($_.Name) $([int]($_.Length / 1024)) KB" }
exit 0
