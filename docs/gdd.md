# Game Design Document: Hadaf (هدف)

Version 0.1 · Last reviewed 2026-12-09

Working title per [ADR-002](decisions/ADR-002-working-title.md). This document states **what** the game is and **how we know a feature is done**. The [TDD](tdd.md) states how it is built; the [Physics Specification](physics-spec.md) holds the ball model.

## 1. Vision and pillars

An original, realistic 3D football game for PC: convincing simulation, an aerodynamic ball, intelligent players and officials, broadcast presentation, deep tactics and a career with consequences. It takes inspiration in quality and depth from the genre's leaders and copies nothing (no assets, code, names, logos, UI layouts, music or likenesses).

| Pillar | Meaning | How we test it |
|---|---|---|
| **The ball is honest** | Every flight, bounce and roll comes from the physics model, never from canned paths | Trajectory bands in the Physics Specification §5 |
| **Football intelligence** | Teammates, opponents, goalkeepers and the referee behave like footballers and officials | AI-vs-AI statistics inside documented ranges (AI Architecture §6) |
| **Control with assistance** | Simulation controls; every assisted action has a manual path | Assistance-level tests per action (§4) |
| **Two languages, one quality** | Arabic and English are equal: full RTL, correct shaping, mixed text | Every screen verified in both, plus Eastern digits ([Localisation Guide](localisation-guide.md)) |
| **Runs on this laptop** | The low-tier dev PC sets the quality we ship | [Performance Budget](performance-budget.md) |

## 2. Decisions already made (Master Prompt §1)

| Topic | Decision | Recorded in |
|---|---|---|
| Working title | Hadaf / هدف | ADR-002 |
| Engine | Unity 6 (URP), C#; engine-free simulation core | [ADR-001](decisions/ADR-001-engine-selection.md) |
| Art direction | Realistic, broadcast-style presentation is the target; shipped quality is set by this PC; the gap is tracked in the Performance Budget. Own visual identity | [Art Bible](art-bible.md) |
| Controls | Simulation with assistance levels; default **medium**; separate settings for passing, shooting, crossing and player switching, each from fully manual to assisted | §4 |
| Languages | Arabic and English from the first build; full RTL; numeral-style setting; no hard-coded strings; one open-licence font (IBM Plex Sans Arabic, OFL) | Localisation Guide |
| Commentary | Designed for several languages; language decided later | [Audio Design](audio-design.md) |
| Tools | Blender for models and VFX sources (headless scripts are the source of truth); CapCut desktop for video editing only, free features, no cloud upload | [Asset Pipeline](asset-pipeline.md) |
| Platform | PC first; mobile only after written approval of the PC build | Roadmap M11 |
| Online play | Out of scope unless approved; architecture stays friendly to it | [ADR-003](decisions/ADR-003-determinism-scope.md) |

## 3. Rules

- **Laws of the Game edition: `2026/27`** (IFAB). The edition string lives in `data/config/rules.json` (`ifabEdition`). A test checks that this document and the data agree.
- Dimensions come from Laws 1–2, in metres, from the same file: pitch 105 × 68, goal 7.32 × 2.44, posts and bar 0.12 wide, ball circumference 0.69 m, mass 0.43 kg.
- **Offside** is judged on a snapshot of positions at the moment a teammate plays the ball, plus later involvement in play.
- **Advantage** opens a short window. If no real advantage follows, the foul is called back.
- **The referee** has a position and a line of sight, and can miss things. Strictness is a setting.
- Rule wording changes between editions are data, not code.

## 4. Controls and assistance

- Input is a stream of quantised commands (stick direction, held buttons, charge). Assistance is applied **inside the simulation** from settings carried in the match setup, so replays reproduce it.
- Every key of the keyboard layout and every button of a standard gamepad can be changed; a control that is in use changes places with the old one, so no action is left without one. The arrow keys, Esc, the F keys and the left stick are fixed. Other controllers go through their own setup. Sprint and the power of a shot can be set to presses instead of holding.
- There are four assistance channels: passing, shooting, crossing and player switching. Each has the levels Manual, Semi, Medium (default) and Assisted.
- Assistance may change aim snapping, power curves and switch targeting. It never changes physics or player attributes.

