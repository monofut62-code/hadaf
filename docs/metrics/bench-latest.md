# Latest benchmark

2026-12-12 14:32 - commit 04bdbf1+uncommitted - 1 runs x 300 s (+3 s warm-up), seed 2026

Conditions: BATTERY (61%), power plan 'Utilisation normale', 1920x1080, quality 'Ultra', pipeline Hadaf_URP, render scale 1
Hardware: 13th Gen Intel(R) Core(TM) i5-1334U; Intel(R) Iris(R) Xe Graphics; engine Unity 6000.6.12f1
Scene: graybox match: pitch, goal frames, 22 players, ball; scripted bot

| Metric (median of runs) | Value | Budget (Performance Budget) |
|---|---|---|
| Average fps | 281.323 | >= 60 |
| 1% low fps | 145.537 | >= 50 |
| Frame time p50 / p95 / p99 (ms) | 3.41 / 5.102 / 6.871 | 16.6 |
| Worst frame (ms) / hitches > 50 ms | 52.359 / 3 | no hitch > 50 ms |
| CPU main thread (ms) | 2.498 | - |
| CPU render thread (ms) | 0.539 | 3.0 (submission) |
| GPU (ms) avg / p99 | 2.542 / 4.843 | 15.0 total |
| Process CPU (% of all cores) | 16.252 | - |
| Simulation per tick (us) avg / p99 | 263.718 / 1004.6 | 1500 |
| Start to ready (s) / scene setup (ms) | 4.505 / 1685.27 | 15 s menu to kick-off |
| Working set / private (MB) | 320.469 / 468.734 | 6 GB total |
| Headless replay matches rendered match | True | must be true |

Raw results: docs/metrics/bench/2026-12-12-1426-run*.json; summary: docs/metrics/bench/2026-12-12-1426-summary.json
