# AI Architecture Document

Version 0.2 · Last reviewed 2026-12-12

Design of the football AI (Master Prompt §7E). Implemented in M3: §9 records what was built, how it differs from the design, and the acceptance results. The AI lives in the simulation package (`packages/com.hadaf.simulation/Runtime/AI`, namespace `Hadaf.Sim.AI`), not in a separate Unity assembly, so the engine-free test host runs it unchanged. It is deterministic and has no engine references.

## 0. M2 placeholder (superseded in M3)

`Runtime/Match/PlaceholderAI.cs` is only enough to make a graybox match playable (M2 P7). It writes the same `PlayerCommand`s a human would, so AI players use the same actions, cones and physics.

- **Shape:** formation slots from `data/teams/graybox.json` (4-4-2), shifted with the ball and pushed up in possession.
- **Chaser:** one per team, the outfield player nearest the predicted ball.
- **Ball carrier:**
  - shoots inside 24 m;
  - passes when pressed within 3.5 m (60% per decision) or now and then;
  - otherwise dribbles at goal, away from the nearest opponent.
- **Pass receiver:** runs to the pass target.
- **Keeper with the ball:** keeps the keeper duty (not carrier). Holds a caught ball 1–2 s, then plays a safe short pass when one is estimated at 80% or more, otherwise a long ball to the most advanced teammate 25–50 m away.
- **Restarts:** the nearest player of the awarded team goes to the ball and plays it after 0.5 s. Opponents keep 9.15 m (2 m at a throw-in).
- **Goalkeeper:** see GDD §6.

Evidence (`AiMatchTests`), 20 full headless AI-vs-AI graybox matches:
- all reached full time;
- 20 goals in total, with 12 matches scoring at least once;
- 254–325 passes per match;
- the longest time without a touch was 7.2 s;
- about 4 µs per tick.

Superseded: since M3 the match uses `FootballBrain` (§9). The placeholder stays in the package, behind the same `IMatchBrain` interface, for comparison and tests.

## 1. Layers

```
Team      phase (build-up, attack, defensive transition, defence, attacking transition),
          shape, line height, width, pressing triggers         ~ every 10 ticks
Role      target position + intent per player                  ~ every 5 ticks
Action    on-ball choice: pass / shot / dribble / clear / hold  on possession, every tick
Steering  arrive, pursue, separation, offside-line constraint   every tick
Locomotion (Hadaf.Locomotion) turns desired velocity into attribute-limited motion
```

- Every layer outputs a `PlayerCommand`, the same type a human produces. This keeps AI and human players on one code path, and keeps replays exact.
- Each layer may read only the simulation state and the layers above it.

## 2. Positioning

1. **Formation slot.** The base position comes from formation data, shifted by the ball position and the team phase.
2. **Refinement.** A pitch-control evaluator refines the slot, following Spearman-style time-to-intercept models as surveyed in Martens, Dick & Brefeld (2021). It samples candidate points near the slot and scores each one: control gained, threat (expected-threat grid), spacing to teammates, and an offside-line penalty.
3. **Cost.** The evaluator runs on a coarse grid (about 3 m cells) at Role-layer rate to stay inside the AI budget of 2.0 ms per frame for 22 players ([Performance Budget](performance-budget.md)).

## 3. Decisions (utility)

For each candidate action a:

**score(a) = P_success(a) × V(a) + bias_tactics(a) + bias_personality(a) + noise_difficulty**

- **P_success** for a pass comes from the opponents' time to intercept the ball path against the ball's arrival time.
- **V** is the threat gained from the ball's start location to its end location.
- **Noise** is drawn from the AI's forked `DetRng` stream, so decisions stay deterministic.

## 4. Defending, goalkeeper, referee

- **Defending:** zonal, man or mixed marking; cover and balance; pressing triggers (back pass, heavy touch, sideline); compactness; offside trap; blocking lanes.
- **Goalkeeper:** angle-bisector positioning with depth by shot threat; set-piece positioning; sweeping; distribution choice. The interface is `IGoalkeeperPositioner`, so a learned model can replace the rule-based one without changing callers (GDD §9, Stretch).
- **Referee:** position follows the ball on a diagonal; line of sight is checked against player occlusion. Decisions come from the rules module; strictness and advantage window come from settings.

## 5. Difficulty (five levels)

Difficulty changes perception, noise, pressing and error. **It never changes physics or attributes.**

| Level | Perception delay | Decision noise (σ) | Pressing intensity | Error-cone scale |
|---|---|---|---|---|
| 1 Beginner | 400 ms | 0.30 | 0.4 | 1.6 |
| 2 Amateur | 300 ms | 0.20 | 0.6 | 1.3 |
| 3 Professional | 220 ms | 0.12 | 0.8 | 1.1 |
| 4 World Class | 160 ms | 0.07 | 0.9 | 1.0 |
| 5 Legendary | 120 ms | 0.04 | 1.0 | 0.9 |

