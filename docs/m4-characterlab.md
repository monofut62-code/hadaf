# M4: first player in Unity (CharacterLab)

Date: 2026-12-14. Unity 6000.6.12f1, URP. Status: imported and tested in a separate lab. **Not** in the match.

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
   - Output: `captures/m4/unity/characterlab_report.json` and `characterlab_sheet.png`. One run takes 50 s.

## Results (measured, run of 2026-12-14)

| Test | Result | Value |
|---|---|---|
| T1 Humanoid avatar | **PASS** | Player avatar valid and human, 15/15 required bones mapped, 6 finger bones. Y Bot avatar valid. 26/26 clips are humanoid motion. |
| T2 Scale / ground / facing | **PASS** | Height 1.7935 m (Blender 1.7935). Lowest vertex y = 0.0000. Faces +Z. Hips 0.955 m. Rest pose is the T-pose (upper arm 2.0° from horizontal). 56,264 tris, 32,513 vertices after import, 6 sub-meshes, 65 bones, 10,137 kit outer-layer vertices tagged. |
| T3 Clip sweep | **PASS** | 26 clips at 30 fps. No NaN. Largest bone length change 0.001% (limit 1%). |
| T4 Skin through kit | Measured, no threshold | Rest: 32 skin vertices in front of the kit's outer layer (Blender rest: 46). Per-clip values are in the table below. |
| T5 Triangle area | Measured, no threshold | Collapsed (< 25% of rest area): skin 0.20–0.72%, kit 0.32–3.46%. Worst: the goalkeeper dive (kit) and the tackle (skin). |
| T6 Foot sliding | **FAIL** (target < 0.1 m/s) | See below. Walking is 0.105. The run and sprint are clearly worse on the player than on Y Bot. |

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

- **Measure:** horizontal speed of a planted joint, as a median in m/s. A joint counts as planted when it is within 2 cm of its lowest height over the cycle.
- **Sampling:** one cycle at 60 fps, with the clip's own travel kept, so a well-planted foot reads 0.
- **Sampling path:** `AnimationClip.SampleAnimation`, without foot IK.
- **Reference:** the same measure on Y Bot, the skeleton the clips were made for.

| Clip | Speed m/s | Player ankle | Player toes | Y Bot ankle | Y Bot toes |
|---|---:|---:|---:|---:|---:|
| Dribble | 2.49 | 0.24 | 0.40 | 0.28 | 0.22 |
| jog backward | 2.18 | 0.30 | 0.33 | 0.20 | 0.19 |
| jog forward | 2.30 | 0.25 | 0.17 | 0.27 | 0.14 |
| jog strafe left | 2.78 | 0.15 | 0.20 | 0.08 | 0.19 |
| jog strafe right | 2.22 | 0.31 | 0.24 | 0.37 | 0.15 |
| Sprint | 4.89 | 1.59 | 1.73 | 0.44 | 1.00 |
| Standard Run | 3.47 | 0.75 | 1.40 | 0.22 | 0.18 |
| Walking | 1.65 | 0.10 | 0.16 | 0.08 | 0.07 |

**Reading T6:**
- Even Y Bot misses 0.1 m/s with this measure and without IK. The plan's target can only be reached with foot IK or foot locking in the animation layer, which is planned and not built yet.
- For walking and the jogs, the player is close to Y Bot.
- The **run and sprint are 3–4× worse on the player**. This is a retargeting difference at the feet: the player's foot and toe joints sit on the CMU body's pivots, not Y Bot's.
- Next check: compare foot and toe joint placement and the foot length against Y Bot, and fix the joints in the Blender build if they are off.
- A reading of the clips' foot-IK goal curves was tried and then dropped. Their space and scale could not be confirmed, so no number from it is reported.

## Problems found and fixed during the run

- **Edit-mode PlayableGraph did not pose the joints.** It moved only the root and left the bones at rest. Shown by a probe on 2026-12-14. The tests use `AnimationClip.SampleAnimation` instead. The lab scene's `LabClipPlayer` runs in Play mode, where the graph works normally.
- **The first contact sheet showed the arms in the T-pose.** In edit mode, `Camera.Render` drew the skinned mesh with stale skinning, even though the bones and `BakeMesh` were correct (checked: arms down in the baked mesh, weights correct). The sheet now draws the baked mesh itself, the same mesh T4 and T5 measure. The first shot is rendered twice to warm up.

## Not done / next

- **T7:** the player in the match behind `-characters ref`, with the golden hashes checked.
- **T8:** team materials.
- **Benchmark:** 25 characters, C0 (capsules) vs C1.
- **Foot IK / foot locking** in `Hadaf.Animation` (needed for T6).
- **Foot joint placement check** against Y Bot (run and sprint slide).
- **Frame-by-frame visual check** of the T4 hot spots (tackle, strike, Walking).

## Re-running

```
python -I tools/unity/m4_stage_characterlab.py          # needs third_party/m4 (local)
powershell -ExecutionPolicy Bypass -File tools/ci/run-characterlab.ps1
```

- Unity must be closed.
- Exit codes: 0 = all criteria met, 3 = criteria failed (currently T6), 1 = crash.
- The full suite was checked after this work with `tools/ci/run-tests.ps1`:
  - Simulation: 173 passed, 0 failed.
  - Unity EditMode: 14 passed, 0 failed.
- No simulation, physics, control, AI or match file was changed.
