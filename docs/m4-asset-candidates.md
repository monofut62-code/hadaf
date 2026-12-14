# M4 asset candidates (hybrid strategy)

Version 0.2 · Technical review 2026-12-14 · Status: **waiting for the user to download**

Nothing on this list has been bought, downloaded or imported. All evidence below was read in the built-in browser on 2026-12-14 from the sources' own pages and from the data those pages load (Fab's per-format technical details, Mixamo's pack details, Freesound's licence links). **Nothing has been tested in Unity or Blender yet**: anything marked "needs test" is checked only after delivery.

v0.2 corrects v0.1 in four places:
- **The outfit kit has no boots.** The socks end in modelled feet.
- **The outfit kit is not rigged, and it is heavy.** It has 48,416 triangles and eight 4K textures.
- **The Mixamo FAQ does not mention redistribution.** v0.1 said it did.
- **PolyOne's base mesh has no textures.**

## 1. Verification table

Status: **Confirmed** = proved by the source's own data. **Needs test** = the facts are confirmed, but compatibility can only be proved after download. **Rejected** = not to be used.

| # | Asset | Status | Evidence (read 2026-12-14) | Possible problems | What to download | Priority |
|---|---|---|---|---|---|---|
| A1 | Mixamo **Soccer Game Pack** (54 clips) | Content and licence **confirmed**; retarget **needs test** | Pack data loaded by mixamo.com: all 54 names (§3). Adobe Mixamo FAQ: free with an Adobe ID, royalty-free for commercial projects "including … video games" | Every clip in the data we saw has `supports_inplace: false`: root motion stays in the clip, and Unity removes it at import (§3.4). Pack data lists duplicate names without left/right; check each clip after download | The whole pack, FBX for Unity, on Y Bot | **P1** |
| A2 | Mixamo **single clips** missing from the pack (§3.3) | **Confirmed** (each found by name in Mixamo search) | Same FAQ | Same | Each clip, same settings | **P1** |
| A3 | Mixamo **Y Bot** (reference skeleton) | **Confirmed** as Mixamo's default character | Same FAQ | Robot look; for testing only, not shipped | One FBX, T-pose | **P1** |
| B1 | **Male Character Base – Rigged** (Braingapps) – body and head | Facts **confirmed**; skeleton type and quality **need test** | Fab FBX data: 26,748 tris, 13,386 verts, 2 materials, 2 textures at 2048, rigged, 5.5 MB. Licence CC-BY 4.0 (Fab licence taxonomy). Preview: textured realistic bald male | CC-BY: credit "Braingapps". Skeleton is not Mixamo's, so we re-rig it with Mixamo's auto-rigger or Blender. Bald: hair must be made (original). Body under the clothes must be cut away. | FBX zip | **P1** |
| B2 | **Soccer Outfit Kit 01** (Paradoox) | Facts and licence **confirmed**; fit on B1 **needs test** (Blender) | Fab FBX data: 48,416 tris, 26,209 verts, 3 meshes, 3 materials, 8 textures at 4096, **no rig**, 95.1 MB zip, cm units. 3D viewer: A-pose on a mannequin, shirt + shorts + socks, **no boots**. Fab Standard licence, Personal and Professional both $0 | Too heavy for 22 players as it is (§5): must be decimated to ~8–10k tris and textures cut to 1K–2K. A-pose vs Mixamo T-pose: the clothes are fitted to our body in Blender. The shirt print (wolf graphic) gets replaced by our own team designs. | FBX zip | **P1** |
| B3 | **Free Pack – Male Base Mesh** (PolyOne) | **Confirmed**, fallback only | Fab data: 8,786 tris, 1 material, **0 textures**, no rig, FBX 0.2 MB. Personal $0, Professional $0.99 | No skin texture: we would have to paint one. Only if B1 fails. | Not now | P3 |
| B4 | Football **boots** | **Nothing free found** | Fab free searches "football boots", "soccer cleats", "soccer shoes" return balls and pitches only | — | — | Original: we model a simple boot (~1.5k tris), part of the original Hadaf work |
| C1 | **Generic Soccer Ball Low-poly PBR** (Max3d) | **Confirmed** | Fab FBX data: 1,440 tris, 722 verts, 1 material, 5 textures at 4096, 10.3 MB. Personal and Professional $0 | Textures reduced to 1K. We paint our own panel design. | FBX zip | **P1** |
| C2 | **Worn Football** (Megascans) | **Confirmed** | Fab: 4 LODs (368 / 2,496 / 10,000 / ~1M tris), 8K textures; $0 both tiers | Large (2–238 MB per LOD). Only for menus or replay close-ups. | Only the "low" (2.1 MB) or "mid" (12.4 MB) zip if wanted | P3 |
| D1 | **ambientCG Grass004, Grass005, Ground037** | **Confirmed** | ambientCG licence page: all assets CC0 1.0; asset pages answer 200 | None. Base for our own pitch shader. | 2K JPG sets | **P1** |
| D2 | **Artificial Turf** (Megascans) | **Confirmed** | Fab: texture set 1K 8.7 MB / 2K 30.2 MB / 4K 37.3 MB; $0 both tiers | Close-up detail only | 1K or 2K set | P2 |
| D3 | **Poly Haven pure skies** (qwantani set, kloofendal_43d_clear) | **Confirmed** | Poly Haven licence page: all assets CC0; asset page answers 200 | Large EXR files at high resolution; take 2K | 2K EXR/HDR | **P1** |
| D4 | **Flood light 02** (Chamod1999) | **Confirmed** | Fab: 2,790 tris, 1 material, 23 textures up to 4096, 74.6 MB zip, CC-BY 4.0 | CC-BY credit. Reduce textures to 512–1K. | FBX zip | P2 |
| D5 | **Bleacher** (Hellz) | **Confirmed** | Fab: 888 tris, 2 materials, CC-BY 4.0 | Only for a small training ground | FBX (0.1 MB) | P3 |
| D6 | **Football stadium with surrounding area** (Myall1) | **Confirmed**, backdrop only | Fab: 47,267 tris, 5 materials, 10 textures at 1024, 4.6 MB, CC-BY 4.0 | Low detail; does not replace our own stadium | FBX zip | P3 |
| E1 | **Free Crowd Cheering Sounds** (Gregor Quendel) | **Confirmed** | Fab: one `.unitypackage` of 40.9 MB, 10 recordings, CC-BY 4.0 | CC-BY credit. Import into a test project first, then copy only the audio. | Unity package | **P1** |
| E2 | Freesound whistles: 218318 (SpliceSound, 3.3 s), 538422 (Rosa-Orenes256, 0.5 s) | **Confirmed** CC0 on each page | Each page links `creativecommons.org/publicdomain/zero/1.0/` | Needs a free Freesound account to download | WAV | **P1** |
| E3 | Freesound kicks: 261267, 555042, 521825, 515908 | **Confirmed** CC0 on each page | Same | 521825 (13.9 s) and 515908 (33.9 s) are multi-kick takes to cut | WAV | **P1** |
| E4 | Freesound crowd: 528799 (goal reaction, 1:33), 113698, 397434 | **Confirmed** CC0 on each page | Same | — | WAV | P2 |
| E5 | **Sonniss GameAudioGDC** | Licence summary **confirmed**; full licence text not read | Page: royalty-free, commercial, no attribution, AI/ML training prohibited; full terms at sonniss.com/gdc-bundle-license | 9–48 GB per year | Not now | P3 |
| F1 | **Kenney Particle Pack** (80 textures, 512 px) | **Confirmed** | kenney.nl page: CC0 licence link | None | Zip | **P1** |
| F2 | Kenney Smoke Particles | Page **not opened** (it refused an automated request); only seen as a link on F1's page | — | Check the licence on the page before downloading | Zip | P3 |
| G1 | Quaternius Universal Animation Library (free part) | **Confirmed** CC0 on its page | Different skeleton from Mixamo; fallback only | — | Not now | P3 |
| R1 | NoEdge rigged males | **Rejected** | Fab: 62,192 and 63,938 tris, **21 materials, 33 textures at 4096**, 67–80 MB; Professional tier $9.99 | Far too heavy for 22 players on Iris Xe | — | — |
| R2 | Low Poly Soccer Player (PropShop) | **Rejected** | Fab gives no triangle or rig data; printed shirt text | No rig, unclear specs | — | — |
| R3 | Real stadiums (Ekana, Commerzbank Arena, Cheltenham, Nottingham, Perge) | **Rejected** | Names on Fab | Project rule: no real stadiums | — | — |
| R4 | Unreal-only items (OverCrowd stand, MetaHuman / City Sample crowds, Niagara VFX, 59 Crowd Idle on the UE5 Mannequin) | **Rejected** | Formats on Fab are Unreal-only or UE skeleton | Not usable in Unity without rebuilding | — | — |

