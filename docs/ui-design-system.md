# UI/UX Design System (draft)

Version 0.1 · Last reviewed 2026-12-09

The tokens and rules are drafted in M1; components and screens are built in M5. The colours come from the [Art Bible](art-bible.md) §3, and the RTL rules from the [Localisation Guide](localisation-guide.md).

## 1. Tokens

| Group | Tokens |
|---|---|
| Colour | `bg` #0F1B2D, `panel` #16263D, `accent` #2BD67B, `warn` #FFB23F, `neg` #FF5A5F, `text` #F2F5F8, `text-dim` #A9B4C2 |
| Spacing (px at 1080p) | 4, 8, 12, 16, 24, 32, 48 |
| Type scale (px at 1080p) | 14 caption, 18 body, 22 label, 28 title, 40 headline, 64 display |
| Font | IBM Plex Sans Arabic Regular and Bold for both scripts |
| Radius | 6 px, plus the notched corner on primary tiles |
| Motion | 120 ms for focus changes, 200 ms for panel transitions; ease-out; respects the reduce-motion setting |

UI scales with the screen height from 720 to 2160, so the 1080p values are the reference.

## 2. Rules

1. **Dark base, one accent per context.** The primary action is always the largest, brightest tile (Reference Index §4.1).
2. **Focus is always visible:** a 3 px `accent` outline plus 1.04 scale. Controller first; mouse and keyboard work everywhere.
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

Each screen also gets a heuristic review against the ten usability heuristics (NN/g, applied to games).