## 5. Features and acceptance criteria

Criteria are written before a feature is built (Master Prompt §7). Features for later milestones get their full criteria when their milestone opens; until then the line below records the minimum.

### 5.1 M2 graybox (criteria final)

| Feature | Acceptance criteria |
|---|---|
| Player control | A human-controlled player reaches 95% of sprint speed within the attribute-defined time ±10%; the stick-to-motion response shows on the next gameplay tick |
| Ground pass | 1,000 simulated assisted passes at 10–30 m to a stationary teammate: ≥ 90% arrive within 1.5 m (medium assistance, average attributes) |
| Shooting | A placed shot from the penalty spot with zero error lands inside the aimed 0.5 m square; with attribute error, the spread matches the documented error cone in 95% of 1,000 trials |
| Tackling | A standing tackle in range wins the ball when timing and angle are inside the documented window; a mistimed tackle from behind produces FoulCommitted |
| Ball physics | All Physics Specification §5 tests pass |
| Goals | GoalScored fires if and only if the whole ball crosses the goal line between the posts and under the bar (Law 10); 0 misses in 10,000 randomised shots |
| Kick-off and out of play | Ball out over touch line → throw-in to the other team; over the goal line → goal kick or corner per Law 16/17; kick-off after a goal per Law 8 |
| Replay | A recorded input stream replays to the same state hash at every tick (same build) |

### 5.2 Later features (minimum criteria; expanded at milestone start)

| Feature group | Milestone | Minimum criterion |
|---|---|---|
| Passing types, crossing, first touch, dribbling, skill moves | M2–M3 | Each type has a documented error cone; 1,000-trial tests stay inside it 95% of the time |
| Offside | M3 | At least 30 authored scenarios, all pass |
| Fouls, cards, advantage | M3 | Advantage call-back is correct in authored scenarios; card rates in AI-vs-AI inside documented ranges |
| Goalkeeping | M3 | Save rate against a fixed shot set inside the documented range per difficulty |
| Set pieces | M3 | Each restart type starts at the Law-correct place with the correct team |
| AI, difficulty | M3 | 50 headless matches per build inside AI Architecture §6 ranges; no player idle > 3 s in open play |
| Animation and contact | M4 | Median contact error < 5 cm, P95 < 12 cm |
| Presentation, audio | M4 | Event-driven; performance budget met |
| Modes and UI | M5 | Every screen in Arabic and English, controller and keyboard/mouse, 1280×720 to 4K |
| Career | M6 | A 10-season automated simulation completes inside documented ranges |

## 6. Players and attributes

Attributes are 0–99 (the full list is in Master Prompt §7C). **Attributes never decide outcomes directly**: they set parameters such as error cones, reaction delays, speed curves and stamina drain. Every mapping gets a row in the table below when it is implemented, with its formula and its test.

| Attribute | Parameter it sets | Formula | Test |
|---|---|---|---|
| Sprint speed | Top speed v_max | 6.8 + 2.8·n m/s (n = attribute/99): 6.8 to 9.6 m/s | `PlayerControlTests.TopSpeedAndRunSpeedFollowTheMapping`, `FasterAttributesAreFaster` |
| Acceleration | Sprint time constant τ in v(t) = v_max(1 − e^(−t/τ)) (Furusawa–Hill–Parkinson model) | τ = 1.4 − 0.4·n s; time to 95% = 3τ, from 4.2 s to 3.0 s; braking uses 0.5·τ | `ReachesNinetyFivePercentOfSprintSpeedInTheDefinedTime` (0, 50, 99: measured 4.200, 3.600 and 3.000 s) |
| Agility | Turn rate at top speed | 120 + 180·n °/s, blended linearly with speed from 720 °/s when standing | `AgilityTurnsFasterAndBalanceKeepsSpeedAtTopSpeed` |
| Balance | Speed lost while turning | (2.4 − 1.6·n) × (turn angle / 180°) per second | same test |
| (no attribute) | Running without the sprint button | 0.65·v_max | `TopSpeedAndRunSpeedFollowTheMapping` |

