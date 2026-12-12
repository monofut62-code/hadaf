# Latest benchmark

2026-12-12 11:36 - commit 07192f2+uncommitted - 3 runs x 597 s (+3 s warm-up), seed 2026

Conditions: AC (battery 94%), power plan 'Utilisation normale', 1920x1080, quality 'Ultra', pipeline Hadaf_URP, render scale 1
Hardware: 13th Gen Intel(R) Core(TM) i5-1334U; Intel(R) Iris(R) Xe Graphics; engine Unity 6000.6.12f1
Scene: graybox match: pitch, goal frames, 22 players, ball; scripted bot

| Metric (median of runs) | Value | Budget (Performance Budget) |
|---|---|---|
| Average fps | 323.892 | >= 60 |
| 1% low fps | 159.043 | >= 50 |
| Frame time p50 / p95 / p99 (ms) | 2.913 / 4.458 / 6.288 | 16.6 |
| Worst frame (ms) / hitches > 50 ms | 101.573 / 2 | no hitch > 50 ms |
| CPU main thread (ms) | 2.477 | - |
| CPU render thread (ms) | 0.551 | 3.0 (submission) |
| GPU (ms) avg / p99 | 1.972 / 3.907 | 15.0 total |
| Process CPU (% of all cores) | 18.574 | - |
| Simulation per tick (us) avg / p99 | 134.208 / 411.6 | 1500 |
| Start to ready (s) / scene setup (ms) | 4.191 / 1424.228 | 15 s menu to kick-off |
| Working set / private (MB) | 262.84 / 466.844 | 6 GB total |
| Headless replay matches rendered match | True | must be true |

Raw results: docs/metrics/bench/2026-12-12-1106-run*.json; summary: docs/metrics/bench/2026-12-12-1106-summary.json
