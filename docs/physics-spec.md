# Physics Specification

Version 0.1 · Last reviewed 2026-12-09

The ball model as implemented in `packages/com.hadaf.simulation/Runtime/Ball/`. **Every constant in §3 is checked against `data/config/*.json` by an automated test** (`DocsTests`); changing one without the other fails the build. Values marked *estimate* have no published source yet and are on the calibration list (§6).

## 1. Clocks and integration

| Key | Value | Meaning |
|---|---|---|
| `clocks.gameplayHz` | 60 | Gameplay tick (players, rules, events) |
| `clocks.ballSubsteps` | 2 | Ball sub-steps per gameplay tick, so the ball runs at 120 Hz |
| `clocks.matchHalfSeconds` | 300 | Graybox length of each half in game seconds (M2); Law 7 keeps 45 minutes in `rules.halfMinutes` |

Integration is **semi-implicit Euler** on the fixed ball tick: `v += a·dt`, then `x += v·dt`. In a vacuum it stays within 1% of the analytic range (test `VacuumMatchesAnalyticRange`). Rendering interpolates between ticks (Fiedler, *Fix Your Timestep!*).

## 2. Forces in flight

With air density ρ, ball radius r, cross-section A = πr², mass m, speed v, spin ω:

- **Gravity:** g = 9.81 m/s², downwards.
- **Drag:** a_D = −(ρA / 2m) · C_D(v) · v · **v**. C_D falls from `ball.cdLow` to `ball.cdHigh` across the drag crisis between `ball.crisisStart` and `ball.crisisEnd` m/s, with a smoothstep blend.
- **Magnus lift:** a_L = (ρA / 2m) · C_L(S) · v² along (**ω** × **v**)/|**ω** × **v**|, where S = rω/v is the spin parameter and C_L = clamp(`ball.liftSlope` · S, 0, `ball.liftMax`).
- **Spin decay:** ω ← ω · exp(−dt / `ball.spinDecayTau`).
- **Knuckle (bounded, seeded):** if airborne, v > `ball.knuckleMinSpeed` and |ω| < `ball.knuckleMaxSpin`, a lateral acceleration `ball.knuckleAmp` · sin(9t + φ) acts, where φ is drawn from the match RNG at the kick. It is deterministic for a given seed.

## 3. Constants

| Key | Value | Source |
|---|---|---|
| `ball.airDensity` | 1.225 | ISA sea level, 15 °C |
| `ball.cdLow` | 0.45 | Sub-critical drag of a football, Goff (2010) and Goff & Carré (2012) |
| `ball.cdHigh` | 0.17 | Post-crisis drag; same sources (wind-tunnel values for modern balls lie near 0.15–0.2) |
| `ball.crisisStart` | 12.0 | Drag crisis roughly 12–15 m/s (Goff 2010; Master Prompt §7B) |
| `ball.crisisEnd` | 15.0 | Same |
| `ball.liftSlope` | 1.2 | *Estimate*: fit to C_L ≈ S at low S reported by Goff & Carré; calibration in M4 |
| `ball.liftMax` | 0.35 | *Estimate*: cap on C_L at high spin parameter |
| `ball.spinDecayTau` | 8.0 | *Estimate*: slow decay over a flight of 1–3 s |
| `ball.knuckleAmp` | 1.2 | *Estimate*: tuning value (m/s²); Goff, Asai & Hong on knuckle instability |
| `ball.knuckleMinSpeed` | 15.0 | *Estimate*: knuckling needs a fast, near-spinless ball |
| `ball.knuckleMaxSpin` | 0.5 | *Estimate*: rad/s |
| `ball.woodRestitution` | 0.55 | *Estimate*: post and bar coefficient of restitution |
| `rules.ball.circumference` | 0.69 | Law 2: 68–70 cm |
| `rules.ball.mass` | 0.43 | Law 2: 410–450 g |
| `rules.goal.width` | 7.32 | Law 1 |
| `rules.goal.height` | 2.44 | Law 1 |
| `rules.goal.postWidth` | 0.12 | Law 1: posts and bar no wider than 12 cm |
| `rules.goal.depth` | 2.0 | Not in the Laws; net depth chosen for play |
| `rules.pitch.length` | 105.0 | Law 1 range; recommended international size |
| `rules.pitch.width` | 68.0 | Same |

## 4. Contacts

### 4.1 Ground

- **Bounce** (incoming vertical speed above 0.4 m/s): v_y ← e · v_y,in. The tangential slip at the contact point, **v**_t + **ω** × (−r**n**), is reduced by an impulse limited by Coulomb friction, μ(1 + e)·v_y,in, and capped at 2/7 (the rolling limit for a thin shell). The same impulse sets spin, so topspin and backspin change the bounce.
- **Rolling:** horizontal speed falls by μ_r · g · dt per tick and spin matches rolling.

