# Handover: Hadaf / هدف

Written 2026-12-22 for the next Claude session (Opus 5.6). Read this first, then `docs/status.md`, then `docs/master-prompt.md` §2, §11 and §12.

> **Later on 2026-12-22 the direction changed.** The user found the 11-a-side game messy and approved a new prototype, "الهيبة" (Haiba), including changes to simulation, AI and controls for it. It lives on branch `haiba-prototype`; see `docs/status.md`. Sections 3, 5 and 6 below describe the older game.

## 1. What the user asked for

In the user's words (2026-12-22):

> "i want thta model opus 5.6 to improve everything in our workflow and system to make a better quality output and olso fix evry problem that it can find"

The user's language is mostly Arabic with some Tunisian, sometimes English. **Reply in Arabic**; code, commits and docs are in English.

The request does not say whether it replaces the older freeze on the stable systems (§4). Section 6 has a suggested way to handle that.

## 2. Where everything is

| What | Path |
|---|---|
| **Project (the folder to open in the chat)** | `C:\Users\ayoub\Documents\Claude\Football-Game` |
| Remote | `github.com/monofut62-code/hadaf` (private, Git LFS), branch `main` |
| Nightly backups (02:00, or when the PC wakes) | `C:\Users\ayoub\Documents\Claude\Football-Game-Backups` |
| Original downloads of the M4 assets (do not change) | `C:\Users\ayoub\Documents\Claude\Resources-M4` |
| Claude's memory for this project | `C:\Users\ayoub\.claude\projects\C--Users-ayoub-Documents-Claude-Football-Game\memory` |
| Unity 6000.6.12f1 | `C:\Program Files\Unity\Hub\Editor\6000.6.12f1\Editor\Unity.exe` |
| .NET SDK 10 (the one on PATH has no SDK) | `C:\Users\ayoub\Tools\dotnet\dotnet.exe` |
| The built game | `game\Builds\Match\Hadaf.exe` |
| Player's saves, settings and recordings | `C:\Users\ayoub\AppData\LocalLow\DefaultCompany\Hadaf` |

The other folders in `Documents\Claude` belong to other projects. Do not touch them.

Inside the project:

| Folder | Content |
|---|---|
| `packages/com.hadaf.simulation` | The match: physics, rules, AI, competitions, drills. C# with no engine references, deterministic |
| `packages/com.hadaf.localisation` | Text tables, digits, right-to-left |
| `game/Assets/Hadaf` | The Unity 6 URP game. Menus and flow in `Modes/Shell`, UI kit in `UI/Kit`, drawing in `Presentation`, saves in `Persistence` |
| `game/Assets/HadafLocal` | Third-party models, clips and sound the build needs. **Git-ignored, never push** |
| `sim/` | .NET projects that compile the same sources, and the tests |
| `data/` | Config, texts (`loc/en.json`, `ar.json`), clubs, credits |
| `tools/ci` | Test and benchmark scripts. `tools/dev` has small helpers |
| `third_party/m4` | Original assets. Only `README.md` and `SHA256SUMS` go to git |
| `ressorses/` | The user's reference images. **Read-only** |
| `captures/` | Pictures and logs from tests |
| `docs/` | Design documents, roadmap, backlog, reports, licence log |

## 3. State

- M0 to M5 are closed and tagged (`m0` to `m5`). `main` is pushed; the last code commit is `99d9cf0` (M5 P11).
- Last full check, 2026-12-15: .NET 289 passed, 25 skipped on purpose; Unity EditMode 31 passed; every player script passed.
- Last full check of branch `haiba-prototype`, 2027-01-01 (part 29: from one page to the next without a jump): .NET 341 passed, 29 skipped on purpose; Unity EditMode 31 passed, 1 skipped; classic match with characters passed with matching replays (before the new men; the classic mode does not use them); pad script ALL PASS in the match for one, for two (`-two`), for the dodges (`-tricks`), for the cup (`-cup`), for the challenge (`-daily`) and in the story. A build to give away is made with `HAIBA_SHARE=1` (no faces from pictures), then `tools/installer/make.ps1`.
- Never open the game on the user's screen for a test: `tools/ci/hidden.ps1` runs it out of sight and silent.
- **No human has played the M5 build.** Everything about M5 rests on automatic tests and on pictures Claude looked at.
- The game has: friendly matches, cups and groups, leagues, penalty shootout, four training drills, settings, automatic saves, credits, all in Arabic and English.
- Next on the roadmap: M6 Career (master prompt §7H). It has no plan yet; write the plan and exit criteria into `docs/roadmap.md` first. The user was asked whether to start it and has not answered; the message in §1 came instead.

## 4. Rules from the user that still stand

- No spending, no paid trials. No secrets in the repo or logs. Never handle passwords.
- Never change, move or delete anything in `ressorses/` or the original assets. Work on copies.
- No destructive change without a backup and the user's approval.
- Only original, CC0 or commercially licensed assets, logged in `docs/asset-licence-log.md` **and** `data/credits/credits.json` (a test compares them). No real clubs, players, stadiums or leagues. Ask before importing any asset.
- Do not change simulation, physics, controls, AI, or the stable systems of M2 and M3 (said during M4). Visual motion stays independent of the simulation.
- Never claim a test or a measurement that was not run. No estimated figures presented as results. Benchmarks on this laptop, on mains power.
- Do not lower model quality before comparing quality and speed.
- Small technical decisions: take the safest one and go on.
- "Save usage" means shorter reports, **not** less work. The user noticed a drop in quality once and said so. Look at every visual result up close before calling it done.
- Each part: build, targeted tests, look at it, full check, docs, one commit, push. Keep `main` buildable. Tags stay where they are.

## 5. Known problems

Ordered by how much the player would notice, in the previous session's judgement. Full text in `docs/backlog.md`.

