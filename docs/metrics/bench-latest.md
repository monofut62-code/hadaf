# Latest benchmark

2026-12-11 17:19 - commit f1880fe+uncommitted - 3 runs x 30 s (+3 s warm-up), seed 2026

Conditions: BATTERY (33%), power plan 'Utilisation normale', 1920x1080, quality 'Ultra', pipeline Hadaf_URP, render scale 1
Hardware: 13th Gen Intel(R) Core(TM) i5-1334U; Intel(R) Iris(R) Xe Graphics; engine Unity 6000.6.12f1
Scene: graybox match: pitch, goal frames, 22 players, ball; scripted bot

| Metric (median of runs) | Value | Budget (Performance Budget) |
|---|---|---|
| Average fps | 222.95 | >= 60 |
| 1% low fps | 116.233 | >= 50 |
| Frame time p50 / p95 / p99 (ms) | 4.366 / 6.685 / 8.603 | 16.6 |
| Worst frame (ms) / hitches > 50 ms | 32.583 / 0 | no hitch > 50 ms |
| CPU main thread (ms) | 3.507 | - |
| CPU render thread (ms) | 0.778 | 3.0 (submission) |
| GPU (ms) avg / p99 | 1.908 / 5.971 | 15.0 total |
| Process CPU (% of all cores) | 17.584 | - |
| Simulation per tick (us) avg / p99 | 102.313 / 354 | 1500 |
| Start to ready (s) / scene setup (ms) | 4.124 / 1574.8 | 15 s menu to kick-off |
| Working set / private (MB) | 300.066 / 420.43 | 6 GB total |
| Headless replay matches rendered match | True | must be true |

Raw results: docs/metrics/bench/2026-12-11-1717-run*.json; summary: docs/metrics/bench/2026-12-11-1717-summary.json
