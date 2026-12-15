# M4 Looks and feels like football: milestone report

Version 1.0 · Last reviewed 2026-12-15

Status: **closed 2026-12-15 by the user's decision** ("أغلق M4 الآن"), tag `m4`. Criteria 3 and 6 are only partly met. The user chose to close with those gaps carried into the backlog (§3). M3 still awaits the user's review and has no tag.

## 1. Criteria and evidence

| # | Criterion (Roadmap M4) | State | Evidence |
|---|---|---|---|
| 1 | Every third-party asset logged with an eligible licence before use; no real clubs, players, stadiums or leagues | **Met** | `docs/asset-licence-log.md`: Braingapps body (CC BY 4.0), Paradoox kit (Fab Standard), Mixamo clips, Quendel crowd (CC BY 4.0), two user-supplied sound files (licence confirmed by the user). The Belgrano chant was refused because it belongs to a real club. Stadium, brands, sky, crowd, ball, pitch and sound effects are original work. |
| 2 | Skinned players in data-driven original kits; validator passes for every imported asset | **Partly met** | The players, kits, numbers, names and referee pass CharacterLab T1–T6 (`m4-characterlab.md`). There is no general asset validator (Asset Pipeline §5) and no LODs (B-022). |
| 3 | Animation follows the sim; contact frames align with sim contacts within tolerance over a full match | **Partly met** | Locomotion is driven only by sim velocity, and recordings replay to the same hash with characters. Foot lock: slide median 0.000 m/s. **Action clips (kick, pass, tackle, header, keeper) are not driven yet, so contact alignment is not measured** (B-021). |
| 4 | A first stadium, pitch and two lighting presets; three cameras; a goal replay from recorded ticks | **Met** | A stadium with two tiers, a roof, a tunnel, dugouts and fictional boards. A procedural pitch. Three lighting presets (day, evening, night) with a sky and floodlights. A crowd of 28,508. Five cameras. A two-pass instant goal replay from buffered ticks. Captures are in `captures/m4/`. |
| 5 | Event-driven audio for ball, whistle and crowd at the documented loudness target | **Met** | `Hadaf.Audio.MatchAudio`: a crowd mixed by the play, a goal roar, whistles, strikes, woodwork, net and bounces. Mix: −16.9 LUFS, peak −0.9 dBFS, no clipping (seed-11 match). |
| 6 | Performance Budget met on mains in a full-match benchmark (median of 3); replay hashes unchanged by presentation | **Frame rate met; hitches not proven** | Performance Budget §4.3. Medium preset: 80–95 fps average, 1% low 53–78. Low: 118. High: 71. 6 frames over 50 ms in 2 of 13 runs, none in the last 8 minutes. This is the known B-017, now logged per hitch. Replay hashes are unchanged with characters, stadium, crowd, cameras and sound (`3574f5cb3edde320`, seed 11). |
| 7 | Full suite green, no open S1/S2, docs updated | **Met** | Simulation: 173 passed, 0 failed. EditMode: 14 passed. `run-match.ps1`: PASS. No S1/S2. Docs updated: roadmap, status, changelog, backlog, Performance Budget, licence log, `m4-characterlab.md`. |

## 2. What M4 delivered (by commit)

First player built from the delivered assets (`30b6efe` to `a04a946`). The reference character in the match (`890f87a`). Kits, numbers and names (`dfffbad`, `9380774`, `59bd86f`, `e39de7c`). Ball and pitch (`d4e6602`). Lighting and quality presets (`e701dcc`). Stadium (`a4ce9aa`). Floodlights and sky (`1f57473`). Crowd (`d5cc2d1`). Cameras and replays (`7784d5e`). Audio (`0d9fa9e`). Final measurement (`7ff5335`).

## 3. Carried over

- B-017: frames over 50 ms. Run a long benchmark on a cool machine, then read the `HADAF_HITCH` lines.
- B-021: action clips driven by sim events, plus contact-alignment measurement (criterion 3).
- B-022: asset validator and character LODs (criterion 2).
- B-023: sprint at sim top speeds, either faster clips or stride scaling.
- B-024: credits screen with the CC BY notices (Braingapps, Quendel) before any release (M5).
- Not used in M4: the evening broadcast view looks close to day; names in the benchmark harness.