| Problem | Where |
|---|---|
| **Kicks, passes, tackles, headers and saves have no animation in open play.** The clips are imported but not driven by simulation events. Only the shootout uses some | B-021 |
| Feet slide at a sprint: the clip covers 3.96 m/s, players reach 9 m/s | B-023 |
| Rare frames over 50 ms, 1 to 3 a minute, already in M4. Cause unknown; no garbage collection at the time | B-017 |
| Difficulty hardly changes who keeps the ball | B-020 |
| Far too many red cards between AI teams (21 in 50 matches) | B-019 |
| Controls do not match the screen with the end-to-end cameras, so the menu does not offer them. Needs the user's OK | B-025 |
| No real controller has been tried | B-016 |
| No simpler models for distant players, no general check of imported assets | B-022 |
| A development tool (MCP for Unity) and Json.NET end up in the player | B-018 |
| Arabic decimal separator | B-013 |
| Ball physics still to compare with published data | B-004, B-006 |
| One reference picture is missing; the user is to check | B-011 |

Noticed but not in the backlog, and not investigated:

- The company name in Unity is still `DefaultCompany`, so saves go to `LocalLow\DefaultCompany\Hadaf`. Changing it moves the folder: existing saves need a migration.
- The nightly backup covers git and LFS only. `game/Assets/HadafLocal` and `third_party/m4` are not in it, nor on GitHub. There are one-off copies in the backup folder from 14 and 15 December, not checked for completeness.
- In the background matches seen in tests, many ended 0-0 or 1-0 (they last 2 × 15 minutes). Measure whether league tables look believable.
- `ShellTest.cs` (1,209 lines), `FootballBrain.cs` (1,114) and `MatchSimulation.cs` (909) are large.
- Full checks take 30 to 40 minutes and re-upload about 150 MB of pictures at every checkpoint. Check the LFS quota, and whether all those pictures need to be tracked.
- Some documents were last reviewed around 9 to 12 December (GDD, animation bible, audio design, risk register). `docs/status.md` still carries M1 to M3 detail.
- No `CLAUDE.md`, so each session depends on memory and on this file.
- Long soak test (90-minute match, then 30 minutes of menus) never run.
- Before any release: source pages of the user's two sound files (drums, indoor crowd) and a trademark check of the club names.

## 6. Suggested way to start

A proposal, not something the user has approved step by step.

1. Check that the state in §3 still holds: `git status`, targeted tests, start the game.
2. Audit before changing: play each mode, look at the pictures up close, review the code, and compare with the master prompt. Write findings to the backlog with evidence and priority.
3. Show the user a short ranked list in Arabic. Ask one question: may the simulation, AI and controls be changed for these fixes? That is what B-019, B-020 and B-025 depend on. Fixes outside those systems need no such answer.
4. Fix in small parts, each tested and pushed. Animation in open play (B-021, B-023) is probably the largest gain in visible quality, and it can be done without touching the simulation.
5. Workflow: a short `CLAUDE.md`, a faster check for everyday work, a backup of the ignored asset folders, shorter status and fresher documents.
6. Then the M6 plan.

Ask the user to play the M5 build early. That feedback is missing entirely.

## 7. Working on this PC

- Low-end laptop: i5-1334U, Iris Xe, 16 GB. Frame rates move with its temperature. To compare two versions, build both and run them in turn (Performance Budget §4.4 shows how).
- **Do not edit C# while a Unity build or `run-tests.ps1` runs.** Close the Unity editor before a batch build.
- Builds always change `GraphicsSettings.asset`, `QualitySettings.asset`, `Match.unity` and `Shell.unity`. Do not commit those. `captures/m4/match/*` and `captures/m4/unity/*` also show as changed; leave them.
- Write long scripts to a file and run them; very long shell commands get refused. Scripts from PowerShell: `powershell -ExecutionPolicy Bypass -File <script>`.
- The .NET output is in French ("Réussi", "Échoué").
- Text files mix CRLF and LF: keep what a file has. In `ar.json` keep the `\u2066`, `\u2069` and `\u00a0` escapes.
- Every text key must exist in both languages with the same placeholders. Every visible screen is audited in both languages at 100 % and 150 % text.
- Golden hashes in `data/tests` must not change unless the simulation is changed on purpose. A changed draw or random generator also breaks saved competitions (TDD §8).
- `functest.hadafreplay` never replays to a match: that test moves the ball by hand. M2 recordings stopped matching when M3 replaced the AI.
- In player tests, a virtual generic pad opens the controller setup a moment after kick-off and takes the first Esc.

Commands (from the project folder):

| Purpose | Command |
|---|---|
| Some .NET tests | `bash tools/dev/test-some.sh "FullyQualifiedName~SaveTests"` |
| All .NET and EditMode tests | `powershell -ExecutionPolicy Bypass -File tools/ci/run-tests.ps1` |
| Build the player and test one part of the menus | `powershell -ExecutionPolicy Bypass -File tools/ci/run-shell.ps1 -Part settings` (also `saves`, `credits`, `menus`, `pens`, `training`) |
| Everything | `bash tools/dev/full-check.sh` (rewritten from the last session's script; only its syntax was checked) |
| Several pictures on one sheet | `python tools/dev/contact-sheet.py out.png 2 0,0,1,1 a.png b.png` (columns, then the crop as fractions) |

## 8. First message for the new chat

> Read `docs/HANDOVER.md` completely, then `docs/status.md` and sections 2, 11 and 12 of `docs/master-prompt.md`. Reply to me in Arabic. Check the real state of the project, then audit the game, the code, the tests and our workflow. Show me a short list of what you found, most important first, with evidence. Then improve the quality and fix the problems part by part, testing each one. Ask me before you change the simulation, the AI, the physics or the controls.
