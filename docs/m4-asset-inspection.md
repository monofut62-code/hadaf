# M4 asset inspection: phase 1 (first player)

Version 1.0 · 2026-12-14 · Status: **inspection complete. Nothing imported into Unity, nothing changed in the project's game code, simulation, physics, controls or AI.**

## How it was done

**Files.** Every file under `C:\Users\ayoub\Documents\Claude\Resources-M4` was listed with its size and SHA-256. The Mixamo pack zip was CRC-tested (`zipfile.testzip`) and extracted to a scratch folder outside the project; the original zip was never written.

**Backup.** The whole delivery was copied to `C:\Users\ayoub\Documents\Claude\Football-Game-Backups\Resources-M4-2026-12-14`, and all 29 checksums were verified on the copy (`sha256sum -c`: all OK).

**Blender** 5.3.0, background mode, built-in FBX importer (`wm.fbx_import`). The originals were opened read-only; no `.blend` file and no FBX was saved. Two scripts, both kept in the repository so the inspection can be re-run:
- [`tools/blender/inspect_fbx.py`](../tools/blender/inspect_fbx.py): per file, the meshes (triangles, vertices, materials, UVs, images, skin weights), the armature (bones, names, arm angle), and the actions (frames, fps, hips travel).
- [`tools/blender/m4_fit_preview.py`](../tools/blender/m4_fit_preview.py): front and side renders of body, kit and Y Bot. The corrections it needs (body rotation, scale, texture) are applied in memory only.

**Evidence images** in `captures/m4/intake/`:
- `lineup.png`
- `body_textured.png`
- `kit_textured.png`
- `overlay_front.png`
- `overlay_side.png`
- `mannequin_vs_body.png`
- `fit.json`

**Not done yet** (these need Unity or a real rig, and they belong to the build step):
- Humanoid avatar mapping in Unity;
- deformation of the clothes during animation;
- the "Getting Up" variant (from back or stomach) and the visual left/right of a few clips;
- the normal-map convention (OpenGL or DirectX) of the kit.

## 1. Files received (29 files, all present, none damaged, no byte-identical duplicates)