## 2. Licences (what each one allows)

| Licence | Assets | Commercial game | Modify | Redistribute | Credit | Account or platform conditions | Source |
|---|---|---|---|---|---|---|---|
| Fab Standard (Personal or Professional) | B2, B3, C1, C2, D2 | Yes | Yes | Only inside our game; not the raw files on their own, free or paid | Not required | Fab account. **Personal tier:** only if you and related entities earned under **US$100,000** in gross revenue from digital-content business in the last 12 months (advances and funds raised count). You need not upgrade if you pass that after acquiring. Both tiers give the same rights. | https://www.fab.com/eula (summary and §"Niveau de licence") |
| CC BY 4.0 (via Fab) | B1, D4, D5, D6, E1 | Yes | Yes | Yes | **Required**: author name, licence link, note of changes | Fab account | https://creativecommons.org/licenses/by/4.0/ (linked by Fab's licence list) |
| Adobe Mixamo | A1–A3 | Yes, royalty-free, "including … video games" | Yes (FAQ does not restrict it) | **Not stated in the FAQ**. We ship clips only inside the build, never as loose files (conservative reading) | Not required by the FAQ | Free Adobe ID; not for Enterprise/Federated IDs or China country codes | https://helpx.adobe.com/creative-cloud/faq/mixamo-faq.html |
| CC0 | D1, D3, E2–E4, F1, G1 | Yes | Yes | Yes | No | Freesound needs a free account to download | ambientCG, Poly Haven and Kenney licence pages; each Freesound page |
| Sonniss GDC licence | E5 | Yes (media production) | — | Not checked (full text not read) | No | AI/ML training prohibited | https://sonniss.com/gdc-bundle-license/ |

