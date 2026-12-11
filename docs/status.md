# Status

Last updated 2026-12-11

**Current milestone:** M1 Foundations. M0 was approved by the user on 2026-12-09.

## Done this session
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

## In progress
M1 criterion 7 (screenshots of one screen in English, Arabic, Arabic with Eastern digits), then 8 (debug overlays) and 9 (tag m1).

## Next three tasks
1. Localised test screen in the game project and its three screenshots (criterion 7).
2. Debug overlays: frame-time graph, ball prediction, event log (criterion 8).
3. Benchmark on mains power (B-009); reference index after the user's reorganisation (B-010); M1 report.

## Blockers (need the user)
None. Unity's licence lapsed on 2026-12-11 and was restored after the user reopened Unity Hub.

## Latest metrics
- Tests: .NET 34 passed, Unity EditMode 8 passed.
- Benchmark (graybox, 1080p, on battery, indicative): 223 fps median, 1% low 116 fps, GPU 1.9 ms, sim 102 µs/tick, private memory 420 MB.
- Vertical rebound from 2 m (dry): 0.70 m (band 0.60–1.00 m).
- Ball: range 32.73 m and apex 3.28 m at 25 m/s, 20°.
- Free-kick curve: 2.68 m at 18.3 m.
- FIFA ramp roll: dry 6.4 m, worn 4.8 m.
- 10,000 fast shots: 0 penetrations (2,540 frame contacts).
- Unity spike graybox: 223 fps at 1080p.
