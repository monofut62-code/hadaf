# Production Roadmap: Hadaf (هدف)

Version 0.2 · Last reviewed 2026-12-15

Each milestone lists its exit criteria **before** work starts (Master Prompt §11). A milestone closes only when every criterion has evidence (test log, metrics file, screenshots or video), it has no open S1/S2 bugs, and the user signs off.

| Milestone | Phases | State |
|---|---|---|
| M0 Setup | 1–2 | **Closed 2026-12-09.** Approved by the user; remote `github.com/monofut62-code/hadaf` (private) with LFS; locking verified (lock/unlock as monofut62-code); tag `m0` pushed |
| M1 Foundations | 3 | **Closed 2026-12-11**: signed off by the user; tag `m1` ([M1 report](reports/m1-report.md)) |
| M2 Playable graybox | 4–5 | **Closed 2026-12-14**: play-tested and signed off by the user; tag `m2` ([report](reports/m2-report.md)) |
| M3 Football brain | 6 | **Closed 2026-12-15**: signed off by the user; tag `m3` ([M3 report](reports/m3-report.md)) |
| M4 Looks and feels like football | 7–8 | **Closed 2026-12-15** by the user's decision, with criteria 3 (action-clip contact alignment) and 6 (hitches) partly met and carried over; tag `m4` ([M4 report](reports/m4-report.md)) |
| M5 Game shell | 9 | **Closed 2026-12-15** by the user's decision; tag `m5` ([M5 report](reports/m5-report.md)). Open: a real pad (B-016), hitches (B-017) |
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

## M2 Playable graybox: plan and exit criteria (approved by the user 2026-12-11)

**Goal.** A real, playable 11v11 football match in a Windows build, built on the simulation core. Graybox look only: no cosmetic work until the gameplay systems below pass their tests.

**Rule for every part.** Implement it in the simulation core first, with .NET tests. Then integrate it in the Unity build, test it there, commit it, and update the docs. The next part starts only when the current part is green.

**Out of scope for M2** (each is due in a later milestone):
- full AI tactics, goalkeeper saves logic, offside, advantage and cards, set-piece routines (M3);
- animation and skinned characters, stadium, audio (M4);
- menus beyond a minimal start and pause screen (M5).

### Parts, in order

| Part | Content | Tested by |
|---|---|---|
| P0 Carry-overs | B-014 one kick per touch (possession rule); B-007 restarts awarded to the correct team; B-008 Animation Bible skeleton (document only) | Restart tests per Laws 15–17; one ShotTaken per kick |
| P1 Players and control | First attribute subset (acceleration, sprint speed, agility, balance, ball control, passing, shot power and accuracy, tackling), with the mapping documented; locomotion from attributes; human control of one player; player switching (automatic to the nearest player, plus manual) | GDD §5.1 player-control criterion; next-tick response |
| P2 Possession and dribbling | Control radius, touch-based dribbling, a simple first touch, loose-ball contests | Dribbling keeps the ball within the documented distance at each speed |
| P3 Passing | Assisted ground pass, lofted pass and through ball, each with an attribute error cone | GDD §5.1: 1,000 passes at 10–30 m, ≥ 90% within 1.5 m |
| P4 Shooting | Placed and power shots with an error cone; a placeholder goalkeeper (rule-based angle and depth, Foundation level) | GDD §5.1 shooting criterion (1,000 trials) |
| P5 Tackling | Standing and sliding tackles; foul detection that produces FoulCommitted; a free kick at the foul spot | GDD §5.1 tackling criterion |
| P6 Match flow | Law 10 goals; out of play with Law 15–17 restarts; Law 8 kick-off after a goal and at each half; match clock with halves and full time | 10,000 randomised shots with 0 goal misses; restart scenario tests |
| P7 Placeholder team behaviour | Formation slots, one chaser per team, simple pass or shoot choices. This is only enough to make a match playable, not the M3 AI | 20 headless AI-vs-AI matches: no stall over 10 s, goals scored, restarts taken |
| P8 Playable Windows build | Keyboard and gamepad input; broadcast camera following play; minimal HUD (clock; home and away scores as separate elements, B-012); controlled-player marker; pause and restart; record and replay from inputs | Scripted-input functional test in the player; the replay hash matches |
| P9 Evidence and report | Test suite green; full-match graybox benchmark (still not representative of M4 visuals); recorded play session; a play-test by the user; M2 report | Everything in the criteria below |

### Exit criteria