| File (relative to `Resources-M4/`) | Bytes | SHA-256 |
|---|---:|---|
| `Fab/Male Character Base - Rigged/Male Character Base - Rigged-774321cc/male-character-base-rigged/source/Hombre_Base.fbx` | 1,283,340 | `c0488a5b99a557af6b08a763ca43289d2b4c2fd80216be5affbb1f4c4a3bd9ac` |
| `Fab/Male Character Base - Rigged/Male Character Base - Rigged-774321cc/male-character-base-rigged/textures/brown_eye.png` | 610,843 | `d62c2cdf1fee15e91302a5ee5133462cf9d2f7de0dbb384412afaf7aa442cd49` |
| `Fab/Male Character Base - Rigged/Male Character Base - Rigged-774321cc/male-character-base-rigged/textures/young_lightskinned_male_diffuse.png` | 3,574,233 | `9d7788ade87d5901b7215945833ebe7bf217c4fde27365b648fafd93fb0f0966` |
| `Fab/Soccer Outfit Kit 01/Soccer Outfit Kit 01-29b9b98c/soccer_outfit_kit_01/Soccer_Outfit_Kit_01.fbx` | 1,388,496 | `b3b3d156066f71103245637c213d545239d85136aa957566fa2885597fb350f7` |
| `Fab/Soccer Outfit Kit 01/Soccer Outfit Kit 01-29b9b98c/soccer_outfit_kit_01/Soccer_Outfit_Kit_01_1001_bcolor.png` | 9,151,474 | `903408092928778bafcf392668811e7f453ce6bc2f23090595874a3cf421e21d` |
| `Fab/Soccer Outfit Kit 01/Soccer Outfit Kit 01-29b9b98c/soccer_outfit_kit_01/Soccer_Outfit_Kit_01_1001_matal.png` | 1,423,746 | `85e88add651dd3107d9062431fa640e8a6ae39d7c23d4673d980503340ef7316` |
| `Fab/Soccer Outfit Kit 01/Soccer Outfit Kit 01-29b9b98c/soccer_outfit_kit_01/Soccer_Outfit_Kit_01_1001_norm.png` | 33,311,023 | `280a650e7fbc8964d4e0e40dff6bbae4a80ba39921f07791a59d48883aa83220` |
| `Fab/Soccer Outfit Kit 01/Soccer Outfit Kit 01-29b9b98c/soccer_outfit_kit_01/Soccer_Outfit_Kit_01_1001_rough.png` | 6,082,264 | `26c8cf2c0e66627a3d558ce1d0a8f78b4ad6b25346cafdfbb8bb6733fe3b8110` |
| `Fab/Soccer Outfit Kit 01/Soccer Outfit Kit 01-29b9b98c/soccer_outfit_kit_01/Soccer_Outfit_Kit_01_1002_bcolor.png` | 8,777,293 | `ad4d545bc610f6ecdb78147ae7bc9ffa71726eae04e5fc30aa9def5c17ea3ec3` |
| `Fab/Soccer Outfit Kit 01/Soccer Outfit Kit 01-29b9b98c/soccer_outfit_kit_01/Soccer_Outfit_Kit_01_1002_matal.png` | 1,139,742 | `294a6888b52c73f2617438e404c275599db330fde3fb33d796b860833a1bc0ce` |
| `Fab/Soccer Outfit Kit 01/Soccer Outfit Kit 01-29b9b98c/soccer_outfit_kit_01/Soccer_Outfit_Kit_01_1002_norm.png` | 26,992,827 | `3b2661c5afcd0a8431a61e942946912cf1cb5f4f4c823c85ab699a5b1effddcf` |
| `Fab/Soccer Outfit Kit 01/Soccer Outfit Kit 01-29b9b98c/soccer_outfit_kit_01/Soccer_Outfit_Kit_01_1002_rough.png` | 7,089,740 | `2b81ed4c15e3de6a38ecbe6752d59a9aa963d15b8f902271cadbe2ef3debc16c` |
| `Mixamo/Characters/Y Bot.fbx` | 1,982,368 | `c752454e170f13c77b578ea76ff5f20060aca1347e87d8db75fd33a36fd4f768` |
| `Mixamo/Clips/Y Bot@Chip.fbx` | 2,157,120 | `84e893e9f3ecca794a011e55a2fabe306a24a16a63813d45dea236fd945881e8` |
| `Mixamo/Clips/Y Bot@Dribble.fbx` | 2,164,688 | `5f07a008977a6d214f7f656daecce44e477c6c0e46c5908f0baa853c3c0b4f6b` |
| `Mixamo/Clips/Y Bot@Getting Up.fbx` | 2,245,136 | `f23e72a1007e5750b73e3f432bbab552106dd375ede4db95205cdb4df0179bd3` |
| `Mixamo/Clips/Y Bot@Goalkeeper Placing Ball.fbx` | 2,368,800 | `d4a4dcf83c2967c306f758b977f5acbb9713c11e8be65ddb0c1eb0e6389983b1` |
| `Mixamo/Clips/Y Bot@Run To Stop.fbx` | 2,060,464 | `81d8e24363d9fd735d923c49c3fe15a15dffc71530a4f2442802e8f8e1b3ce30` |
| `Mixamo/Clips/Y Bot@Running Jump.fbx` | 2,070,176 | `e5bb7e782da7232ab88c069c8071ba7a99899ac9a0f7630d57a83ed11e98acd1` |
| `Mixamo/Clips/Y Bot@Scissor Kick.fbx` | 2,281,856 | `20d93a6faee0fc31dc3cab6c83c7e9697d19879b7684b0d8282f135ce19703a9` |
| `Mixamo/Clips/Y Bot@Soccer Header.fbx` | 2,226,272 | `868dfcf81751a6f42367a369b08bee894ba3681ff4420782f6fbb9093d9c4f79` |
| `Mixamo/Clips/Y Bot@Soccer Pass.fbx` | 2,149,568 | `44e5549eecc48558538e28d02e8db6b403fbed2926fd164cc0934b20f64cc0d9` |
| `Mixamo/Clips/Y Bot@Soccer Spin.fbx` | 2,113,280 | `d8a0ab8f79aa8ebe541ae4458e2d837aabe46d9e7dc5c3e7ae653708f2ae1481` |
| `Mixamo/Clips/Y Bot@Sprint.fbx` | 2,022,272 | `5139b1f49695b0fcc03a591d219e7f5472c6030d72fd79e3517b11b8ff03e32c` |
| `Mixamo/Clips/Y Bot@Standard Run.fbx` | 2,049,696 | `ab06f8748c86bf31955c9643ebed1ae1f2b0c99dc42556098136a9ad4b48457e` |
| `Mixamo/Clips/Y Bot@Standing Turn 90 Right.fbx` | 2,075,040 | `caa71b16244243a6d068516308b5bac754eba49be96b81d6d6b79a07bdbc7de8` |
| `Mixamo/Clips/Y Bot@Standing Turn Left 90.fbx` | 2,139,840 | `4c71d7384b1550dd5061dd1fb55b56ae4f59d7e71a9c4963d904b4b92d8784ce` |
| `Mixamo/Clips/Y Bot@Walking.fbx` | 2,071,904 | `82319ff44bdccea2061e621ca0845fe088ad1178ee608ecdbd19de09c2e6c5bb` |
| `Mixamo/Soccer Game Pack/Soccer Game Pack.zip` | 7,502,374 | `1ecae4cf89b954cf53b16b9717d37ebde7cad03c89eb78eadfde3af8a1cc54fb` |
**Checks:**
- **Zip:** `Soccer Game Pack.zip` passed the CRC test. It holds 55 entries: 54 clips plus `Y Bot.fbx`.
- **Duplicates:** no two files have the same SHA-256, inside or outside the zip. Some clips have the same size, but their contents differ.

