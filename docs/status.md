# Status

Last updated 2026-12-11

**Current milestone:** M1 Foundations. **All 9 exit criteria have evidence**; tag `m1` set; **awaiting the user's sign-off** before M2 starts. Report: [M1 report](reports/m1-report.md).

## Done this session (2026-12-11, second part)
- Reference index updated to the user's new library layout (B-010), with a test that keeps index and folder in sync.
- Localisation test screen and three verified player screenshots (criterion 7). One bidi defect was found and fixed ("(0-9)" shown as "(9-0)").
- Debug overlays (criterion 8), tested in .NET and captured in a player. The replay still matches with the overlays on.
- Benchmark on mains power (B-009), with conditions, three runs, history and limits.
- Benchmark robustness:
  - corrupt and zero GPU timer samples are filtered and counted;
  - generated scenes are untracked.
- `run-tests.ps1` proven to exit non-zero on a failing test.

## In progress
Nothing. Waiting for sign-off.

## Next three tasks (after sign-off; M2 must not start before)
1. Write the M2 exit criteria in the roadmap before any M2 work.
2. B-007 and B-014: restarts awarded to the correct team; one kick per touch.
3. B-008: Animation Bible skeleton.

## Blockers (need the user)
- Sign-off on M1.
- B-011: was reference A3 (stadium blueprint) removed from `ressorses/images/` on purpose?

## Latest metrics
- Tests: .NET 41 passed; Unity EditMode 12 passed.
- Benchmark (graybox, 1080p Ultra, **mains power**, median of 3 × 30 s):
  - 292.7 fps, 1% low 223;
  - frame p99 4.48 ms;
  - GPU 1.65 ms;
  - sim 88 µs/tick;
  - private memory 455 MB;
  - replay matches.

  This is not a full-match figure (Performance Budget §4.2).
- Vertical rebound from 2 m (dry): 0.70 m (band 0.60–1.00 m).
- 10,000 fast shots: 0 penetrations.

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

