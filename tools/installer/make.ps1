# The finished build of the rooftop game as one file to give away: game/Builds/Haiba-Setup.exe. Build first (StreetBuild.Build).
param([string]$From = "game/Builds/Haiba", [string]$Out = "game/Builds/Haiba-Setup.exe")
$ErrorActionPreference = "Stop"; Set-Location (Join-Path $PSScriptRoot "..\..")
if (-not (Test-Path "$From/Haiba.exe")) { throw "no build in $From" }
$tmp = Join-Path $env:TEMP ("haiba-setup-" + [guid]::NewGuid().ToString("N")); New-Item -ItemType Directory $tmp | Out-Null
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"; $stub = "$tmp\stub.exe"; $zip = "$tmp\game.zip"
$icon = @(); if (Test-Path tools/installer/haiba.ico) { $icon = "/win32icon:tools\installer\haiba.ico" }
[IO.File]::WriteAllText("$tmp\Setup.cs", [IO.File]::ReadAllText((Resolve-Path tools/installer/Setup.cs).Path).Replace('"DisplayVersion", "1.0"', '"DisplayVersion", "' + (Get-Content tools/installer/VERSION.txt -Raw).Trim() + '"'))
& $csc /nologo /target:winexe /platform:anycpu /optimize+ /codepage:65001 /out:$stub /win32manifest:tools\installer\app.manifest $icon /r:System.IO.Compression.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll "$tmp\Setup.cs"
if ($LASTEXITCODE) { throw "csc $LASTEXITCODE" }
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$root = (Resolve-Path $From).Path; $z = [IO.Compression.ZipFile]::Open($zip, "Create")
try {
    Get-ChildItem $root -Recurse -File | Where-Object { $_.FullName -notmatch "_BackUpThisFolder_|_BurstDebug|\.pdb$" } | ForEach-Object { [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($z, $_.FullName, $_.FullName.Substring($root.Length + 1).Replace("\", "/"), "Optimal") }
    [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($z, (Resolve-Path tools/installer/CREDITS.txt).Path, "CREDITS.txt", "Optimal")
} finally { $z.Dispose() }
$full = Join-Path (Get-Location) $Out; $o = [IO.File]::Create($full)
try { foreach ($f in $stub, $zip) { $i = [IO.File]::OpenRead($f); $i.CopyTo($o); $i.Dispose() }; $n = [BitConverter]::GetBytes([long](Get-Item $zip).Length); $o.Write($n, 0, 8); $m = [Text.Encoding]::ASCII.GetBytes("HAIBAZIP"); $o.Write($m, 0, 8) } finally { $o.Dispose() }
Remove-Item -Recurse -Force $tmp
"HAIBA_SETUP {0:N1} MB from {1:N1} MB, SHA256 {2}" -f ((Get-Item $full).Length / 1MB), ((Get-ChildItem $root -Recurse -File | Measure-Object Length -Sum).Sum / 1MB), (Get-FileHash $full).Hash