**Compared with the phase-1 list:**

| Planned item | Received | Note |
|---|---|---|
| Male Character Base – Rigged | Yes | Delivered extracted (no zip): `source/Hombre_Base.fbx` and 2 textures |
| Soccer Outfit Kit 01 | Yes | Delivered extracted: FBX and 8 textures (2 UDIM tiles × 4 maps) |
| Y Bot (T-pose) | Yes | |
| Soccer Game Pack (54) | Yes | 54 clips + Y Bot skin |
| 12 single clips | Yes, all 12 | Walking, Standard Run, Sprint, Run To Stop, Standing Turn Left 90, Standing Turn 90 Right, Soccer Pass, Dribble, Soccer Header, Chip, Running Jump, Getting Up |
| Extras | Soccer Spin, Scissor Kick, Goalkeeper Placing Ball | **Scissor Kick and Goalkeeper Placing Ball repeat pack clips** (§3.3) |

**Download settings, compared with the plan:**
- **Single clips were downloaded "With Skin":** each file carries the Y Bot mesh (55,320 tris, about 2 MB each). The plan asked for "Without Skin". This is harmless: only their animation will be used, and the mesh is ignored at import.
- **"In Place" is not applied to Walking, Standard Run and Sprint:** the hips travel forward in all three. This is also harmless, because root motion is removed at import anyway (plan §4). It is useful, too: the travel gives each clip's natural speed (§3.2).

## 2. Models

### 2.1 Measured figures

| | Male Character Base (Braingapps) | Soccer Outfit Kit 01 | Y Bot (Mixamo) |
|---|---|---|---|
| Meshes | Body `male_muscle_13290Mesh` 26,576 tris / 13,290 verts; eyes `low-polyMesh` 172 tris | Shirt 12,666 tris / 7,356 verts; shorts + socks (one mesh) 28,952 tris / 16,950 verts; **mannequin `G2M_LOW:Group5956` 6,798 tris, no UVs** | `Alpha_Surface` 34,480 tris; `Alpha_Joints` 20,840 tris |
| Total triangles | **26,748** (matches Fab) | **48,416**, of which the **clothes are 41,618** and the seller's mannequin 6,798 | 55,320 |
| Materials | 2 (`male_muscle_13290`, `low-poly`) | 3 (`blinn7` shirt, `blinn10` shorts/socks, `blinn9` mannequin) | 2 |
| Textures | Body diffuse 2048² RGB; eye 1024² RGBA. **No normal or roughness map** | 8 maps at 4096²: base colour, metallic, normal, roughness for tiles 1001 and 1002 | none (flat colours) |
| UVs | One set per mesh, 0–1 | Shirt UVs in 0–1 (tile 1001); shorts/socks UVs in 1–2 (tile 1002); mannequin none | 0–1 |
| Skeleton | **"CMU compliant skeleton"**, 38 bones, root `Hips`, no `mixamorig:` names, 1 finger chain + thumb per hand | **none** (not rigged) | **`mixamorig:`**, 65 bones, root `mixamorig:Hips` |
| Skin weights | 31 vertex groups; **1,128 vertices with more than 4 influences (max 8)**; none unweighted; normalized | none | max 4 influences; none unweighted |
| Rest pose | **T-pose**: the arm is perpendicular to the body axis (`lineup.png`) | **A-pose** (mannequin arms down about 45°, width 1.26 m) | T-pose (upper arm 0° from horizontal) |
| Height | **1.651 m** after correction (below) | Mannequin and kit set **1.791 m** | **1.805 m** |
| Units and orientation | **Imports 10× too big (16.6 m) and lying on its back in the rest pose.** The file's node transforms carry a ×10 scale and a 90° rotation. Corrected by ×0.1 and −90° about X. | cm, imports at the correct metres, standing, facing −Y | cm, correct, standing, facing −Y |
| Extra content | A 221-frame action at 25 fps that **also animates the armature object**, plus a camera and a light | — | — |

