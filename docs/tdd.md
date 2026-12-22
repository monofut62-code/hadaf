# Technical Design Document

Version 0.2 · Last reviewed 2026-12-11

How Hadaf is built. Design intent is in the [GDD](gdd.md); the ball model is in the [Physics Specification](physics-spec.md). Automated tests (`ArchitectureTests`, `DocsTests`) check that this document's module list and event list match the code.

## 1. Engine and toolchain

| Item | Choice | Evidence |
|---|---|---|
| Engine | Unity 6000.6.12f1 (6.6 Supported); move to 6.7 LTS when it ships | [ADR-001](decisions/ADR-001-engine-selection.md) |
| Render pipeline | URP 17.6.0 | ADR-001 spike: 223 fps graybox at 1080p |
| Language | C# (simulation: netstandard2.1, LangVersion 9) | Compiles under Unity and `dotnet` |
| UI | UI Toolkit (+ uGUI 2.6.0 only where needed) | Arabic shaping measured correct in the spike |
| Tests | NUnit 3 via `dotnet test` (net10.0) and Unity Test Framework 1.8.0 | `tools/ci/run-tests.ps1` |
| Version control | Git + LFS with file locking; remote on GitHub (private) | Roadmap M0 |
| Scripting backend | Mono for now. Golden hashes are per runtime ([ADR-003](decisions/ADR-003-determinism-scope.md)); switching to IL2CPP needs its own golden hash | ADR-003 |

## 2. Layers and dependency rule

```
Presentation layer (UnityEngine)            Simulation layer (no UnityEngine)
  Platform  InputBridge  Animation            Hadaf.Simulation (core: ball, rules, match, events, input, data)
  CameraRig Presentation Audio  UI    ───►     Locomotion  AI  Career  Persistence
  Modes     DebugTools
```

- The simulation layer reads **commands** and produces **state + events**. It never references the presentation layer or `UnityEngine` (`noEngineReferences: true`).
- The presentation layer only reads simulation state and subscribes to events. Pose evaluation, camera, audio, UI, commentary and statistics never write back into the match.
- Enforced by `ArchitectureTests.SimulationLayerHasNoEngineAndNoPresentationReferences`.

## 3. Module map

Master Prompt §6 lists the minimum modules. Each one maps to an assembly.

| Master Prompt module | Assembly | Layer | References |
|---|---|---|---|
| Core, MatchSimulation (Rules, Ball, Players, Referee), Input (commands) | `Hadaf.Simulation` (UPM package `packages/com.hadaf.simulation`) | Simulation | none |
| Locomotion | `Hadaf.Locomotion` | Simulation | Simulation |
| AI (Team, Role, Action, Goalkeeper, Referee) | `Hadaf.AI` | Simulation | Simulation, Locomotion |
| Career | `Hadaf.Career` | Simulation | Simulation |
| Persistence (versioned saves) | `Hadaf.Persistence` | Simulation | Simulation, Career |
| Platform (Core, engine side) | `Hadaf.Platform` | Presentation | Simulation |
| Input (device → commands) | `Hadaf.InputBridge` | Presentation | Simulation |
| Animation (pose evaluation) | `Hadaf.Animation` | Presentation | Simulation, Locomotion |
| Camera | `Hadaf.CameraRig` | Presentation | Simulation |
| Presentation/Replay | `Hadaf.Presentation` | Presentation | Simulation, Animation, CameraRig |
| Audio | `Hadaf.Audio` | Presentation | Simulation |
| Street (Haiba prototype) | `Hadaf.Street` | Presentation | Simulation, Animation, Presentation, Audio, Localisation, Platform |
| UI | `Hadaf.UI` | Presentation | Simulation, Platform |
| Modes | `Hadaf.Modes` | Presentation | Simulation, Career, Persistence, Platform, UI |
| Tools/Debug | `Hadaf.DebugTools` | Presentation | Simulation, Platform, Presentation, CameraRig, URP |
| Localisation (text, isolates, numerals) | `Hadaf.Localisation` (UPM package `packages/com.hadaf.localisation`) | Shared, engine-free | Simulation (JSON reader) |
| Editor tooling (player builds) | `Hadaf.Editor` (editor only) | Editor | all runtime modules |
| Tests | `Hadaf.Tests.EditMode` (Unity) and `sim/Hadaf.Simulation.Tests` (.NET) | Test | all |

Engine-free packages compile twice: in Unity through the package, and as `sim/*.csproj` for the fast `dotnet test` loop. For the simulation: in Unity through the package, and as `sim/Hadaf.Simulation/Hadaf.Simulation.csproj` for the fast `dotnet test` loop.

## 4. Simulation loop and clocks

- Gameplay tick 60 Hz (`clocks.gameplayHz`); ball 2 sub-steps per tick, so 120 Hz (`clocks.ballSubsteps`).
- The engine side runs an accumulator. For each whole tick it collects one `InputFrame`, calls `MatchSimulation.Tick(frame)`, then interpolates rendering between the last two states.
- All randomness comes from `DetRng` (PCG32), seeded per match, with forked streams per subsystem (`Fork`). Nothing reads wall-clock time, `System.Random` or `UnityEngine.Random` in the simulation.
- State is hashed with FNV-1a over the float bits (`StateHasher`). Golden hashes live in `data/tests/golden-hash-*.txt`.

## 5. Input format

`InputFrame { Tick, PlayerCommand[] }`, where `PlayerCommand` is:
- `Controller`: 0–7 for human slots, 255 for AI;
- `MoveX`, `MoveZ`: stick direction quantised to sbyte;
- `Held`: `ActionButtons` flags;
- `Power`: byte.

