<#
.SYNOPSIS
  Local benchmark (Testing Strategy section 4): builds the Unity benchmark player, runs the
  graybox match on a fixed seed several times, writes one JSON per run plus a summary with
  medians to docs/metrics/bench/, and docs/metrics/bench-latest.md. Exits non-zero on failure.
.PARAMETER Seconds   Measured seconds per run (after warm-up). Default 30.
.PARAMETER Runs      Number of runs; the summary reports medians. Default 3.
.PARAMETER Warmup    Warm-up seconds excluded from statistics. Default 3.
.PARAMETER Seed      Match seed. Default 2026.
.PARAMETER SkipBuild Reuse the existing player in game/Builds/Benchmark.
.PARAMETER Shot      Save a screenshot from the first run to captures/bench/latest.png.
#>
param([int]$Seconds = 30, [int]$Runs = 3, [int]$Warmup = 3, [int]$Seed = 2026, [switch]$SkipBuild, [switch]$Shot)
$ErrorActionPreference = "Stop"
$root  = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$ver   = (Get-Content "$root\game\ProjectSettings\ProjectVersion.txt" | Select-String 'm_EditorVersion: (.+)').Matches[0].Groups[1].Value
$unity = "C:\Program Files\Unity\Hub\Editor\$ver\Editor\Unity.exe"
$exe   = "$root\game\Builds\Benchmark\Hadaf.exe"
$log   = "$root\captures\tests"; New-Item -ItemType Directory -Force $log | Out-Null
$benchDir = "$root\docs\metrics\bench"; New-Item -ItemType Directory -Force $benchDir | Out-Null
$utf8  = New-Object System.Text.UTF8Encoding($false)