1. **Player control:** GDD §5.1, via a .NET test plus a player test with scripted input.
2. **Passing:** GDD §5.1 ground-pass criterion. The lofted pass and the through ball have documented error cones that hold in 95% of 1,000 trials.
3. **Shooting:** GDD §5.1.
4. **Tackling:** GDD §5.1, including FoulCommitted for a mistimed tackle from behind.
5. **Ball physics:** all Physics Specification tests still pass, and ball contacts come from the player actions, not the placeholder kick (B-014 closed).
6. **Goals and restarts:**
   - GDD §5.1 goal criterion (0 misses in 10,000 randomised shots);
   - throw-in, goal kick, corner and kick-off are awarded to the correct team at the Law-correct place (B-007 closed);
   - the match runs two halves to full time.
7. **11v11 on a correct-size pitch:** 22 players, with Law 1 and Law 2 dimensions taken from the rules data. 20 headless AI-vs-AI matches finish without stalls.
8. **Playable:** in the Windows build, the user can play a full match against the placeholder team with keyboard or gamepad: control, switch, pass, shoot, tackle, score, and play through restarts. Evidence: a recorded session, plus the user's play-test.
9. **Replay:** a recorded human match replays to the same state hash at every tick (same build), both headless and in the player.
10. **Tests and performance:**
    - the full suite is green;
    - no open S1 or S2 bugs;
    - a full-match graybox benchmark is measured on mains power with three runs. It is reported only as a graybox figure.

### Decisions (approved 2026-12-11)

