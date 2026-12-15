# Changelog

## [M5] - 2026-12-15 (closed by the user; tag m5)

### Added
- UI design system (`Hadaf.UI` Kit): tokens with a colour-blind palette, text scaling to 150 %, buttons, tiles, options, toggles, sliders, tabs, dialogs, hint bar; focus movement by position, mirrored for Arabic; layout audit and pictures (`tools/ci/run-ui-shots.ps1`).
- Game shell: title, main menu, loading, pause and results with statistics of both teams and scorers (`MatchReport`), in both languages, by keyboard, gamepad, generic controller (with its setup in the menu) and mouse. Player test `tools/ci/run-shell.ps1`.
- 20 fictional clubs with three kits, a formation, 23 players and ratings each (`data/teams/clubs.json`, written by `tools/data/make_clubs.py`); team select screen; kit clash rule that also covers red-green colour blindness, the keepers and the referee; kit patterns on the players. `-teams home:away:kit:kit` starts such a match directly, and recordings store it.
- Match settings for a friendly: side (home or away), half length, difficulty, time of day and camera. Recordings store the side when it is away.
- Tournaments: a cup of 4, 8 or 16 clubs, or groups of four then a cup. Seeded draw, tables with tie-breakers, bracket, and the other matches simulated in the background.
- Leagues of 4 to 20 clubs: one match or home and away, 3 or 2 points for a win, table, and the matches of every round. A league and a tournament can be in progress at the same time.
- A competition match can be simulated instead of played.
- Extra time in knockout matches that are level after 90 minutes (`MatchSimulation.ExtraTime`, off by default; existing matches and golden hashes unchanged).

- Penalty shootout, as a mode of its own and after extra time in knockout matches: Law 10 order and sudden death, aim and power for the taker, steps and dives for the keeper, its own camera, kick and dive animations, a row of kicks for each team (`MatchShootout.cs`). Matches without one, and the golden hash, are unchanged. Matches played in the background are still decided from the attributes. `-shootout` starts one directly; `run-shell.ps1 -Part pens` tests it alone.
- Goal nets.
- Training: four scored drills (passing, shooting, dribbling, defending) with bronze, silver and gold, at five levels, and the best score of each. The simulation gained only "start from this state" (`MatchDrill.cs`); the rules of a drill are in `TrainingDrill.cs`. Matches and the golden hash are unchanged. `-drill passing` starts one directly; `run-shell.ps1 -Part training` tests them alone.
- Settings, from the main menu and the pause menu: graphics (preset, render scale, window, resolution), audio (overall, crowd, match sounds), every key and gamepad button, accessibility (text to 150 % in the menus and in the match, colour-blind palette, reduce motion, sprint and shot without holding a button), language and digits. Changes show at once and are kept in `settings.json` in the player's data folder: checksum, atomic write, the file before it as `.bak` (`SaveFile`, `GameSettings`). Matches started by a flag do not read them. `run-shell.ps1 -Part settings` tests them, with a second start of the game.
- Saved progress: the tournament, the league and the best training scores are saved by themselves when they change, each in its own file (`tournament.json`, `league.json`, `training.json`) with a checksum and the save before it as `.bak`. A player's competition match is saved at its final whistle, before the other matches of the round. The main menu says when a save was damaged and what was opened instead. `SaveFormat` brings older versions up to date step by step. `run-shell.ps1 -Part saves` tests them over three starts of the game.
- Credits screen, opened from the main menu: every work by others in the game with its author, licence and whether it was changed (`data/credits/credits.json`). `CreditsTests` compares it with the licence log. The build puts the full licence texts in `Hadaf_Data/StreamingAssets/notices`.
- `run-shell.ps1 -Part menus` measures the frame rate of every menu, the load time and the memory.

### Changed
- The hint lines of a match name the keys as they are set, and their digits follow the digits setting.
- The match player opens on the title screen. Any match flag (for example `-match`, `-seed 1`, `-functest`) still starts the match directly, as before.
- Matches started from the menu use the skinned player, the day preset and a clock in football minutes (45 a half).

## [M4] - 2026-12-15 (closed by the user; tag m4)

### Added
- Skinned reference player (`-characters ref`) with foot lock; original team kits with back, chest and shorts numbers and shirt names; referee figure.
- Procedural pitch and ball; lighting presets day, evening and night, with painted sky and floodlights; quality presets low, medium and high.
- First original stadium (two tiers, roof, tunnel, dugouts, fictional boards) and a crowd of 28,508 with goal celebrations.
- Five cameras (C or right stick) and a two-pass instant goal replay.
- Match audio: crowd mixed by the play, goal roar, whistles, strikes, woodwork, net (`Hadaf.Audio`).
- Benchmark: sound on by default (`-audio off`), per-hitch log `HADAF_HITCH`.