# 1. Build
if (-not $SkipBuild) {
  if (-not (Test-Path $unity)) { Write-Host "Unity $ver not found"; exit 1 }
  Write-Host "Building benchmark player (Unity $ver)..."
  $sw = [Diagnostics.Stopwatch]::StartNew()
  $p = Start-Process -FilePath $unity -Wait -PassThru -ArgumentList @(
    "-batchmode", "-quit", "-projectPath", "`"$root\game`"",
    "-executeMethod", "Hadaf.EditorTools.PlayerBuild.BuildBenchmark", "-logFile", "`"$log\build-bench.log`"")
  $buildLine = Select-String -Path "$log\build-bench.log" -Pattern "HADAF_BUILD" | Select-Object -Last 1
  if ($p.ExitCode -ne 0 -or -not (Test-Path $exe)) {
    Write-Host "Build FAILED (exit $($p.ExitCode)); see captures/tests/build-bench.log"
    Select-String -Path "$log\build-bench.log" -Pattern "error CS" | Select-Object -First 20 | ForEach-Object { Write-Host $_.Line }
    exit 1
  }
  Write-Host "$($buildLine.Line) (wall $([int]$sw.Elapsed.TotalSeconds) s)"
}

# 2. Conditions (recorded with every result; Performance Budget section 4)
$battery = Get-CimInstance Win32_Battery -ErrorAction SilentlyContinue | Select-Object -First 1
$power = if (-not $battery) { "AC (no battery)" } elseif ($battery.BatteryStatus -eq 2) { "AC (battery $($battery.EstimatedChargeRemaining)%)" } else { "BATTERY ($($battery.EstimatedChargeRemaining)%)" }
$planLine = (powercfg /getactivescheme) -join " "
$plan = if ($planLine -match '\(([^)]+)\)') { $Matches[1] } else { $planLine }
$commit = (git -C $root rev-parse --short HEAD) 2>$null
# Result folders (docs/metrics, captures) do not count: earlier runs' outputs must not mark the build as modified.
$dirty = if ((git -C $root status --porcelain -- . ":!docs/metrics" ":!captures") 2>$null) { "+uncommitted" } else { "" }
$stamp = Get-Date -Format "yyyy-MM-dd-HHmm"
Write-Host "Power: $power | Plan: $plan | Commit: $commit$dirty"
if ($power -like "BATTERY*") { Write-Host "WARNING: running on battery; results are not comparable (risk R7)" }

# 3. Runs
$results = @(); $failed = $false
for ($i = 1; $i -le $Runs; $i++) {
  $out = "$benchDir\$stamp-run$i.json"
  $runArgs = @("-bench", $Seconds, "-warmup", $Warmup, "-seed", $Seed, "-out", "`"$out`"",
            "-screen-width", "1920", "-screen-height", "1080", "-screen-fullscreen", "0", "-logFile", "`"$log\bench-run$i.log`"")
  if ($Shot -and $i -eq 1) { New-Item -ItemType Directory -Force "$root\captures\bench" | Out-Null; $runArgs += @("-shot", "`"$root\captures\bench\latest.png`"") }
  Write-Host "Run $i/$Runs ($Seconds s + $Warmup s warm-up)..."
  $p = Start-Process -FilePath $exe -PassThru -ArgumentList $runArgs
  if (-not $p.WaitForExit(1000 * ($Seconds + $Warmup + 120))) { $p.Kill(); Write-Host "Run $i timed out"; $failed = $true; continue }
  if (-not (Test-Path $out)) { Write-Host "Run $i wrote no result (exit $($p.ExitCode)); see captures/tests/bench-run$i.log"; $failed = $true; continue }
  $r = Get-Content $out -Raw | ConvertFrom-Json
  if ($r.render_pipeline -eq "none") { Write-Host "Run ${i}: no render pipeline active (URP shaders would render magenta); result rejected"; $failed = $true; continue }
  if ($r.frame_timing_invalid_samples -gt [math]::Max(3, $r.frames * 0.01)) { Write-Host "Run ${i}: $($r.frame_timing_invalid_samples) invalid frame-timing samples (over 1%); result rejected"; $failed = $true; continue }
  Write-Host "  frame-timing samples dropped: invalid gpu/main/render $($r.frame_timing_invalid_gpu_main_render), zero $($r.frame_timing_zero_gpu_main_render)"
  if (-not $r.headless_replay_matches) { Write-Host "Run ${i}: headless replay hash MISMATCH"; $failed = $true }
  $results += $r
  Write-Host ("  avg {0} fps, 1% low {1} fps, gpu {2} ms, sim {3} us/tick, hash {4}" -f $r.avg_fps, $r.one_percent_low_fps, $r.gpu_ms_avg, $r.sim_us_per_tick_avg, $r.state_hash)
}
if ($results.Count -eq 0) { exit 1 }

# 4. Summary (medians)
function Median($vals) { $s = @($vals | Sort-Object); $n = $s.Count; if ($n % 2) { $s[($n - 1) / 2] } else { ($s[$n / 2 - 1] + $s[$n / 2]) / 2 } }
$keys = "avg_fps","frame_ms_p50","frame_ms_p95","frame_ms_p99","frame_ms_max","one_percent_low_fps","hitches_over_50ms",
        "cpu_main_ms_avg","cpu_render_ms_avg","gpu_ms_avg","gpu_ms_p99","process_cpu_percent","sim_us_per_tick_avg","sim_us_per_tick_p99",
        "startup_to_ready_s","scene_setup_ms","working_set_mb_end","private_mb_end","unity_allocated_mb","managed_heap_mb"
$summary = [ordered]@{ date = (Get-Date -Format "yyyy-MM-dd HH:mm"); commit = "$commit$dirty"; power = $power; power_plan = $plan;
  runs = $results.Count; seconds_per_run = $Seconds; warmup_s = $Warmup; seed = $Seed;
  engine = $results[0].engine; gpu = $results[0].gpu; cpu = $results[0].cpu; resolution = $results[0].resolution;
  quality_level = $results[0].quality_level; render_pipeline = $results[0].render_pipeline; render_scale = $results[0].render_scale; scene = $results[0].scene;
  all_runs_replay_match = -not ($results | Where-Object { -not $_.headless_replay_matches }) }
foreach ($k in $keys) { $summary["median_$k"] = [math]::Round((Median ($results | ForEach-Object { [double]$_.$k })), 3) }
[IO.File]::WriteAllText("$benchDir\$stamp-summary.json", ($summary | ConvertTo-Json), $utf8)

$md = @("# Latest benchmark", "",
  "$($summary.date) - commit $($summary.commit) - $($summary.runs) runs x $Seconds s (+$Warmup s warm-up), seed $Seed", "",
  "Conditions: $power, power plan '$plan', $($summary.resolution), quality '$($summary.quality_level)', pipeline $($summary.render_pipeline), render scale $($summary.render_scale)",
  "Hardware: $($summary.cpu); $($summary.gpu); engine $($summary.engine)", "Scene: $($summary.scene)", "",
  "| Metric (median of runs) | Value | Budget (Performance Budget) |", "|---|---|---|",
  "| Average fps | $($summary.median_avg_fps) | >= 60 |",
  "| 1% low fps | $($summary.median_one_percent_low_fps) | >= 50 |",
  "| Frame time p50 / p95 / p99 (ms) | $($summary.median_frame_ms_p50) / $($summary.median_frame_ms_p95) / $($summary.median_frame_ms_p99) | 16.6 |",
  "| Worst frame (ms) / hitches > 50 ms | $($summary.median_frame_ms_max) / $($summary.median_hitches_over_50ms) | no hitch > 50 ms |",
  "| CPU main thread (ms) | $($summary.median_cpu_main_ms_avg) | - |",
  "| CPU render thread (ms) | $($summary.median_cpu_render_ms_avg) | 3.0 (submission) |",
  "| GPU (ms) avg / p99 | $($summary.median_gpu_ms_avg) / $($summary.median_gpu_ms_p99) | 15.0 total |",
  "| Process CPU (% of all cores) | $($summary.median_process_cpu_percent) | - |",
  "| Simulation per tick (us) avg / p99 | $($summary.median_sim_us_per_tick_avg) / $($summary.median_sim_us_per_tick_p99) | 1500 |",
  "| Start to ready (s) / scene setup (ms) | $($summary.median_startup_to_ready_s) / $($summary.median_scene_setup_ms) | 15 s menu to kick-off |",
  "| Working set / private (MB) | $($summary.median_working_set_mb_end) / $($summary.median_private_mb_end) | 6 GB total |",
  "| Headless replay matches rendered match | $($summary.all_runs_replay_match) | must be true |", "",
  "Raw results: docs/metrics/bench/$stamp-run*.json; summary: docs/metrics/bench/$stamp-summary.json")
[IO.File]::WriteAllText("$root\docs\metrics\bench-latest.md", ($md -join "`n") + "`n", $utf8)
$md | ForEach-Object { Write-Host $_ }
if ($failed -or -not $summary.all_runs_replay_match) { exit 1 } else { exit 0 }
