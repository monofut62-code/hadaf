<#
.SYNOPSIS
  Pictures and layout audit of the design system's components (M5 P1): English and Arabic, 150 % text,
  colour-blind palette, dialogs, at 1080p, 1280x800 (16:10), 720p and 2160p. Writes captures/m5/ui/<size>/. Exits non-zero
  when the audit finds cut or overlapping text, or a picture is missing.
.PARAMETER SkipBuild   Use the player already in game/Builds/LocShots.
#>
param([switch]$SkipBuild)
$ErrorActionPreference = "Stop"
$root  = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$ver   = (Get-Content "$root\game\ProjectSettings\ProjectVersion.txt" | Select-String 'm_EditorVersion: (.+)').Matches[0].Groups[1].Value
$unity = "C:\Program Files\Unity\Hub\Editor\$ver\Editor\Unity.exe"
$exe   = "$root\game\Builds\LocShots\Hadaf-Loc.exe"
$log   = "$root\captures\tests"; New-Item -ItemType Directory -Force $log | Out-Null
if (-not $SkipBuild) {
  $p = Start-Process -FilePath $unity -Wait -PassThru -ArgumentList @("-batchmode", "-quit", "-projectPath", "`"$root\game`"",
    "-executeMethod", "Hadaf.EditorTools.PlayerBuild.BuildLocalisationShots", "-logFile", "`"$log\build-loc.log`"")
  if ($p.ExitCode -ne 0) {
    Write-Host "Build FAILED (exit $($p.ExitCode)); see captures/tests/build-loc.log"
    Select-String -Path "$log\build-loc.log" -Pattern "error CS" | Select-Object -First 20 -Unique | ForEach-Object { Write-Host $_.Line }
    exit 1
  }
}
$failed = $false
foreach ($size in @(@(1920, 1080), @(1280, 800), @(1280, 720), @(3840, 2160))) {
  $out = "$root\captures\m5\ui\$($size[0])x$($size[1])"; New-Item -ItemType Directory -Force $out | Out-Null
  Get-ChildItem $out -File | ForEach-Object { $_.IsReadOnly = $false; Remove-Item $_.FullName }   # this script's own pictures
  $a = @("-uishots", "`"$out`"", "-screen-width", $size[0], "-screen-height", $size[1], "-screen-fullscreen", "0", "-logFile", "`"$log\ui-shots.log`"")
  if ($size[1] -gt 1080) { $a += @("-uisize", "$($size[0])x$($size[1])") }     # larger than the monitor: drawn into a texture
  $p = Start-Process -FilePath $exe -PassThru -ArgumentList $a
  $null = $p.Handle
  if (-not $p.WaitForExit(120000)) { $p.Kill(); Write-Host "Screenshot run timed out"; exit 1 }
  if (-not (Test-Path "$out\audit.txt")) { Write-Host "No audit written; see captures/tests/ui-shots.log"; exit 1 }
  Get-Content "$out\audit.txt" | ForEach-Object { Write-Host $_ }
  if (-not (Select-String -Path "$out\audit.txt" -Pattern "^size=$($size[0])x$($size[1]) " -Quiet)) { Write-Host "Not drawn at $($size -join 'x')"; $failed = $true }
  if ($p.ExitCode -ne 0 -or (Get-ChildItem "$out\*.png").Count -ne 9) { $failed = $true }
}
if ($failed) { Write-Host "UI SHOTS: FAIL"; exit 1 }
Write-Host "UI SHOTS: PASS"
exit 0
