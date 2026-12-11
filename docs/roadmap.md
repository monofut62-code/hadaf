# Production Roadmap: Hadaf (هدف)

Version 0.1 · Last reviewed 2026-12-09

Each milestone lists its exit criteria **before** work starts (Master Prompt §11). A milestone closes only when every criterion has evidence (test log, metrics file, screenshots or video), it has no open S1/S2 bugs, and the user signs off.

| Milestone | Phases | State |
|---|---|---|
| M0 Setup | 1–2 | **Closed 2026-12-09.** Approved by the user; remote `github.com/monofut62-code/hadaf` (private) with LFS; locking verified (lock/unlock as monofut62-code); tag `m0` pushed |
| M1 Foundations | 3 | **In progress**: criteria 1, 2, 3, 4, 5, 6 met (evidence: `docs/metrics/tests-latest.md`, `docs/metrics/bench-latest.md`); 7 in progress (tables, isolates, numerals, `RtlMirror` done and tested; screenshots open); 8, 9 open |
| M2 Playable graybox | 4–5 | Planned |
| M3 Football brain | 6 | Planned |
| M4 Looks and feels like football | 7–8 | Planned |
| M5 Game shell | 9 | Planned |
| M6 Career | 10 | Planned |
| M7 Integration | 11 | Planned |
| M8 QA | 12 | Planned |
| M9 PC Release Candidate | 13 | Planned |
| M10 User testing | 14 | Planned |
| M11 Mobile (gated) | 15 | Only after written approval of the PC build |

## M1 Foundations: exit criteria

1. **Core documents drafted**, each with a version line and last-reviewed date:
   - GDD;
   - TDD;
   - Physics Specification;
   - AI Architecture;
   - Testing Strategy;
   - Localisation Guide;
   - Asset Pipeline;
   - Art Bible, UI/UX Design System and Audio Design (draft level);
   - Build and Release Checklist.

   The GDD carries the §1 decisions, the IFAB edition ("2026/27"), and Foundation, Production and Stretch levels for every expensive system. The documents still to come are listed in the GDD with the milestone where each is due.
2. **Architecture skeleton compiles** in the Unity project `game/`, using assembly definitions for the minimum modules of Master Prompt §6:
   - Core;
   - Input;
   - MatchSimulation (Rules, Ball, Players, Referee);
   - Locomotion;
   - Animation;
   - AI;
   - Camera;
   - Presentation/Replay;
   - Audio;
   - UI;
   - Modes;
   - Career;
   - Persistence;
   - Tools/Debug;
   - Tests.

   **The dependency direction is enforced:** simulation assemblies reference no presentation assembly, and the deterministic core does not reference `UnityEngine`.
3. **Deterministic simulation core** in plain C# (netstandard2.1):
   - fixed clocks (gameplay 60 Hz, ball 120 Hz);
   - a seeded RNG;
   - a command-based input stream;
   - a typed event bus with the §6 event list;
   - data-driven configuration loaded from files.

   **Proven by a test:** the same seed and inputs produce identical state hashes over 10 minutes of simulated play. Running with or without presentation changes nothing.
4. **Ball model v1** in the simulation core, ported from the spike, with surface presets, plus the §7B trajectory tests (range, apex and curve inside tolerance bands). No tunnelling through the goal frame in 10,000 randomised fast shots.
5. **Test runner** as a local script `tools/ci/run-tests.ps1`:
   - `dotnet test` for the core;
   - the Unity EditMode tests in batch mode.

   It writes results to `docs/metrics/` and returns a non-zero exit code on failure.
6. **Benchmark runner** as a local script `tools/ci/run-benchmark.ps1`:
   - builds the Unity player;
   - runs the benchmark scene on a fixed seed;
   - writes JSON (fps, percentiles, CPU, GPU, simulation cost, memory, load time) to `docs/metrics/`.
7. **Localisation base:**
   - string tables in data files;
   - the UI Toolkit RTL mirroring helper, with tests;
   - FSI/PDI isolate wrapping;
   - the numeral-style setting.

   **Proven by** screenshots of one screen in English, Arabic and Arabic with Eastern digits.
8. **Debug tooling (first pass):**
   - frame-time graph;
   - ball trajectory prediction overlay;
   - an event log overlay.
9. **Repository:** remote connected with LFS, locking verified, tag `m1`. If the remote is still missing, the tag is set locally and the gap is reported.

## M2 to M11

Exit criteria follow Master Prompt §11 and §7. They are expanded here into numbered, testable criteria at the start of each milestone.