These are starting values (estimates), tuned in M3 against §6. Adaptive difficulty is optional and must be switchable off.

## 6. Acceptance ranges (AI-vs-AI, 50 headless matches per build)

| Statistic (per match, both teams) | Median must fall in | Basis |
|---|---|---|
| Goals | 2.0–3.4 | Premier League 2023/24 record of 3.28 per match, previous record 2.85 [1]; usual top-league seasons about 2.5–3.0 |
| Shots | 18–30 | Premier League 2023/24 about 27.6–28.7 per match [1][2]; LaLiga about 24 per game [3] |
| Possession split (stronger side) | 50–65% | Not sourced to a dataset: AI teams of equal strength should sit near 50%, and a clearly stronger side rarely averages over 65% |
| Pass completion | 75–88% | Premier League 2023/24 league pass accuracy 82.87% [1] |
| Fouls | 16–30 | Top-five leagues 2022/23: about 25.9 per game, the lowest since 2005/06 [4]; the Premier League has the fewest of the five [5] |
| Player idle > 3 s in open play | 0 occurrences | Master Prompt §7E |

Sources (B-005, closed 2026-12-12):
1. Premier League, season review "The numbers that show this has been a season like no other" (2023/24): https://www.premierleague.com/news/4031506
2. Premier League, mid-season statistics (2023/24, first 39 matches): https://premierleague.com/news/3674323
3. The Analyst, "Playing styles of the top five European leagues": https://theanalyst.com/articles/playing-styles-top-five-european-leagues-stats
4. The Analyst, "Top five league stats: goals, cards, time wasting" (2022/23): https://theanalyst.com/articles/top-five-league-stats-goals-cards-time-wasting
5. Italian Journal of Applied Statistics, comparison of the top five leagues: https://oajournals.fupress.net/index.php/ijas/article/download/15890/14433

These are 90-minute figures. The AI-vs-AI harness therefore runs 90-minute matches, not the 2 × 5-minute graybox length.

## 7. Debug overlays (from day one)

From M1, the debug tooling (`Hadaf.DebugTools`) provides:
- a ball-prediction overlay;
- an event log;
- a frame-time graph.

AI overlays came with the AI in M3 (`Hadaf.DebugTools.AiOverlay`, in the match player; off by default, F4/F5/F6 or `-aioverlays`):
- F4 player slots: a disc at each player's current formation slot, in the team colour;
- F5 decisions: each team's phase and defensive line, every player's duty, and the last on-ball choice with its estimated success and score (the winning candidate; the losing candidates are not listed);
- F6 pitch-control heat map: the Home team's share of control of each 3 m cell (`PitchControl`, from the difference in time to reach), refreshed 5 times a second.

Their cost in the player is 0.24 ms per frame (`captures/match/ai-overlays.png.txt`).

## 8. Test harness

A headless `dotnet` host runs N matches from seeds, writes per-match statistics as JSON to `docs/metrics/ai/`, and checks §6. Each match is reproducible from its seed and build.

## 9. Implementation and results (M3)

### 9.1 Code

| Part | File | Notes |
|---|---|---|
| Brain interface | `Runtime/Match/MatchSimulation.cs` (`IMatchBrain`) | `Decide`, `Hash` (part of the state hash), `ErrorScale(side)`. The sim applies the scale to AI players' pass and shot cones only; human players always get 1. |
| Layered AI | `Runtime/AI/FootballBrain.cs` | Team layer every 10 ticks, roles every 5, actions every 20 ticks per carrier (plus reactions). Writes `PlayerCommand`s like a human. |
| Pitch control | `Runtime/AI/PitchControl.cs` | Grid of Home control share for the debug heat map. |
| Settings | `Runtime/AI/AiSettings.cs`, `data/config/ai.json`, `data/teams/formations.json` | Difficulty table (§5), team instructions (line height, width, pressing, tempo, offside trap), five formations. |
| Pitch value | `Runtime/AI/PitchValue.cs` | Goal-angle chance model, xG = 1 − exp(−0.75 θ^2.2); threat xT = max(0.9·xG, 0.006 + 0.17·e^(−d/17)); time-to-reach. These are closed-form estimates, not a fitted grid. |
| Goalkeeper | `Runtime/AI/Goalkeeper.cs` | `IGoalkeeperPositioner`; `AngleBisectorKeeper` (depth 1 + 0.05·d inside 20 m, then 0.14 per m, capped at 6 + 6·line height). |
| Statistics | `Runtime/Diagnostics/MatchStatsCollector.cs` | §6 statistics from match events. |
| Harness | `sim/Hadaf.Simulation.Tests/AiHarness.cs`, `tools/ci/run-ai-harness.ps1` | §8. |

### 9.2 Behaviour