After delivery each asset gets a row in `docs/asset-licence-log.md`, with the CC-BY credit text and a copy of the licence file from its download.

## 3. Mixamo animations

### 3.1 Soccer Game Pack: all 54 clips (from the pack's own data)

Durations are at Mixamo's 30 fps. "loop" = the pack marks the clip as loopable.

**Keeper (22):**
- **Idle:** idle 4.6 s loop; idle 3.3 s loop (the separate clips are named "Idle Without Ball" and "Idle Holding Ball").
- **Footwork:** sidestep 0.5 s loop ×2 (left and right).
- **Gathering the ball:** scoop 2.6 s.
- **Catches:** 2.07 s, 1.23 s, 2.7 s and 2.73 s (low, medium, high, jump).
- **Blocks:** body block 2.63 s, 2.43 s and one more (left and right).
- **Saves and misses:** diving save 3.4 s and 3.23 s (left and right); miss (jump and miss) 2.93 s.
- **Distribution:** rolling pass 3.13 s; placing ball 3.53 s and 7.97 s (short, long); overhand throw 2.83 s; drop kick 3.9 s.
- **Directing:** 7.17 s and 7.67 s.

**Field players (32):**
- **Idle:** offensive idle 10.5 s loop.
- **Restarts:** throw in 2.77 s.
- **Ball control:** receive soccerball 5.1 s; kick up 1.3 s; kick soccerball ×2 (0.57 s, loop); kneeing ×2; header soccerball ×2; stall ×4.
- **Transitions:** transition 0.77 s (low kick to idle).
- **Shots:** penalty kick; scissor kick; strike forward jog.
- **Tackles and falls:** soccer tackle ×3 (slide tackle, fall over a tackle running, fall over a tackle standing); soccer trip; fallen idle; standing up.
- **Jogs:** forward, backward, strafe left, strafe right, forward diagonal ×2, backward diagonal ×2.

