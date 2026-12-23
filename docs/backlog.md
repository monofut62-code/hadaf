# Backlog

Version 0.2 · Last reviewed 2026-12-12

Prioritised; P1 first. Each task has its acceptance criterion. Bugs carry a severity (Testing Strategy §6).

| ID | Pri | Task | Acceptance | Milestone |
|---|---|---|---|---|
| B-001 | Done 2026-12-11 | Benchmark runner `tools/ci/run-benchmark.ps1` | Builds the player, runs a fixed seed, writes JSON with fps, percentiles, CPU, GPU, sim cost, memory, load time | M1 |
| B-002 | Done 2026-12-11 | Localisation base | Tables with an equal key set, isolates, numerals, `RtlMirror` with tests; three screenshots | M1 |
| B-003 | Done 2026-12-11 | Debug overlays | Frame-time graph, ball prediction, event log, visible in a capture | M1 |
| B-004 | P2 | Recheck the FIFA ramp and rebound bands against the current FIFA test method (not an M2 exit criterion; moved 2026-12-12) | Physics Specification §6.2 closed with a citation | M7 (not done in M3 or M4) |
| B-005 | Done 2026-12-12 | Source the AI statistic ranges from a public dataset | AI Architecture §6 cites the data | M3 |
| B-006 | P2 | Calibrate lift and spin decay against published trajectories | Physics Specification §6.1 closed | M7 (not done in M4) |
| B-007 | Done 2026-12-11 | Match restarts award the correct team (the placeholder gives every restart to Home) | Restart tests per Laws 15–17 | M2 |
| B-008 | Done 2026-12-11 | Animation Bible skeleton | Document exists with clip metadata schema | M2 |
| B-009 | Done 2026-12-11 | Repeat the M1 benchmark on mains power | `bench-latest.md` shows AC power | M1 |
| B-011 | Waiting on user | Reference A3 (stadium blueprint vs 3D) is temporarily missing from `ressorses/images/`; the user will check. Keep the index entry, invent no substitute, do not restore it into `ressorses/` | User reports the outcome | — |
| B-010 | Done 2026-12-11 | Update the reference index after the user's reorganisation of `ressorses/images/` (Ball/, References/, Stadium/, Ui/) | Every image in the index matches a file on disk | M1 |
| B-012 | Done 2026-12-12 | Match HUD shows home and away scores as separate elements beside each team (one string flips order between Western and Eastern digits; Localisation Guide §7.1) | HUD screenshots in all three modes show the home score beside the home team | M2 |
| B-013 | P3 | Use the Arabic decimal separator ٫ (U+066B) with Eastern digits | `Digits.Apply` test and a capture | M5 |
| B-014 | Done 2026-12-11 | Placeholder kick fires on two consecutive ticks (event log, 2026-12-11: `Shot #0` at 00:03.82 and 00:03.83); replaced by possession and kick rules | A shot produces one ShotTaken event; test | M2 |
| B-015 | Done 2026-12-12 | Debug overlay cost: prediction every 6 frames (at once after a strike), text every 10 frames, line points in one call. Measured 0.247 ms per frame with all three on (`captures/bench/overlays.png.txt`) | Overlay cost under 0.3 ms in its report | M3 |
| B-016 | P1 | Controllers. 2026-12-12: the user's generic USB pad (VID_0810 PID_0001) was not read; generic pads are now supported through an in-game setup screen, tested with a virtual pad (`-padtest`, 12/12). 2026-12-23: the rooftop match reads the user's pad (12 buttons, at rest) and has a page to change its buttons; made-up pad test 26/26. Still open: the user playing on the real pad, and an Xbox/PlayStation pad (none available) | The user plays with the real pad: move, pass, shoot, tackle, switch, pause | M2 |
| B-017 | P2 (S3) | Full-match benchmark 2026-12-12: 8 frames over 50 ms in 3 × 600 s (runs: 0 / 2 / 6; worst 239 ms). Cause unknown (GC is one candidate, unverified). Repro: `run-benchmark.ps1 -Seconds 597 -Runs 3`, seed 2026 | Profile a full match; no frame over 50 ms in 3 full-match runs | M5 soak (M4 update 2026-12-15: 6 frames over 50 ms in 2 of 13 runs on mains, worst 78 ms, none in the last 8 min; the benchmark now logs each with time and GC (`HADAF_HITCH`). M3 update: two 300 s runs on battery after the AI cost fixes gave 0 and 3 frames over 50 ms, worst 52 ms; three other runs closed early with exit 0 and no error logged, cause unknown) |
| B-018 | P3 | MCP for Unity (dev tool, `com.coplaydev.unity-mcp`) adds a small runtime assembly to player builds | Release builds contain no MCP for Unity assembly (move the package to a dev-only setup or strip it at build time) | M10 |
| B-019 | P3 | AI-vs-AI red cards are frequent: 21 in 50 matches (real top leagues about 0.1–0.2 per match). Mostly second cautions and DOGSO from AI challenges | Median and total reds within the real band in the 50-match run | M7 (match tuning, with M4 animation in place) |
| B-020 | P3 | Difficulty barely changes possession (level 5 vs 1: 0.496) and the goal gap narrowed after the M3 P10 cost fixes (42–17, 12–5–3). Shots sit low in range (median 21) | A level-5 side keeps more of the ball than a level-1 side; shots median nearer 24 | M7 (match tuning, with M4 animation in place) |
| B-021 | P1 | M4 criterion 3 carried over: action clips (kick, pass, tackle, header, keeper) are imported but not driven by sim events; contact alignment not measured | Action clips play on sim contacts; contact error median < 5 cm, p95 < 12 cm over a full match | M7 |
| B-022 | P2 | M4 criterion 2 carried over: no general asset validator (Asset Pipeline §5); no character LODs | Validator runs in EditMode tests over every imported asset; LODs for the player | M7 |
| B-023 | P2 | Sprint clip covers 3.96 m/s while players reach 9 m/s: feet are dragged at sprint (foot-slide p95 3.87 m/s) | Faster sprint clips or stride scaling; moving-slide p95 under the Animation Bible threshold | M7 |
| B-024 | Done 2026-12-15 | CC BY notices (Braingapps body, Quendel crowd) must be shown in the game credits before any release | Credits screen lists every CC BY asset as the licence log says | M5 |
| B-025 | P2 | The stick and keys move in pitch directions (right = +X), which is right for the side-on cameras only. With the end-to-end and player cameras (C in play) the directions do not match the screen, so the match settings do not offer them | Directions follow the camera in all five views, recorded commands still replay to MATCH, and both cameras join the menu | Needs the user's OK (controls) |
