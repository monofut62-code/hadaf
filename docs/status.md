# Status

Last updated 2026-12-09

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
M1 criteria 1, 6, 7, 8, 9 (see roadmap).

## Next three tasks
1. Core documents: GDD, TDD, Physics Specification (with sources for every band), Testing Strategy, Localisation Guide; then AI Architecture, Asset Pipeline, Art Bible, UI/UX, Audio and Build Checklist drafts.
2. Benchmark runner `tools/ci/run-benchmark.ps1`: a Unity player that drives `MatchSimulation` with the scripted bot, plus JSON metrics.
3. Localisation base (string tables, RTL helper, isolates, digit setting) and the first debug overlays.

## Blockers (need the user)
None. Remote: github.com/monofut62-code/hadaf (private), LFS locking verified, tag `m0` pushed.

## Latest metrics
- Tests: .NET 17 passed (3 s), Unity EditMode 3 passed (9 s).
- Ball: range 32.73 m and apex 3.28 m at 25 m/s, 20°.
- Free-kick curve: 2.68 m at 18.3 m.
- FIFA ramp roll: dry 6.4 m, worn 4.8 m.
- 10,000 fast shots: 0 penetrations (2,540 frame contacts).
- Unity spike graybox: 223 fps at 1080p.
