# Localisation Guide

Version 0.2 · Last reviewed 2026-12-11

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

- Literal Western digits in an RTL string (not inserted through a placeholder) must be inside an isolate, for example `(⁦0-9⁩)`. `LocalisationTests.LiteralLatinDigitsInRtlTextAreIsolated` enforces this.
- Setting `numerals`: `western` (0–9) or `eastern` (Arabic-Indic ٠–٩, U+0660–U+0669). The default is `western` for English and `eastern` for Arabic; the player can change it.
- The setting converts **values inserted through placeholders** (numbers, seasons, scores). Digits written inside table text are left as the translator wrote them, so a label such as "Western (0-9)" stays correct. The hint lines of a match are the exception: they are converted whole, to agree with the score beside them. Keys, data files and saves always store Western digits.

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

### 7.1 First review: localisation test screen (M1, 2026-12-11)

How the screenshots were made:
- Screen: `game/Assets/Hadaf/UI/LocalisationTestScreen.cs`, built and captured by `tools/ci/run-loc-shots.ps1` in a Windows player at 1920×1080.
- Font: IBM Plex Sans Arabic (OFL).
- Output: `captures/loc/en.png`, `ar.png` and `ar_eastern.png`, plus `layout-report.txt`. The report records the layout resolved after rendering, so the mirroring is evidenced by numbers as well as by eye.

Checked by eye, with zoomed crops, and against the layout report:

| Check | en | ar | ar + Eastern |
|---|---|---|---|
| Mirroring | Top bar, primary button, rows and alignment are left-to-right | Top bar swapped; primary button on the right (x 1436–1856 = the mirror of 64–484); rows reversed; text right-aligned | Same as ar |
| Connected letters | — | All words are joined, including هدف, الإعدادات and أطلس الرياضي | Same |
| Latin name in Arabic (`Crescent League`) | — | Stays left-to-right and whole, in the correct place in the sentence | Same |
| Season `2026/27` and round `12` | Correct | Correct order | ٢٠٢٦/٢٧ and ١٢, in the correct order |
| Clipped text | None | None | None |

Defects and observations from this review:

1. **Defect (fixed):** in Arabic with Western digits, the literal range in `settings.numerals.western` read **(9-0)**. It was not isolated, and Unity's text engine reorders it. The fix isolates the range in `data/loc/ar.json`, and a new test rejects un-isolated literal digits. After the fix the capture reads (0-9); this was checked by a pixel comparison of the two captures.
2. **Observation: score order.** Both captures follow Unicode BiDi for a score inserted as one string ("2–1"):
   - With Western digits, the score reads left to right as 2–1.
   - With Eastern digits, the digits are Arabic numbers and the run reads right to left, so ٢ (home) sits next to the word النتيجة.

   Neither is wrong, but the two styles place the home score on opposite sides. The match HUD (M2) must therefore draw home and away scores as separate elements beside each team name, never as one string. Logged as B-012.
3. **Observation: decimal separator.** With Eastern digits, `12.5` becomes ١٢.٥ with a Latin full stop. The Arabic decimal separator ٫ (U+066B) is more correct typographically. Logged as B-013; it is a polish item, not a reading error.
