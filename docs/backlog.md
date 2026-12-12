# Backlog

Version 0.2 · Last reviewed 2026-12-12

Prioritised; P1 first. Each task has its acceptance criterion. Bugs carry a severity (Testing Strategy §6).

| ID | Pri | Task | Acceptance | Milestone |
|---|---|---|---|---|
| B-001 | Done 2026-12-11 | Benchmark runner `tools/ci/run-benchmark.ps1` | Builds the player, runs a fixed seed, writes JSON with fps, percentiles, CPU, GPU, sim cost, memory, load time | M1 |
| B-002 | Done 2026-12-11 | Localisation base | Tables with an equal key set, isolates, numerals, `RtlMirror` with tests; three screenshots | M1 |
| B-003 | Done 2026-12-11 | Debug overlays | Frame-time graph, ball prediction, event log, visible in a capture | M1 |
| B-004 | P2 | Recheck the FIFA ramp and rebound bands against the current FIFA test method (not an M2 exit criterion; moved 2026-12-12) | Physics Specification §6.2 closed with a citation | M3 |
| B-005 | Done 2026-12-12 | Source the AI statistic ranges from a public dataset | AI Architecture §6 cites the data | M3 |
| B-006 | P2 | Calibrate lift and spin decay against published trajectories | Physics Specification §6.1 closed | M4 |
| B-007 | Done 2026-12-11 | Match restarts award the correct team (the placeholder gives every restart to Home) | Restart tests per Laws 15–17 | M2 |
| B-008 | Done 2026-12-11 | Animation Bible skeleton | Document exists with clip metadata schema | M2 |
| B-009 | Done 2026-12-11 | Repeat the M1 benchmark on mains power | `bench-latest.md` shows AC power | M1 |
| B-011 | Waiting on user | Reference A3 (stadium blueprint vs 3D) is temporarily missing from `ressorses/images/`; the user will check. Keep the index entry, invent no substitute, do not restore it into `ressorses/` | User reports the outcome | — |
| B-010 | Done 2026-12-11 | Update the reference index after the user's reorganisation of `ressorses/images/` (Ball/, References/, Stadium/, Ui/) | Every image in the index matches a file on disk | M1 |
| B-012 | Done 2026-12-12 | Match HUD shows home and away scores as separate elements beside each team (one string flips order between Western and Eastern digits; Localisation Guide §7.1) | HUD screenshots in all three modes show the home score beside the home team | M2 |
| B-013 | P3 | Use the Arabic decimal separator ٫ (U+066B) with Eastern digits | `Digits.Apply` test and a capture | M5 |
| B-014 | Done 2026-12-11 | Placeholder kick fires on two consecutive ticks (event log, 2026-12-11: `Shot #0` at 00:03.82 and 00:03.83); replaced by possession and kick rules | A shot produces one ShotTaken event; test | M2 |
| B-015 | P3 | Debug overlay costs about 0.7–0.8 ms of main-thread CPU with all three on (prediction of up to 3 s plus UI); fine for debug, but reduce it (predict every few frames) before using it in long play sessions. The playable match does not use the overlay (moved 2026-12-12) | Overlay cost under 0.3 ms in its report | M3 |
| B-016 | P1 | Controllers. 2026-12-12: the user's generic USB pad (VID_0810 PID_0001) was not read; generic pads are now supported through an in-game setup screen, tested with a virtual pad (`-padtest`, 12/12). Still open: the user's real pad, and an Xbox/PlayStation pad (none available) | The user plays with the real pad: move, pass, shoot, tackle, switch, pause | M2 |
| B-017 | P2 (S3) | Full-match benchmark 2026-12-12: 8 frames over 50 ms in 3 × 600 s (runs: 0 / 2 / 6; worst 239 ms). Cause unknown (GC is one candidate, unverified). Repro: `run-benchmark.ps1 -Seconds 597 -Runs 3`, seed 2026 | Profile a full match; no frame over 50 ms in 3 full-match runs | M3 (M5 soak) |
| B-018 | P3 | MCP for Unity (dev tool, `com.coplaydev.unity-mcp`) adds a small runtime assembly to player builds | Release builds contain no MCP for Unity assembly (move the package to a dev-only setup or strip it at build time) | M10 |