- **Input System package** (`com.unity.inputsystem`, free, from Unity's registry) is added for gamepad support. It is installed when P8 needs it and logged in `docs/environment.md`.
- **Graybox match length:** 2 × 5 minutes of game time, configurable in the data. Law 7's 45 minutes stays as the rules value.

## M3 Football brain: plan and exit criteria (written 2026-12-12)

The user asked on 2026-12-12 to run the remaining milestones back to back and report at the end. These criteria were therefore written without a separate approval. M2 sign-off and the `m2` tag still wait for the user's play-test.

**Goal.** Replace the M2 placeholder team with the layered AI in the [AI Architecture](ai-architecture.md), and add a referee that applies offside, fouls, advantage and cards. All of it is simulation-core first with .NET tests, then the Unity build.

### Parts, in order

| Part | Content | Tested by |
|---|---|---|
| P0 Ranges | B-005: source the §6 match-statistics ranges from public data | AI Architecture §6 cites the data |
| P1 Offside | Law 11: positions snapshotted when a teammate plays the ball; offence on involvement; indirect free kick at the offence spot | ≥ 30 authored scenarios |
| P2 Fouls, advantage, cards | Law 12 severity (careless, reckless, excessive force) → foul, yellow, red; second yellow; a sent-off player leaves; advantage window with call-back | Scenario tests |
| P3 Referee | Position on the diagonal, line of sight, strictness; can miss what it cannot see | Tests with occlusion and strictness |
| P4 Team and role layers | Phase, shape, line height, width, pressing triggers; slot plus pitch-control refinement with spacing and offside line | Shape tests per phase and instruction |
| P5 Action layer | Utility: P(success) from time to intercept × threat gained (xT grid), for pass, shot, dribble, clear, hold | Unit tests of P and V; decision tests |
| P6 Defending | Zonal marking, cover, pressing, compactness, offside trap | Scenario tests |
| P7 Goalkeeper AI | Angle and depth, sweeping, distribution; `IGoalkeeperPositioner` | Positioning tests |
| P8 Tactics and difficulty | ≥ 4 formations, team instructions; five difficulty levels that change perception, noise, pressing and error only | Instruction-effect tests; stronger level wins more |
| P9 Statistics | 50 headless 90-minute AI-vs-AI matches | §6 ranges; idle check |
| P10 Unity and report | Playable build uses the new AI and referee; HUD shows cards, offside, advantage; difficulty from the command line (menus are M5); benchmark AI cost; M3 report | Player checks; replay matches |

### Exit criteria

1. **Offside:** at least 30 authored scenarios pass (Law 11 positions, involvement, exceptions for throw-in, goal kick and corner).
2. **Fouls and cards:** severity decides foul, yellow or red; a second yellow gives a red; a sent-off player takes no further part.
3. **Advantage:** play continues when advantage is played. The foul is called back if no real advantage follows within the window.
4. **Referee:** it can miss a foul it cannot see, and strictness changes the foul and card counts in a measurable way.
5. **Layered AI:** the team, role, action and steering layers exist, and each outputs `PlayerCommand`. Phase, shape and instruction tests pass.
6. **Goalkeeper AI:** angle and depth positioning, sweeping and distribution, behind `IGoalkeeperPositioner`.
7. **Difficulty:** five levels change only perception, noise, pressing and error. A test proves physics and attributes are untouched, and the stronger level wins more often over N matches.
8. **Statistics:** across 50 headless 90-minute AI-vs-AI matches, the medians fall inside the sourced §6 ranges, with no player idle more than 3 s in open play.
9. **Build:** the playable build uses the new AI and referee; player checks pass and the replay matches; AI cost is measured against the 2.0 ms budget.
10. **Quality:** the full suite is green, there are no open S1 or S2 bugs, and the docs are updated.

## M4 Looks and feels like football: draft plan and exit criteria (written 2026-12-12)

Draft. It needs one decision from the user before work starts: where characters, animation clips, the stadium and sounds come from (Master Prompt licence rules; every asset is logged in `docs/asset-licence-log.md` before use). The user signs in to any store; nothing is acquired before the user approves the list.

### Parts, in order

| Part | Content | Tested by |
|---|---|---|
| P0 Assets | Candidate list (characters, animation clips, stadium kit, crowd, sounds), each with licence, engine restrictions and cost; the user approves; the user signs in and acquires | Licence log entries |
| P1 Validator | Asset validator per Asset Pipeline §5 (triangle, bone, texture limits; naming; licence entry present) | Unity EditMode tests |
| P2 Characters | Skinned players in team kits from data (original kits, no real clubs), LODs | Validator; capture |
| P3 Animation | Locomotion blend driven by sim velocity; action clips with `.anim.json` sidecars; contact alignment to sim contact ticks; foot IK | Sidecar test; contact-error log (Animation Bible) |
| P4 Stadium, pitch, lighting | First original stadium, pitch shader with mowing pattern, day/night presets | Captures; GPU budget |
| P5 Crowd | Impostor or instanced crowd within budget | GPU budget |
| P6 Cameras and replays | Broadcast, wide and player cameras; goal replay from the recorded ticks | Player test |
| P7 Audio | Event-driven ball, crowd and whistle sounds (`Hadaf.Audio`), loudness target | Audio test; capture |
| P8 Performance and report | Benchmark on mains power against the Performance Budget; M4 report | Benchmark; report |

### Exit criteria (draft)

1. Every third-party asset is logged with an eligible licence before use; no real clubs, players, stadiums or leagues.
2. Players are skinned characters in data-driven original kits; the validator passes for every imported asset.
3. Animation follows the sim (the sim is never driven by animation); contact frames align with sim contacts within the Animation Bible tolerance, measured over a full match.
4. A first stadium, pitch and two lighting presets; three cameras; a goal replay from recorded ticks.
5. Event-driven audio for ball, whistle and crowd at the documented loudness target.
6. Performance Budget met on mains power in a full-match benchmark (median of 3 runs); replay hashes unchanged by presentation.
7. Full suite green, no open S1/S2, docs updated.

## M5 Game shell: plan and exit criteria (written 2026-12-15)

Goal: Hadaf starts as a game, not as a match. You open it, choose a mode and teams from menus in Arabic or English, play, see the result, and your settings and progress are saved. The match itself (simulation, AI, referee, M4 presentation) does not change. Every mode drives it through `MatchSimulation` and the existing commands.

### Decisions taken (safest option, recorded here)

- **UI technology:** UI Toolkit, as the HUD and the localisation test screen already use. RTL through the existing `RtlMirror`, and the font is the IBM Plex Sans Arabic already in the game.
- **Teams:** 16 original fictional clubs in data (`data/teams/clubs.json`). Each club has its own colours, kit pattern, 23 players with attributes, and Arabic and English names. They are written by a seeded generator script and checked in as data. No real club, player or league. The full world generator is M6.
- **Matches the player does not play** (other fixtures in a tournament or league) run the full simulation headless with AI on both sides. Fifty 90-minute matches take about 20 s, so no statistical engine is needed before M6.
- **Penalty shootout:** additive simulation support (a shootout state with the Law 10 ABAB order and sudden death). It is not a change to existing rules. The golden replay hashes must stay identical.
- **Training:** drills are set up from a starting state (ball and player positions) and scored by the presentation layer from simulation events. The simulation only gains an additive "start from this state" entry point.
- **Save format:** as TDD §8. Versioned JSON with a checksum, atomic write, a `.bak` copy and ordered migrations, in `Hadaf.Persistence`.
- **Deferred:** Practice Arena, the Custom Competitions editor and the Team/Player editor to M7, and career to M6. They are in §7G but not in the M5 summary of Master Prompt §11.

### Parts, in order

| Part | Content | Tested by |
|---|---|---|
| P1 Design system (**done 2026-12-15**) | Tokens from UI Design System §1 (in C#, not USS variables: see its §5); components: tile, button, list, toggle, slider, tabs, dialog, button-hint bar, focus ring; controller, keyboard and mouse navigation; scaling 720–2160 | EditMode tests (focus order, RTL mirror, contrast of every token pair ≥ 4.5:1); screenshot sheet in both languages |
| P2 Shell and flow (**done 2026-12-15**; the stadium joins the request when there is a second one) | Boot → title → main menu (screen map §3); one scene manager carrying a `MatchRequest` (teams, kits, length, difficulty, stadium, lighting, camera) into the match and a `MatchResult` back; pause menu; full-time results with statistics | Player test: menu to kick-off to result and back, by keyboard and by pad (virtual pad) |
| P3 Clubs (**done 2026-12-15**) | 16 fictional clubs (20 since P6), generator script, team select with kits and ratings, kit clash check | Data tests (unique names in both scripts, attribute ranges, kit contrast); capture |
| P4 Exhibition (**done 2026-12-15**) | Kick-off: teams, sides, half length, difficulty, time of day, camera | Player test; replay MATCH |
| P5 Tournament (**done 2026-12-15**) | Cup (knockout) and group + knockout; fixtures, tables, brackets; extra time and penalties in knockouts | .NET tests: fixture generation, tie-breakers, bracket advance; a full tournament simulated headless |
| P6 League (**done 2026-12-15**) | 4–20 clubs, single or double round robin, points rules, table with tie-breakers, fixtures and results screens | .NET tests; a full season simulated headless |
| P7 Penalty shootout (**done 2026-12-15**) | Mode and knockout tie-breaker; taker and keeper controls | .NET: Law 10 order, sudden death, winner; golden hashes unchanged |
| P8 Training (**done 2026-12-15**) | At least four scored drills (passing, shooting, dribbling, defending) | Drill-scoring tests; player test |
| P9 Settings (**done 2026-12-15**) | Graphics (preset, resolution, window mode, render scale), audio (master, crowd, effects), controls (remap keyboard and pad, hold-to-toggle), accessibility (text size up to 150 %, colour-blind palette, reduce motion), language | Settings persist across restarts; remap test; screenshot sheet |
| P10 Save and load (**done 2026-12-15**) | Versioned saves for settings, tournament and league progress; autosave after each match; corruption fallback to `.bak` | .NET tests: round-trip, migration v1→v2, truncated file, wrong checksum |
| P11 Credits and report (**done 2026-12-15**) | Credits screen with every CC BY notice and third-party notice (B-024); performance check of the menus; M5 report | Licence-log cross-check test; report |

### Exit criteria

1. Every M5 screen works by pad, by keyboard and by mouse. Focus is always visible, and screenshots in Arabic (RTL) and English show no clipped or overlapping text.
2. Exhibition, Tournament (both formats), League, Penalty Shootout and Training can each be played from the main menu to a result and back, without command-line flags.
3. Tournament and league rules are proven by tests: fixture generation, standings, tie-breakers, brackets, extra time and penalties. One full tournament and one full season run headless with no error.
4. The simulation is unchanged for existing matches: golden hashes and the M2–M4 recordings replay MATCH. The new entry points (shootout, drill start) are deterministic and replay MATCH.
5. Settings persist across restarts and apply live. Remapping works on keyboard and pad. Accessibility options are present and checked against UI Design System §4.
6. Saves are versioned and survive a truncated or corrupt file (falling back to `.bak`). Autosave runs after every competition match.
7. The credits screen lists every logged third-party asset and its notice. No real club, player, league or brand appears anywhere.
8. Menus hold 60 fps on this PC. Opening a match from the menu takes 15 s or less on SSD (budget §2). Match performance is no worse than the M4 measurement.
9. Full suite green, no open S1/S2, docs updated (UI Design System, TDD §8, GDD §7, Localisation Guide, status, changelog), M5 report delivered.

## M3 to M11

Exit criteria follow Master Prompt §11 and §7. They are expanded here into numbered, testable criteria at the start of each milestone.