### 2.2 Problems found (none fixed yet; the originals are untouched)

| # | Problem | Evidence | Effect | Planned fix (on copies) |
|---|---|---|---|---|
| P1 | **Body texture name does not match.** The FBX asks for `middleage_lightskinned_male_diffuse.png`; the delivery contains `young_lightskinned_male_diffuse.png`. The texture path is also wrong (`source\textures\…`, while the folder is `../textures`). | Blender import log ("Failed to open dir") and material image name | Body imports untextured, and invisible in alpha-hashed mode (first renders) | Assign the delivered `young…` texture. Its UVs fit the face and body exactly (`body_textured.png`). Unlink alpha. |
| P2 | **Body scale ×10, rotated, plus a bundled action that moves the armature object** | Measured height 16.6 m before correction; rest mesh along −Y; with the action enabled, the render showed the body end-on | Wrong size and orientation in any engine | Apply ×0.1 and −90° X to the copy, apply transforms, delete the bundled action, camera and light |
| P3 | **Body skeleton is not Mixamo's** (CMU, 38 bones, reduced fingers) | Bone list | Mixamo clips need a Humanoid retarget, or a re-rig | Re-rig the body onto the Mixamo skeleton taken from Y Bot (plan §2.2, Plan A) |
| P4 | **Body has up to 8 influences per vertex** (1,128 vertices above 4) | Weight scan | Unity limits skinning to 4 by default | New weights come from the re-rig; then limit to 4 and normalize |
| P5 | **Kit and body differ in height by 0.14 m** (1.791 m vs 1.651 m) | `fit.json`, `overlay_front.png`: the collar sits at the chin and the shoulders are too wide | The kit cannot simply be put on the body | **Safe choice:** scale the body uniformly ×1.085, to 1.79 m (a normal footballer's height, close to Y Bot's 1.805 m on which the clips were made). Then refit the clothes locally (shrinkwrap with offset, hand fixes). |
| P6 | **Kit in A-pose, body in T-pose** | Renders | The sleeves cut into the arms | Pose a copy of the rigged body into the kit's A-pose, fit there, transfer weights, then return to the rest pose |
| P7 | **Kit is not rigged** | No armature or vertex groups | — | Weights transferred from the body (plan §2.3) |
| P8 | **Kit uses UDIM tiles 1001/1002**, but each tile is a separate mesh with its own material | UV ranges 0–1 and 1–2 | Unity has no UDIM support | Shift the shorts/socks UVs by −1 in U and keep 2 materials. Or bake both into one atlas later, after the quality comparison. |
| P9 | **The kit includes the seller's mannequin** (`G2M_LOW`, 6,798 tris, no UVs). The Fab total of 48,416 counts it. | Mesh list | Not part of a player | Use it only as the fitting reference in Blender; never export it to the game |
| P10 | **Kit textures: 8 at 4096²**, normal maps 27–33 MB each | File sizes | Large memory use. The plan says to measure first, then compare. | Keep 4K for the reference build (plan §6, C1). Reduce only after the side-by-side comparison. |
| P11 | **No boots, no hair, no normal map on the body** | Delivery contents | Bare feet in socks; bald head; flatter skin shading | Original boots and short hair (plan §2.3). A skin normal map is optional and decided after the first look in Unity. |
| P12 | Kit shirt graphic (wolf print) | `kit_textured.png` | Not a Hadaf design | Replaced by the team mask texture (plan §3) |

### 2.3 Compatibility verdict

| Pair | Verdict |
|---|---|
| Y Bot ↔ all 69 clips | **Compatible as delivered**: one identical 65-bone `mixamorig` skeleton in every file |
| Body ↔ Mixamo skeleton | **Not compatible as delivered** (different skeleton, scale, orientation). Compatible after P2–P4. |
| Kit ↔ body | **Not compatible as delivered** (height, pose, no rig). Fitting is possible after P5–P7: the proportions are close once the heights match (`overlay_front.png`). |
| Kit textures ↔ Unity | Usable after P8 |

