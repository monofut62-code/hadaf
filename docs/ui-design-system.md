# UI/UX Design System

Version 0.2 · Last reviewed 2026-12-15

The tokens and components are built (M5 P1, §5); the screens follow in M5 P2 to P11. The colours come from the [Art Bible](art-bible.md) §3, and the RTL rules from the [Localisation Guide](localisation-guide.md).

## 1. Tokens

| Group | Tokens |
|---|---|
| Colour | `bg` #0F1B2D, `panel` #16263D, `panel-focus` #1A2D48, `accent` #2BD67B, `warn` #FFB23F, `neg` #FF5A5F, `text` #F2F5F8, `text-dim` #A9B4C2 |
| Colour-blind palette | `accent` #5BB8FF, `warn` #FFE066, `neg` #FF9340; the rest unchanged |
| Spacing (px at 1080p) | 4, 8, 12, 16, 24, 32, 48 |
| Type scale (px at 1080p) | 14 caption, 18 body, 22 label, 28 title, 40 headline, 64 display |
| Font | IBM Plex Sans Arabic Regular and Bold for both scripts |
| Radius | 6 px, plus the notched corner on primary tiles |
| Motion | 120 ms for focus changes, 200 ms for panel transitions; ease-out; respects the reduce-motion setting |

UI scales with the screen height from 720 to 2160, so the 1080p values are the reference.

## 2. Rules

1. **Dark base, one accent per context.** The primary action is always the largest, brightest tile (Reference Index §4.1).
2. **Focus is always visible:** a 3 px `accent` outline plus 1.04 scale (1.01 on full-width rows, which would otherwise cover their neighbours). The outline stands 5 px off the control, so it also shows around an accent-coloured one. Controller first; mouse and keyboard work everywhere.
3. **Colour never carries meaning alone.** Changes show ▲/▼ as well as green/red; colour-blind modes swap the palette.
4. **Mirrored comparison bars** for team statistics. They swap sides in RTL, but home stays on the reading-start side.
5. **Button-hint bar** at the bottom of the screen. It follows the last input device.
6. **Contrast** of at least 4.5:1 for body text and 3:1 for large text.

## 3. Screen map (M5)

```
Main menu
├─ Kick-off: team select → match settings → match
├─ Modes: Tournament | League | Training | Penalties | Practice
├─ Career: Manager | Player
├─ Squad and tactics
└─ Settings: graphics | audio | controls | accessibility | language
```

In match: HUD (minimal by default), pause menu, statistics, results.

## 4. Accessibility checklist (based on the Xbox Accessibility Guidelines)

Each screen is checked against:
- text size (minimum 18 px body at 1080p, user scaling up to 150%);
- contrast;
- colour-blind modes;
- full input remapping;
- hold-to-toggle options;
- subtitles for commentary;
- reduce-motion;
- no information carried by sound alone.

State after M5 P9:

| Point | State |
|---|---|
| Text size | Body text 18 px or more at 1080p, up to 150 % in the menus and the match HUD. The 14 px caption size exists but no screen uses it |
| Contrast | Tested for both palettes (`UiKitTests`) |
| Colour-blind palette | Menus and HUD; medals, kicks and switches also differ in shape; kit clash rule (P3) |
| Remapping | Keyboard and standard gamepad in the settings; generic controllers by their setup. The menus keep arrows, Enter, Esc and the pad's usual buttons |
| Hold-to-toggle | Sprint; power of a shot |
| Reduce motion | No transitions in the menus; the goal replay stays on the broadcast camera |
| Subtitles | There is no commentary yet |
| Sound alone | Nothing: whistle and crowd always come with a banner or the score |

Each screen also gets a heuristic review against the ten usability heuristics (NN/g, applied to games).

## 5. Components (`game/Assets/Hadaf/UI/Kit`)

