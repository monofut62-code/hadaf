# AI Architecture Document

Version 0.1 · Last reviewed 2026-12-09

Design of the football AI (Master Prompt §7E). Nothing in this document is implemented yet: work starts in M2 with steering and simple actions, and the full layered AI is due in M3. The AI lives in `Hadaf.AI`, which is part of the simulation layer. It is deterministic and has no engine references.

## 0. M2 placeholder (not the AI in this document)

`Runtime/Match/PlaceholderAI.cs` is only enough to make a graybox match playable (M2 P7). It writes the same `PlayerCommand`s a human would, so AI players use the same actions, cones and physics.

- **Shape:** formation slots from `data/teams/graybox.json` (4-4-2), shifted with the ball and pushed up in possession.
- **Chaser:** one per team, the outfield player nearest the predicted ball.
- **Ball carrier:**
  - shoots inside 24 m;
  - passes when pressed within 3.5 m (60% per decision) or now and then;
  - otherwise dribbles at goal, away from the nearest opponent.
- **Pass receiver:** runs to the pass target.
- **Restarts:** the nearest player of the awarded team goes to the ball and plays it after 0.5 s. Opponents keep 9.15 m (2 m at a throw-in).
- **Goalkeeper:** see GDD §6.

Evidence (`AiMatchTests`), 20 full headless AI-vs-AI graybox matches:
- all reached full time;
- 20 goals in total, with 12 matches scoring at least once;
- 254–325 passes per match;
- the longest time without a touch was 7.2 s;
- about 4 µs per tick.

The layers below replace this placeholder from M3.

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
| Goals | 2.0–3.4 | Typical top-league averages (about 2.5–3.0); *provisional*: cite a dataset in M3 |
| Shots | 18–30 | Same; *provisional* |
| Possession split (stronger side) | 50–65% | *provisional* |
| Pass completion | 75–88% | *provisional* |
| Fouls | 16–30 | *provisional* |
| Player idle > 3 s in open play | 0 occurrences | Master Prompt §7E |

Sourcing these ranges from a public dataset is backlog task B-005, due at M3 start.

## 7. Debug overlays (from day one)

From M1, the debug tooling (`Hadaf.DebugTools`) provides:
- a ball-prediction overlay;
- an event log;
- a frame-time graph.

AI overlays come with the AI in M3:
- player slots;
- decision scores per candidate;
- a pitch-control heat map.

## 8. Test harness

A headless `dotnet` host runs N matches from seeds, writes per-match statistics as JSON to `docs/metrics/ai/`, and checks §6. Each match is reproducible from its seed and build.
