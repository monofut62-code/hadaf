# Status

Last updated 2026-12-15

**Current milestone:** M4 **closed 2026-12-15** by the user's decision (tag `m4`, [M4 report](reports/m4-report.md)); next M5 Game shell (plan and exit criteria in the roadmap, 2026-12-15). M3 closed 2026-12-15 (signed off by the user, tag `m3`). M2 closed 2026-12-14 (tag `m2`). M1 closed (tag `m1`).

## Done (M3, 2026-12-12)
- Referee: offside (34 scenarios), fouls and cards by severity, advantage with call-back, a referee who can miss what it cannot see, Law 12.2.
- Layered football AI (`FootballBrain`): team, role, action and steering layers; goalkeeper; five formations and team instructions; five difficulty levels.
- 50-match 90-minute AI-vs-AI acceptance run: all six §6 ranges pass.
- Unity: the playable build uses the new AI and referee; `-difficulty 1..5`; HUD banners for cards, offside and advantage; AI debug overlays (F4/F5/F6); AI cost fixed and measured.

## Next three tasks
1. M5 P11 (see the roadmap). P1 design system, P2 shell and flow, P3 clubs, P4 exhibition, P5 tournament, P6 league, P7 penalty shootout, P8 training, P9 settings and P10 saves done 2026-12-15.
2. B-017: frames over 50 ms (long run on a cool machine, read `HADAF_HITCH`).
3. B-016: confirm with the user's real pad.

## Blockers (need the user)
- B-016: the user's real pad.
- B-011: reference A3 is temporarily missing.

## Latest metrics
- Tests: .NET 173 passed (25 explicit diagnostics skipped); Unity EditMode 31 passed; UI pictures audit PASS at four sizes (`tools/ci/run-ui-shots.ps1`); player checks PASS (`tools/ci/run-match.ps1`).
- AI acceptance (50 × 90 min): goals 3, shots 21, possession 0.517, pass completion 0.793, fouls 21.5, idle 0.
- Benchmark (on battery, not comparable with M2; two 300 s runs): 290 / 281 fps; sim incl. AI p99 616 / 1,005 µs (budget 1,500); frames over 50 ms 0 / 3 (B-017).

## M2 summary (2026-12-11 to 2026-12-12)
- Playable graybox build with control, passing, shooting, tackling, match flow, HUD in English and Arabic, recording and replay, generic pad support. Full-match benchmark on mains power: 323.9 fps, sim 134 µs/tick; 8 frames over 50 ms (B-017).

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

