# M4: first player, Blender build (reference version)

Version 1.0 · 2026-12-14 · Status: **built and measured in Blender. Nothing has been imported into Unity yet.**

**Inputs:**
- the read-only originals in `third_party/m4/` (29 files, checksums in `third_party/m4/SHA256SUMS`). They stay on this machine and in the backups only: they are **not pushed to GitHub** (see `third_party/m4/README.md` to restore them);
- the inspection in [`docs/m4-asset-inspection.md`](m4-asset-inspection.md).

**Builder:** [`tools/blender/m4_build_player.py`](../tools/blender/m4_build_player.py) builds everything in one run. Every number below comes from that run's `art/m4-player/build_report.json`.

```
blender.exe -b --factory-startup -P tools/blender/m4_build_player.py -- .
```

**Outputs:**

| File | What it is |
|---|---|
| `art/m4-player/export/Hadaf_Player_Ref.fbx` (2.1 MB) | Armature + one skinned mesh; textures linked by relative path |
| `art/m4-player/Hadaf_Player_Work.blend` (3.0 MB) | Work file in the rest pose; `Body_Full_Ref` inside it is the uncut body, used only for tests |
| `art/m4-player/textures/boots_basecolor.png`, `hair_basecolor.png` | 8×8 solid colours; team tint comes later |
| `art/m4-player/build_report.json` | All measurements |
| `captures/m4/build/*.png` | Evidence renders (24) |

## 1. What the builder does

| Stage | Work | Measured result |
|---|---|---|
| A. Body | Applies the file's ×0.1 scale and the −90° X rotation; puts the feet on the ground. Drops the bundled 221-frame action, the camera and the light. Links the delivered `young_lightskinned_male_diffuse.png`. | Height after the upright fix: 1.651 m. Uniform scale **×1.08409** gives **1.790 m**. |
| B. Weights | Renames the CMU vertex groups to Mixamo names and merges them: hip joints → `Hips`; `Neck1` → `Neck`; finger base → `HandMiddle1/2`; thumb → `HandThumb1`. Then keeps at most 4 influences per vertex and normalizes. | 680 vertices trimmed from up to 8 influences to 4. Max 4, none unweighted, all normalized. |
| C. Rig | Builds a new 65-bone skeleton with **Y Bot's exact names (`mixamorig:*`) and hierarchy**. Mapped bones sit on the body's own CMU pivots, so the original skinning is kept. Fingers, `Spine2` and the end bones use Y Bot's layout fitted to the body's hand. | 65 bones, same as every Mixamo clip |
| D. Kit | The seller's mannequin works as a cage: the clothes are bound to it with Surface Deform. The body is posed into the kit's A-pose, measured from the mannequin. The mannequin is then projected onto the body along its own normals, max 5 cm. After that, a clearance pass, weight transfer from the body, and inverse skinning back to the T-pose rest. Finally UDIM tile 1002 is shifted to 0–1. | Mannequin upper arm 54.5° and forearm 39.0° below horizontal; legs 2.2°; kit shifted 2.8 cm in Y. Un-pose round trip error **5.2×10⁻⁷ m**. |
| E. Parts | Removes hidden body faces: those covered by clothes or boots, keeping 3 rings at every edge and never near shoulders or neck, plus the foot inside the boot. Removes the sock feet inside the boots. Adds **original boots** (lofted shell around foot and sock, flat sole) and **original short hair** (scalp copy, 3.5 mm out, hairline smoothed). | 3,581 body faces and 3,864 sock faces removed. Boots 2,400 tris, hair 388 tris. |
| F. Export | One mesh, 6 materials. FBX: −Z forward, Y up, scale applied, no leaf bones, no animation. The FBX is re-imported in an empty scene to check it. | Re-import: 1 armature, **65 bones**, 1 mesh, **56,264 tris**, 28 weight groups, height 1.794 m (boot sole included) |

**About the clothes:** they are made of double panels, an outer surface and an inner one with reversed winding (15 + 33 outer panels). The clearance pass keeps the outer layer at least 5 mm off the skin and the inner one 3 mm.

**Two fixes found during the build, both kept in the script:**
1. Projecting the mannequin to the *nearest* body point snapped arm points onto the torso near the armpit. That tore the sleeves, and skin showed on the shoulders (`D_kit_on_apose_front.png` of the first runs). Projecting along the normals fixed it.
2. Smoothing the body's foot never removed the toes. The boot is now a lofted shell instead.

