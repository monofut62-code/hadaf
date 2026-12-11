# Localisation Guide

Version 0.1 · Last reviewed 2026-12-09

Arabic and English ship together from the first build with full right-to-left (RTL) support (GDD §2). **No user-visible string is hard-coded.**

## 1. String tables

- One JSON file per language in `data/loc/`: `en.json`, `ar.json`.
- Shape: `{ "locale": "ar", "direction": "rtl", "strings": { "<key>": "<text>" } }`.
- **Keys** are lowercase, dot-separated, and grouped by screen: `menu.play`, `settings.language`, `hud.score`.
- **Every language has the same key set.** A test fails on a missing key, an extra key, or an empty value.
- **Placeholders** are named, `{home}` or `{minutes}`, never positional, because translators reorder sentences. Every language must use the same placeholder names for a key; a test checks this too.
- A missing key at runtime shows `⟦key⟧`, so it is visible in screenshots and never crashes.

## 2. Mixed-direction text (Unicode BiDi)

- Every placeholder value is wrapped in **First Strong Isolate** U+2068 … **Pop Directional Isolate** U+2069 when it is inserted. A Latin club name, a score or a number then cannot reorder the Arabic sentence around it (risk R13, seen in both engine spikes).
- Translators never type isolates; the formatter adds them.
- Scores are formatted as one isolated unit (`2–1`), so the order stays home–away in both directions.

## 3. Numerals

- Setting `numerals`: `western` (0–9) or `eastern` (Arabic-Indic ٠–٩, U+0660–U+0669). The default is `western` for English and `eastern` for Arabic; the player can change it.
- The setting converts **values inserted through placeholders** (numbers, seasons, scores). Digits written inside table text are left as the translator wrote them, so a label such as "Western (0-9)" stays correct. Keys, data files and saves always store Western digits.

## 4. Layout mirroring (UI Toolkit)

UI Toolkit shapes Arabic and applies BiDi correctly (measured in the spike), but it does **not** mirror layouts. Our helper `RtlMirror` in `Hadaf.UI` does it once per tree when the direction changes:

| Property | LTR | RTL |
|---|---|---|
| `flex-direction` | `row` | `row-reverse` (and the reverse) |
| `-unity-text-align` | left | right (centre unchanged) |
| margin, padding, border width | left ↔ right swapped | |
| absolute `left` / `right` | swapped | |
| elements with the class `no-mirror` | untouched (media controls, pitch diagrams, clocks) | |

Mirroring twice restores the original layout. A test proves this.

## 5. Font

IBM Plex Sans Arabic (Regular and Bold), SIL OFL 1.1. One family covers Arabic and Latin. It is logged in the [Asset Licence Log](asset-licence-log.md). `OFL.txt` ships with the game.

## 6. Code

| Part | Where | Tests |
|---|---|---|
| String tables, formatter, isolates, numerals | `Hadaf.Localisation` (engine-free, `packages/com.hadaf.localisation`) | `sim/Hadaf.Simulation.Tests/LocalisationTests.cs` |
| Layout mirroring | `Hadaf.UI.RtlMirror` | `game/Assets/Hadaf/Tests/EditMode/RtlMirrorTests.cs` |

## 7. Verification

Each screen is captured three ways: English; Arabic; Arabic with Eastern digits. Captures are stored under `captures/` and linked from the milestone report. Each capture is checked for:
- correct mirroring;
- connected letters;
- no reordered numbers or names;
- no clipped text.
