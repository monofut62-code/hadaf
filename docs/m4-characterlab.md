# M4: first player in Unity (CharacterLab)

Date: 2026-12-14. Unity 6000.6.12f1, URP. Status: imported and tested in a separate lab; in the match behind `-characters ref` since T7 (off by default).

## What was done

1. **Staging (local only).**
   - `tools/unity/m4_stage_characterlab.py` copies these into `game/Assets/HadafLocal/M4Player/`, which is git-ignored like `third_party/m4`:
     - the player FBX and its textures;
     - the skin and eye textures;
     - the 8 kit textures;
     - Y Bot;
     - 26 clips: 11 single clips plus 15 from the Soccer Game Pack zip, read without unpacking it.
   - Every copy is checked against `third_party/m4/SHA256SUMS`, and a `staging_manifest.json` is written.
   - The originals are untouched.
2. **Import setup.**
   - Run as `-executeMethod Hadaf.EditorTools.CharacterLabSetup.Setup` (`game/Assets/Hadaf/Editor/CharacterLab/CharacterLabSetup.cs`). It only touches files in `Assets/HadafLocal`.
   - **Textures:**
     - normal maps are imported as normal maps;
     - rough and metal maps are linear;
     - size stays at 4096, with no reduction before the quality/performance comparison.
   - **Kit metallic/smoothness maps:** URP Lit reads metallic from R and smoothness from A. So `Kit_1001_MetalSmooth.png` and `Kit_1002_MetalSmooth.png` are generated as metal → R and (1 − rough) → A.
   - **Materials:** six URP Lit materials (Skin, Eyes, Shirt, ShortsSocks, Boots, Hair), remapped onto the FBX's six slots.
   - **Avatars:**
     - the player: Humanoid, avatar created from the model;
     - Y Bot: Humanoid, avatar created from the model;
     - all 26 clips: Humanoid, avatar copied from Y Bot, so there is one humanoid definition for every clip.
   - **Root motion** (correction to the plan's wording "bake XZ into pose"):
     - rotation and height are baked into the pose (`lockRootRotation`, `lockRootHeightY`, original orientation and Y);
     - horizontal travel is **left on the root** and discarded at runtime (`applyRootMotion = false`).
     - Baking XZ into the pose would make looping clips drift away from the simulation position. With this setting, the simulation stays the only owner of the position.
   - **Loop time** is on for the 10 locomotion and idle clips.
   - **Lab scene:** `Assets/HadafLocal/M4Player/CharacterLab.unity` (local). It holds one player at rest plus one copy per clip, each played by `Hadaf.Animation.LabClipPlayer`.
     - That component is a small PlayableGraph player with root motion discarded. It reads nothing from the simulation and writes nothing back.
3. **Tests T1–T6.**
   - Run as `-executeMethod Hadaf.EditorTools.CharacterLabTests.RunAll` (`CharacterLabTests.cs`), or the whole chain with `tools/ci/run-characterlab.ps1`.
   - Output: `captures/m4/unity/characterlab_report.json`, `characterlab_sheet.png` and `characterlab_footlock.png`. One run takes 50 s.

## Results (measured, run of 2026-12-14)

| Test | Result | Value |
|---|---|---|
| T1 Humanoid avatar | **PASS** | Player avatar valid and human, 15/15 required bones mapped, 6 finger bones. Y Bot avatar valid. 26/26 clips are humanoid motion. |
| T2 Scale / ground / facing | **PASS** | Height 1.7935 m (Blender 1.7935). Lowest vertex y = 0.0000. Faces +Z. Hips 0.955 m. Rest pose is the T-pose (upper arm 2.0° from horizontal). 56,264 tris, 32,513 vertices after import, 6 sub-meshes, 65 bones, 10,137 kit outer-layer vertices tagged. |
| T3 Clip sweep | **PASS** | 26 clips at 30 fps. No NaN. Largest bone length change 0.001% (limit 1%). |
| T4 Skin through kit | Measured, no threshold | Rest: 32 skin vertices in front of the kit's outer layer (Blender rest: 46). Per-clip values are in the table below. |
| T5 Triangle area | Measured, no threshold | Collapsed (< 25% of rest area): skin 0.20–0.72%, kit 0.32–3.46%. Worst: the goalkeeper dive (kit) and the tackle (skin). |
| T6 Foot sliding | **PASS** with the foot lock (since the 2nd run of 2026-12-14) | Planted-foot slide median 0.000 m/s on all 8 locomotion clips. IK correction p95 between 0.03 and 0.16 m. See below. |

### T3, T4 and T5 per clip

- **Skin in front of kit:** skin vertices lying in front of the kit's outer surface, within 2 cm of it. Measured on every third frame. Same measure as the Blender build.
- **Collapsed:** triangle area below 25% of rest.
- **Min foot y:** the lowest ankle or toe joint, not the sole. Negative values in the dives, the trip and the tackle are the clip lying on the ground.

| Clip | Length s | Loop | Bone len dev % | Min foot y m | Skin in front of kit (max / mean) | Skin tris collapsed % | Kit tris collapsed % |
|---|---:|:-:|---:|---:|---:|---:|---:|
| Chip | 1.67 | - | 0.001 | 0.007 | 143 / 88 | 0.41 | 1.22 |
| Dribble | 1.73 | yes | 0.001 | 0.003 | 513 / 210 | 0.39 | 0.64 |
| Getting Up | 2.70 | - | 0.000 | 0.049 | 232 / 88 | 0.54 | 1.65 |
| goalkeeper catch | 2.07 | - | 0.000 | 0.056 | 184 / 94 | 0.47 | 1.59 |
| goalkeeper diving save (2) | 3.23 | - | 0.000 | -0.046 | 404 / 136 | 0.61 | 1.99 |
| goalkeeper diving save | 3.40 | - | 0.001 | -0.070 | 324 / 101 | 0.67 | 3.46 |
| goalkeeper idle | 4.63 | yes | 0.000 | 0.068 | 56 / 48 | 0.29 | 1.35 |
| jog backward | 0.80 | yes | 0.000 | 0.010 | 90 / 73 | 0.28 | 0.54 |
| jog forward | 0.83 | yes | 0.000 | 0.016 | 81 / 66 | 0.28 | 0.52 |
| jog strafe left | 0.70 | yes | 0.000 | 0.033 | 128 / 74 | 0.21 | 0.32 |
| jog strafe right | 0.73 | yes | 0.000 | 0.015 | 107 / 55 | 0.32 | 0.36 |
| offensive idle | 10.50 | yes | 0.000 | 0.025 | 108 / 54 | 0.33 | 0.70 |
| Run To Stop | 0.90 | - | 0.000 | 0.019 | 249 / 94 | 0.51 | 1.29 |
| Soccer Header | 2.37 | - | 0.000 | 0.025 | 77 / 51 | 0.37 | 1.14 |
| Soccer Pass | 1.60 | - | 0.000 | 0.018 | 282 / 70 | 0.40 | 0.86 |
| soccer penalty kick | 1.50 | - | 0.000 | 0.018 | 125 / 74 | 0.31 | 0.77 |
| soccer tackle | 2.73 | - | 0.001 | -0.016 | 793 / 202 | 0.72 | 2.27 |
| soccer trip | 1.53 | - | 0.000 | -0.104 | 344 / 140 | 0.58 | 1.74 |
| Sprint | 0.53 | yes | 0.000 | -0.018 | 168 / 114 | 0.51 | 1.06 |
| Standard Run | 0.73 | yes | 0.000 | -0.010 | 511 / 144 | 0.46 | 1.59 |
| Standing Turn 90 Right | 1.10 | - | 0.000 | 0.026 | 56 / 50 | 0.24 | 0.53 |
| Standing Turn Left 90 | 1.77 | - | 0.000 | 0.037 | 59 / 52 | 0.20 | 0.54 |
| standing up | 1.67 | - | 0.000 | -0.048 | 212 / 137 | 0.45 | 1.70 |
| strike foward jog | 1.30 | - | 0.000 | 0.015 | 784 / 216 | 0.38 | 1.25 |
| throw in | 2.77 | - | 0.000 | -0.021 | 102 / 56 | 0.38 | 0.79 |
| Walking | 1.03 | yes | 0.000 | -0.015 | 422 / 250 | 0.33 | 0.37 |

**Reading T4:**
- It counts candidates, not confirmed visible holes.
- The calm clips (idles, turns, jogs) stay near rest: 48–74 on average against 32 at rest.
- The large values come from deep leg and hip bends: tackle, strike, Dribble, Standard Run, Walking. This matches the Blender pose tests, where shorts fold into the thigh under linear skinning.
- Where those vertices actually show on screen has **not** been checked frame by frame yet. The contact sheet (24 frames) shows no obvious hole.

### T6 foot sliding

**First run (no IK): failed.** Planted ankle slide went from 0.10 (walking) to 1.59 m/s (sprint). On Y Bot, the skeleton the clips were made for, the same measure gave 0.08 to 0.44.

**Cause (measured, not assumed).**
- Both bodies travel exactly the same distance per cycle, because they have the same `humanScale` (1.035).
- But in the run and the sprint, the player's planted foot keeps moving **forward** during contact. The median is +0.44 and +1.20 m/s, against +0.13 and +0.29 on Y Bot. So the player's foot sweeps back more slowly than the body travels.
- The player's leg proportions differ from Y Bot's:

  | | Player | Y Bot |
  |---|---:|---:|
  | Ankle height | 0.074 m | 0.105 m |
  | Hip to ankle | 0.878 m | 0.826 m |
  | Knee bend at rest | ≈ 7.6° | ≈ 2° |
  | Feet outside the hip joints | 2.8 cm | 0 |

- None of these is a wrong joint. They are the CMU body's real proportions, so the Blender build was **not** changed. The fix sits in the presentation layer, which is the usual place for it.

**Fix, in two parts (presentation only, `Hadaf.Animation`).**
1. **The player's own ground speed per clip:** the clip speed minus the median forward creep of the planted foot, measured on the player. The animation layer will play a clip at `sim speed / ground speed`, not `sim speed / clip.averageSpeed`.
   - Sprint: 3.96 m/s on the player against 5.92 for the clip.
   - Standard Run: 3.46 against 4.24.
   - Walk and jogs: within ±0.3.
2. **`FootLock`** (`game/Assets/Hadaf/Animation/FootLock.cs`), applied after the pose is evaluated:
   - **What is pinned:** the contact point, which is the ankle or the toes, whichever is lower relative to its rest height. The toes matter for forefoot strikes in the sprint.
   - **When it locks:** contact within 3.5 cm of rest height, and moving slower than 2.5 m/s.
   - **How it holds:** an analytic two-bone IK on thigh, shin and foot pins the foot on the ground plane. Heights follow the animation, and the foot keeps its animated rotation.
   - **When it releases:** only when the foot lifts 6 cm. If the animated foot gets more than 25 cm from the pin, the pin is **dragged** along so that it never lags further. The foot then slides slowly, only by the excess, instead of snapping back.
   - **Blending:** no blend-in, because the pin starts exactly at the contact point and locking makes no jump. 0.10 s blend-out after lift.
   - **Lock speed:** the 2.5 m/s limit is multiplied by the playback rate when the gait plays faster than the clip (match speeds).
   - These three points were changed during T7, after measuring the match (see "T7" below). The lab grid that follows chose the first version (15 cm release, 0.04 s blend-in).
   - **Heel–toe roll:** when contact rolls from heel to toes, the correction carries over, so there is no jump.
   - It never touches the simulation or the character's root.

**How the parameters were chosen.** Grid run on 2026-12-14:

| Drift limit m | Lock speed m/s | Result |
|---:|---:|---|
| 0.08 | none | Run and sprint fail (0.90 and 1.28) |
| 0.12 | none | Sprint fails (0.35) |
| 0.15 | none | All pass, walking correction p95 0.158 |
| 0.18 | none | All pass |
| 0.25 | none | All pass, walking correction p95 0.209 |
| 0.25 | 1.2 | Sprint fails (0.88) |
| **0.15** | **2.5** | **All pass, smallest corrections. Kept for the lab; replaced in T7 (below).** |

**Measure (second run).**
- **Runtime model:** the clip's travel is removed (root motion discarded), the character moves at the player's ground speed, over two cycles at 60 fps.
- **Slide:** the speed of the contact point (ankle or toes) while within 2 cm of its rest height, always on the same joint in both frames.
- **Raw columns:** the clip with its own travel kept, on the player and on Y Bot, so a perfectly planted foot reads 0.
- **IK correction:** how far the IK moved the ankle from the animated pose.
- **Out of reach:** frames where the pin could not be reached and the leg stopped at 99.5% of full length.

Re-run with the final T7 settings (25 cm drag, no blend-in, release on lift only). T6 still passes on all 8 clips. The only notable change is the walking correction, which grew from 0.18 to 0.28 m max. On the side-view sheet it still reads as a natural stance.

| Clip | Clip speed | Player ground speed | Raw player | Raw Y Bot | In place, no lock | **Foot lock** median / p95 | IK correction p95 / max m | Out of reach frames |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Dribble | 2.68 | 2.42 | 0.41 | 0.27 | 0.24 | **0.000** / 0.00 | 0.072 / 0.087 | 0 |
| jog backward | 2.28 | 2.02 | 0.34 | 0.21 | 0.21 | **0.000** / 0.00 | 0.071 / 0.118 | 0 |
| jog forward | 2.48 | 2.42 | 0.18 | 0.22 | 0.19 | **0.000** / 0.00 | 0.029 / 0.030 | 0 |
| jog strafe left | 2.89 | 2.92 | 0.22 | 0.09 | 0.18 | **0.000** / 0.00 | 0.112 / 0.123 | 3 |
| jog strafe right | 2.30 | 2.37 | 0.25 | 0.29 | 0.17 | **0.000** / 0.06 | 0.126 / 0.161 | 4 |
| Sprint | 5.92 | 3.96 | 2.13 | 0.37 | 1.08 | **0.000** / 0.00 | 0.105 / 0.108 | 0 |
| Standard Run | 4.24 | 3.46 | 1.25 | 0.23 | 1.08 | **0.000** / 0.00 | 0.121 / 0.134 | 0 |
| Walking | 1.71 | 1.78 | 0.16 | 0.08 | 0.11 | **0.000** / 0.00 | 0.250 / 0.284 | 0 |

**Visual check.** `captures/m4/unity/characterlab_footlock.png` shows walking, run and sprint from the side, 6 frames each, foot lock on, over a ground plane. In every frame:
- no knee is over-straightened;
- no leg is broken;
- the planted feet sit on the ground.

**Limits.**
- **The slide is zero while a foot is locked, by design.** The quality cost shows instead as the IK correction, up to 0.18 m in walking. On the contact sheet it reads as a natural stance.
- **Ground speed vs the simulation's sprint.** The player's own sprint ground speed (3.96 m/s) is well below the simulation's sprint range (`LocomotionModel` 6.8–9.6 m/s). At top speed the clip would play at about 2.4×. This has to be judged when the animation layer drives the match (T7). Faster sprint clips, or a stride-scaling step, may be needed.
- **Driven by the match since T7.** The ground speeds are stored in `CharacterSet` at setup, and `FootLock` runs in `CharacterAnimator` (see T7).

## T7: the reference character in the match (`-characters ref`)

Date: 2026-12-14. Status: **done**. The flag is off by default, and capsules stay the default.

### How it is built

- **`CharacterSet`** (`Hadaf.Animation`): the model plus the locomotion clips, each with its ground speed measured on this model (the same measure as T6).
  - Forward clips: offensive idle, Walking 1.78, jog forward 2.42, Standard Run 3.46, Sprint 3.96 m/s.
  - Other directions: jog backward 2.02, strafe left 2.92, strafe right 2.37 m/s.
  - `CharacterLabSetup` writes it to `Assets/HadafLocal/M4Player/Resources/HadafCharacterRef.asset`. That folder is local and git-ignored, so `main` stays buildable without the third-party assets.
- **`MatchView`:** with `-characters ref` it loads the set.
  - If the set is missing, it logs `HADAF_CHARACTERS ... missing ... using capsules` and draws capsules.
  - It reads only what it read before (position, velocity, heading) and writes nothing back to the simulation.
- **`CharacterAnimator`** (`Hadaf.Animation`): one PlayableGraph per player, evaluated manually.
  - **Forward speed:** the two clips around the speed are blended so the feet match the body. Above the sprint clip (3.96 m/s) the playback rate rises, capped at 2.5×.
  - **Other directions:** backward and strafe are chosen from the direction of travel against the facing, with a 0.2 s cross-fade.
  - **Phase:** all moving clips share one gait phase.
  - **Foot lock:** runs after each evaluation.
  - **Time is game time.** `MatchView` passes the simulation time elapsed since the last frame. The first version used `Time.deltaTime`, and in autoplay (faster than real time) the gait fell far behind the body. The in-match check measured a median slide of 2.5 m/s before this fix.
- **`CharacterCheck`** (`Hadaf.DebugTools`, `-charcheck <report>`): an in-match measurement for all 22 players.
  - Planted-foot slide, using the contact point and the same joint in both frames.
  - Lock share, releases and drags.
  - Speed, and how often the playback rate hits its cap.
  - `-charshot <png>` adds 6 side close-ups of the fastest player, spaced by game time.
- **Reproduce:** `tools/ci/run-match-characters.ps1`.

### Results (whole match: 2 × 60 s, autoplay bot, 22 players)

| Check | Result |
|---|---|
| Match with characters | Completed: 7,200 ticks, log `HADAF_CHARACTERS mode=ref model=Hadaf_Player_Ref clips=8`. Player build 216.7 MB, against 102.5 MB with capsules only. The difference is the 4K textures and the clips, not yet optimised. |
| Simulation untouched | The recording made **with characters** replays headless with every tick's hash identical: `mismatches=0`, `result=MATCH`, final `838d01a8b1df60d1`. Same result replayed with capsules and with characters. |
| Existing checks (capsules, the default) | `tools/ci/run-match.ps1`: functest PASS, autoplay done, replay MATCH, padtest PASS. |
| Test suites | Simulation 173 passed, 0 failed. Unity EditMode 14 passed, 0 failed. CharacterLab T1–T6 pass. |
| Foot slide in the match (moving) | **Median 0.000 m/s.** p90 2.54, p95 3.87, p99 5.88 m/s (84,294 planted samples). Feet locked 53% of the time. 10,812 lift releases; 24,418 frames where the pin was dragged at the 25 cm limit. |
| Speeds in the match | Median 4.73, p90 7.12, max 8.96 m/s. Players move 99.9% of the time. The 2.5× rate cap was never reached. |
| Visual | `captures/m4/match/match_ref.png` (broadcast camera). `charshot.png`: one stride at 8.5 m/s, playback rate 2.15, natural poses. |

**Foot-lock tuning in the match** (40 s match, same seed). The in-match measure drove each change; each row is cumulative:

| Change | Moving slide median | p90 |
|---|---:|---:|
| First version (`Time.deltaTime`) | 4.34 | 11.35 |
| Game time | 0.388 | 4.36 |
| Lock speed × playback rate | 0.272 | 3.44 |
| Drift limit 0.25 m (release) | 0.000 | 3.29 |
| No blend-in, drag the pin instead of releasing | 0.000 | 2.73 |

**What the tail is.** Most of the p90–p99 tail comes from sprint speeds:
- The sprint clip covers only 3.96 m/s on this body.
- Match speeds run up to 9 m/s, so it plays at 1.3–2.3×.
- Its in-place foot is not still even at its own ground speed (1.08 m/s before the lock, T6).
- So the pin is dragged during the stance.

A better fix needs content, not more tuning: faster sprint clips, or stride scaling (lengthening the step at high speed). This was already flagged at T6.

**One unexplained early exit.** One autoplay run closed by itself after 17 s (554 ticks), with no error in the log. The next run, with identical arguments, completed. The cause was not found, and it did not happen in the other 6 runs. Its recording, cut short, still replayed `MATCH`.

**Not in T7:**
- Team colours (both teams wear the same kit; T8).
- Action clips (kick, pass, tackle, header, goalkeeper; the clips are imported but not yet driven).
- The 25-character benchmark C0 vs C1.

## T8: team kits and numbers

Date: 2026-12-14. Status: **done** (front numbers and the referee are not included).

**Original kit design (`KitDesign`, editor).** Kit masks are drawn from the player's own mesh, not from the third-party kit picture. Each kit texel is classified by the body part it lies on (bone weights, bind-pose position, normal):

| Tile | Region | Colour |
|---|---|---|
| Shirt | Collar | Trim |
| Shirt | Cuffs (last 3.5 cm of the sleeve) | Trim |
| Shirt | Side panels (outer 3.5 cm of the torso outline, side-facing only) | Trim |
| Shirt | Everything else | Primary |
| Shirt | Pattern on the torso (M5 P3): mask G = across, B = up; stripes, hoops, halves, sash or band from `clubs.json` | Second |
| Shorts | Hem, outer side stripes | Trim |
| Shorts | Body | Shorts colour |
| Socks | Socks | Socks colour |
| Socks | Band at the sock top | Trim |
| Shorts (waistband) | Part hidden under the shirt | Shirt colour |

- **Problems found up close and fixed:**
  - (M5 P3) The shorts' waistband came through the shirt in motion, which patterned kits made visible. `KitDesign` writes a copy of the body mesh (`Kit_Body.asset`, local) with the waistband up to 12 mm further in.
  - Side panels drawn from the normal alone were patchy (cloth wrinkles). They now use the smoothed body outline per 1 cm band.
  - The shirt has an inner layer sharing the outer layer's UVs. Only the outer faces are drawn (5,063 of 12,666 faces skipped).
  - The shorts' waistband poked through the shirt while running, which showed as broken patches on the lower back. It is now painted in the shirt colour.
  - The third-party shirt's normal and smoothness maps carry the printed wolf graphic, which showed on the keeper's kit. They are replaced by an original fine-knit detail normal and a constant smoothness.
- **Match:**
  - Each kit (home, away, two keepers) is baked once at start: 8 textures in 82–96 ms each, compressed to DXT, with no CPU copy kept.
  - One material per kit and slot, shared by every player wearing that kit.
- **Back numbers:**
  - Original stroke font drawn in code into one digit atlas.
  - A 105-vertex mesh projected onto the back of the shirt 5 mm out, skinned with the weights of the shirt under it, so it bends with the shirt.
  - One alpha-tested material per kit, in the trim colour.
  - Numbers: keeper 1, outfield 2–11 by formation slot.
- **Close-up check (`-closeups <png>`):**
  - Sheet: `captures/m4/look/closeups.png`.
  - Six views: home back and front, away player, keeper, ball, grass at eye height.
  - Clean in every view after the fixes above.
- **Checks:**
  - Whole match with characters (2 × 60 s): replay `MATCH` with capsules and with characters, final `807a86d36d40996e`.
  - `run-match.ps1`: PASS.
  - Simulation 173 and EditMode 14 passed, 0 failed.
  - CharacterLab T1–T6: 0 failures.
- **Performance** (benchmark player, 22 characters, medium quality, 1920×1080 windowed, 3 runs × 20 s, mains power):
  - Average 118.4 / 116.2 / 115.6 FPS (median 116.2).
  - 1% low 78.9 / 63.1 / 80.0.
  - GPU 6.2–7.0 ms.
  - The single medium run before the kits gave 112.3 FPS, so the kits cost nothing measurable.
- **Not included in this step:** numbers on the front and on the shorts, player names, and a referee figure. They were added in the next step, below.

### Front numbers, shorts numbers, names and the referee

- **One markings mesh per player, one draw call per material:**
  - 26 glyph slots: back number, chest number, shorts number (two-digit or centred one-digit), and the name in 8 or 9 slots (by name length).
  - Each slot is a 4 × 6 grid projected onto the kit and skinned like it.
  - Submesh 0 is on the shirt and uses the trim colour.
  - Submesh 1 is on the shorts. Its colour is the trim or the shirt colour, whichever contrasts more with the shorts.
- **Font:** the original stroke font now has A–Z, in one atlas of 37 glyphs.
- **Names:** fictional surnames added to `data/loc/en.json` and `ar.json` (`player.atlas.01`…`player.wadi.11`). `MatchDirector` passes them to `MatchView.ShirtName`. The shirt prints the English form in capitals. The benchmark has no names: its slots stay blank, at the same cost.
- **Numbers:** the squad numbers from the team data.
- **Referee:**
  - The simulation already moves the referee (`MatchSimulation.RefereePos`). `MatchView` only draws it.
  - Same model and animation, in an original referee kit (charcoal, gold trim, no markings).
  - It faces the ball (turning at most 300°/s); the gait follows its travel, so it walks, runs, backpedals or side-steps.
  - Shown only with `-characters ref`; the capsule view is unchanged.
- **Close-ups:** `captures/m4/look/closeups.png`.
  - Seen and readable: names (SAMIRI, ZOUBARI, RAHMOUL), back and chest numbers, and the keeper's shorts number.
- **Checks:**
  - Whole match: replay `MATCH` with capsules and with characters, final `0c02f286436b73ee`.
  - `run-match.ps1`: PASS.
  - Simulation 173 and EditMode 14 passed, 0 failed.
- **Performance:**
  - A first 3-run measurement ran **on battery** (96–109 FPS). It is not comparable and was replaced.
  - **Measured again on mains** (same settings: 22 characters + referee, medium, 1920×1080 windowed, 3 × 20 s):

    | Run | Average FPS | p95 frame ms | 1% low FPS | GPU ms |
    |---|---:|---:|---:|---:|
    | 1 | 118.2 | 10.05 | 91.8 | 6.66 |
    | 2 | 113.9 | 10.13 | 91.8 | 7.09 |
    | 3 | 113.8 | 10.41 | 88.2 | 7.09 |

  - Median 113.9 FPS, against 116.2 before the markings and the referee: about 2%, within run-to-run noise. The 1% lows are better (88–92 against 63–80).
- **Shorts number moved** from 0.80 m to 0.72 m. At 0.80 m it sat near the waistband and the hands hid it while running. Now it reads on the thigh: checked on a running home player ("2") and on the keeper ("1"). The replay still gives `MATCH`.

## Ball and pitch (procedural, original)

- **Pitch:**
  - Natural greens.
  - Three scales of colour variation (large patches, metre scale, fine), visible from the broadcast camera.
  - Worn, dry turf in both goalmouths and around the centre spot, broken up by noise.
  - A tiling grass detail map for close views (URP Lit detail, `_DETAIL_MULX2`).
- **Ball:**
  - Original 32-panel design.
  - Rolls along its travel on the ground and keeps its spin in the air (presentation only).
- **Checked up close** in `captures/m4/look/closeups.png` (ball, grass at eye height) and from the broadcast camera (`captures/m4/look/broadcast.png`).
- **Not used yet:** the CC0 ambientCG grass (D1) and the Fab ball (C1). Each needs your approval to download and import.

## Lighting and quality presets (first pass)

Date: 2026-12-14. `LookSettings` (presentation only) sits on the camera in the match and benchmark scenes.

- **Flags:**
  - `-lighting day|evening|night` sets the sun, the ambient light and the sky colour.
    - Night is one high, cool key light standing in for the floodlights, with a dark sky.
  - `-quality low|medium|high`:

    | Preset | Render scale | Shadows | Anti-aliasing | Post-processing |
    |---|---|---|---|---|
    | Low | 0.75 | 50 m, 1 cascade | none | off |
    | Medium | 1.0 | 80 m, 2 cascades | FXAA | Neutral tonemapping, light bloom |
    | High | 1.0 | 120 m, 4 cascades | MSAA 4× | ACES, bloom |

- **No flag, no change.** The M2 look and the benchmark baseline stay as they were.
- **The project's URP asset is never modified.** The preset changes a copy made at runtime.
- **Renderer:** the renderer asset now references URP's default `PostProcessData`, which post-processing needs.
- **Screenshots:** `captures/m4/look/day.png`, `evening.png`, `night.png` (medium quality, with characters).

**Measured (benchmark player, 22 characters, 1920×1080 windowed, 20 s after 3 s warm-up, one run each, mains power, Iris Xe):**

| Quality | Average FPS | p95 frame ms | 1% low FPS | GPU ms | CPU main ms |
|---|---:|---:|---:|---:|---:|
| No flag (current) | 130.1 | 9.61 | 91.6 | 5.01 | 7.03 |
| Low | 149.0 | 8.54 | 97.4 | 3.72 | 6.43 |
| Medium | 112.3 | 10.79 | 78.6 | 6.61 | 8.13 |
| High | 95.6 | 12.61 | 65.4 | 9.29 | 8.48 |

- **Determinism:** the headless replay matched in all 4 runs.
- **Caution:** these are single runs, not the 3-run median of `run-benchmark.ps1`. They are good for comparing the presets, not as the official benchmark.
- **Not yet:**
  - real floodlight models and lights;
  - a sky (HDRI) for day and evening;
  - automatic preset choice from the hardware;
  - a settings menu (M5).

## Audio (crowd, whistle, ball)

Presentation only (`game/Assets/Hadaf/Audio/`): `MatchAudio` reads the simulation's state and listens to its events; it never writes to either. A recording replays to the same hash with sound on.

- **Crowd: recorded loops mixed by what happens on the pitch** (`tools/unity/m4_stage_audio.py` cuts, loops and loudness-matches them into `HadafLocal/Audio`, kept local like the player assets):
  - a murmur bed (Quendel "Ambience"), always on;
  - a livelier layer (Quendel "Ambience and cheering") and a dense layer (indoor crowd, user-supplied) that rise as the ball nears either goal, and after a shot;
  - the home end's chant (Quendel "Rhythmic cheering") and drums (user-supplied) while the home side has the ball in the opponents' half;
  - the goal roar (Quendel "Strong cheering"; a shorter, quieter one when the away side scores), and a groan after a save or a shot that goes out for a goal kick or corner.
- **Synthesised in code** (`SfxSynth`, original): the referee's pea whistle (short for fouls and offside, long for a card or penalty, two blasts at half time, three at full time, one as kick-offs and free kicks are taken), ball strikes in three strengths and a header, the woodwork's ring, the net, the ball bouncing. Strikes are panned and softened by their distance from the camera.
- Pause lowers everything to 30 %. `-audio off` mutes the game; batch mode has no sound. `-audiorecord file` writes the mix to a WAV for level checks.
- Import: Vorbis, compressed in memory (`Editor/AudioImport.cs`).
- Not used: the Belgrano chant (a real club) and the hilltop recording (distant, with a hum). See `docs/asset-licence-log.md`.
- **Checked (2026-12-15):**
  - The seed-11 recording (2 × 60 s, one goal) replayed in the player with sound on and its mix recorded (`-audiorecord`): replay MATCH, final hash `3574f5cb3edde320` (the same as without sound).
  - Events heard in that match: 128 strikes, 12 whistles, 1 net, 10 bounces, 1 goal roar, 1 groan. Whistles fall where the log puts the yellow card, the goal, half time (two blasts), the second-half kick-off and full time (three blasts).
  - Mix: integrated -16.9 LUFS, peak -0.9 dBFS, no clipped samples. The goal roar is the loudest moment (-11.6 dBFS RMS). The first pass left the strikes buried under the crowd (33 transients more than 6 dB above the bed); after raising them, 63.
  - `tools/ci/run-match.ps1 -SkipBuild` PASS; simulation 173/0, EditMode 14/0.
  - **Cost, on mains, Blender open** (characters, medium, 1920×1080, 20 s): sound on 89.0 / 88.6 / 88.9 average FPS, sound off 88.8 / 89.2. Sound costs nothing measurable. The whole machine ran slower than at the crowd stage (GPU 10.8 ms against 9.2 ms, with sound off too), so these runs do not replace the earlier numbers. The final M4 budget check is to be run with nothing else open.
  - Listening copy (local, not in git): `captures/m4/look/match_audio_seed11.ogg`.

## Problems found and fixed during the run

- **Edit-mode PlayableGraph did not pose the joints.** It moved only the root and left the bones at rest. Shown by a probe on 2026-12-14. The tests use `AnimationClip.SampleAnimation` instead. The lab scene's `LabClipPlayer` runs in Play mode, where the graph works normally.
- **The first contact sheet showed the arms in the T-pose.** In edit mode, `Camera.Render` drew the skinned mesh with stale skinning, even though the bones and `BakeMesh` were correct (checked: arms down in the baked mesh, weights correct). The sheet now draws the baked mesh itself, the same mesh T4 and T5 measure. The first shot is rendered twice to warm up.

## Not done / next

- **T8 (rest):** front numbers, names, referee figure.
- **Benchmark:** 25 characters, C0 (capsules) vs C1.
- **Action clips** in the match (kick, pass, tackle, header, goalkeeper) driven by simulation events.
- **Sprint at the simulation's top speeds:** decide between faster clips and stride scaling (see the T6 limits).
- **Frame-by-frame visual check** of the T4 hot spots (tackle, strike, Walking).

## Re-running

```
python -I tools/unity/m4_stage_characterlab.py          # needs third_party/m4 (local)
powershell -ExecutionPolicy Bypass -File tools/ci/run-characterlab.ps1
```

- Unity must be closed.
- Exit codes: 0 = all criteria met (the current state), 3 = criteria failed, 1 = crash.
- The full suite was checked after this work with `tools/ci/run-tests.ps1`:
  - Simulation: 173 passed, 0 failed.
  - Unity EditMode: 14 passed, 0 failed.
  - Re-run after the foot lock, same result.
- No simulation, physics, control, AI or match file was changed.

### First stadium (stands, roof, tunnel, dugouts, boards)

- **Original, built in code** (`Presentation/Stadium.cs`); no external asset. On by default; `-stadium off` gives the bare pitch.
- **Plan** (offsets from the pitch lines; every ring is the same loop with rounded corners):

  | Part | Offset | Height |
  |---|---|---|
  | Advertising boards (0.9 m) | 3.5 m | ground |
  | Dugouts (8 m each side of the tunnel) and tunnel walkway | 6.5–10 m | 2.0–2.5 m |
  | Front wall | 10 m | 2.5 m |
  | Lower tier: 22 rows (0.8 × 0.42 m) | 10–27.6 m | 2.5–11.7 m |
  | Concourse | 27.6–31.5 m | 11.7 m |
  | Upper tier: 18 rows (0.85 × 0.55 m) | 31.5–46.8 m | 14.5–24.4 m |
  | Roof | 24–50 m | 28–30 m |

- The broadcast camera (24 m high, 28 m behind the near line) sits under the roof edge above the concourse, like a gantry. The far stand fills the top of the frame.
- **Seats:** seat backs in blocks of 16 with aisles, teal (the Hadaf colour). **Tunnel:** a 6 m mouth in the near-side wall with a covered walkway.
- **Boards:** six invented brands (HADAF, ORVANTA, TELVIQ, MIRZALO, KAVENO, ZUREL), lettered with the Hadaf stroke font, 12 m panels. Logged in `docs/asset-licence-log.md`.
- **Cost:** 38,566 triangles in 10 meshes, one per material.
- **Checks:**
  - Close-ups `captures/m4/look/closeups_stadium.png` (far stand, tunnel, corner, boards, view from the top tier, dugout) and broadcast `broadcast.png`, `broadcast_evening.png`, `broadcast_night.png`.
  - A first look found the board text mirrored and the aisles too light (white flecks in the broadcast view). Both fixed and checked again.
  - Replay `MATCH` with capsules and with characters (`141fe0399bf8bb49`), `run-match.ps1` PASS, Simulation 173 and EditMode 14 passed.
- **Performance** (on mains, characters, medium, 1920×1080, 3 × 20 s each):

  | Stadium | Average FPS | 1% low FPS | GPU ms |
  |---|---|---|---|
  | On | 83.3* / 107.5 / 108.2 | 78.8 / 81.5 / 85.7 | 8.56 / 8.60 / 8.60 |
  | Off | 121.4 / 123.0 / 120.0 | 94.6 / 92.1 / 84.1 | 6.52 / 6.53 / 6.61 |

  \* Run 1's average is low while its p95 (10.8 ms) matches the others: a stall, not steady cost.
  - The stadium costs about 2 GPU ms (median 107.5 against 121.4 FPS).
  - Turning off the terraces' shadow casting saved only about 0.2 ms (106.6–109.0 FPS), so the cost is shading the large stand surfaces, not shadows. That change was not kept.
- **Known issue for the next step:** with `-lighting evening` the low sun puts the whole pitch in the stands' shadow (dark pitch). Floodlights, the next step, have to light it.

### Floodlights and sky

- **Sky** (`Presentation/Sky.cs`): original, painted in code onto an unlit dome 500 m out, from 10° below the horizon to the zenith. No skybox asset.
  - Day: blue gradient, fair-weather clouds projected on a flat layer (they thin toward the horizon), sun glow.
  - Evening: warm horizon brightest toward the low sun, pink-lit clouds, deep blue zenith.
  - Night: near-black zenith, stars, the stadium's light haze low on the horizon.
  - The sky's sun is placed where the scene's sun light comes from.
- **Floodlights:** a ring of lamp panels hung below the roof's front edge, one about every 3 m, tilted 50° toward the pitch, in dark housings.
  - Unlit. Switched on (HDR white, caught by the bloom) for evening and night; dull grey by day.
  - A first placement behind the fascia hid them from the pitch; they were moved below its edge and checked again.
- **Lighting** (`LookSettings`): extra directional lights without shadows (URP per-pixel additional lights). The sun stays the main shadow light (`RenderSettings.sun`).
  - Evening: the floodlights (62° high, 0.85) light the pitch. Before this the low sun left the whole pitch in the stands' shadow; now it is lit, with the sun's warm light on the stands.
  - Night: a fill from the opposite side (0.4) adds to the existing key light.
- **Checked by eye:** `broadcast_day|evening|night.png` and `closeups_day|evening|night(_stadium).png` in `captures/m4/look/`.
- **Checks:** replay `MATCH` with capsules and with characters (`141fe0399bf8bb49`, recorded with `-lighting night`), `run-match.ps1` PASS, Simulation 173 and EditMode 14 passed.
- **Performance** (measured again on mains; characters, medium, 1920×1080, 3 × 20 s each). The first measurement went partly on battery and was replaced.

  | Case | Average FPS | GPU ms |
  |---|---|---|
  | Day: sky, lamps off | 106.0 / 105.7 / 105.0 | 8.68–8.74 |
  | Night: sky, lamps on, fill light | 106.4 / 105.1 / 106.0 | 8.89 |
  | Stadium off | 119.4 / 121.2 / 122.8 | 6.54–6.65 |

  The sky and floodlights cost about 0.1–0.3 ms on top of the stadium (105.7 against 107.5 FPS median).

### Crowd

- **Original, painted in code** (`Presentation/Crowd.cs`). Fans sit on the seats, about 78 % of 36,355 (28,508 people).
  - Lower tier 92 %, upper tier 82 % and thinning toward the back, corners 20 % emptier.
  - None in the aisles.
- **Figures:** one alpha-tested quad per person, facing the pitch, cut from an atlas: 24 people × 4 poses.
  - People vary in shirt, skin, hair and cap.
  - Poses: arms down, clapping, arms up, scarf held up.
  - The atlas's mipmaps are built in code with an alpha boost, so the far stands keep their people.
- **Sections:**
  - Behind the left goal: 82 % home colours.
  - Behind the right goal: 80 % away colours.
  - Sides: 55 % home, 25 % away, the rest neutral clothes.
- **Life:** the stands are cut into 30 chunks (10 outline segments × tier), each one mesh and one draw call.
  - Each chunk switches between two idle pose sets every 0.6–1.8 s of game time: people clap, raise an arm, settle.
  - After a goal, the scoring side's fans stand with arms and scarves up for 9 s, and some neutrals clap.
  - The crowd reads only the score (`HomeGoals`, `AwayGoals`); it never touches the simulation. A pose change rewrites only that chunk's UVs.
- **Material:** `Mat_Crowd`, URP Lit with alpha clip. `PlayerBuild` creates it and assigns it in both scenes, so the shader variant ships. `-crowd off` empties the stands.
- **Checked by eye:**
  - `closeups_stadium.png`: the last cell is the crowd up close (faces, hair, caps, clapping).
  - `broadcast.png`.
  - `cheer_stadium.png`: night, with the home goal celebration forced by the debug flag `-crowdcheer`. No goal happened in the 14 s test run.
  - The crowd was first too bright in the broadcast view; it is now darkened to 84 %.
- **Checks:** replay `MATCH` with capsules and with characters (`141fe0399bf8bb49`), `run-match.ps1` PASS, Simulation 173 and EditMode 14 passed.
- **Performance** (on mains, characters, medium, 1920×1080, 3 × 20 s):

  | Crowd | Average FPS | 1% low FPS | GPU ms |
  |---|---|---|---|
  | On | 101.8 / 101.6 / 102.8 | 81.6 / 80.0 / 83.5 | 9.20–9.25 |
  | Off | 107.0 / 106.0 / 105.0 | 83.9 / 81.2 / 81.5 | 8.71–8.91 |

  The crowd costs about 0.4–0.5 GPU ms (median 101.8 against 106.0 FPS).

### Cameras and instant replays

- **Cameras** (`CameraRig/BroadcastCamera.cs`). Presentation only: they read the ball's and players' transforms. Motion is damped in real time, so they also work in pause, slow motion and replays.
  - **Broadcast:** the M2 view, with look-ahead on the ball's travel and damped motion.
  - **Wide (`tele`):** higher, in front of the roof edge; most of the pitch in frame.
  - **Dynamic:** low and close, follows the ball.
  - **End to end:** behind the play, toward the goal the human's team attacks.
  - **Player (`pro`):** behind the controlled player.
  - **Behind the net:** replays only.
- **Switching:** C on the keyboard or the right stick button cycles the cameras, with a banner such as "Camera: Wide" (en/ar). `-camera name` picks the first one.
- **Instant goal replays** (`MatchDirector`, `MatchView`):
  - The view keeps its own state for the last 12 s: per tick, every player's position, heading and velocity, the ball and the referee (about 0.5 MB).
  - The animation is driven by velocity and game time, so playing this state back looks exactly like live play. The simulation is not touched.
  - Two seconds after a goal the match waits and the goal plays twice, with a "Replay" banner (en/ar):
    1. The last 5 s of the move, at real speed, from the dynamic camera.
    2. The finish in slow motion (0.45×), from just behind the net.
  - Esc, Start or Enter skips. Afterwards the match continues from where it waited; nothing is recorded meanwhile.
  - Replays are off in `-verify`, batch mode and the input-driven tests (`functest`, `autoplay`, `padtest`), and with `-noreplays`.
  - They also play when watching a recording (`-replay file` without `-verify`).
- **Recordings:** full-match replay from the recorded input stream already existed (M2). It now gets the camera choice and the goal replays as well.
- **Checked by eye:**
  - `captures/m4/look/cameras.png`: the five cameras (debug flag `-camerashots`).
  - `captures/m4/look/replays.png`: six frames of the replays of the 1-0 goal in a recorded match (seed 11, 2 × 60 s; debug flag `-replayshots`).
  - Fixed after the first look:
    - The wide view looked almost like the broadcast one; it was widened.
    - The behind-the-goal camera sat behind the advertising boards, whose dark backs filled the bottom of the frame. It now stands just behind the net.
- **Checks:**
  - Replay of that recording `MATCH` with capsules and with characters (`3574f5cb3edde320`).
  - `run-match.ps1` PASS (the functional tests run with instant replays off).
  - Simulation 173 and EditMode 14 passed, including the en/ar string tables.
- **Performance** (on mains, characters, medium, 1920×1080, 6 × 20 s): 101.5 / 101.7 / 76.4 / 88.4 / 96.6 / 102.7 FPS.
  - The four runs at about 9.15 GPU ms match the crowd measurement (101.8). The benchmark uses the broadcast camera, so no change was expected.
  - The two slow runs (GPU 9.6–11.1 ms) came while other programs were running (Blender was open). They are kept here but not used as a result.

