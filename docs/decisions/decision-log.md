# Decision Log

Version 0.1 · Last reviewed 2026-12-09

Short entries for decisions and deviations. Larger decisions get an ADR.

| Date | Decision / deviation | Reason | Ref |
|---|---|---|---|
| 2026-12-09 | Decisions from Master Prompt §1 adopted as given: realistic broadcast target, simulation controls with per-action assistance (default medium), Arabic+English with full RTL from the first build, Blender for source assets and VFX sources, CapCut for video editing only under the stated rules | User decisions | master-prompt.md §1 |
| 2026-12-09 | Knowledge base corrected: Unreal Engine stable is **5.8**; 5.9 is a preview | Re-verified on the web | environment.md |
| 2026-12-09 | Development PC = this laptop (low tier) | User answer | environment.md |
| 2026-12-09 | Engine: **Unity 6 URP, C#** (4.36 vs Godot 3.81 vs Unreal 2.94) | Spike measurements | ADR-001 |
| 2026-12-09 | Spike ran on Unity **6.6** (Supported), not 6.3 LTS; production moves to 6.7 LTS | User installed the newest release; 6.6 is supported until 6.7 | ADR-001 |
| 2026-12-09 | Unreal not spiked | Ranked third before measurement; about 12+ h download at 10.5 Mbit/s | ADR-001 |
| 2026-12-09 | Spike character exported as **FBX** for Unity (glTF for Godot) from the same Blender script | Unity has no built-in glTF importer without a package | tools/blender/make_spike_character.py |
| 2026-12-09 | Working title proposed: **Hadaf / هدف** (to be confirmed by the user) | Web name checks | ADR-002 |
| 2026-12-09 | Font: IBM Plex Sans Arabic (OFL 1.1) | Covers Arabic and Latin; open licence | asset-licence-log.md |
| 2026-12-09 | Localisation rule: embedded Latin text and numbers in Arabic strings are wrapped in Unicode isolates | Eastern digits reorder next to Latin text under the BiDi algorithm (seen in both engines) | R13 |
| 2026-12-09 | Version control: Git + LFS with locking; remote = a private GitHub repo the user creates | User answer | ADR-001 |
| 2026-12-09 | **M0 approved** by the user, including Unity 6 URP as the engine | User sign-off in chat | ADR-001 |
| 2026-12-09 | Working title **Hadaf / هدف** adopted (user may rename) | Master Prompt §1 leaves it to the agent | ADR-002 |
| 2026-12-09 | Simulation core lives in a local Unity package `packages/com.hadaf.simulation` (noEngineReferences), also compiled by `sim/Hadaf.Simulation.csproj` for `dotnet test` | One source of truth; fast tests; dependency rules enforced | TDD, ArchitectureTests |
| 2026-12-09 | Determinism is per build and runtime; golden hashes per runtime (CoreCLR `4d2cc640a153ee6c`, Mono `d9fd08fde7b75a9a`) | Mono and CoreCLR differ by 1 ULP at tick 1 (float intermediate rounding) | ADR-003 |
| 2026-12-09 | Rolling resistance recalibrated (dry 0.045 to 0.080, worn 0.110, wet 0.060, snow 0.200) | FIFA Quality Pro ball-roll band 4–8 m; the old value rolled 10.3 m. Band checked before tuning; ramp exit speed derived (to verify against FIFA Test Method 2024-02) | physics tests |
| 2026-12-09 | Test fixes after first run: free-kick deviation measured at 18.3 m downrange (as in Bray & Kerwin), not at landing; roll test now uses the FIFA ramp band instead of a drag-free formula; determinism test now uses a recorded, ball-chasing input stream | The first versions of these tests did not match their sources or exercised nothing | BallTrajectoryTests, DeterminismTests |
| 2026-12-09 | Bug fixed: the cheap net pulled balls beside the post into the goal through the post (50 penetrations in 10,000 shots). Net now applies only inside the goal-mouth footprint; outer side netting deferred to M4 | Found by the no-tunnelling test | BallModel.Net |
| 2026-12-09 | Remote `github.com/monofut62-code/hadaf` (private). Remote URL and LFS endpoint carry the account name, because this PC also stores a GitHub sign-in for another account. GitHub's initial README merged, not overwritten. LFS lock verification on | First push hit 403 / lock-verify errors with the other account's credential | M0 |
| 2026-12-09 | Vertical-rebound band set to 0.60–1.00 m (2 m drop). An earlier draft said 0.60–0.85 m; no source confirmed it, so the sourced band was used before running the test | FIFA natural pitch rating system (2022) and the FA's quote of the FIFA turf handbook (2006) both give 0.60–1.00 m | M1 |
| 2026-12-09 | Core documents checked by tests (`DocsTests`): version line, links, physics constants = data, TDD lists every assembly and event, GDD IFAB edition = rules data | Master Prompt §6: a document that no longer matches the code is a bug | M1 |
| 2026-12-11 | The game project now carries its own URP asset (`Assets/Hadaf/Settings/Hadaf_URP.asset`), created and assigned by `PlayerBuild.EnsurePipeline`; benchmark runs without an active pipeline are rejected | The first benchmark screenshot showed magenta (no pipeline asset); numbers from that run were discarded | M1 |
| 2026-12-11 | Localisation lives in an engine-free package `com.hadaf.localisation`, tested with `dotnet test`; layout mirroring (`RtlMirror`) lives in `Hadaf.UI` and is tested in Unity. The numeral setting converts inserted values only, not digits authored in table text | Keeps the text logic fast to test; avoids corrupting labels such as "Western (0-9)" | M1 |
| 2026-12-11 | Reference index re-keyed to the user's new `ressorses/images/` layout by content hash; A3 marked missing, analysis kept; `DocsTests.ReferenceIndexMatchesTheLibraryOnDisk` keeps index and folder in sync (read-only) | User finished reorganising the library and confirmed it | M1 |
| 2026-12-11 | Localisation test screen: scene generated by `PlayerBuild.BuildLocalisationShots` (rebuilt each time, guard against a missing PanelSettings); screenshots verified by eye and by a rendered-layout report | First capture was blank: `NewScene` unloaded the PanelSettings asset before it was assigned; the guard now fails the build instead of producing empty screenshots | M1 |
| 2026-12-11 | Debug overlays: engine-free logic in `Hadaf.Sim.Diagnostics` (tested in .NET), drawing in `Hadaf.DebugTools`; off by default; benchmark scene now regenerated on every build | Keeps the benchmark clean and makes the overlay logic testable without the engine; regeneration avoids stale scenes | M1 |
| 2026-12-11 | M1 closed: user sign-off on the documented evidence; tag `m1` fixed at `2e87951`. Reference A3 treated as temporarily missing (entry kept, no substitute) | User decision | M1 |
| 2026-12-11 | M2 plan, parts P0–P9 and ten exit criteria approved; Input System package approved; graybox match 2 × 5 min (configurable) | User approval | M2 |
| 2026-12-11 | M2 P0: kicks fire on the button press with a 15-tick cooldown (B-014); restarts per Laws 8, 15, 16, 17 with `RestartInfo` in the state hash (B-007); goal-area depth added to rules data. Golden hashes updated as an intended behaviour change: CoreCLR `093c5e4d5b3899ae`, Mono `2f9bd72dd4d9ff25` | ADR-003: golden hashes change in the same commit as the behaviour, with tests as evidence | M2 |
| 2026-12-11 | M2 P1: attribute-driven locomotion (Furusawa sprint model, mappings in GDD §6), line-ups in `data/teams/graybox.json`, controllers bound to a team with manual, direction-based and automatic switching. Golden hashes updated as an intended change: CoreCLR `4dfdedb1ccb402fc`, Mono `c0c6706f24586e9c` | GDD §5.1 player-control criterion; ADR-003 | M2 |
| 2026-12-11 | M2 P2: possession and touch-based dribbling (`BallControl`). The touch speed is solved against rolling resistance and air drag, so the measured lead matches the documented lead; `BallModel.DragDecel` added as a read-only helper. Golden hashes updated as an intended change: CoreCLR `aabc20e9463613e3`, Mono `21d02cbc6b708a27` | GDD §6 mappings; ADR-003 | M2 |
| 2026-12-11 | M2 P3–P7, built as one restructure of `MatchSimulation`:
- passing and shooting via `Strike` (error inside the documented cone, launch solved against the ball physics);
- placeholder goalkeeper;
- standing and sliding tackles, fouls, free kicks and penalties;
- restarts that wait for the awarded team;
- clock, halves and change of ends;
- Laws 9 and 10 checked per ball step, after the goal oracle found 3 misses in 10,000 shots at per-tick checks;
- `PlaceholderAI`.

