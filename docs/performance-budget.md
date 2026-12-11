# Performance Budget

Version 0.3 · Last reviewed 2026-12-11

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

### 4.1 M1 official measurement on mains power (2026-12-11 18:18, commit `8066914`)

Running conditions:

| | |
|---|---|
| Machine | 13th Gen Intel Core i5-1334U (12 logical cores), Intel Iris Xe Graphics (integrated), 16 GB RAM (16027 MB reported) |
| Power | **Mains (AC)**, battery charging (58%); Windows power plan "Utilisation normale" (Balanced) |
| Build | Windows x64 player, Mono, Unity 6000.6.12f1, Direct3D 11 (Unity's device filter refuses D3D12 on this integrated GPU), windowed 1920×1080, quality Ultra, URP `Hadaf_URP`, render scale 1, vSync off, no frame cap |
| Scene | Graybox match: pitch texture, 2 goal frames, 22 capsule players, ball, broadcast camera, one directional light with soft shadows. Scripted bot, seed 2026; debug overlays present but off |
| Method | 3 runs × 30 s after 3 s warm-up; 3 frames after the screenshot excluded; median reported. Each run's headless replay must reproduce its state hash |

| Run | Avg fps | 1% low fps | Frame p50 / p99 (ms) | Worst frame (ms) | Hitches > 50 ms | CPU main (ms) | GPU avg / p99 (ms) | Sim µs/tick avg / p99 | Private MB | Replay matches |
|---|---|---|---|---|---|---|---|---|---|---|
| 1 | 299.5 | 223.0 | 3.32 / 4.48 | 33.0 | 0 | 2.86 | 1.76 / 2.16 | 79 / 148 | 455 | yes |
| 2 | 285.0 | 216.4 | 3.49 / 4.62 | 33.7 | 0 | 2.99 | 1.65 / 2.29 | 92 / 179 | 456 | yes |
| 3 | 292.7 | 224.6 | 3.42 / 4.45 | 33.6 | 0 | 2.92 | 1.65 / 2.29 | 88 / 162 | 454 | yes |
| **Median** | **292.7** | **223.0** | 3.42 / 4.48 | 33.6 | 0 | 2.92 | 1.65 / 2.29 | 88 / 162 | 455 | — |

Start to ready is 4.2–4.5 s. GPU timing samples dropped: 514–782 zero readings per run (the timer had no value yet for that frame) and 0–2 corrupt values. They are listed per run in the JSON.

Evidence:
- `docs/metrics/bench/2026-12-11-1818-run{1,2,3}.json` and `-summary.json`;
- `docs/metrics/bench-latest.md`;
- `captures/bench/latest.png` (checked: correct URP render, not magenta).

**Measurement history the same day.** All files are kept except one set, noted below.

| Time | Status | What happened |
|---|---|---|
| 18:10 | Valid, files deleted | Median 289 fps, 1% low 213. The files were deleted by mistake when the generated scene was found to mark the commit as modified; the numbers are from the console output. |
| 18:12 | Kept | Run 3 contains a corrupt `gpu_ms_avg` of 156 614 000 ms, caused by one GPU timer sample of about 1.2·10¹² ms (its p99 was a normal 2.25 ms). This led to the sample filter. |
| 18:15 | Kept, all runs rejected | The first version of the filter counted zero readings as corrupt and rejected all three runs. |

Earlier GPU averages (before 18:18) included the zero readings, so they were slightly low.

The battery measurement (223 fps, 1% low 116) is not directly comparable: it was taken on battery and on an earlier commit.

### 4.2 What this benchmark proves, and what it does not

It proves, on this laptop:
- the rendering path (URP, shadows, 1080p) and the simulation loop run far inside the 16.6 ms frame;
- simulation cost is about 0.09 ms per tick at 60 Hz, against 1.5 ms budgeted;
- presentation never changes the match (the replay matches);
- memory and start-up are well inside budget.

It does **not** show the performance of a full match. The test scene has none of the following, which a real match has:

| Missing from the test scene | Expected effect | Budget line (§3) | Measured in |
|---|---|---|---|
| Skinned, animated players (22 skeletons, motion matching or blend trees, IK) | Largest CPU cost: skinning, animation graph and IK | Animation 3.0 ms CPU | M2 graybox animation, M4 with final rigs |
| Real AI (perception, decisions, positioning for 20 outfield players) | Grows with the number of agents and evaluations | AI 2.5 ms | M3 |
| Stadium, crowd, advertising boards, floodlights, weather | GPU: geometry, overdraw, transparency, lighting | GPU 15 ms total | M4 |
| Real materials and textures (grass, kits, faces) | GPU bandwidth and VRAM; memory | Memory 6 GB | M4 |
| HUD and in-match UI, audio, commentary | CPU and memory | UI 1.0 ms, audio 1.0 ms | M2, M6 |
| Long sessions (90-minute match, career) | Memory growth, garbage collection, thermal throttling | No hitch > 50 ms | M5 soak test |
| Only one scripted kicker (placeholder rules) | Little ball activity: few contacts and restarts | — | M2 |

Two more limits:
- The test is short (30 s) and on one machine, so it says nothing about thermal behaviour over a full match, or about other hardware.
- The fps figures here are far above the 60 fps target only because the scene is nearly empty. They must not be quoted as the game's frame rate.

