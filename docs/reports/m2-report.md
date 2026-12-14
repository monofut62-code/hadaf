# M2 Playable graybox: milestone report

Version 0.9 · Last reviewed 2026-12-12

Status: **closed 2026-12-14.** The user play-tested the M2 build and signed off in writing ("جرّبت نسخة M2 بنفسي، وتأكدت من أن كل شيء يعمل بشكل ممتاز"). Tag `m2` on `79b3678`, the last M2 commit. Criteria 1–7, 9 and 10 have automated evidence below; criterion 8 is met by that play-test.

## 1. Criteria and evidence

| # | Criterion (Roadmap M2) | Evidence | How it was checked |
|---|---|---|---|
| 1 | Player control: 95% of sprint speed in the attribute-defined time ±10%; next-tick response. Tested by a .NET test and a player test with scripted input | `PlayerControlTests` (16); player `-functest`: measured 3.250 s against 3.255 s defined; vx > 0 after one tick | .NET; Windows player through the Input System with a virtual keyboard (`tools/ci/run-match.ps1`) |
| 2 | Passing: ground pass ≥ 90% within 1.5 m; lofted and through-ball cones hold in 95% of 1,000 trials | `PassShotTests`: ground 999/1,000 within 1.5 m; lofted 1,000/1,000 and through 1,000/1,000 inside their cones | .NET, 1,000 trials each; cones documented in GDD §6 |
| 3 | Shooting: a zero-error placed shot from the penalty spot lands in the aimed 0.5 m square; the spread matches the cone in 95% of 1,000 trials | Zero-error shot within 0.15 m of the aim; placed 973/1,000 (97.3%), power 961/1,000 (96.1%) inside the cone | .NET; measured at a plane 0.15 m inside the goal line, and shots that don't cross count as failures |
| 4 | Tackling, including FoulCommitted for a mistimed tackle from behind | `TackleFlowTests`: tackle inside the window wins; out of reach misses with no foul; from behind is a foul and gives a direct free kick; inside own area gives a penalty; slide fair or foul. Player test: H tackle won the ball | .NET; mutation of the from-behind rule is caught |
| 5 | Ball physics tests still pass; contacts come from player actions (B-014 closed) | Physics Specification tests green; one ShotTaken per kick | Full suite |
| 6 | Goals and restarts: 0 misses in 10,000 randomised shots; restarts to the correct team at the Law-correct place (B-007); two halves to full time | `GoalDetectionHasNoMissesInTenThousandRandomisedShots` (0 disagreements with an independent oracle); `RestartAndKickTests`; `MatchRunsTwoHalvesChangesEndsAndStopsAtFullTime`; the player autoplay match reaches FullTime | .NET and player. Laws 9/10 run at every 120 Hz ball substep. That fixed 3 post-edge disagreements the oracle found |
| 7 | 11v11 on a correct-size pitch from the rules data; 20 headless AI-vs-AI matches with no stalls | `AiMatchTests`: 20 matches, all reach full time; 20 goals (12 matches score); 254–325 passes per match; longest time without a touch 7.2 s (limit 10 s) | .NET |
| 8 | Playable full match with keyboard or gamepad; recorded session plus the user's play-test | Build `game/Builds/Match/Hadaf.exe`. The player functional test checks control, switch, pass, shot, tackle, pause and goal through real key events. A full match was played by a keyboard bot through key presses only and recorded (`captures/match/autoplay.hadafreplay`) | **Met** by the user's play-test (2026-12-14). The user's report did not single out the gamepad, so B-016 (the real pad) stays open |
| 9 | A recorded human match replays to the same state hash at every tick, headless and in the player | Autoplay recording replayed with `-batchmode -nographics` and in the windowed player (`captures/match/replay.log`, `replay-windowed.log`): 7,200/7,200 tick hashes match. Changing one command makes it fail at tick 3001 (exit 3). `MatchReplayTests` (EditMode, Mono) checks save/load and a hash at every tick | Player runs and EditMode |
| 10 | Full suite green; no open S1/S2 bugs; full-match graybox benchmark, mains power, 3 runs | See §2 | Suite and benchmark scripts |

## 2. Test results and benchmark

- .NET (`dotnet test`, net10.0): **99 passed, 0 failed**, 1 explicit diagnostic skipped.
- Unity EditMode (6000.6.12f1): **14 passed, 0 failed**, 1 explicit diagnostic skipped.
- Player checks (`tools/ci/run-match.ps1`): functional test 9/9 PASS; autoplay full match; replay MATCH; generic-pad test 12/12 PASS.
- Open S1/S2 bugs: none. One S3: B-017.
- HUD captures for B-012: `captures/match/hud-en-western.png`, `hud-ar-western.png`, `hud-ar-eastern.png`. The home score sits beside the home team in all three. The same seed gives the same match in all three, so language and digit style don't change the simulation.