## 2. Final mesh

| Part | Material | Tris |
|---|---|---:|
| Body (after hidden faces removed) | Skin (2048² diffuse) | 19,414 |
| Eyes | Eyes (1024²) | 172 |
| Shirt | Shirt (4096² base, normal, roughness, metal) | 12,666 |
| Shorts and socks (sock feet removed) | ShortsSocks (4096² × 4) | 21,224 |
| Boots | Boots | 2,400 |
| Hair | Hair | 388 |
| **Total** | **6 materials** | **56,264** |

**Weights:** at most 4 per vertex, none unweighted, all normalized (checked after the join).

**Not reduced yet, as you asked.** This is the reference version (C1 in the plan). Any LOD or texture cut comes only after the Unity quality/performance comparison.

## 3. Pose tests in Blender (clothing vs skin)

These are static poses set by rotating bones, not Mixamo clips: Blender cannot play the clips on this rig without retargeting (that is Unity Humanoid's job, test T3).

**Columns:**
- **kit inside**: kit vertices more than 2 mm behind the *uncut* body surface. This is the strictest measure: most of them sit over removed skin, so nothing shows.
- **outer touching**: outer-layer kit vertices under 0.5 mm from the uncut body.
- **skin in front**: vertices of the skin actually rendered that lie in front of the clothes' outer surface, within 2 cm of it. At rest these are at the sleeve, shorts and sock openings.

| Pose | Kit inside (>2 mm) | Deepest mm | Outer touching | Skin in front | Max mm |
|---|---:|---:|---:|---:|---:|
| rest (T) | 0 (0%) | 0 | 0 | 46 | 16.9 |
| A-pose | 0 (0%) | 0 | 0 | 48 | 18.2 |
| arms up 60° | 0 (0%) | 0 | 0 | 49 | 16.9 |
| arms down 75° | 30 (0.15%) | 9.4 | 41 | 68 | 19.8 |
| run stride | 8 (0.04%) | 13.3 | 17 | 96 | 18.7 |
| high kick (hip 85°) | 140 (0.69%) | 26.9 | 146 | 84 | 18.1 |
| crouch (hips 90°, knees 110°) | 245 (1.21%) | 32.5 | 346 | 152 | 19.7 |
| twist + bend | 1 (0.005%) | 2.3 | 8 | 64 | 16.9 |

**What the renders show** (`captures/m4/build/T_*`, `F_*`):
- rest, arms-up, run and twist are clean;
- high kick and crouch fold the shorts into the thigh and buttocks. This is the usual limit of linear skinning with loose shorts.

These two poses are the ones to watch in Unity's T4 with real clips. If they show in play, the options are:
- a corrective blend shape for the hip;
- a twist/helper bone on the shorts;
- more hidden skin removed under the shorts.

## 4. Known limits of this reference version

1. **Boots are simple.** Lofted shell, flat sole, no studs or laces: readable at match distance, plain up close. A detailed original boot can replace it later; the slot and its material already exist.
2. **Hair is a short buzz cut** made from the scalp (one material, colour by `_HairColor` later). A tiny gap may show at one temple in the close-up render.
3. **The shirt still carries the seller's wolf print.** It is replaced by the Hadaf team texture/mask in the team-materials step (plan §3).
4. **Normal maps:** the kit's normal-map convention (OpenGL or DirectX) is not checked yet. It will be checked visually in Unity.
5. **The FBX links its textures by relative path** to `third_party/` and `art/`. In Unity, they will be copied next to the model at import time. Since `third_party/m4/` is not in git, a fresh clone needs the originals restored before building or importing.

## 5. Next steps (need your go-ahead: they touch the Unity project)

1. Import `Hadaf_Player_Ref.fbx` and a first set of clips into a separate `CharacterLab` scene; Humanoid rig, Bake Into Pose.
2. Run tests T1–T6 of `docs/m4-first-player-plan.md`: avatar, scale, clip sweep, clothing penetration with real clips, joints, foot sliding.
3. Team materials (T8), then `-characters ref` in the match behind the flag (T7: golden hashes unchanged).
4. Benchmark C0 vs C1 with 25 characters.