- **Tokens** are in C# (`UiPalette`, `UiContext`), not USS variables. The RTL mirror (`RtlMirror`) works on inline styles, so one source in code keeps both directions in step.
- **`UiContext`** carries the language, palette, text scale, reduce-motion and last input device. A screen is rebuilt when one of them changes.
- **Controls:** `UiButton`, `UiTile`, `UiOption`, `UiToggle`, `UiSlider`, `TabBar`, `UiDialog`, `UiHintBar`, `UiGlyph`. A list is a column of rows, inside a `ScrollView` when it is long.
- **`FocusNav`** moves the focus by position on screen. Devices send it `NavCommand`s, so unmapped generic pads work the same way. `MenuInput` connects the keyboard, standard gamepads and generic controllers (held directions repeat); the mouse works through the panel.
- **Checks:** `UiKitTests` (contrast, focus movement, RTL values, dialogs) and `tools/ci/run-ui-shots.ps1` (pictures in `captures/m5/ui` at 720p, 1280x800, 1080p and 2160p; `UiAudit` looks for cut or overlapping text; mouse events).

## 6. Shell (`game/Assets/Hadaf/Modes/Shell`)

- **`GameFlow`** is the one scene manager: title, menu, loading, playing, paused, results. It takes a `MatchRequest` into the match scene and gives a `MatchResult` back. A match flag on the command line skips it.
- **`MenuHost`** draws a stack of `MenuScreen`s and sends them input. A screen holds only its data and is built again when the language, device or text size changes.
- **Team select** (`TeamSelect.cs`): all choices in one middle column, so up and down reach everything and left and right change values. Kits are drawn from the same pattern function the match bakes (`MatchView.Pattern`), and are never mirrored. Away kits that clash with the home kit are not offered.
- **Match settings** (`MatchSetup.cs`): side, half length (real minutes), difficulty, time of day, camera; kept in `GameFlow.Setup` until the game closes. Only the side-on cameras are offered (B-025).
- **Tournament** (`CompetitionRun.cs`, `CompetitionScreen.cs`, `TournamentScreens.cs`): setup, then one screen with group tables, matches and bracket (tabs; the bracket alone for a cup). Rules are in `Hadaf.Sim.Competition`: tables by points, goal difference, goals scored, the matches between the level clubs, then lots. The matches nobody plays run as full simulations (2 × 15 min) on worker threads: a round of seven took 14 s on this PC in the Mono player, with the menus live. A match left half-way is still to be played.
- **League** (`LeagueScreens.cs`, on the same base screen): setup offers even sizes only, so no club rests (the rules also take odd numbers). Up to ten clubs stand in one table; above that the table is in two halves side by side, so 20 clubs fit at 150 % text without scrolling. The matches page steps through the rounds.
- **Penalty shootout:** the same team and settings screens without halves and camera. In play the score bar counts the kicks and a row of five marks stands under it for each team: a disc for a goal, a cross for a miss, a ring for one to come (shape, not only colour). The hint line gets a panel of its own because the camera is close to the grass.
- **Training:** four tiles with the task, the three medals with the points each needs (filled with a tick when reached, an outline when not: shape, not only colour) and the best score. In play the score bar shows the drill, the points, the time and the ball number; the hint line says how to score; each call flashes with its points. The next gate is a wide amber strip, later ones are thin and pale; the marked teammate stands in an amber ring.
- **Settings** (`SettingsScreen.cs`, `GameOptions.cs`): six pages of rows, the same from the main menu and over a paused match. There is no "apply": a change shows at once and is saved 0.4 s later (window and resolution follow after 0.6 s, so stepping through the list does not switch the display each time). "Reset this page" asks first. A control's row waits for a press; Esc, or five seconds without one, keeps the old control. `MatchHud.SetStyle` builds a live HUD again when text size, palette or digits change.
- **Saves** (`GameSaves.cs`): automatic, with no save button or slots. The main menu shows one line in the warning colour when a save was damaged or could not be written.
- **Credits** (`CreditsScreen.cs`): a button beside the language on the main menu. A scrolling list of cards (`UiCard`: they take the focus only so that the pad can scroll), then one line for our own work.
- **Guards:** the button that closes a menu does not also play the ball; leaving or restarting a match and quitting ask first, with the focus on Cancel.
- **Check:** `tools/ci/run-shell.ps1` plays the whole loop with four devices, audits every screen in both languages at 100 % and 150 % text, and replays the menu match headless. `-Part settings` changes every page through the screen, plays with the new controls, then starts the game a second time and compares.
