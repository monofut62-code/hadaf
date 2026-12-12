# Status

Last updated 2026-12-12

**Current milestone:** M3 Football brain: **evidence complete; awaiting the user's review** ([M3 report](reports/m3-report.md)); no `m3` tag yet. M2: evidence complete, awaiting the user's play-test and sign-off ([M2 report](reports/m2-report.md)). M1 closed (tag `m1`).

## Done (M3, 2026-12-12)
- Referee: offside (34 scenarios), fouls and cards by severity, advantage with call-back, a referee who can miss what it cannot see, Law 12.2.
- Layered football AI (`FootballBrain`): team, role, action and steering layers; goalkeeper; five formations and team instructions; five difficulty levels.
- 50-match 90-minute AI-vs-AI acceptance run: all six §6 ranges pass.
- Unity: the playable build uses the new AI and referee; `-difficulty 1..5`; HUD banners for cards, offside and advantage; AI debug overlays (F4/F5/F6); AI cost fixed and measured.

## Next three tasks
1. M4 plan and exit criteria (looks and feels like football), then M4 work.
2. The user reviews M3 and plays M2 (sign-offs and tags `m2`, `m3`).
3. B-017: frames over 50 ms (M5 soak test).

## Blockers (need the user)
- M2 criterion 8: the user's play-test; M2 and M3 sign-off.
- B-016: the user's real pad.
- B-011: reference A3 is temporarily missing.

## Latest metrics
- Tests: .NET 173 passed (25 explicit diagnostics skipped); Unity EditMode 14 passed; player checks PASS (`tools/ci/run-match.ps1`).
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