## [M3] - 2026-12-12 (signed off by the user 2026-12-15; tag m3)

### Added
- Referee (Laws 5, 11, 12, 13): offside, foul severity, cautions and sendings-off, DOGSO/SPA, advantage with call-back, referee position and line of sight, strictness; Law 12.2 (blocking a keeper's release).
- Football AI `Hadaf.Sim.AI.FootballBrain`: team, role, action and steering layers; angle-bisector goalkeeper; five formations; team instructions; five difficulty levels (`data/config/ai.json`).
- AI-vs-AI harness `tools/ci/run-ai-harness.ps1` with the sourced §6 ranges.
- Match player: `-difficulty 1..5` (stored in recordings, format 2); HUD banners for cards, offside and advantage; AI debug overlays F4 slots, F5 decisions, F6 pitch control.

### Changed
- Sim rules for humans and AI: a controlled ball is won only with a tackle; uncontrollable balls deflect off the body; exact pass aim within 4°.
- AI cost: launch-speed table for pass rating, cached throw-in show points.
- M1 debug overlay cost 0.7–0.8 → 0.25 ms per frame (B-015).

## [M2] - 2026-12-12 (play-tested and signed off by the user 2026-12-14; tag m2)

### Added
- Player attributes with a documented mapping; attribute-driven locomotion; human control and switching.
- Possession, touch-based dribbling, first touch and loose-ball contests.
- Ground, lofted and through passes and placed and power shots, each with an attribute error cone.
- Placeholder goalkeeper (positioning, saves, catches, parries, back-pass rule).
- Standing and sliding tackles, fouls, direct free kicks and penalties.
- Match flow: Laws 8–10 and 15–17 restarts, two halves, full time.
- Placeholder team behaviour (formation, chaser, pass or shoot choices).
- Playable Windows build (`PlayerBuild.BuildMatch`):
  - keyboard and gamepad input through the Input System 1.20.1;
  - HUD in English and Arabic, with separate score elements (B-012);
  - controlled-player marker, pause and new match;
  - recording and replay (`-replay`, `-verify`).
- `tools/ci/run-match.ps1`: player functional test, keyboard-bot full match, headless replay check, generic-pad test.
- Generic USB/HID controller support with an in-game setup screen (F10 to run it again); the mapping is saved per controller.

### Fixed
- B-007 restarts awarded to the correct team; B-014 one kick per press.
- Goal detection at post edges (Laws 9/10 now per ball substep).

## [M1] - 2026-12-11 (signed off by the user 2026-12-11; tag m1)

### Added
- Deterministic simulation core (`packages/com.hadaf.simulation`), with:
  - ball model v1;
  - event bus;
  - data-driven config;
  - scripted bot.
- Unity project `game/` with 15 module assemblies and EditMode tests.
- Local CI scripts:
  - `run-tests.ps1`;
  - `run-benchmark.ps1`;
  - `run-loc-shots.ps1`;
  - `run-overlay-shot.ps1`.
- Core documents with `DocsTests`, which tie them to code and data.
- Localisation package with:
  - string tables;
  - isolates;
  - numerals;
  - `RtlMirror`;
  - a localised test screen and three screenshots.
- Debug overlays (frame-time graph, ball prediction, event log) and `Hadaf.Sim.Diagnostics`.
- Benchmark on mains power with full conditions and limits (Performance Budget §4.1–4.2).
- M1 report: `docs/reports/m1-report.md`.

### Changed
- Reference index re-keyed to the user's reorganised `ressorses/images/`. A3 is missing.
- Generated scenes are no longer tracked.

## [M0] - 2026-12-09 (awaiting the user's sign-off)

### Added
- Environment report with hardware tier (low) and install log (`docs/environment.md`).
- ADR-001 (engine: Unity 6 URP, C#) with spike evidence; ADR-002 (working title, proposed).
- Godot 4.7.2 spike and Unity 6.6 spike. Each has:
  - a pitch to regulation size;
  - our own ball integrator, with tests;
  - a Blender-script character that runs, turns and kicks;
  - an Arabic/English RTL menu;
  - a benchmark.
- Metrics in `docs/metrics/`; captures in `captures/`.
- Risk Register, Performance Budget, Decision Log, Asset Licence Log, Status.
- Git + LFS rules (lockable binary types), backup script and a nightly backup task.