The keepy-up clips (kick, knee, stall, header soccerball) are juggling, not match actions: menu or celebration use only.

### 3.2 Coverage check

| Needed | Status | Clip(s) |
|---|---|---|
| Jog (8 directions) | In the pack | jog forward / backward / strafes / diagonals |
| Run, sprint | **Not in pack**, single clips | Standard Run, Medium Run, Sprint, Two Cycle Sprint |
| Walk | **Not in pack** | Walking, Start Walking |
| Stop | **Not in pack** | Run To Stop ("Fast Stop From Full Run") |
| Turn | **Not in pack** | Standing Turn Left 90 / Right 90, Sprint Turn, Walking Turn 180 |
| Pass | **Not in pack** | Soccer Pass |
| Shot | In the pack | penalty kick, strike forward jog, scissor kick; plus single Chip |
| Dribble | **Not in pack** | Dribble ("Forward Jog Dribbling") |
| Receive / first touch | In the pack + single clip | receive soccerball; single Receive (chest) |
| Header | **Not in pack** (except juggling) | Soccer Header, Header (idle) |
| Tackle (slide) | In the pack | soccer tackle |
| Standing tackle / shoulder challenge | **Missing in Mixamo** | — (blend from the slide-tackle start; or an original clip later) |
| Jump and landing | **Not in pack** | Standing Jump, Running Jump, Standing Jump Running Landing |
| Fall and get up | In the pack | soccer trip, fallen idle, standing up; extra single clips: Getting Up (from back, from stomach) |
| Keeper: ready stance, sidestep, dive, catch, block, distribution | In the pack | see §3.1 |
| Keeper: get up after a dive | **Missing as a keeper clip** | Getting Up (from back / stomach) as a stand-in |
| Keeper: punch / tip over the bar | **Missing in Mixamo** (no such clip found) | Later: original clip, or a block clip |
| Celebration | **Not in pack** | Victory, Cheering, Fist Pump |
| Crowd | **Not in pack** | Cheering While Sitting (several), Clapping (seated), Sitting Clap |

### 3.3 Single clips to download (beyond the pack)

Soccer Pass · Soccer Header · Header · Dribble · Chip · Receive (chest) · Soccer Idle · Goalie Throw · Standard Run · Sprint · Two Cycle Sprint · Run To Stop · Walking · Start Walking · Standing Turn Left 90 · Standing Turn Right 90 · Sprint Turn · Standing Jump · Running Jump · Standing Jump Running Landing · Getting Up (from back) · Getting Up (from stomach) · Victory · Cheering · Fist Pump · Cheering While Sitting (2–3 variants) · Clapping (seated).

**Settings for every clip:**
- Format "FBX for Unity", 30 fps, keyframe reduction "none".
- Character: Y Bot.
- "In Place": tick it for locomotion clips that offer it; for all others leave it off.

### 3.4 One skeleton for everything

1. Every Mixamo download is on the same `mixamorig` skeleton. Y Bot gives the reference avatar.
2. **The Hadaf body (B1) is uploaded once to Mixamo's auto-rigger** ("Upload Character") or rigged in Blender onto a copy of the Mixamo skeleton. Either way it ends on the same bone names.
3. In Unity every FBX is imported as **Humanoid**. Clips use the body's avatar, and the 54 + ~28 clips play through one Animator Controller for all 20 field players, plus a keeper sub-state machine.
4. **Root motion:** the simulation owns positions. Clips are imported with "Root Transform Position (XZ) → Bake Into Pose", rotation baked, and `applyRootMotion = false`. Animation speed is matched to the simulated speed, and positions never come from the animation. The M3 presentation layer already places players from the simulation's positions, and the simulation does not change.
5. **Clothes** (B2 and our boots) are skinned to the same skeleton in Blender with weights copied from the body. Each player is then one skinned mesh.

## 4. Characters and kits

