# M5 Game shell: milestone report

Version 1.0 · Last reviewed 2026-12-15

Status: **closed 2026-12-15 by the user's decision** ("كمل وكي تخلص أغلق M5"), tag `m5`. At that point only the automatic tests had played the M5 build; the gaps in §3 are carried over.

## 1. Criteria and evidence

| # | Criterion (Roadmap M5) | State | Evidence |
|---|---|---|---|
| 1 | Every screen by pad, keyboard and mouse; focus visible; no cut or overlapping text in either language | **Met with virtual devices** | `run-shell.ps1` goes from the menu into a match and back with a keyboard, a standard gamepad, a generic controller and the mouse. All screens take the same commands (`FocusNav`), but not every screen was driven by every device. `UiAudit` checks every screen in both languages at 100 % and 150 % text, at 1280×800 and 1920×1080; the pictures were looked at. A real pad has not been tried (B-016). |
| 2 | Exhibition, Tournament (both formats), League, Shootout and Training playable from the menu to a result and back | **Met** | `run-shell.ps1` starts each mode from the main menu: a friendly, a whole cup with extra time and penalties, league rounds (played and simulated), a shootout, four drills. The groups format is drawn, shown and simulated in the player, and its matches run through the same code; no test plays a group match by hand. |
| 3 | Tournament and league rules proven by tests; a full tournament and season headless | **Met** | `CompetitionTests`, `ShootoutTests` (.NET). |
| 4 | Simulation unchanged for existing matches; new entry points deterministic | **Met for M3 and M4** | Golden hashes unchanged. The AI match recordings of tags `m3` and `m4` replay MATCH on today's player. M2's recordings do not, and did not at M4 either: M3 replaced the AI. Those and the functional-test recording (the test moves the ball by hand) end in the same state on the M4 and the M5 player. Shootout and drill recordings replay MATCH. |
| 5 | Settings persist and apply live; remapping; accessibility | **Met** | `run-shell.ps1 -Part settings`: every page, a match with the new controls, a second start of the game. UI Design System §4. |
| 6 | Saves versioned, survive a damaged file, autosave after every competition match | **Met** | `SaveTests`, `SettingsTests`; `run-shell.ps1 -Part saves`: three starts, with the files damaged before the last. |
| 7 | Credits list every logged asset; no real club, player, league or brand | **Met, with one open point** | `CreditsTests` compares the screen's data with the licence log. Club names had a quick web search, not a trademark check. The source pages of the user's two sound files are not recorded yet. Both are needed before a release. |
| 8 | Menus at 60 fps; match opens in 15 s; match no slower than M4 | **Met** | Performance Budget §4.4: menus 507–537 fps; 4.7–7.5 s; M4 and M5 players run in turn give the same frame rate within 1 %. |
| 9 | Full suite green, no open S1/S2, docs updated | **Met** | `docs/metrics/tests-latest.md`; `run-shell` (two sizes), `run-match`, `run-match-characters`, `run-ui-shots`: PASS. |

## 2. What M5 delivered (by commit)

P1 design system (`a98c354`), P2 shell and flow (`e607818`), P3 clubs (`69aeea2`), P4 match settings (`1b3bff6`), P5 tournaments (`2d37982`), P6 leagues (`1589afc`), P7 penalty shootout (`95c181d`), P8 training (`315ccd9`), P9 settings (`9d2dec9`), P10 saves (`e2e0597`), P11 credits, measurements and this report (`99d9cf0`).

Correction: the test run recorded with P8 says 244 .NET tests. Eleven of them were the settings tests of P9, already in the folder but not in that commit.

## 3. Carried over

- B-016: a real pad.
- B-017: frames over 50 ms, still there (1 to 3 in 60 s).
- B-018: the MCP for Unity development tool leaves a small assembly, and Json.NET with it, in the player. Both are in the credits until it is removed.
- B-021 to B-023: action clips in open play, character LODs, sprint clip (from M4).
- B-025: stick directions with the end-to-end cameras (waits for the user).
- Before a release: the source pages of two sound files, a trademark check of the club names.
- The 90-minute match and 30-minute menu soak test.