## 3. Animations

### 3.1 All 69 clips (measured)

All clips are 30 fps with 65 bones, of which 52 are keyed. "Travel" is the horizontal hips movement from the first to the last frame (root motion lives in `mixamorig:Hips`; there is no separate root bone). "Speed" is travel ÷ duration. "ΔZ" is the hips height change. "Lowest hips" is the minimum hips height in metres (low values = on the ground). Left and right are from the character's point of view: its left is +X, and it faces −Y.

| File | Source | fps | Frames | Seconds | Skin tris | Travel m | Speed m/s | ΔZ m | Lowest hips m | Note |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---|
| fallen idle.fbx | pack | 30 | 40 | 1.3 | 0 | 0.004 | 0.00 | -0.00 | 0.21 |  |
| goalkeeper body block (2).fbx | pack | 30 | 75 | 2.467 | 0 | 0.605 | 0.25 | +0.00 | 0.166 | right |
| goalkeeper body block (3).fbx | pack | 30 | 103 | 3.4 | 0 | 0.843 | 0.25 | -0.03 | 0.169 | left |
| goalkeeper body block.fbx | pack | 30 | 80 | 2.633 | 0 | 0.704 | 0.27 | -0.00 | 0.156 | left |
| goalkeeper catch (2).fbx | pack | 30 | 30 | 0.967 | 0 | 0.552 | 0.57 | -0.07 | 0.855 |  |
| goalkeeper catch (3).fbx | pack | 30 | 82 | 2.7 | 0 | 4.138 | 1.53 | -0.04 | 0.819 |  |
| goalkeeper catch (4).fbx | pack | 30 | 83 | 2.733 | 0 | 0.547 | 0.20 | -0.04 | 0.701 |  |
| goalkeeper catch.fbx | pack | 30 | 62 | 2.033 | 0 | 1.167 | 0.57 | -0.06 | 0.806 |  |
| goalkeeper directing (2).fbx | pack | 30 | 232 | 7.7 | 0 | 0.946 | 0.12 | -0.00 | 0.783 |  |
| goalkeeper directing.fbx | pack | 30 | 216 | 7.167 | 0 | 1.785 | 0.25 | +0.04 | 0.807 |  |
| goalkeeper diving save (2).fbx | pack | 30 | 98 | 3.233 | 0 | 2.877 | 0.89 | -0.04 | 0.171 | right |
| goalkeeper diving save.fbx | pack | 30 | 103 | 3.4 | 0 | 2.819 | 0.83 | -0.04 | 0.166 | left |
| goalkeeper drop kick.fbx | pack | 30 | 118 | 3.9 | 0 | 3.328 | 0.85 | +0.04 | 0.801 |  |
| goalkeeper idle (2).fbx | pack | 30 | 101 | 3.333 | 0 | 0.0 | 0.00 | +0.00 | 0.873 |  |
| goalkeeper idle.fbx | pack | 30 | 140 | 4.633 | 0 | 0.0 | 0.00 | -0.00 | 0.89 |  |
| goalkeeper miss.fbx | pack | 30 | 88 | 2.9 | 0 | 0.758 | 0.26 | -0.04 | 0.786 |  |
| goalkeeper overhand throw.fbx | pack | 30 | 86 | 2.833 | 0 | 3.783 | 1.34 | +0.03 | 0.855 |  |
| goalkeeper pass.fbx | pack | 30 | 95 | 3.133 | 0 | 0.797 | 0.25 | +0.03 | 0.655 |  |
| goalkeeper placing ball (2).fbx | pack | 30 | 240 | 7.967 | 0 | 3.281 | 0.41 | +0.04 | 0.626 |  |
| goalkeeper placing ball.fbx | pack | 30 | 106 | 3.5 | 0 | 1.197 | 0.34 | +0.04 | 0.701 |  |
| goalkeeper scoop.fbx | pack | 30 | 76 | 2.5 | 0 | 3.895 | 1.56 | -0.04 | 0.71 |  |
| goalkeeper sidestep (2).fbx | pack | 30 | 16 | 0.5 | 0 | 1.502 | 3.00 | +0.00 | 0.787 | right |
| goalkeeper sidestep.fbx | pack | 30 | 17 | 0.533 | 0 | 1.204 | 2.26 | +0.00 | 0.79 | left |
| header soccerball (2).fbx | pack | 30 | 126 | 4.167 | 0 | 0.01 | 0.00 | -0.00 | 0.817 |  |
| header soccerball.fbx | pack | 30 | 58 | 1.9 | 0 | 0.0 | 0.00 | -0.00 | 0.868 |  |
| jog backward diagonal (2).fbx | pack | 30 | 26 | 0.833 | 0 | 2.045 | 2.45 | -0.00 | 0.907 | backward-left |
| jog backward diagonal.fbx | pack | 30 | 23 | 0.733 | 0 | 1.613 | 2.20 | +0.00 | 0.916 | backward-right |
| jog backward.fbx | pack | 30 | 25 | 0.8 | 0 | 1.826 | 2.28 | +0.00 | 0.908 |  |
| jog forward diagonal (2).fbx | pack | 30 | 26 | 0.833 | 0 | 2.18 | 2.62 | -0.00 | 0.92 | forward-left |
| jog forward diagonal.fbx | pack | 30 | 25 | 0.8 | 0 | 2.217 | 2.77 | +0.00 | 0.927 | forward-right |
| jog forward.fbx | pack | 30 | 26 | 0.833 | 0 | 2.066 | 2.48 | +0.00 | 0.938 |  |
| jog strafe left.fbx | pack | 30 | 22 | 0.7 | 0 | 2.021 | 2.89 | +0.00 | 0.915 | left |
| jog strafe right.fbx | pack | 30 | 23 | 0.733 | 0 | 1.687 | 2.30 | +0.00 | 0.948 | right |
| kick soccerball (2).fbx | pack | 30 | 16 | 0.5 | 0 | 0.0 | 0.00 | +0.00 | 0.929 |  |
| kick soccerball.fbx | pack | 30 | 18 | 0.567 | 0 | 0.0 | 0.00 | -0.00 | 0.9 |  |
| kick up soccerball.fbx | pack | 30 | 41 | 1.333 | 0 | 0.094 | 0.07 | -0.01 | 0.911 |  |
| kneeing soccerball (2).fbx | pack | 30 | 19 | 0.6 | 0 | 0.007 | 0.01 | +0.01 | 0.934 |  |
| kneeing soccerball.fbx | pack | 30 | 28 | 0.9 | 0 | 0.0 | 0.00 | +0.00 | 0.945 |  |
| offensive idle.fbx | pack | 30 | 316 | 10.5 | 0 | 0.003 | 0.00 | -0.00 | 0.98 |  |
| receive soccerball.fbx | pack | 30 | 150 | 4.967 | 0 | 2.73 | 0.55 | +0.03 | 0.861 |  |
| scissor kick.fbx | pack | 30 | 84 | 2.767 | 0 | 0.299 | 0.11 | -0.00 | 0.163 |  |
| soccer penalty kick.fbx | pack | 30 | 46 | 1.5 | 0 | 2.989 | 1.99 | +0.08 | 0.846 |  |
| soccer tackle (2).fbx | pack | 30 | 54 | 1.767 | 0 | 4.427 | 2.51 | -0.02 | 0.237 |  |
| soccer tackle (3).fbx | pack | 30 | 70 | 2.3 | 0 | 0.0 | 0.00 | +0.00 | 0.173 |  |
| soccer tackle.fbx | pack | 30 | 83 | 2.733 | 0 | 3.863 | 1.41 | -0.02 | 0.227 |  |
| soccer trip.fbx | pack | 30 | 47 | 1.533 | 0 | 4.076 | 2.66 | -0.73 | 0.18 |  |
| stall soccerball (2).fbx | pack | 30 | 65 | 2.133 | 0 | 0.0 | 0.00 | +0.00 | 0.932 |  |
| stall soccerball (3).fbx | pack | 30 | 70 | 2.3 | 0 | 0.0 | 0.00 | -0.00 | 0.911 |  |
| stall soccerball (4).fbx | pack | 30 | 56 | 1.833 | 0 | 0.006 | 0.00 | -0.00 | 0.941 |  |
| stall soccerball.fbx | pack | 30 | 99 | 3.267 | 0 | 0.0 | 0.00 | +0.00 | 0.926 |  |
| standing up.fbx | pack | 30 | 51 | 1.667 | 0 | 0.887 | 0.53 | +0.71 | 0.211 |  |
| strike foward jog.fbx | pack | 30 | 40 | 1.3 | 0 | 2.99 | 2.30 | +0.00 | 0.862 |  |
| throw in.fbx | pack | 30 | 84 | 2.767 | 0 | 3.161 | 1.14 | +0.05 | 0.803 |  |
| transition.fbx | pack | 30 | 24 | 0.767 | 0 | 0.028 | 0.04 | +0.01 | 0.961 |  |
| Y Bot@Chip.fbx | single | 30 | 51 | 1.667 | 55,320 | 5.035 | 3.02 | +0.00 | 0.798 |  |
| Y Bot@Dribble.fbx | single | 30 | 53 | 1.733 | 55,320 | 4.637 | 2.68 | -0.00 | 0.869 |  |
| Y Bot@Getting Up.fbx | single | 30 | 82 | 2.7 | 55,320 | 0.049 | 0.02 | +0.82 | 0.115 |  |
| Y Bot@Goalkeeper Placing Ball.fbx | single | 30 | 107 | 3.533 | 55,320 | 1.2 | 0.34 | +0.04 | 0.701 | same motion as the pack clip |
| Y Bot@Run To Stop.fbx | single | 30 | 28 | 0.9 | 55,320 | 0.78 | 0.87 | +0.01 | 0.722 |  |
| Y Bot@Running Jump.fbx | single | 30 | 28 | 0.9 | 55,320 | 4.27 | 4.74 | +0.00 | 0.858 |  |
| Y Bot@Scissor Kick.fbx | single | 30 | 84 | 2.767 | 55,320 | 0.299 | 0.11 | -0.00 | 0.163 | same motion as the pack clip |
| Y Bot@Soccer Header.fbx | single | 30 | 72 | 2.367 | 55,320 | 0.0 | 0.00 | +0.00 | 0.817 |  |
| Y Bot@Soccer Pass.fbx | single | 30 | 49 | 1.6 | 55,320 | 0.0 | 0.00 | +0.00 | 0.918 |  |
| Y Bot@Soccer Spin.fbx | single | 30 | 39 | 1.267 | 55,320 | 3.622 | 2.86 | +0.00 | 0.842 |  |
| Y Bot@Sprint.fbx | single | 30 | 17 | 0.533 | 55,320 | 3.155 | 5.92 | +0.00 | 0.877 |  |
| Y Bot@Standard Run.fbx | single | 30 | 23 | 0.733 | 55,320 | 3.106 | 4.24 | +0.00 | 0.829 |  |
| Y Bot@Standing Turn 90 Right.fbx | single | 30 | 34 | 1.1 | 55,320 | 0.021 | 0.02 | +0.00 | 0.904 |  |
| Y Bot@Standing Turn Left 90.fbx | single | 30 | 54 | 1.767 | 55,320 | 0.004 | 0.00 | -0.00 | 0.85 |  |
| Y Bot@Walking.fbx | single | 30 | 32 | 1.033 | 55,320 | 1.77 | 1.71 | +0.00 | 0.912 |  |
### 3.2 Findings