| Question | Answer and evidence |
|---|---|
| Can the kit go on a Mixamo character? | **Not directly.** The kit is three unrigged meshes in A-pose with cm units (Fab data and 3D viewer). Mixamo characters are T-pose. |
| Does it really fit the body and skeleton? | **Unknown until tested.** The kit was modelled on the seller's own mannequin, not on B1. Proportions will differ. |
| Manual Blender work? | **Yes, certain.** Scale cm→m. Pose B1 into the kit's A-pose, or the reverse. Shrink-wrap and adjust the cloth to the body. Decimate the kit from 48k to ~8–10k tris. Copy skin weights from the body. Delete the body faces under the clothes. Join into one mesh. Bake new 1K–2K textures. Estimate: 1–2 days of Blender work for the first player, then minutes per variant. |
| Different teams, colours, numbers, boots? | **Yes, by design.** One mesh and one material, with a team texture (base colour and pattern) plus a number decal through a per-renderer property block. That gives 2 team kits + 2 keeper kits + referee, and numbers 1–99, with no extra meshes. Boots: one original model, colours in the same texture. Skin tones and hair: a few original variants. Licence: the Fab Standard licence allows modification. |

## 5. Performance estimate for 22 players (plus 2 keepers' parts, referee)

**These are estimates from the published figures, not measurements.** Real numbers come from `run-benchmark.ps1` after each integration step.

- **Baseline (measured, M3):** about 281–290 average fps in the 300 s benchmark, with simple capsule players (on battery).
- **Target:** 60 fps on Iris Xe at 1080p "Medium", with the simulation's step cost unchanged (avg 212–264 µs per tick).

### 5.1 Per player (LOD0)

| Part | As delivered | Our budget | How |
|---|---|---|---|
| Body + head (B1) | 26,748 tris | ~9k (only the visible parts) | Delete faces under the clothes; decimate |
| Kit (B2) | 48,416 tris | ~8k | Decimate and retopology; the normal map keeps the folds |
| Boots (original) | — | ~1.5k | Model simply |
| Hair (original) | — | ~1k | Cards |
| **Total LOD0** | **~75k** | **~19–20k** | |
| Materials | 5 (2 + 3) | 1–2 | One atlas per player: body + kit |
| Textures | 8 at 4K + 2 at 2K | 3 at 1K–2K (albedo, normal, mask) | Rebake in Blender |
| Bones | Mixamo skeleton (about 65 bones with fingers; to count after download) | ~25–30 influence bones | Fingers can be dropped at LOD1 |

### 5.2 Whole match

| | As delivered (×25) | With budget |
|---|---|---|
| Skinned triangles | ~1.9M | ~480k at LOD0. With LOD1 (~8k) and LOD2 (~3k) on the broadcast camera, ~150–250k |
| Skinned mesh renderers | 25 × 5 meshes = 125 | 25 |
| Draw calls for players (plus shadow pass) | ~125 + shadows | ~25–50 + shadows |
| Texture memory | 8 × 4K × kit ≈ 170 MB for one kit design, more for others | ~2–3 MB per kit at 1K (BC7); ~40 MB in total for all kits |

### 5.3 Model and animation file sizes (as published)

| Item | Size |
|---|---|
| Kit zip | 95 MB |
| Body zip | 5.5 MB |
| Ball zip | 10 MB |
| Floodlight zip | 75 MB |
| Crowd sound package | 41 MB |
| Mixamo clips | Usually a few MB per FBX (not measured here). Inside Unity, compressed clips are much smaller; we measure after import. |

### 5.4 Skinned meshes, LOD and instancing

- **Skinned mesh cost:** 25 skinned meshes are well within normal URP limits. Unity 6 URP can skin on the GPU, which helps the CPU on a 4-core laptop. With 19–20k tris each, skinning is small next to shadows and post-processing.
- **GPU instancing does not apply to skinned meshes.** Players rely on the SRP Batcher (same shader for all players) and LODGroup.
- **Instancing applies to:** the crowd, the adboards, the seats and the floodlight heads.

### 5.5 Crowd, lights and grass on Iris Xe and 16 GB

