<#
.SYNOPSIS
  M4 CharacterLab: stage the local inputs, set up the import (materials, avatars, clips, lab scene) and
  run tests T1-T6. Report: captures/m4/unity/characterlab_report.json (+ contact sheet).
  Needs the originals in third_party/m4 (local only; see third_party/m4/README.md). Unity must be closed.
.PARAMETER TestsOnly
  Skip staging and setup; only run the tests on what is already imported.
#>
param([switch]$TestsOnly)
$ErrorActionPreference = "Stop"
$root  = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$ver   = (Get-Content "$root\game\ProjectSettings\ProjectVersion.txt" | Select-String 'm_EditorVersion: (.+)').Matches[0].Groups[1].Value
$unity = "C:\Program Files\Unity\Hub\Editor\$ver\Editor\Unity.exe"
$log   = Join-Path $root "captures\m4\unity"; New-Item -ItemType Directory -Force $log | Out-Null

function Invoke-Unity([string]$method, [string]$name) {
  $p = Start-Process -FilePath $unity -Wait -PassThru -ArgumentList @(
    "-batchmode", "-projectPath", "`"$root\game`"", "-executeMethod", $method, "-logFile", "`"$log\$name.log`"")
  Select-String -Path "$log\$name.log" -Pattern "HADAF_LAB|error CS|Exception" | Select-Object -First 60 | ForEach-Object { Write-Host $_.Line }
  return $p.ExitCode
}

if (-not $TestsOnly) {
  python -I "$root\tools\unity\m4_stage_characterlab.py"
  if ($LASTEXITCODE -ne 0) { Write-Host "Staging failed"; exit 1 }
  $c = Invoke-Unity "Hadaf.EditorTools.CharacterLabSetup.Setup" "setup"
  if ($c -ne 0) { Write-Host "Setup failed (exit $c); see captures/m4/unity/setup.log"; exit 1 }
}
$c = Invoke-Unity "Hadaf.EditorTools.CharacterLabTests.RunAll" "tests"
Write-Host "CharacterLab tests exit code $c (0 = all criteria met, 3 = criteria failed, 1 = crash)"
exit $c
