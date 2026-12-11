# Performance Budget

Version 0.2 · Last reviewed 2026-12-09

This budget is a **constraint every system must meet**, not a runtime module (Master Prompt §9).

## 1. Hardware it is written for

HP Laptop 15-fd0xxx: Intel Core i5-1334U, Intel Iris Xe (integrated, shared memory), 16 GB DDR4-3200, NVMe SSD, 1920 × 1080 @ 60 Hz display. Tier: **low** (see `environment.md`).

## 2. Target vs achieved

| Item | Target (art direction) | Realistic on this PC (estimate, to be measured) | Achieved (measured) |
|---|---|---|---|
| Visual style | Realistic, broadcast-style | Broadcast framing and presentation; simple lighting; textured pitch; card/impostor crowds | — |
| Resolution | Native 1080p | 720p–900p internal, upscaled to 1080p | Graybox: native 1080p at 223 fps (Unity URP) |
| Frame rate | 60 fps avg, 1% low ≥ 50 fps | 60 fps on Low/Medium preset with graybox and first stadium; to be confirmed | Graybox (20k crowd cards, 22 players): 223 fps avg, 1% low 149 fps, GPU 2.0 ms |
| Hitches | none > 50 ms in play | same | 0 in 30 s runs (worst 49 ms in one run; watch) |
| Input to visible response | ≤ 100 ms | same | — |
| Menu to kick-off | ≤ 15 s on SSD | same | — |
| Memory | no growth over 90 min match + 30 min menus | same; total process ≤ 6 GB RAM incl. shared GPU memory (estimate) | — |

## 3. Frame budget at 60 fps (16.6 ms), first draft

| System | CPU ms | GPU ms |
|---|---|---|
| Match simulation (ball 120 Hz, gameplay 60 Hz, rules) | 1.5 | — |
| AI (22 players + referee) | 2.0 | — |
| Animation (pose evaluation, IK) | 2.0 | — |
| Rendering submission | 3.0 | — |
| Pitch and grass | — | 3.0 |
| Stadium geometry | — | 3.0 |
| Players (22 + officials) | — | 3.0 |
| Crowd | — | 2.0 |
| Lighting, shadows, post | — | 3.5 |
| UI, audio, other | 1.5 | 0.5 |
| Headroom | 6.6 | 1.6 |

These are starting values for a low-tier GPU. The spike replaces them with measurements.

## 4. Measurements

Every measurement records date, build, preset, resolution, power source and power plan.

- 2026-12-09, engine spikes: `docs/metrics/2026-12-09-spike.md`. The Unity URP graybox uses about **2.0 ms GPU** and **0.11 ms simulation** of the 16.6 ms frame. The rest is the budget for real art, animation, AI and UI.
- Reading: the graybox costs about 12% of the GPU budget. The "realistic broadcast" target is still out of reach on Iris Xe at full quality (no real-time GI, high-density grass or hero-quality characters), but stylised realism with baked lighting, impostor crowds and 0.67–0.8 render scale is achievable. To be re-measured with real assets in M4.
- 2026-12-11, M1 benchmark runner (`tools/ci/run-benchmark.ps1`), graybox match in the `game/` project (pitch, goal frames, 22 players, ball, scripted bot), 1080p, quality Ultra, render scale 1, URP. Median of 3 × 30 s: **223 fps, 1% low 116 fps, GPU 1.9 ms (p99 6.0 ms), CPU main thread 3.5 ms, simulation 102 µs/tick, start to ready 4.1 s, private memory 420 MB, 0 hitches > 50 ms**. Taken **on battery (33%)**, power plan "Utilisation normale": indicative only (risk R7); to be repeated on mains power before the M1 report. Evidence: `docs/metrics/bench-latest.md`, `captures/bench/latest.png`.
- The same day, a first run without a URP asset assigned rendered magenta and measured a higher, meaningless 265 fps. It was discarded. The build now assigns URP, the runner rejects runs without a pipeline, and a test checks it (`ProjectSetupTests`).
