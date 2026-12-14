# M4 first Hadaf player: build, test and benchmark plan

Version 0.1 · 2026-12-14 · Status: **plan only. Nothing is imported or changed until the user delivers the phase-1 files and says go.**

The hybrid asset strategy is approved in principle (user, 2026-12-14). This plan covers one complete player first. It uses Male Character Base – Rigged (Braingapps), Soccer Outfit Kit 01 (Paradoox) and Mixamo clips. All other M4 assets wait until this player passes the tests in §5 and §6.

## 0. Rules for this phase

1. **Originals are read-only.**
   - `Resources-M4/` (the user's delivery) is never changed.
   - I copy each source into `third_party/m4/<source>/original/` with SHA-256 checksums.
   - All work happens on copies under `art/m4-player/`.
2. **Simulation, physics, controls and AI do not change.**
   - The animation layer only reads simulation state.
   - It never writes to it and never moves a player.
   - Positions keep coming from `MatchView` interpolation, as in M2/M3.
   - The golden hashes must stay `82558ccb0bc250aa` (CoreCLR) / `39238ecba0777a99` (Mono).
3. **M2/M3 systems stay as they are.**
   - The capsule view stays the default.
   - The new character view is a separate component, switched on by a command-line flag (`-characters`) until it passes §5–§6.
   - The match scene, replay, benchmark and tests keep working with capsules.
4. **No figure is reported unless it was measured.** Polygon counts in this plan are the Fab-published numbers, marked "published". Every count and FPS in the results comes from Blender, the Unity Profiler or `run-benchmark.ps1` output, with the file it came from.
5. **No quality reduction before comparison.**
   - The first test runs the assets as delivered (full mesh, full textures). It gives the quality reference and the performance cost.
   - Reduced versions are made after that.
   - Each reduction is compared side by side: same camera, same frames, same clip, screenshots in `captures/m4/`.
   - A reduction is kept only if the visual loss is acceptable to the user and the frame time gain is measured.
6. **Licences** are logged in `docs/asset-licence-log.md` before any file enters `game/`. CC-BY credit is required for Braingapps.

## 1. Pipeline overview

```
Resources-M4/ (user, untouched)
  -> third_party/m4/<source>/original/   checksummed copies (git LFS)
  -> art/m4-player/work/*.blend           Blender 5.3 working files (body + kit + boots + hair, one rig)
  -> tools/blender/m4_player_export.py    scripted, repeatable export (FBX), records versions and counts
  -> game/Assets/Hadaf/Characters/        imported player prefab, materials, avatar, Animator
  -> game/Assets/ThirdParty/Mixamo/       clips (FBX, Humanoid)
```

Every Blender step that changes geometry is a script in `tools/blender/` (as with the M1 spike character), so the result can be rebuilt from the originals.

## 2. Building the first player in Blender

### 2.1 Intake (inspection only, no edits)

For each delivered file, record in `docs/reports/m4-player-intake.md`:
- object list, triangle and vertex counts per mesh (measured in Blender);
- materials and textures with sizes;
- units and scale;
- rest pose (T or A);
- UV sets and overlaps;
- skeleton: bone count, names, hierarchy, and whether the bones match Humanoid needs.

Expected from the published data (to be confirmed):

| Item | Published | What to confirm |
|---|---|---|
| Braingapps body | 26,748 tris · 2 materials · 2 textures at 2048 · rigged | Skeleton type, rest pose, head/eye meshes, scale |
| Outfit kit | 48,416 tris · 3 meshes · 3 materials · 8 textures at 4096 · no rig · cm | Rest pose (viewer shows an A-pose), body proportions it was built for, UDIM or not (Fab tags it "Udim") |
| Y Bot (Mixamo) | — | Bone names `mixamorig:*`, bone count, T-pose |

**Blocking check:** if the kit uses UDIM tiles, Unity cannot use it directly. I bake it to a single 0–1 UV set in Blender (one step, still on a copy).

### 2.2 One skeleton: the Mixamo skeleton

The target skeleton is Mixamo's (`mixamorig:Hips … mixamorig:RightHandIndex4`), taken from Y Bot.

**Plan A: rig in Blender (preferred, no extra upload).**
1. Import Y Bot (skeleton only) and the Braingapps body.
2. Match the rest pose: pose the body into Y Bot's T-pose (or the reverse), apply it as the rest pose, and align joint positions to the body (shoulders, elbows, knees, hips) without renaming any bone.
3. Bind the body to the Mixamo armature:
   - copy weights from the body's own rig where the bones map;
   - otherwise use automatic weights;
   - then hand-fix shoulders, hips and knees.
4. Delete the body's original armature.

**Plan B (if Plan A deforms badly at shoulders or hips): the Mixamo auto-rigger.**
- The user uploads the prepared body FBX to Mixamo ("Upload Character") with their Adobe ID, and downloads the rigged result ("FBX for Unity", T-pose).
- This costs one more user step. I do not sign in for the user.

### 2.3 Dressing the body with the kit

1. Scale the kit from cm to m. Bring it to the body's rest pose by posing the kit's carrier: a temporary copy of the body rigged as in §2.2, posed to the kit's A-pose.
2. Fit:
   - Shrinkwrap with an offset of a few mm, then hand adjustment where the kit's mannequin differs from our body (shoulders, chest, thighs).
   - No change to the kit's look in this step.
3. Skin the clothes to the same armature: Data Transfer modifier, vertex groups copied from the body (nearest face interpolated). Then clean the weights:
   - max 4 influences per vertex (Unity's default for skinning quality);
   - normalized weights.
4. **Hidden body faces:** delete the body faces fully covered by the shirt, shorts and socks, on a copy, keeping a 1–2 cm overlap at the cuffs. This prevents skin poking through, and it is a geometry change that is visible only if it fails. It is compared in §5.
5. **Boots:** an original Hadaf boot, modelled on the kit's sock feet, skinned to foot and toe bones.
6. **Hair:** an original short hair mesh.
7. Join body, kit, boots and hair into one skinned mesh with material slots for:
   - skin;
   - kit;
   - boots and hair (possibly shared).
   
   Material slot count is decided after the texture plan in §3.

### 2.4 Exports (scripted)

| File | Content | Purpose |
|---|---|---|
| `Hadaf_Player_Ref.fbx` | As delivered: full kit mesh and 4K textures, rigged | Quality reference and worst-case cost (§6, configuration "Ref") |
| `Hadaf_Player_LOD0.fbx` | Only after the §6 comparison and the user's agreement: reduced mesh and textures | Shipping candidate |
| `Hadaf_Player_LOD1/2.fbx` | Further reductions for distance | LODGroup |

## 3. Team textures, colours and numbers without duplicating materials

**Goal:** all 22 players + 2 keepers + the referee share **one shader and one material per material slot**. Per-player data goes through a `MaterialPropertyBlock`, which is compatible with the SRP Batcher in Unity 6 URP when only per-renderer properties change.

**Kit design (original Hadaf).** The kit texture is re-authored as a **mask texture** (R = primary colour area, G = secondary/trim, B = pattern, A = number panel area). The normal and roughness maps keep the cloth detail. The kit's own shirt graphic (the wolf print) is not used in Hadaf kits.

**Per-player properties:**

| Property | Source |
|---|---|
| `_PrimaryColor`, `_SecondaryColor`, `_PatternIndex` | Team data, chosen per team (home/away/keeper kits) |
| `_Number` | Squad number 1–99 |
| `_NumberColor` | Team data, contrast checked against the primary colour |
| `_SkinTone`, `_HairColor` | Player appearance data |

**Numbers:**
- One digits atlas texture (0–9, one original font).
- The shader draws one or two digits inside the number UV panel (back of the shirt, front of the shorts).
- No per-number textures and no per-player materials.

**Data:** kit colours and patterns go in `data/` JSON beside team data (no real clubs), loaded by the presentation layer only.

**Check:** the Frame Debugger shows all players in SRP Batcher batches. The benchmark records SetPass calls and batches (§6).

## 4. Animation layer (separate from the simulation)

New presentation-only components in `game/Assets/Hadaf/Animation/` (the module exists and is empty):

### `PlayerAnimDriver`

Reads, per player per frame, only what the simulation already exposes:
- `Players[i].Pos`, `Vel` and `Heading` (interpolated as now);
- `Sliding(i)`, `Stunned(i)`, `KeeperHolding`, `IsKeeper(i)`.

It also listens to existing events:
- `PassAttempted`, `ShotTaken`, `TackleAttempted`, `FoulCommitted`, `SaveMade`;
- `GoalScored`, `BallTouched`, `BallOutOfPlay`.

It sets Animator parameters:
- speed, turn rate;
- action triggers: pass, shot, header, slide, fall, get-up;
- keeper: ready, dive left/right, catch, throw.

**Missing data:** if a needed fact is not exposed (for example which way a keeper dives), the driver derives it from ball and keeper positions in the presentation layer. Any read-only accessor added to the simulation would need the user's approval first, and the golden hashes must not change.

### Animator Controller

| Element | Content |
|---|---|
| Locomotion blend tree | Idle, walk, jog, run, sprint, plus 8-direction jog strafes for facing vs moving direction |
| Upper/full-body action layer | Pass, shot, chip, header, throw-in |
| Full-body override states | Slide tackle, trip/fall, fallen idle, get up |
| Keeper sub-state machine | |
| Celebration states | |

**Root motion:**
- Clips import as Humanoid with Root Transform Position XZ and Rotation **baked into pose**.
- `applyRootMotion = false`.
- The clip's speed is matched to the simulated speed through the blend tree threshold and a playback-speed parameter. The character never moves by itself.

**Foot sliding:** measured in §5, and fixed only by animation speed matching or, later, foot IK. Never by moving the player.

**Timing:** a strike animation's contact frame is aligned to the simulation's strike tick by starting the clip early from the AI/human intent where known. Otherwise it plays from the event, and the visual delay is measured and reported, not hidden.

## 5. Unity test plan (quality)

All tests run in a dedicated scene `Assets/Hadaf/Scenes/CharacterLab.unity`. Results go to `docs/reports/m4-player-test.md` with screenshots and short captures.

| # | Test | How | Pass condition |
|---|---|---|---|
| T1 | Import and avatar | Import the body + kit FBX as Humanoid; Avatar configure; check the muscle ranges | Avatar valid, no missing required bones, no import warnings about bone mapping |
| T2 | Rest pose and scale | Compare with Y Bot side by side; measure height in metres | Height within the planned player height range; feet on the ground |
| T3 | **Clip sweep** | An editor tool plays every imported clip (54 pack + singles) on the player in turn, from a front, side and top camera, and records screenshots at fixed normalized times (0, 0.25, 0.5, 0.75, 1) | Every clip plays, with no NaN or exploding bones (the tool checks bone lengths against the bind pose, within 1 %) |
| T4 | **Clothing deformation** | Same sweep. The tool also computes, per frame, how many body vertices end up outside the shirt/shorts/socks surface (skinned positions baked with `BakeMesh`, nearest-point test). Visual review of the extreme frames: deep squat, slide tackle, dive, header, high kick, get-up | Zero body vertices poking through in the extreme frames, or each case listed with a fix (weights, overlap, corrective adjustment); visual check signed off by the user |
| T5 | Joint quality | Shoulders at arms up (throw-in, keeper catch high); hips and knees at slide and dive; wrists at the keeper throw | No candy-wrapper twist, no collapsing volume visible at 1080p from the broadcast camera; close-up issues listed |
| T6 | Foot sliding | During locomotion blends at fixed speeds 1–8 m/s, measure foot velocity while the foot is planted | Planted-foot drift reported per speed; target below 0.1 m/s, otherwise tune thresholds |
| T7 | Simulation independence | Run `run-tests.ps1` (all .NET + EditMode) and `run-match.ps1` (replay MATCH) with characters on | Golden hashes unchanged; replay MATCH; functest PASS |
| T8 | Team look | 4 kits (home, away, 2 keepers) + referee, numbers 1, 7, 10, 99; one screenshot per kit from the broadcast camera | Readable numbers, correct colours, one material per slot (Frame Debugger screenshot) |

## 6. Benchmark: 22 players + 2 keepers + referee (25 characters)

The existing benchmark (`run-benchmark.ps1` → `BenchmarkHarness`, fixed seed, scripted bot, 1080p) already runs a full 11 v 11 match. It is extended **without changing what it measures today**.

### New flag

`-characters <ref|lod>` swaps the capsules for the character view. Without the flag the benchmark is exactly the M3 benchmark, so results stay comparable. A referee figure is added in the character view only. It is presentation-only and follows the ball at a distance, so the simulation is unchanged.

### Configurations

All configurations use the same seed, camera, duration (300 s), runs (≥3) and power state (AC, plan recorded).

| Config | Players | Purpose |
|---|---|---|
| C0 | Capsules (today's benchmark) | Baseline on the same day and power state |
| C1 "Ref" | 25 characters, as delivered (full kit mesh, 4K textures) | Quality reference cost |
| C2 | 25 characters, LOD0 candidate | Shipping candidate |
| C3 | C2 + LODGroup (LOD1/2) | Distance savings |
| C4 | C2 with GPU skinning on vs off (Player Settings) | Choose the skinning path on Iris Xe |

### Recorded per run

Most of these are already in the harness. New ones are marked.

**Frame timing:**
- avg / median / p95 / p99 frame ms;
- CPU main and render thread;
- GPU ms (FrameTiming);
- frames over 16.7 ms and over 33 ms.

**Simulation:** step cost per tick (must match C0 within noise).

**Rendering (new, via `ProfilerRecorder`):**
- batches, SetPass calls, draw calls;
- triangles and vertices rendered;
- skinned mesh count;
- "Animators.Update" time.

**Memory (new):** total used memory, texture memory and mesh memory.

**Conditions:** power, plan, commit, build type (Mono, as now).

### Decision rule

- A reduction (C2/C3) is adopted only when it is measured to be needed to reach the 60 fps target on Medium, or when it gives a clear measured gain with no visible loss in the side-by-side comparison.
- The user sees both the numbers and the screenshots before the reference quality is dropped.
- No FPS number is written anywhere without the JSON file it came from.

## 7. Order of work after delivery

1. Intake report (§2.1). Licence log rows.
2. Plan A rig and fit (§2.2–2.3) → `Hadaf_Player_Ref.fbx`.
3. CharacterLab tests T1–T6 on one player.
4. Animation driver and controller in the match with `-characters ref`; T7.
5. Team materials (§3); T8.
6. Benchmark C0 + C1. Report to the user.
7. Only then: reductions (C2–C4) with side-by-side comparisons, and the user's choice.

Each step ends with targeted tests and a commit. The full suite runs at steps 4 and 6.

## 8. Phase-1 downloads (this phase only)

| # | File | Link | Settings |
|---|---|---|---|
| 1 | Male Character Base – Rigged (Braingapps) | https://www.fab.com/listings/774321cc-4838-4690-b866-7dbaa227e6c3 | Fab → Download → format **FBX** (the zip `male-character-base-rigged.zip`, 5.5 MB published). Licence CC-BY |
| 2 | Soccer Outfit Kit 01 (Paradoox) | https://www.fab.com/listings/29b9b98c-9e8e-4e17-abf4-b65b0afeb7a8 | Fab → licence tier **Personal** or **Professional** (both $0) → format **FBX** (`soccer_outfit_kit_01.zip`, 95 MB published) |
| 3 | Mixamo **Y Bot** | https://www.mixamo.com/#/?type=Character, search "Y Bot" | Select Y Bot, no animation (T-pose) → Download: Format **FBX for Unity (.fbx)**, Pose **T-pose** |
| 4 | Mixamo **Soccer Game Pack** (54) | https://www.mixamo.com/#/?query=soccer%20game%20pack&type=MotionPack | Character **Y Bot** → Download: Format **FBX for Unity**, Skin **With Skin**, Frames per second **30**, Keyframe reduction **none** |
| 5 | Mixamo single clips for the test | https://www.mixamo.com (search each name) | Same as #4, but Skin **Without Skin**. Tick **In Place** only where offered for: Walking, Standard Run, Sprint. Clips: Walking, Standard Run, Sprint, Run To Stop, Standing Turn Left 90, Standing Turn Right 90, Soccer Pass, Dribble, Soccer Header, Chip, Running Jump, Getting Up (from back) |

**Delivery folder:**
- `Resources-M4/Fab/Male Character Base - Rigged/`
- `Resources-M4/Fab/Soccer Outfit Kit 01/`
- `Resources-M4/Mixamo/Characters/`
- `Resources-M4/Mixamo/Soccer Game Pack/`
- `Resources-M4/Mixamo/Clips/`

The Mixamo dialog labels above are the usual ones; the download dialog itself was not opened in this review (it needs the user's sign-in), so if a label differs, choose the closest option and tell me. Keep the downloaded zips as they are. The other M4 assets (ball, pitch, sky, crowd, audio, VFX) wait until this phase passes.
