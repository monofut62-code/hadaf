# Project Football - backup script
# Writes a full git bundle (all branches, tags, history) plus the LFS objects
# to a folder OUTSIDE the project. Keeps the newest $Keep backups.
# Usage: powershell -NoProfile -ExecutionPolicy Bypass -File tools\backup\backup.ps1 [-Target <folder>] [-Keep 14]
param(
    [string]$Target = (Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'Claude\Football-Game-Backups'),
    [int]$Keep = 14
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$dest = Join-Path $Target $stamp
New-Item -ItemType Directory -Force -Path $dest | Out-Null

git -C $repo bundle create (Join-Path $dest 'football.bundle') --all
if ($LASTEXITCODE -ne 0) { throw "git bundle failed" }
git -C $repo bundle verify (Join-Path $dest 'football.bundle') | Out-Null
if ($LASTEXITCODE -ne 0) { throw "git bundle verify failed" }

$lfs = Join-Path $repo '.git\lfs\objects'
if (Test-Path $lfs) { Copy-Item $lfs -Destination (Join-Path $dest 'lfs-objects') -Recurse }

# Uncommitted work is saved too, as a patch (text files only)
git -C $repo diff HEAD > (Join-Path $dest 'uncommitted.patch')

"$stamp  $(git -C $repo rev-parse HEAD)" | Add-Content (Join-Path $Target 'backup-log.txt')

Get-ChildItem $Target -Directory | Sort-Object Name -Descending | Select-Object -Skip $Keep |
    ForEach-Object { Remove-Item $_.FullName -Recurse -Force }

Write-Output "Backup OK: $dest"
