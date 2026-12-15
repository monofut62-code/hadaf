# M3 Football brain: milestone report

Version 1.1 · Last reviewed 2026-12-15

Status: **closed 2026-12-15: signed off by the user** ("نعم، أوقّع"), tag `m3`. Before the sign-off the evidence was rechecked on main after M4: the simulation and its config are unchanged since `3724d4c`; the 50-match AI-vs-AI run gave the same per-match results (all fields except the timing `usPerTick`), all six ranges PASS; .NET 173/0, EditMode 14/0, `run-match.ps1` PASS. The user played a short match (about 28 s of play, `-difficulty 3`) with no errors. The criteria were written and checked without a separate approval, because the user asked on 2026-12-12 to run milestones back to back.

## 1. Criteria and evidence

| # | Criterion (Roadmap M3) | Evidence | How it was checked |
|---|---|---|---|
| 1 | Offside: ≥ 30 authored scenarios | `OffsideTests`: 34 tests (Law 11 positions, involvement, deliberate play by an opponent, no offence directly from a throw-in, goal kick or corner) | .NET |
| 2 | Fouls and cards: severity decides foul, yellow or red; second yellow gives red; a sent-off player takes no further part | `RefereeTests` (23 tests): careless, reckless and excessive force; second caution; a sent-off player leaves (a sent-off keeper is replaced); DOGSO/SPA; Law 12.2 (blocking a keeper's release) | .NET; the from-behind rule and the Law 12.2 rule are mutation-checked |
| 3 | Advantage: play continues; called back if no real advantage follows | `RefereeTests`: advantage played and standing at the end of the window; called back when the ball is lost quickly or goes out to the opponents; none without a teammate near the ball; none for a penalty (no advantage for a sending-off is a rule in the code, not separately tested) | .NET |
| 4 | Referee can miss what it cannot see; strictness changes counts measurably | `RefereeTests`: line of sight and distance change what the referee sees; an unseen foul is not punished; a lenient referee cautions about a fifth of reckless fouls, a strict one all of them | .NET |
| 5 | Layered AI: team, role, action, steering layers output `PlayerCommand`; phase, shape and instruction tests pass | `FootballBrain` (AI Architecture §9). `AiTests` (17): phase follows possession (1,496 of 1,516 samples), line height (deep −21.0 m vs high −15.0 m), width (30.8 vs 42.0 m), pressing (20 vs 31 challenges), a controlled ball won only with a tackle, body blocks, determinism | .NET |
| 6 | Goalkeeper AI: angle and depth, sweeping, distribution, behind `IGoalkeeperPositioner` | `AngleBisectorKeeper`; tests for bisector geometry, sweeping, distribution after a catch | .NET |
| 7 | Difficulty: five levels change only perception, noise, pressing and error; physics and attributes untouched; stronger level wins more | Tests: the table matches `ai.json` and §5; difficulty never changes physics, attributes or human strikes. `HigherLevelBeatsLowerLevel` (20 matches, level 5 vs 1): goals 42–17, 12 wins, 5 draws, 3 losses | .NET. Possession barely moves (0.496); see §3 |
| 8 | Statistics: 50 headless 90-minute AI-vs-AI matches inside the sourced §6 ranges; no player idle > 3 s in open play | `docs/metrics/ai/latest.md` (14:33, after the last AI change): goals 3, shots 21, possession 0.517, pass completion 0.793, fouls 21.5, idle 0. All six PASS | `tools/ci/run-ai-harness.ps1`, seeds 1–50, level 3 vs 3 |
| 9 | Build uses the new AI and referee; player checks pass; replay matches; AI cost measured against the 2.0 ms budget | `run-match.ps1`: functional test PASS, autoplay full match, replay 7,200/7,200 hashes MATCH, pad test PASS. `-difficulty 5` applied (`HADAF_MATCH ... difficulty=5`). Referee banners seen in a 2 × 10 min autoplay match (`captures/match/referee-banners.log`: yellow, red, offside, advantage). AI overlays: `captures/match/ai-overlays.png`. Cost: see §2 | Windows player |
| 10 | Full suite green; no open S1/S2; docs updated | .NET 173 passed, 0 failed (25 explicit diagnostics skipped); Unity EditMode 14 passed. No S1/S2. AI Architecture §7 and §9, decision log, backlog, roadmap, status and CHANGELOG updated | `tools/ci/run-tests.ps1` |

## 2. Performance

**AI cost.** A first benchmark after the AI work (30 s, 14:03) showed the simulation tick at p99 3.4 ms, over the 1.5 ms simulation budget. Profiling found two hot spots:
- rating a candidate pass integrated the ball's roll in 5 cm steps (about 1,000 drag evaluations for a 50 m pass), up to 30 times per decision;
- at throw-ins every teammate recomputed the show points on every tick, and a waiting thrower re-rated all options every tick.

The fixes (a per-ball launch-speed table for the AI, cached show points, a 0.1 s re-check) brought:
- .NET, 90-minute AI-vs-AI match (`AiCostProbe`): sim and AI together 27 µs per tick on average, p99 106 µs; rating 40 candidate passes 1,034 → 158 µs; 51 KB allocated over the match after warm-up, no collections.
- Windows player (Mono), benchmark scene, two complete 300 s runs:

| Metric | Run A (14:17) | Run B (14:26) | Budget |
|---|---|---|---|
| Average fps | 290 | 281 | ≥ 60 |
| Frame time p99 | 5.13 ms | 6.87 ms | 16.6 ms |
| Simulation per tick avg / p99 (incl. AI) | 212 / 616 µs | 264 / 1,005 µs | 1,500 µs (AI 2,000 µs) |
| Frames over 50 ms | 0 (worst 37 ms) | 3 (worst 52 ms) | none |
| Replay matches the rendered match | yes | yes | must match |

- **Conditions: on battery (70% and 61%)**, so these numbers are not comparable with the M2 baseline, which ran on mains power (risk R7). Medians of three runs were planned: three other runs closed early with exit code 0 and nothing in their logs (cause unknown; possibly the window was closed). Only the two complete runs are reported.
- The AI is inside its 2.0 ms budget, and the simulation including it is inside 1.5 ms at p99 in both runs.
- B-017 (frames over 50 ms) is still open: run B had 3.

**Debug overlays.** AI overlays (F4/F5/F6): 0.24 ms per frame. The M1 overlays (B-015, done): 0.25 ms per frame with all three on, down from 0.7–0.8 ms.

## 3. Not met, not tested, or tested only partly

- **Red cards are frequent:** 21 in 50 matches, against about 0.1–0.2 per match in top leagues (B-019).
- **Difficulty:** level 5 wins more, but by less than before the cost fixes (57–15 then, 42–17 now), and possession barely changes (B-020).
- **Shots** sit low in their range (median 21; real figure about 24–28) (B-020).
- **Decision overlay** shows the winning choice per team, not every scored candidate.
- **The HUD banners** were checked through the player log and the build, not by a person looking at them, and not in Arabic on screen (the strings are in both tables).
- **No human play-test** of the new AI. "Fun" and difficulty feel are untested by design.
- **B-004** (FIFA ramp and rebound recheck) was planned for M3 and is not done; it moves to M4 with the ball calibration (B-006).

## 4. Issues found during M3 and their state

| Found | Fix or state |
|---|---|
| Kick-off never taken (the taker drifted off the spot) | Hysteresis at the spot; the taker stands still |
| Pass completion counted first-time passes as failures | Collector fix |
| 22 own goals in 4 matches during tuning | Danger-zone clearances, no lofted back passes, keeper meets back passes; now 0–1 per 4 matches |
| A keeper caught, kicked into a pressing forward and caught again for up to 19 s | Law 12.2 offence added; the AI does not press a keeper holding the ball |
| AI cost over budget (sim p99 3.4 ms) | Fixed; see §2 |
| Advantage banner replaced the card banner for the same foul | Card banner has priority |

## 5. Open items carried forward (none are S1/S2)

| Item | Description | Milestone |
|---|---|---|
| B-004 | FIFA ramp and rebound recheck | M7 (not done in M4) |
| B-006 | Lift and spin calibration | M7 (not done in M4) |
| B-011 | Reference A3 missing (waiting on the user) | — |
| B-013 | Arabic decimal separator | M5 |
| B-016 | Confirm with the user's real pad | M2 play-test |
| B-017 | Frames over 50 ms (S3) | M5 soak |
| B-018 | MCP for Unity runtime assembly in builds | M10 |
| B-019 | Red-card frequency | M7 |
| B-020 | Difficulty gap, possession by level, shots | M7 |