| Surface | `restitution` e | `friction` μ | `rollResist` μ_r | Source |
|---|---|---|---|---|
| dry | `surfaces.dry.restitution` = 0.62 | `surfaces.dry.friction` = 0.55 | `surfaces.dry.rollResist` = 0.080 | e: FIFA vertical rebound band (2 m drop → 0.60–1.00 m); μ_r: FIFA ramp roll band 4–8 m |
| wet | `surfaces.wet.restitution` = 0.55 | `surfaces.wet.friction` = 0.35 | `surfaces.wet.rollResist` = 0.060 | *Estimate*: wet grass is faster and skiddier |
| worn | `surfaces.worn.restitution` = 0.58 | `surfaces.worn.friction` = 0.65 | `surfaces.worn.rollResist` = 0.110 | μ_r inside the FIFA ramp band; e and μ *estimate* |
| snow | `surfaces.snow.restitution` = 0.30 | `surfaces.snow.friction` = 0.75 | `surfaces.snow.rollResist` = 0.200 | *Estimate*: slowest surface |

### 4.2 Goal frame and net

- **Posts and bar** are capsules with radius = post width / 2. The ball is swept as a ray against each capsule inflated by the ball radius (continuous collision). It resolves to the exact contact distance and reflects with `ball.woodRestitution`, plus 3% tangential loss and 40% spin loss. Up to 4 contacts are allowed per tick; if the ball is still colliding after that, it stops at the first contact.
- **Net (cheap):** inside the goal's footprint, the back, side and roof planes damp the ball (velocity × 0.35, spin × 0.3). It applies only when the ball centre is inside the goal mouth, so a ball beside or above the frame is never pulled in. Outer side netting and deformation: M4.

### 4.3 Not yet implemented

Foot-, head-, body- and hand-ball contact, player-player contact and goalkeeper-ball contact are specified in Master Prompt §7B. They arrive with players in M2–M3, and their equations will be added here in the same commit.

## 5. Validation tests

The bands were fixed from published data before the model was run against them.

| Test (sim/Hadaf.Simulation.Tests) | Launch | Band | Source of band |
|---|---|---|---|
| `VacuumMatchesAnalyticRange` | no air | within 1% of the analytic range | Kinematics |
| `DragCrisisCurve` | C_D(v) | 0.45 below, 0.17 above, monotonic between | §3 |
| `LongPassRangeAndApexInBand` | 25 m/s, 20°, no spin | range 30–37 m, apex 3.0–4.0 m | Drag-reduced range vs vacuum 41 m / 3.8 m (Goff 2010 magnitudes) |
| `CurlingFreeKickDeviationInBand` | 25 m/s, 16°, sidespin 8 rev/s | lateral 2–5.5 m at 18.3 m downrange | Bray & Kerwin (2003), J. Sports Sci. 21(2) |
| `TopspinDipsBackspinFloats` | ±30 rad/s | topspin lower and shorter | Magnus direction |
| `BallRollMatchesFifaRampBand` | 1 m ramp exit (≈3.43 m/s) | dry and worn 4–8 m; wet > dry; snow < worn | FIFA Quality Programme handbook (ball roll) |
| `VerticalReboundMatchesFifaBand` | drop from 2 m on dry | rebound 0.60–1.00 m | FIFA natural pitch rating system (2022), top band; same band in the FIFA turf handbook (2006) |
| `SameSeedSameFlightBitExact` | seeded knuckle | identical landing | Determinism |
| `GoalFrameTests` | 10,000 random fast shots | 0 penetrations of post or bar | Master Prompt §7B |

## 6. Calibration list (open)

1. Fit `liftSlope`, `liftMax` and `spinDecayTau` to published trajectory data (Goff & Carré). Due M4.
2. Re-check the ramp and rebound bands against the current FIFA Test Method (2024-02 handbook). The bands used now come from the published FIFA Quality handbook. Due M2.
3. Wet, worn and snow restitution and friction: find published values or measure our own reference clips. Due M4.

## Sources

- Goff, J. E. (2010). *Power and spin in the beautiful game.* Physics Today: https://physicstoday.aip.org/quick-study/power-and-spin-in-the-beautiful-game
- Goff, J. E. & Carré, M. J. (2012). *Investigations into soccer aerodynamics via trajectory analysis.* Procedia Engineering: https://eprints.whiterose.ac.uk/id/eprint/98035/
- Goff, Asai & Hong. *Jabulani vs Brazuca drag and knuckle-ball study:* https://tsukuba.repo.nii.ac.jp/record/32041/files/JSET_228-3.pdf
- Bray, K. & Kerwin, D. (2003). *Modelling the flight of a soccer ball in a direct free kick.* Journal of Sports Sciences 21(2).
- FIFA Quality Programme for Football Turf, handbook of requirements (ball roll, vertical rebound): https://www.footballvictoria.com.au/sites/ffv/files/2023-04/FIFA_Quality_Manual_Handbook-of-requirements-2015.pdf
- FIFA natural pitch rating system (May 2022), vertical ball rebound bands: https://digitalhub.fifa.com/m/58aa765dd3e85f26/original/FIFA-natural-pitch-rating-system_EN.pdf
- IFAB Laws of the Game, edition 2026/27 (Laws 1, 2, 10): https://theifab.com/
- Fiedler, G. *Fix Your Timestep!*: https://gafferongames.com/post/fix_your_timestep/