Golden hashes updated as an intended change: CoreCLR `97a3333aed8b4b31`, Mono `078b6bbea85c5fb0` | GDD §5.1 criteria (passing, shooting, tackling, goals) with tests; ADR-003 | M2 |
| 2026-12-12 | M3 P1–P3, in `MatchLaws.cs` (a partial of `MatchSimulation`):
- Law 11 offside: the position is judged at every touch by a teammate. It is an offence when the player then plays the ball. The restart is an indirect free kick at the offender's position. There is no offence directly from a throw-in, goal kick or corner. A deliberate play by an opponent resets it; a save does not.
- Law 13: no goal directly from an indirect free kick.
- Law 12 severity: careless, reckless or excessive, judged from the approach angle, the speed and whether the ball was played. Cautions follow strictness; a second caution or a red card is a sending-off. A sent-off goalkeeper is replaced by an outfield player.
- DOGSO and SPA. In the area, DOGSO is a caution, because a tackle is an attempt to play the ball.
- Law 5 advantage: a 2.5 s window (`rules.json` `advantageSeconds`, a project value). It is called back if the ball is lost or goes out to the opponents. Never for a penalty or a sending-off.
- Referee on the left diagonal at 7 m/s. Chance of seeing a foul: 0.98, falling beyond 25 m and halved when the view is blocked. Unseen fouls are not punished. Strictness 0..1 is a match setting.

