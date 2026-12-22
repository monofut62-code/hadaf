# Status

Last updated 2026-12-22

**Current work:** the **Haiba prototype** (branch `haiba-prototype`), approved by the user on 2026-12-22: a short five-a-side rooftop match with one shared "haiba" meter. The 11-a-side game (M0 to M5, closed and tagged) stays as it is and becomes the "classic mode" later. M6 Career is on hold.

## Haiba prototype (2026-12-22)
- Playable: `game/Builds/Haiba/Haiba.exe`. Simulation in `packages/com.hadaf.simulation/Runtime/Street`, the rest in `game/Assets/Hadaf/Street`, build with `bash tools/dev/unity.sh Hadaf.EditorTools.StreetBuild.Build`.
- In it: walls instead of outs, wall passes, dodge against tackle, first-time play, the meter and its ten lit seconds (goals count double for either side), three levels, kicks, tackles and dives timed from the simulation's ticks, Arabic and English.
- Checks: `tools/dev/suite.sh` (whole .NET suite), `street.sh`, `human.sh` (how a scripted ordinary person fares at each level), `haiba-shots.sh` (pictures and frame times).
- **Part 3, after the user played it** (same moves again and again, slow keeper, ball spinning in his hands, rival shoving a standing carrier, no contact between ball and bodies):
  - The ball meets bodies (`StreetBodies.cs`): it comes off legs and chests, about 29 blocks a match. Players keep apart; the man on the ball gives only 12% of a push. The defender stands off, puts a foot in or slides, and turns away with the ball.
  - Keeper: quicker dive timed to the ball's arrival, standing reflex saves, parries off palm or fingertips. The ball sits still in his hands until he rolls or throws it, and rivals leave him room.
  - 65 action clips (some are mirrored copies, all from the Mixamo pack already in the licence log), chosen per situation and alternated left and right (`StreetPoses.cs`); arms reach for the ball.
  - `-film` with `-shots` writes strips of 15 frames around each event, to judge movement by eye.
- **Part 4, after the user asked for it** (bodies in each other near goal, the shooter's leg, how players run, a better player model):
  - Our own players: one body on one skeleton, ten heads and heads of hair, ten painted looks, sculpted from formulas in Blender (`tools/blender/street_player.py`, about 5 minutes; `draft 1 6` builds two men in under a minute). 9,000 triangles for the body, 2,600 the head, up to 2,400 the hair (about 56,000 before). One material each. Only the rooftop match uses them.
  - Bodies keep further apart and men off the ball steer round each other (`StreetBodies.Steer`): three within a metre 2.0% of the time (5.7% before), near a goal 0.1%, changes of acceleration down 30%. Limits are now in `Players_do_not_stand_in_each_other_and_run_smoothly`.
  - The kicking leg comes down about 0.24 s after the hit. Legs follow the way a man goes while his chest stays where he faces, speeds are eased, heads follow the ball, slides stay on the floor (`CharacterAnimator.Fluid`, off in the classic match).
  - Levels tuned again, because better spacing meant fewer goals: keeper reach 0.82 m, normal and hard sides a little slower and less exact.
- Scripted ordinary person, 40 matches a level: easy 8.2-3.6 (won 38), normal 5.2-5.5 (won 17), hard 3.5-8.9 (won 2). A script cannot say whether it is fun.
- AI against AI, 240 matches: 127 to 113 wins, 762-714 goals, 158 finished within two goals.
- Frame time, demo match at 1080p: 57.4 fps mean, 99% of frames within 17.3 ms (53.6 fps and 21.4 ms in part 3).
- Known gaps: arms and legs can still pass through another man in a close duel; faces do not move; the rival rarely fills his meter against a person (0.0 ignitions a match on normal); a real pad has not been tried; sound has not been listened to; no story, menu or link to the main game yet.
- Removed as no longer needed: `spikes/` (kept in the history, tag `m0`), three old player builds, the frame pictures of the drills and the shootout (made again by `run-shell.ps1 -Part`).

## Done (M3, 2026-12-12)
- Referee: offside (34 scenarios), fouls and cards by severity, advantage with call-back, a referee who can miss what it cannot see, Law 12.2.
- Layered football AI (`FootballBrain`): team, role, action and steering layers; goalkeeper; five formations and team instructions; five difficulty levels.
- 50-match 90-minute AI-vs-AI acceptance run: all six §6 ranges pass.
- Unity: the playable build uses the new AI and referee; `-difficulty 1..5`; HUD banners for cards, offside and advantage; AI debug overlays (F4/F5/F6); AI cost fixed and measured.

## Next three tasks
1. The user plays part 4 and says what feels good or bad.
2. Tune on that, then decide: story ("the wall"), or change the idea.
3. Only then: menu, saves and the classic mode under one roof.

## Blockers (need the user)
- B-016: the user's real pad.
- B-011: reference A3 is temporarily missing.

## Latest metrics
- Tests (2026-12-22): .NET 304 passed; Unity EditMode 31 passed. At M5: UI pictures audit PASS at four sizes (`tools/ci/run-ui-shots.ps1`); player checks PASS (`tools/ci/run-match.ps1`, `tools/ci/run-shell.ps1` with its parts).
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

