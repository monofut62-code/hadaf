# Status

Last updated 2026-12-12

**Current milestone:** M2 Playable graybox. **Evidence complete; awaiting the user's play-test and sign-off** ([M2 report](reports/m2-report.md)). M1 closed (user sign-off 2026-12-11, tag `m1`).

## Done (M2, 2026-12-11 to 2026-12-12)
- P0–P7 in the simulation core: control, possession, passing, shooting with a placeholder goalkeeper, tackling and fouls, match flow, placeholder team behaviour. The GDD §5.1 criteria are met in .NET tests.
- P8 playable Windows build `game/Builds/Match/Hadaf.exe`:
  - Input System 1.20.1;
  - HUD in English and Arabic (B-012 closed);
  - controlled-player marker, pause and new match;
  - recording and replay.
  - Player functional test 9/9 PASS; a full match played through key presses replays to the same hash at every tick, both headless and windowed.
- P9:
  - full-match graybox benchmark, 3 runs on mains power;
  - M2 report, backlog, roadmap and CHANGELOG.

## Next three tasks
1. The user plays a full match (criterion 8) and gives sign-off. On sign-off: tag `m2`.
2. M3 plan and exit criteria, for the user's approval.
3. B-017: profile the frames over 50 ms in a full match.

## Since the report (2026-12-12)
- The user's USB pad was not recognised. Added generic-controller support with a setup screen; tested with a virtual pad (12/12). Waiting for the user to try the real pad.

## Blockers (need the user)
- Criterion 8: the user's play-test and M2 sign-off.
- B-011: reference A3 is temporarily missing; the user will check.

## Latest metrics
- Tests: .NET 99 passed; Unity EditMode 14 passed; player checks PASS (`tools/ci/run-match.ps1`).
- Full-match graybox benchmark (mains power, 1080p Ultra, median of 3 × 600 s):
  - 323.9 fps, 1% low 159;
  - frame p99 6.29 ms;
  - GPU 1.97 ms;
  - sim 134 µs/tick;
  - private memory 467 MB;
  - replay matches.
  - **Not met:** 8 frames over 50 ms across the 3 runs (B-017, S3).

## Earlier (M1, 2026-12-11 first part and before)

- **M0 approved.** ADR-001 (Unity 6 URP, C#) and ADR-002 (working title Hadaf / هدف) accepted.
- `docs/roadmap.md` with M1 exit criteria, written before work started.
- .NET SDK 10.0.405 installed (user-level) and logged.
- **Simulation core** `packages/com.hadaf.simulation` (no engine references):
  - Vec3;
  - PCG32 RNG;
  - state hasher;
  - quantised commands;
  - typed event bus with the §6 events;
  - JSON config (`data/config/`);
  - ball model v1 with surfaces and swept post/bar collision;
  - match skeleton;
  - scripted bot.
- **Unity project `game/`** with 13 module assemblies plus EditMode tests. Simulation-layer modules have no engine references; this is enforced by a test.
- **Local CI:** `tools/ci/run-tests.ps1` runs .NET 17/17 and Unity 3/3 (2 diagnostics skipped on purpose); results in `docs/metrics/tests-latest.md`.
- **Findings fixed:**
  - the net pulled the ball through the post;
  - three tests did not match their sources;
  - rolling resistance recalibrated to the FIFA band.
- **ADR-003:** determinism is per runtime. Mono and CoreCLR differ by 1 ULP from tick 1.