- **Duties** per player: shape, carrier, receiver, chaser, presser (one, plus a second on a trigger: back pass, heavy touch, touchline, own third), cover, marker (up to 6 defenders), runner, keeper, restart. Any defender within 4 m of the carrier engages it.
- **Positioning:** formation slot shifted with the ball and the phase; in possession refined over 7 candidate points (openness, threat, crowding, offside line); out of possession the back line holds or drops by the carrier's pressure and the deepest attacker; markers stay goal-side.
- **Actions:** score = P × (V + possession value) − (1 − P) × loss cost + tempo bias, with loss cost = opponents' threat at the ball × (1 + 2 × depth in the own half), multiplied by (1 + σ·N(0,1)). Candidates: shot (xG ≥ 0.09 after pressure and finishing), ground passes, through balls, lofted passes (never backwards or into the own box, never to the keeper), six dribble directions, a clearance in the deep own third. Pass success uses the sim's own ball pace (`Strike.ArrivalSpeed`; the launch speed from a per-ball table, `Strike.EstimatedPassLaunchSpeed`, error under 0.05 m/s) against each opponent's time to reach six points of the path.
- **Safety near the own goal:** inside 25 m of the own goal, a player who can strike the ball while it or he is moving goalward clears it (pressed) or turns it away from goal (not pressed). Receivers, and the keeper for a back pass or a slow ball rolling at goal, step onto the ball's path.
- **Restarts:** taken after a pause that scales with the match length (90-minute values: throw-in 8 s, goal kick 14 s, corner 20 s, free kick 12–14 s, penalty 35 s, kick-off 30 s; estimates). At a throw-in the three nearest teammates show for the ball in open space, and the thrower waits for an option estimated at 60% or more (up to three times the pause), looking again every 0.1 s. The three show points are computed once per team every 5 ticks.

### 9.3 Simulation changes made with the AI

These change the sim for humans and AI alike:
- **Controlled ball:** a ball within the possessor's dribble lead + 0.5 m is not loose; opponents win it only with a tackle (`ControlledMargin`). A heavy touch beyond that can be intercepted.
- **Body blocks:** a ball a player cannot control (too fast or too high for a touch) that reaches the body is deflected (restitution 0.3, 60% of the pace kept). It is not possession.
- **Exact pass aim:** with the stick within 4° of a teammate 4–50 m away, that teammate is the receiver (before the assisted choice).
- **Reckless challenge:** from behind at 6.5 m/s or more; cautioned with chance 0.2 + 0.8 × strictness (always at strictness 1, as Law 12 requires).
- The keeper reach stays at its M2 value (1.2 + 1.0·Agility); a temporary increase during tuning was reverted.
- **Law 12.2:** blocking a release from the keeper's hands within 0.25 s is an indirect free kick. The AI does not press a keeper holding the ball; it drops off and marks.

### 9.4 Results

Acceptance run, 2026-12-12 14:33, after the M3 P10 cost fixes, `run-ai-harness.ps1` (50 matches of 2 × 45 min, level 3 vs 3, seeds 1–50): all six §6 ranges pass. Medians: goals 3, shots 21, possession of the stronger side 0.517, pass completion 0.793, fouls 21.5. No player was idle more than 3 s in open play in any of the 50 matches. Other medians: offsides 3, yellow cards 5, corners 8; 21 red cards in total. Details: `docs/metrics/ai/latest.md` and `.jsonl`.

Difficulty check (`HigherLevelBeatsLowerLevel`, 20 matches, level 5 vs level 1): goals 42–17, 12 wins, 5 draws, 3 losses. Possession barely moved (0.496). (Before the cost fixes: 57–15, 16–2–2; the change in the pass-speed estimate and the thrower's re-check shifted the matches, and the gap is smaller now.)

**Cost (M3 P10).** Profiling a 90-minute match found two hot spots: every candidate pass integrated the ball's roll in 5 cm steps (about 1,000 drag evaluations for a 50 m pass), and at throw-ins every teammate recomputed the show points every tick. With the table and the caching above, a 90-minute AI-vs-AI match on CoreCLR (`AiCostProbe`, seed 7) costs 27 µs per tick on average for sim and AI together (p50 11, p99 106 µs); rating 40 candidate passes, the core of one carrier decision, took 1,034 µs before the table and 158 µs after, and no memory is allocated per tick after warm-up (51 KB over the match). In the Windows player (Mono), the simulation including the AI measured 212 and 264 µs per tick on average, p99 616 and 1,005 µs, in two 300 s benchmark runs on battery. That is inside the 1.5 ms simulation budget, so the AI is inside its 2.0 ms budget.

Known gaps, recorded in the M3 report:
- Shots (21) sit low in their range (real top-league figure about 24–28).
- Red cards are frequent (21 in 50 matches; real top leagues have roughly 0.1–0.2 per match).
- Difficulty barely changes possession.
- The decision overlay shows the winning choice only, not every scored candidate.