| Area | Plan | Rough cost |
|---|---|---|
| **Crowd** | Not skinned. Seated spectators are instanced low-poly meshes (~300–800 tris) or two-sided cards. Their animation (from Mixamo "Cheering While Sitting" and "Clapping") is baked into a vertex-animation texture. The camera rarely shows the crowd close. Options: Low = cards only; Medium = ~5–8k instanced; High = more. | 1–3 draw calls per block with GPU instancing |
| **Lights** | One real-time directional light with shadows: 2 cascades, shadow distance ~60–80 m around the ball. Floodlights are emissive meshes plus baked or light-probe light, not dozens of shadowed point lights. The HDRI is for sky and ambient only. Post-processing is light: tonemapping and bloom on Medium. | — |
| **Grass** | A shader on the pitch plane: mow stripes, line mask, wear mask, 2K ambientCG textures. No grass blade geometry on Low/Medium; an optional detail layer on High. | — |
| **Memory** | All the above stays under ~1 GB of assets in RAM, well inside 16 GB. Iris Xe uses shared system memory, so texture budgets are kept modest. | — |
| **Quality presets** | Low / Medium / High control resolution scale, shadows, crowd density, LOD bias and post-processing. They never change the simulation. | — |

## 6. Final download list (in order)

**Download first (P1):**
1. Mixamo **Soccer Game Pack** (FBX for Unity, 30 fps, on Y Bot)
2. Mixamo **single clips** in §3.3
3. Mixamo **Y Bot** (FBX for Unity, T-pose)
4. Fab **Male Character Base – Rigged** (Braingapps) – https://www.fab.com/listings/774321cc-4838-4690-b866-7dbaa227e6c3
5. Fab **Soccer Outfit Kit 01** – https://www.fab.com/listings/29b9b98c-9e8e-4e17-abf4-b65b0afeb7a8
6. Fab **Generic Soccer Ball Low-poly PBR** – https://www.fab.com/listings/c59375c6-c63e-4f23-a34b-a4cb051d47b5
7. Fab **Free Crowd Cheering Sounds** – https://www.fab.com/listings/76688ccd-ca05-44a8-a281-0053f27cc9ad
8. Freesound CC0: whistles **218318**, **538422**; kicks **261267**, **555042**, **521825**, **515908**
9. ambientCG **Grass004**, **Grass005**, **Ground037** (2K JPG)
10. Poly Haven **qwantani** pure skies (dawn, noon, late afternoon, dusk, night) and **kloofendal_43d_clear_puresky** (2K)
11. Kenney **Particle Pack** – https://kenney.nl/assets/particle-pack

**Can wait (P2):**
- Artificial Turf 1K/2K
- Flood light 02
- Freesound crowd 528799, 113698, 397434

**Optional (P3):**
- Worn Football (low/mid only)
- Bleacher
- Stadium backdrop
- Male Base Mesh (PolyOne)
- Quaternius
- Sonniss
- Kenney Smoke

**Avoid:**
- NoEdge characters (too heavy; paid Professional tier)
- Low Poly Soccer Player
- Any real stadium or club
- Unreal-only packs
- Megascans RAW/high LODs and 4K/8K texture sets
- Sonniss full bundles: don't download the whole set

**Delivery:** `Resources-M4/` outside `ressorses/`, one sub-folder per source (`Mixamo/`, `Fab/<asset>/`, `Freesound/`, `ambientCG/`, `PolyHaven/`, `Kenney/`). Keep the original zips: I work on copies only.

## 7. After delivery (and only after the user's go-ahead)

1. Read each file; log the licence (with CC-BY credits) in `docs/asset-licence-log.md`.
2. Blender check: bone names, scale, pose, UVs, triangle counts, texture sizes. Write down the real figures, replacing the estimates in §5.
3. Fit the kit to the body (§4), rig it to the Mixamo skeleton, and make LODs, as copies under `art/` and `game/Assets/ThirdParty/`.
4. Integrate in steps: one player → 22 players → keepers → ball → pitch → lights → crowd → audio → VFX. Run the simulation tests and the benchmark after each step. Simulation, physics and controls are not touched.