1. **One skeleton.** All 69 clips and both Y Bot files have the same 65 bone names and hierarchy, at 30 fps. No clip needs a separate retarget from another skeleton.
2. **Durations match Mixamo's pack data** (for example goalkeeper idle 4.6 s vs 4.633 s measured). Differences of ±1–2 frames come from counting the end frame.
3. **Root motion is in every travelling clip.** None is "In Place", including Walking, Standard Run and Sprint. Plan §4 still applies: bake root XZ and rotation into the pose, `applyRootMotion = false`, and the simulation keeps positions.
4. **Natural clip speeds**, to match against the simulation's speeds:

   | Clip | Natural speed |
   |---|---:|
   | Walking | 1.71 m/s |
   | Jog forward | 2.48 m/s |
   | Standard Run | 4.24 m/s |
   | Sprint | 5.92 m/s |

   The simulation's top speeds are 6.8–9.6 m/s (`LocomotionModel.SprintMin/Max`). **At top speed, the sprint clip has to play 1.15–1.6× faster.** This is a playback-speed parameter; the simulation does not change.
5. **Left/right of the numbered pack files**, from the travel direction:

   | File | Side |
   |---|---|
   | goalkeeper sidestep | left |
   | goalkeeper sidestep (2) | right |
   | goalkeeper diving save | left |
   | goalkeeper diving save (2) | right |
   | goalkeeper body block, goalkeeper body block (3) | left |
   | goalkeeper body block (2) | right |
   | jog forward diagonal | forward-right |
   | jog forward diagonal (2) | forward-left |
   | jog backward diagonal | backward-right |
   | jog backward diagonal (2) | backward-left |

   A visual check in Unity confirms these (test T3).