Quantising at the boundary makes the stream exact. A replay is the match setup plus this stream.

## 6. Event bus

`EventBus.Publish<T>(in T)` with typed subscribers and a journal (`Journal`, `Count<T>`). Events are readonly structs (`IMatchEvent`) carrying the tick. Current events:

| Event | Fields (summary) | Published by |
|---|---|---|
| `BallTouched` | player, body part, position, outgoing velocity | Match (kicks, dribble touches, first touches) |
| `PossessionChanged` | new player (-1 = loose), previous player | Match (possession, M2 P2) |
| `SaveMade` | keeper, caught (else parried) | Match (placeholder goalkeeper, M2 P4) |
| `PeriodChanged` | new period (2 second half, 3 full time) | Match clock (Law 7, M2 P6) |
| `PassAttempted` | passer, intended receiver, target | Match (passes, M2 P3) |
| `ShotTaken` | shooter, origin, velocity, spin | Match |
| `TackleAttempted` | tackler, target, sliding, won ball | Match (tackles, M2 P5) |
| `FoulCommitted` | offender, victim, position, card | Match (tackle fouls, M2 P5); referee and cards in M3 |
| `AdvantagePlayed` | foul tick, beneficiary | Referee (Law 5.3, M3 P2) |
| `AdvantageEnded` | foul tick, beneficiary, upheld or called back | Referee (Law 5.3, M3 P2) |
| `OffsideCalled` | offender, tick of the teammate's touch, position | Referee (Law 11, M3 P1) |
| `BallOutOfPlay` | restart, awarded to, position | Match rules |
| `GoalScored` | side, scorer, own goal | Match rules (Law 10) |
| `SubstitutionMade` | off, on, side | Modes (M5) |
| `InjuryOccurred` | player, severity | Match (M3) |
| `PenaltyTaken` | side, taker, scored | Shootout (Law 10; not a match shot or goal) |
| `WoodworkHit` | position, speed | Ball model |

## 7. Data

| File | Content | Loader |
|---|---|---|
| `data/config/rules.json` | IFAB edition, pitch, goal, ball, half length | `RulesConfig` |
| `data/config/ball.json` | Aerodynamic constants | `BallConfig` |
| `data/config/surfaces.json` | Surface presets | `SurfacePreset` |
| `data/config/clocks.json` | Tick rates | `ClockConfig` |
| `data/loc/*.json` | String tables (see the [Localisation Guide](localisation-guide.md)) | `StringTable` (`Hadaf.Localisation`) |
| `data/tests/golden-hash-*.txt` | Golden state hash per runtime | Tests |

JSON is parsed by the in-house `MiniJson` (no engine dependency, no reflection). In a player, `data/config` and `data/loc` are copied into `StreamingAssets/data` at build time by `Hadaf.EditorTools.PlayerBuild`; `Hadaf.Platform.ConfigSource` reads the repository copy in the editor and the copied one in a player.

## 7a. Debug tooling (M1 first pass)

The engine-free parts live in `Hadaf.Sim.Diagnostics` inside the simulation assembly, so they are tested under `dotnet test` (`DiagnosticsTests`):
- **`BallPredictor`** steps a private copy of `BallModel` with the ball tick. Its prediction equals the real free path bit for bit, and it never changes the match: the state hash is identical with and without it.
- **`EventLog`** reads the bus journal and keeps the last N events as readable lines. A test requires a description for every event type.
- **`FrameTimeHistory`** is a ring buffer with average, p99, max and hitches over 50 ms (the same definitions as the benchmark).

`Hadaf.DebugTools.DebugOverlay` draws them:
- F1: frame-time graph (UI Toolkit `Painter2D`).
- F2: prediction line and contact markers (LineRenderer, URP Unlit).
- F3: event log.

All three are off by default and turned on with `-overlays`. The prediction is the path "if nobody touches it": player touches and restart placement are not modelled.

Evidence: `tools/ci/run-overlay-shot.ps1` writes `captures/debug/overlays.png` and a report beside it. The run's headless replay must still match.

## 8. Save format

`Hadaf.Persistence.SaveFile` (engine-free; built for the tests by `sim/Hadaf.Persistence`). In use for the settings since M5 P9 (`GameSettings`, `settings.json` in `Application.persistentDataPath`, or the file given with `-settings`), and for the progress since P10: `tournament.json`, `league.json` and `training.json` beside it (`CompetitionSave`, `TrainingSave`; written by `GameSaves`).

A competition is saved as its entry list, seed, rules and results; the draw, the rounds and the tables are worked out again from those. Changing `Contest`, `Schedule`, `Tournament.Pair` or `DetRng` so that an old seed gives another draw therefore needs a new version of the format with its migration.

JSON document `{"format", "version", "sha256", "body"}`: the format name, its version as an integer, the checksum of the body text, the body. The file is written to a temporary name, then atomically replaced. The previous save is kept as `.bak`. Migrations run in order from old versions (`SaveFormat`); a version newer than the game is refused, not guessed at. Loading a corrupt file falls back to `.bak` and reports the error. A damaged file never takes the place of a good `.bak`. Each settings value that is missing or out of range reads as its original value.

## 9. Build targets

The build copies `data/{config,loc,teams,credits}` to `StreamingAssets/data`, and the licence texts (`data/credits/licences` and the third-party notices of the packages in the player) to `StreamingAssets/notices`.

Windows x64 standalone (development and release configurations). Mobile is gated (Roadmap M11). Build steps are in the [Release Checklist](release-checklist.md); the benchmark build is in [Testing Strategy](testing-strategy.md) §4.
