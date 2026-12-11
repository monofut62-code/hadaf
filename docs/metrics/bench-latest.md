# Latest benchmark

2026-12-11 18:20 - commit 8066914 - 3 runs x 30 s (+3 s warm-up), seed 2026

Conditions: AC (battery 58%), power plan 'Utilisation normale', 1920x1080, quality 'Ultra', pipeline Hadaf_URP, render scale 1
Hardware: 13th Gen Intel(R) Core(TM) i5-1334U; Intel(R) Iris(R) Xe Graphics; engine Unity 6000.6.12f1
Scene: graybox match: pitch, goal frames, 22 players, ball; scripted bot

| Metric (median of runs) | Value | Budget (Performance Budget) |
|---|---|---|
| Average fps | 292.686 | >= 60 |
| 1% low fps | 223 | >= 50 |
| Frame time p50 / p95 / p99 (ms) | 3.42 / 4.128 / 4.484 | 16.6 |
| Worst frame (ms) / hitches > 50 ms | 33.552 / 0 | no hitch > 50 ms |
| CPU main thread (ms) | 2.924 | - |
| CPU render thread (ms) | 0.612 | 3.0 (submission) |
| GPU (ms) avg / p99 | 1.654 / 2.291 | 15.0 total |
| Process CPU (% of all cores) | 20.851 | - |
| Simulation per tick (us) avg / p99 | 88.134 / 161.8 | 1500 |
| Start to ready (s) / scene setup (ms) | 4.339 / 1780.771 | 15 s menu to kick-off |
| Working set / private (MB) | 330.199 / 455.23 | 6 GB total |
| Headless replay matches rendered match | True | must be true |

Raw results: docs/metrics/bench/2026-12-11-1818-run*.json; summary: docs/metrics/bench/2026-12-11-1818-summary.json