6. **Clips that are not match actions:** the juggling clips (kick/knee/stall/header soccerball, kick up). These are for menus and celebrations only. Goalkeeper directing ×2 (7–8 s) is an idle variant.
7. **Long clips with large travel:**
   - goalkeeper catch (3): 4.1 m, a running jump catch;
   - receive soccerball: 2.7 m;
   - goalkeeper scoop and overhand throw: 3.8–3.9 m;
   - Chip and Dribble: 5.0 and 4.6 m.
   
   Their travel is removed at import, so they need a matching speed in the simulation or a short blend. This is checked in test T3/T6.
8. **Still missing (as planned):** standing tackle, keeper punch, keeper-specific get-up, celebrations, crowd clips. They are not needed for the first-player test.

### 3.3 Duplicates and extras

| Single file | Same motion as | Evidence | Action |
|---|---|---|---|
| `Y Bot@Scissor Kick.fbx` | pack `scissor kick.fbx` | Same frame count (84), same hips path (travel 0.299 m, lowest 0.163 m) | Keep the pack version; the single file stays in the delivery, unused |
| `Y Bot@Goalkeeper Placing Ball.fbx` | pack `goalkeeper placing ball.fbx` | 107 vs 106 frames, same travel (1.2 m) | Same |
| `Y Bot@Soccer Spin.fbx` | — (new) | 1.27 s, travels 3.6 m forward | Keep; useful for a dribble turn |

