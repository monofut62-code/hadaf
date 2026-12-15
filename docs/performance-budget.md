# Performance Budget

Version 0.4 · Last reviewed 2026-12-15

This budget is a **constraint every system must meet**, not a runtime module (Master Prompt §9).

## 1. Hardware it is written for

HP Laptop 15-fd0xxx: Intel Core i5-1334U, Intel Iris Xe (integrated, shared memory), 16 GB DDR4-3200, NVMe SSD, 1920 × 1080 @ 60 Hz display. Tier: **low** (see `environment.md`).

## 2. Target vs achieved

| Item | Target (art direction) | Realistic on this PC (estimate, to be measured) | Achieved (measured) |
|---|---|---|---|
| Visual style | Realistic, broadcast-style | Broadcast framing and presentation; simple lighting; textured pitch; card/impostor crowds | M4: skinned players with kits, numbers and names, referee, two-tier stadium with roof, 28,508 card fans, painted sky, floodlights, five cameras, goal replays, crowd and pitch audio |
| Resolution | Native 1080p | 720p–900p internal, upscaled to 1080p | Graybox: native 1080p at 223 fps (Unity URP). M4 (§4.3): native 1080p, render scale 1 |
| Frame rate | 60 fps avg, 1% low ≥ 50 fps | 60 fps on Low/Medium preset with graybox and first stadium; to be confirmed | Graybox (20k crowd cards, 22 players): 223 fps avg, 1% low 149 fps, GPU 2.0 ms. **M4 full scene, Medium: 80–95 fps avg, 1% low 53–78 fps: met** (§4.3) |
| Hitches | none > 50 ms in play | same | 0 in 30 s runs (worst 49 ms in one run; watch). **M4: 6 over 50 ms in 2 of 13 runs (worst 78 ms), none in the last 8 min of measuring: not yet proven met** (§4.3) |
| Input to visible response | ≤ 100 ms | same | — |
| Menu to kick-off | ≤ 15 s on SSD | same | **4.7–7.5 s in ten loads: met** (§4.4) |
| Memory | no growth over 90 min match + 30 min menus | same; total process ≤ 6 GB RAM incl. shared GPU memory (estimate) | Process about 1.0–1.1 GB. No growth over 420 screens and five matches in a row (§4.4); the long soak test is still to do |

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

### 4.3 M4 final measurement (2026-12-15, after commit `0d9fa9e`)

Full M4 scene: reference characters, stadium, crowd (28,508), sky, floodlights, broadcast camera, sound on. Benchmark player, windowed 1920×1080, render scale 1, Direct3D 11, seed 2026, 3 s warm-up. Mains power, Blender closed; a browser (Brave) and the usual background services were open (about 13 % CPU in total). The `quality_level` field in the JSON reads "Ultra" because it is Unity's level. The Hadaf preset is the `-quality` flag.

| Run | Length | Avg fps | 1% low | Worst frame | Hitches > 50 ms | GPU ms |
|---|---:|---:|---:|---:|---:|---:|
| Medium, day ×3 | 30 s | 94.6 / 91.6 / 93.0 | 71.9 / 66.8 / 53.1 | 25 / 78 / 35 ms | 0 / 2 / 0 | 9.5–9.6 |
| Low, day | 30 s | 118.1 | 81.4 | 41 ms | 0 | 5.8 |
| High, day | 30 s | 71.0 | 55.1 | 35 ms | 0 | 13.6 |
| Medium, night | 30 s | 89.4 | 71.0 | 36 ms | 0 | 10.6 |
| Medium, evening | 30 s | 79.9 | 57.8 | 47 ms | 0 | 11.8 |
| Medium, day | 120 s | 80.0 | 58.7 | 52 ms | 4 | 11.7 |
| Medium, day, hitch logging ×2 | 60 s | 82.9 / 87.9 | 63.9 / 76.6 | 49 / 42 ms | 0 / 0 | 11.0–11.5 |
| Medium, day, hitch logging ×3 | 120 s | 89.4 / 88.0 / 89.1 | 77.5 / 75.8 / 78.2 | 45 / 45 / 42 ms | 0 / 0 / 0 | 10.8–10.9 |

- **Frame rate: met** on every preset, including High. The average frame rate is at least 60 fps in every run, and the 1% low is at least 53 fps in every run.
- **Hitches: not yet proven.** Two early runs had hitches over 50 ms: 2 in a 30 s run (worst 78 ms) and 4 in a 120 s run (all near 52 ms). The benchmark now logs every hitch with its time and whether a garbage collection ran (`HADAF_HITCH`). The next 8 minutes of runs had none. Their cause is unknown: they may be outside the game (the laptop has been running for hours, and the GPU time drifts between 9.5 and 11.8 ms from run to run), or a rare spike inside it. Re-check with a long run on a cool machine, then read the `HADAF_HITCH` lines.
- **Sound:** costs nothing measurable. With sound on, 88.6–89.0 fps; with sound off, 88.8–89.2 fps (§ audio in `m4-characterlab.md`).
- **Memory:** private bytes are about 1.0–1.1 GB and do not grow over 120 s. The 90-minute check belongs to a later milestone.
- **Variance:** the same configuration ranges from 80 to 95 fps between runs (GPU 9.5–11.8 ms). The averages above are not one number. Compare only runs taken in the same session.

### 4.4 M5 measurement (2026-12-15)

Mains power, windowed 1920×1080, Medium preset. A browser and an idle Blender window (unsaved work of the user, about 3 % of one core) were open.

**Menus** (`tools/ci/run-shell.ps1 -Part menus`, results in `docs/metrics/menus-m5.txt`): no frame cap, six seconds a screen with the focus moving.

| Screen | Avg fps | 1% low |
|---|---:|---:|
| Nine menu screens, one of them while seven matches are simulated in the background | 507–537 | 253–317 |
| Pause menu, with the match drawn behind it | 84 | 54 |

- Menu to kick-off: 4.9 / 4.7 / 5.5 / 5.3 / 5.3 s; an earlier run the same evening 7.5 / 5.8 / 5.6 / 5.6 / 5.5 s.
- Memory: 465 to 449 MB (Unity's allocations) while 420 screens were opened and closed; 362 / 354 / 349 / 349 / 349 MB in the menu after each of five matches.

**Match, M4 against M5.** A first set of runs gave 76–80 fps, under the 80–95 of §4.3. To tell the game from the state of the laptop, the M4 player was built again from its tag and both were run in turn (60 s each after 5 s, seed 2026, day, characters, crowd and sound; files in `docs/metrics/bench/m5/`):

| Player | Avg fps | 1% low | Worst frame | Hitches > 50 ms | GPU ms |
|---|---:|---:|---:|---:|---:|
| M4 (tag `m4`), run 1 | 74.8 | 59.1 | 55 ms | 2 | 12.1 |
| M5, run 1 | 75.1 | 59.1 | 58 ms | 1 | 12.2 |
| M4 (tag `m4`), run 2 | 75.2 | 60.7 | 53 ms | 3 | 12.2 |
| M5, run 2 | 75.7 | 60.7 | 54 ms | 1 | 12.0 |
| M4 (tag `m4`), run 3 | 75.7 | 61.5 | 57 ms | 3 | 12.0 |
| M5, run 3 | 75.2 | 58.9 | 54 ms | 1 | 12.1 |

The two are the same within 1 %: M5 did not slow the match down. The laptop was slower that evening than in the night of §4.3. The hitches (B-017) are in both players, without a garbage collection at the time.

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