Full-match graybox benchmark (`tools/ci/run-benchmark.ps1 -Seconds 597 -Runs 3`), 2026-12-12 11:06–11:36:
- **Conditions:** mains power (battery 94%), power plan "Utilisation normale", 1920×1080, quality Ultra, URP, i5-1334U with Iris Xe.
- **Scene:** benchmark scene with the M2 simulation (22 players with the placeholder AI, keepers, Laws). Controller 0 is driven by the scripted bot. Each run covers a whole graybox match (3 s warm-up plus 597 s = 600 s of game time).
- **What it is:** a graybox figure only. It is not representative of M4 visuals (Performance Budget §4.2).

| Metric (median of 3 runs) | Measured | Budget |
|---|---|---|
| Average fps | 323.9 (runs: 362.8 / 317.9 / 323.9) | ≥ 60 |
| 1% low | 159.0 fps | ≥ 50 |
| Frame time p50 / p95 / p99 | 2.91 / 4.46 / 6.29 ms | 16.6 ms |
| GPU avg / p99 | 1.97 / 3.91 ms | 15 ms |
| CPU main / render thread | 2.48 / 0.55 ms | — / 3.0 ms |
| Simulation per tick avg / p99 | 134 / 412 µs | 1,500 µs |
| Private memory | 467 MB | — |
| Start to ready | 4.2 s | — |
| Replay matches the rendered match | in all 3 runs | must match |
| **Frames over 50 ms** | **0 / 2 / 6 (worst 49 / 239 / 102 ms)** | **none** |

- **Not met: frames over 50 ms.** 8 frames over 50 ms in 30 minutes of play, in runs 2 and 3. The cause is not yet known; garbage collection over a long session is one candidate, not verified. The Performance Budget places long-session hitches in the M5 soak test. This is logged as **B-017 (S3)**: a momentary freeze, not a broken feature.
- **GPU samples.** The GPU timer returned 0 for most frames (38,078–42,509 per run). Zero and corrupt samples are excluded and counted in each JSON, so the GPU figure comes from the valid samples only.

## 3. Not tested, or tested only partly

- **Controllers.** The user's USB pad (VID_0810 PID_0001, a generic DirectInput/HID pad) did not work at first, because the game read only Xbox/PlayStation "Gamepad" devices. Since 2026-12-12 generic pads are supported through an in-game setup screen (the user presses each button once; the mapping is saved). A virtual generic pad passes 12/12 checks (`-padtest`: setup, mapping, move with an inverted axis, sprint on an analog axis, pass, shot, tackle, switch, pause, new match). A deliberate axis fault is caught. **Not yet confirmed with the user's real pad.** Xbox/PlayStation pads remain untested (none connected).
- **The user's play-test.** Criterion 8 waits for it. "Fun", feel and readability are untested by design.
- **Human recording.** The recorded match was played by a keyboard bot, not a person. The same path saves the user's own matches to `%USERPROFILE%\AppData\LocalLow\DefaultCompany\Hadaf\replays\`.
- **Pass to space.** In the functional test the pass found no teammate in the cone, so it went to space (receiver -1). The pass mechanic is covered by the .NET tests; the player test only checks that J makes this player pass.
- **Cross-runtime determinism.** Replays match only within one runtime (ADR-003).
- **Representative performance.** No animation, stadium, crowd, audio or real materials yet (Performance Budget §4.2).

## 4. Issues found during M2 and their state

| Found | Fix or state |
|---|---|
| Dribble lead short of the documented distance (air drag ignored) | Push solved with drag; now within 0.13 m |
| Goal oracle: 3 disagreements in 10,000 shots at post edges | Laws 9/10 and keepers per ball substep; 0 disagreements |
| Lob landing missed at 60 Hz | Ghost ball at the ball substep with the last contact point |
| AI figures first written into the docs from memory were wrong | Rerun and corrected from the test output |
| Player sprint test measured a player who had the ball (dribble speed) | Test setup moves the ball away and turns off auto-switch |
| Arabic HUD text had un-isolated Latin key names (caught by `LiteralLatinDigitsInRtlTextAreIsolated`) | Latin tokens wrapped in isolates; checked in a capture (no boxes) |
| Player functional test failed 8 of 9 on a rerun, most likely because the window had no focus and the Input System dropped the scripted keys | Scripted tests set `backgroundBehavior = IgnoreFocus`; rerun 9/9 PASS with the same figures |
| 8 frames over 50 ms in the full-match benchmark | Open, B-017 (S3) |
| The user's generic USB pad was not recognised (play-test, 2026-12-12) | Generic pad support with a setup screen; virtual-pad player test 12/12. Waiting for the user's real pad |

## 5. Open items carried forward (none are S1/S2)

| Item | Description | Milestone |
|---|---|---|
| B-004 | Recheck FIFA ramp and rebound bands | M3 |
| B-005 | AI statistic ranges | M3 |
| B-006 | Lift and spin calibration | M4 |
| B-011 | Reference A3 temporarily missing (waiting on the user) | — |
| B-013 | Arabic decimal separator | M5 |
| B-015 | Debug overlay cost | M3 |
| B-016 | Confirm with the user's real pad; test an Xbox/PlayStation pad | M2 play-test / M3 |
| B-017 | Frames over 50 ms in a full match (S3) | M3 investigate; M5 soak test |