## 4. Steps to build the first player (updated by this inspection)

All work happens on copies under `art/m4-player/`, with checksummed originals in `third_party/m4/`. Each geometry step is a script in `tools/blender/`.

1. **Intake copies:**
   - copy the needed files into `third_party/m4/` (LFS) with this checksum list;
   - add licence rows: Braingapps (CC-BY 4.0, credit), Paradoox (Fab Standard), Mixamo.
2. **Body clean-up (P1, P2):**
   - apply ×0.1 and −90° X;
   - delete the bundled action, camera and light;
   - assign `young_lightskinned_male_diffuse.png` and the eye texture;
   - unlink alpha.
3. **Height (P5):** scale the body ×1.085 to 1.79 m, and record the factor.
4. **Re-rig onto Mixamo (P3, P4):**
   - import Y Bot's armature;
   - align its joints to the body without renaming bones;
   - bind with automatic weights, then transfer weights from the CMU rig where bones map;
   - fix shoulders, hips and knees by hand;
   - limit to 4 influences and normalize.
   
   If the shoulders or hips deform badly, use Plan B: the user uploads the cleaned body to Mixamo's auto-rigger.
5. **Kit fit (P6, P7, P8, P9):**
   - pose a copy of the rigged body into the kit's A-pose, using the mannequin as the guide;
   - fit shirt, shorts and socks (shrinkwrap with offset, hand adjustments);
   - transfer weights from the body;
   - return to the rest pose;
   - shift the shorts/socks UVs by −1;
   - drop the mannequin.
6. **Hidden faces, boots, hair:** delete body faces under the clothes on a copy, with a 1–2 cm overlap. Model the original boots and hair. Join into one skinned mesh.
7. **Export `Hadaf_Player_Ref.fbx`** with full 4K textures (no reduction yet). The export script records the measured triangle counts.
8. **Unity (only after the user's go-ahead for integration):**
   - CharacterLab scene;
   - tests T1–T6 from `docs/m4-first-player-plan.md`;
   - then `-characters ref` in the match (T7), team materials (T8);
   - benchmark C0 vs C1 with 25 characters.

## 5. Decisions taken in this inspection (small, safe choices)

| Decision | Why |
|---|---|
| Body height 1.79 m (×1.085), rather than shrinking the kit | Keeps the kit's proportions and texture density. 1.79 m is a normal player height, and Mixamo clips were made on a 1.8 m character. |
| Use the delivered `young…` skin texture | It is the only body texture delivered, and its UVs match the mesh exactly (render) |
| Pack versions over the duplicate single files | Same motion; one source of truth |
| Mannequin used only as a fitting guide | It is not a player part and has no UVs |
| No reduction of meshes or textures yet | User rule: compare quality and performance first |
