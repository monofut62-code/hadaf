<#
.SYNOPSIS
  AI acceptance harness (AI Architecture section 6): plays AI-vs-AI matches in the engine-free
  simulation and checks the medians against the documented ranges (goals, shots, possession,
  pass completion, fouls, idle players). Writes docs/metrics/ai/<Out>.jsonl (one line per match)
  and docs/metrics/ai/<Out>.md (medians and PASS/FAIL). Exits non-zero if any range fails.
.PARAMETER Matches      Number of matches. Default 50 (the acceptance run).
.PARAMETER HalfSeconds  Length of each half in seconds. Default 2700 (90-minute matches).
.PARAMETER Level        AI difficulty level, 1-5, for both teams. Default 3.
.PARAMETER Out          Output file stem in docs/metrics/ai. Default "latest".
#>
param([int]$Matches = 50, [int]$HalfSeconds = 2700, [int]$Level = 3, [string]$Out = "latest")
$ErrorActionPreference = "Stop"
$root   = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$dotnet = Join-Path $env:USERPROFILE "Tools\dotnet\dotnet.exe"
if (-not (Test-Path $dotnet)) { $dotnet = "dotnet" }

$env:HADAF_AI_MATCHES = "$Matches"
$env:HADAF_AI_HALF_SECONDS = "$HalfSeconds"
$env:HADAF_AI_LEVEL = "$Level"
$env:HADAF_AI_OUT = $Out
Write-Host "AI harness: $Matches matches, halves of $HalfSeconds s, level $Level -> docs/metrics/ai/$Out.*"
$sw = [Diagnostics.Stopwatch]::StartNew()
& $dotnet test "$root\sim\Hadaf.Simulation.Tests" -c Release --filter "FullyQualifiedName~AcceptanceRun" --logger "console;verbosity=normal"
$code = $LASTEXITCODE
Write-Host ("Done in {0:0} s, exit {1}" -f $sw.Elapsed.TotalSeconds, $code)
$md = Join-Path $root "docs\metrics\ai\$Out.md"
if (Test-Path $md) { Get-Content $md -Encoding UTF8 | Select-Object -First 16 | ForEach-Object { Write-Host $_ } }
exit $code