New RNG stream (fork 3) for the referee. Golden hashes updated as an intended change: CoreCLR `fcb1ba295c78b49e`, Mono `53c50513f0be4c38`. | Laws of the Game 2026/27 (Laws 5, 11, 12, 13, 14); 34 authored offside scenarios and 23 referee tests | M3 |
| 2026-12-12 | M3 P4–P9, the football AI (`Hadaf.Sim.AI.FootballBrain`, layered as in the AI Architecture document §1–§5), tuned against §6:
- The AI lives in the simulation package, not in a `Hadaf.AI` Unity assembly, so the engine-free test host runs it. It plugs in through the new `IMatchBrain` interface (decide, hash, error scale). `PlaceholderAI` implements the same interface.
- Difficulty (§5 table, `data/config/ai.json`) changes perception delay, decision noise, pressing and the AI's own error cones. The sim applies the error scale to AI players only. Physics and attributes never change (tested).
- Sim rules added with the AI, for humans and AI alike: a controlled ball (within the dribble lead + 0.5 m) is won only with a tackle; balls a player cannot control are deflected off the body; a stick within 4° of a teammate picks that teammate as receiver.
- Law 12: a reckless challenge is one from behind at 6.5 m/s or more. It is cautioned with chance 0.2 + 0.8 × strictness, so a strict referee always cautions (Law 12). Tests updated to challenge at speed.
- The keeper reach stays at its M2 value. A temporary increase during tuning was reverted once its cause (own goals from back passes the keeper ignored) was fixed in the AI.
- Statistics: a pass played on first time by a teammate completes the pass before it. This was a counting error found during tuning.
- `AiMatchTests` now measures stalls in open play and restart time apart (restarts ≤ 15 s), because restarts now take a deliberate pause.
- Law 12.2 (added in P10 after a keeper was found locked in a catch–kick–rebound loop by a pressing forward): blocking a release from the keeper's hands within 0.25 s is an indirect free kick, and the AI no longer presses a keeper holding the ball. A keeper with the ball keeps the keeper duty, so its hold and distribution logic runs.

Golden hashes updated as an intended change: CoreCLR `2e9573f94e67206b`, Mono `353616a3f7697f10` (first set in `04bdbf1`: `5bebb1c2ab6f84cf` / `5d58d177d3250967`). | AI Architecture §6 ranges met in a 50-match, 90-minute acceptance run (`docs/metrics/ai/latest.md`); 9 new AI tests; Laws of the Game 2026/27 Law 12; ADR-003 | M3 |
| 2026-12-12 | MCP for Unity (CoplayDev, MIT) installed at the user's request as a development bridge: package pinned to `v10.3.0`, server registered in Claude Code at local scope. A small runtime assembly ships in player builds until B-018 | User request; logged in `docs/environment.md` | M3 |
| 2026-12-12 | M3 P10, Unity integration and AI cost:
- The match player takes `-difficulty 1..5` (default 3; menus come in M5). The level is written into the recording, which is now format `HADAFREPLAY 2` (format 1 still loads as level 3, but its hashes predate the M3 AI).
- HUD banners for yellow and red cards, offside and advantage, in English and Arabic; a card banner is not replaced by the advantage signal for the same foul. Each one writes `HADAF_REF` to the player log as evidence.
- AI debug overlays (F4 slots, F5 decisions, F6 pitch control) in the match player; `PitchControl` added to the simulation package (read-only).
- AI cost: profiling found the candidate-pass rating integrating the ball's roll in 5 cm steps, and throw-in show points recomputed by every teammate every tick. The AI now reads the launch speed from a per-ball table (`Strike.EstimatedPassLaunchSpeed`, tested against the exact integration within 0.05 m/s; the physics keeps the exact one), caches the show points for 5 ticks, and a waiting thrower looks again every 0.1 s.
- B-015: the M1 debug overlay predicts every 6 frames (at once after a strike) and refreshes its text every 10 frames: 0.25 ms per frame, down from 0.7–0.8.

Golden hashes updated as an intended change: CoreCLR `82558ccb0bc250aa`, Mono `39238ecba0777a99`. | AI Architecture §7 and §9.4; 50-match acceptance rerun after the change (all ranges pass) | M3 |
| 2026-12-14 | M2 closed: the user play-tested the M2 build, reported that everything works, and signed off. Tag `m2` on `79b3678`. B-016 (the user's real pad) stays open because the report did not mention the pad. M4 asset strategy: hybrid (approved third-party assets plus original Hadaf assets) | User's written sign-off and decision, 2026-12-14 | M2/M4 |