| Ball control | Dribble lead (the ball's peak distance ahead of the dribbler) | 0.35 m + v × (0.30 − 0.15·n) s; the touch speed is solved against rolling resistance and air drag so the ball peaks at that lead | `PossessionTests.DribbleKeepsTheBallWithinTheDocumentedLead` (BC 30/90, run and sprint: measured within 0.13 m of the documented lead), `BetterBallControlKeepsTheBallCloser` |
| Ball control | Touch direction error | ±(4° − 3.5°·n) on dribble touches; first touch adds ±(12° − 10°·n) × min(incoming/10 m/s, 1) | `BetterFirstTouchKeepsTheBallCloser` |
| Ball control | Fastest ball a player can control (trap limit) | 10 + 15·n m/s, relative to the player | `FirstTouchControlsASlowBallButNotABlisteringOne` |
| Ball control | Loose-ball contest | the lowest of (distance − 0.15·n) m wins | `LooseBallGoesToTheCloserPlayer`, `BallControlWinsAContestAtEqualDistance` |

| Short passing | Ground-pass error cone (half-angle) | (5° − 4°·n) × assistance (Low 1.0, Medium 0.6, High 0.35) | `PassShotTests.ThousandGroundPassesArriveWithinOneAndAHalfMetres` (999/1000 within 1.5 m at attribute 50, Medium) |
| Short passing | Through-ball cone | (6° − 4.5°·n) × assistance | `ThroughBallsRunInsideTheDocumentedCone` (1000/1000) |
| Long passing | Lofted-pass cone: direction and distance | (6° − 4.5°·n) and ±(10% − 7%·n) of the distance, × assistance | `LoftedPassesLandInsideTheDocumentedCone` (1000/1000) |
| Finishing | Shot cone: a disc around the aim point on the goal plane | radius D·tan((6° − 5°·n) × 1.6 for power shots) | `ShotSpreadMatchesTheDocumentedCone` (placed 973/1000, power 961/1000) |
| Shot power | Shot speed | placed 17 + 5·n m/s; power (22 + 10·n)·(0.8 + 0.2·charge) m/s | `ZeroErrorShotFromThePenaltySpotLandsInTheAimedSquare` |
| Standing tackle | Reach of a standing tackle | 0.9 + 0.5·n m | `TackleFlowTests.StandingTackleInsideTheWindowWinsTheBall`, `StandingTackleOutOfReachMissesWithoutAFoul` |
| Sliding tackle | Reach of the sliding foot | 0.5 + 0.3·n m | `SlidingTackleThatPlaysTheBallFirstIsFair` |
| Agility (goalkeeper, until goalkeeper attributes in M3) | Dive reach across the keeper's line | 1.2 + 1.0·n m; caught below 20 m/s or within 0.6 m, parried otherwise | `KeeperSavesAShotAtItAndCannotReachTheCorner` |

These are first estimates for elite football (top speed about 9–10 m/s). They are recalibrated against data in M3 (B-005).

Implementation: `packages/com.hadaf.simulation/Runtime/Players/LocomotionModel.cs`. Line-ups: `data/teams/graybox.json`, two fictional teams of 11 with the goalkeeper first, values 0–99 and validated on load.

**Control (M2 P1).**
- Each human controller is bound to a team and controls one of its players.
- Actions fire on the button press.
- Manual switch: with the stick pushed, the nearest teammate inside a 45° cone; otherwise the outfield teammate nearest the ball. The goalkeeper is never chosen.
- Automatic switch (a match setting, on by default): to a teammate at least 5 m closer to the ball, with no new switch within 0.5 s of the last one.
- Two controllers never share a player.
- Tests: `PlayerControlTests`.

**Possession (M2 P2).**
- A player is in reach of the ball when the ball is within 0.6 m horizontally and its centre is below 0.5 m.
- Of the players in reach, the contest winner touches the ball.
- The player in possession touches again only after catching up with the ball.
- Possession is lost when the ball is more than 4 m away, after a kick, or at a restart.
- Every change publishes `PossessionChanged`.
- Implementation: `Runtime/Players/BallControl.cs`. Tests: `PossessionTests`.

**Passing and shooting (M2 P3–P4).**
- Every strike first draws the error inside the documented cone around the intended point. It then solves the launch velocity against the same ball physics, on a private copy of the ball (`Runtime/Players/Strike.cs`). The spread of results is therefore the documented cone, and the flight always comes from the physics.
- Ground passes arrive at 4–8 m/s, depending on the distance.
- The receiver is chosen by assistance: a teammate inside 60° of the stick, 4–50 m away. The score uses the angle, a preferred distance of 18 m, forward progress for through balls, and opponents near the passing lane.
- Control follows the pass to the receiver.
- Shoot fires on release. The input bridge sends the charge with the press: a charge of 75% or more makes a power shot.
- The stick aims across the goal. A neutral stick aims at the far side from the goalkeeper.

**Placeholder goalkeeper (M2 P4, Foundation level).**
- **Positioning:** on the line from the goal centre to the ball, at a depth of 0.1 × the ball's distance (0.5–4 m).
- **Saves:** inside its own penalty area, when the ball crosses the keeper's line within dive reach and under 2.6 m.
- **Claiming:** claims loose balls in its area.
- **Back-pass:** never handles a deliberate pass from a teammate (Law 12).
- **Holding:** holds the ball for 1 s, then distributes.

**Tackling and fouls (M2 P5).**
- **Standing tackle:** wins the ball when the ball is within reach (timing) and the challenge is not from behind. "From behind" means more than 120° from the opponent's facing.
- **Fouls:** a standing challenge from behind with body contact (≤ 1.0 m) is a foul. So is a slide that reaches an opponent before the ball, or from behind.
- **Penalty shootout** (`MatchShootout.cs`): teams take turns, five kicks each, then sudden death (Law 10). The taker aims with the stick (up for a high ball) and holds Shoot for power; wide and hard kicks miss more often. The keeper steps along the line and dives to the side pushed. AI against AI scores 0.72 (`AboutThreeInFourGoIn`).
- **Training** (`TrainingDrill.cs`): the home club's players against the away club's, no clock, no restarts, no cards. An attempt that ends stops play for a moment and the next one is set up. A foul on the player is played again.

  | Drill | Task | Points | Bronze / silver / gold |
  |---|---|---|---|
  | Passing | One minute in a ring of six, one opponent inside (two from level 4) | marked teammate 3, any other 1 | 15 / 30 / 45 |
  | Shooting | Ten balls, 8 s each, a defender in the last five | corner 3, goal 2, saved 1 | 8 / 14 / 20 |
  | Dribbling | Ten gates on a winding course in 45 s, two guards (one below level 3) | gate 2, then 1 for each second left | 14 / 24 / 32 |
  | Defending | Eight attacks of 14 s; a higher level starts them nearer to goal, with the defender further out of place | ball won 3, attack stopped 1, left to the keeper 0 | 10 / 15 / 20 |

  The medals were set from a plain scripted player, 20 runs at each of three levels (`TrainingTests`): at level 3 it averages 42, 8, 30 and 18 points. A player who does nothing wins no medal.
- **Free kicks:** a foul gives `FoulCommitted` and a direct free kick at the place of the offence (Law 13). Inside the offender's own penalty area it is a penalty (Law 14).
- Cards and advantage come in M3.

**Match flow (M2 P6).**
- **Restarts:**
  - A restart waits for the awarded team. The ball is in play once it is kicked and clearly moves (more than 0.3 m, or above 0.5 m/s).
  - Opponents cannot touch it before then.
  - Throw-ins are taken as a kick in the graybox; the throw action comes in M3.
- **Clock and halves:**
  - The match length is two graybox halves of `clocks.matchHalfSeconds` (300 s).
  - Home kicks off the first half and Away the second. The teams change ends.
  - Nothing moves after full time.
- **Rule checks:** Laws 9 and 10 and the goalkeeper are applied at every ball step (120 Hz). Checking once per gameplay tick missed 3 posts-edge cases in 10,000 shots. `TackleFlowTests.GoalDetectionHasNoMissesInTenThousandRandomisedShots` now finds 0.

## 7. Game modes

Kick-Off/Exhibition, Tournament, League, Player Career, Manager Career, Training, Practice Arena, Penalty Shootout, Custom Competitions, Team and Player Editor (Master Prompt §7G). Online multiplayer is out of scope.

## 8. Career (summary)

Career is a simulation with consequences (Master Prompt §7H): fictional world generator, board objectives, finances, AI transfers and negotiations, scouting with uncertainty, youth, training, morale, press, dynamic events, a statistical match engine calibrated against the full simulation, versioned saves. All names are fictional and exist in both scripts.

## 9. Scope levels for expensive systems (Master Prompt §13)

| System | Foundation (first playable) | Production (release quality) | Stretch (later) |
|---|---|---|---|
| Ball physics | Point-mass ball, drag crisis, Magnus, surfaces, swept goal frame (done in M1) | Calibrated against published trajectories; seam and knuckle tuning; deforming net | Wind; ball wear by match |
| Locomotion and animation | Blend-space locomotion, contact-frame alignment | Custom pose search (motion matching) with root warping and IK | Larger database or learned compression |
| Outfield AI | Formation slots + steering + simple utility actions | Pitch-control evaluator, pressing triggers, marking schemes | Learned components evaluated in headless matches |
| Goalkeeper AI | Rule-based angle and depth | Tuned utility AI for saves, sweeping, distribution | Learned positioning model behind the same interface |
| Referee | Rules-correct decisions, fixed position | Positioning, line of sight, strictness, advantage window | Assistant referees and VAR-style review (fictional presentation) |
| Crowds | Instanced cards | Animated impostors with event reactions | Near-field 3D fans |
| Pitch | Textured plane with mowing pattern | GPU grass near camera, wear and wetness | Dynamic divots and footprints |
| Stadiums | One modular venue | Three venues of different sizes and styles | Stadium editor |
| Commentary | Event captions | Original line-based audio with no-repeat window | Richer context awareness |
| Career | Season loop with transfers and development | Full manager and player career (Master Prompt §7H) | Deeper story arcs, staff simulation |
| Replays | Re-simulation from inputs, one camera | Several angles, highlights reel | Shareable replay files |

## 10. Documents and their state

| Document | State |
|---|---|
| [TDD](tdd.md), [Physics Specification](physics-spec.md), [AI Architecture](ai-architecture.md), [Testing Strategy](testing-strategy.md), [Localisation Guide](localisation-guide.md), [Asset Pipeline](asset-pipeline.md), [Release Checklist](release-checklist.md) | Drafted in M1 |
| [Art Bible](art-bible.md), [UI/UX Design System](ui-design-system.md), [Audio Design](audio-design.md) | Draft level in M1; expanded in M4 (art, audio) and M5 (UI) |
| Animation Bible (`animation-bible.md`) | Skeleton drafted 2026-12-11 (M2 P0); first clips and validation in M4 |
| [Performance Budget](performance-budget.md), [Roadmap](roadmap.md), [Risk Register](risk-register.md), [Decision Log](decisions/decision-log.md), [Asset Licence Log](asset-licence-log.md), [Backlog](backlog.md) | Living since M0/M1 |
