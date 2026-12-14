# M4 asset candidates (hybrid strategy)

Version 0.1 · Researched 2026-12-14 in the built-in browser · Status: **waiting for the user to download**

Nothing on this list has been bought, downloaded or imported. The user downloads, then puts the files in `Resources-M4/` (see the end of this file). Licences and prices below were read from each page on 2026-12-14. Fab prices come from the listing's own licence data. Recheck any page before downloading, because sellers can change terms.

## How to read this list

- **Priority:** P1 = needed for the M4 exit criteria. P2 = clear gain, take it if time allows. P3 = optional or a fallback.
- **Fab "Personal" vs "Professional":** many Fab items are free only on the Personal tier, and the Professional tier costs money. Fab's standard terms limit the Personal tier to individuals and small studios under a revenue threshold (check the Fab licence page when downloading). Where the Professional tier is not $0, the item is marked. I picked such items only where nothing equal was free on both tiers.
- **CC-BY:** free, commercial use allowed, but the author's name must appear in the credits. Each one gets a row in `docs/asset-licence-log.md` with the credit text.
- **CC0:** no conditions.
- **Unity 6:** FBX, glTF and PNG/EXR import in Unity 6 without plug-ins (glTF needs the free `com.unity.cloud.gltfast` package from Unity's registry). "Unreal-only" items were rejected.
- **Rules that removed items:** real stadiums, clubs or brands (no-real-names rule); AI-generated listings; Unreal-only formats; character models too heavy for 22 players on Iris Xe.

## 1. Characters, rig and animation (one skeleton for everything)

The key decision is **one shared skeleton**. Mixamo characters and animations share one humanoid skeleton. Unity's Humanoid avatar retargets Mixamo clips onto any humanoid rig, so the football clips also work on the Hadaf player mesh. Players and keepers all use the same Animator.

| # | Asset | Preview | Page | Licence | Price | Unity 6 | Why | Priority | Use in Hadaf |
|---|---|---|---|---|---|---|---|---|---|
| 1 | **Mixamo: football animations** (search "soccer", 124 results). Field players: Soccer Pass, Soccer Tackle ×3 (slide tackle, fall over a tackle while running or standing), Soccer Header, Header, Soccer Penalty Kick, Chip, Strike Forward Jog, Scissor Kick, Dribble, Receive (chest), Receive Soccerball, Soccer Idle, Offensive Idle, Soccer Jog forward/backward/strafe/diagonals (8), Throw In, Soccer Trip, Fallen Idle, Standing Up, Soccer Spin, Transition. Keeper (24): Diving Save L/R, Catch low/medium/high/jump/running jump, Body Block L/R, Sidestep L/R, Scoop, Drop Kick, Overhand Throw ×2, Rolling Pass, Placing Ball short/long, Directing, Idle with and without ball, Miss. | Shown live on mixamo.com (3D viewer on the page) | https://www.mixamo.com/#/?query=soccer&type=Motion%2CMotionPack | Adobe Mixamo terms: free with an Adobe ID, no subscription; royalty-free for personal and commercial projects, games included. You may not redistribute the raw files as an asset pack. Not available to Enterprise/Federated IDs. | $0 | FBX for Unity, Humanoid rig | The only free source found with a full football + keeper set on one skeleton. Fab has no free football animation set; the ones there are Unreal-only. | **P1** | Animator for players and keepers. The simulation still decides everything; animation only follows it. |
| 2 | **Mixamo: Soccer Game Pack** (54 animations in one download) | Same viewer | Same search, the "Soccer Game Pack" card | Same as #1 | $0 | FBX | One download instead of ~50, probably the same clips as #1 (to check after download) | **P1** | Same as #1 |
| 3 | **Mixamo: locomotion** for sprint and turns: Sprint, Two Cycle Sprint, Idle To Sprint, Sprint Turn, Standard Run, Running Jump, Medium Run, Standing Turn Left/Right 90, Standing Jump, Standing Jump Running Landing, Walking | Viewer | https://www.mixamo.com/#/?query=sprint&type=Motion%2CMotionPack (207 results) | Same as #1 | $0 | FBX | The soccer set has jogs but no sprint, walk, turn-in-place or landing | **P1** | Blend tree speed 0→sprint, turn, jump and landing |
| 4 | **Mixamo character "Y Bot" or "X Bot"** | Viewer | https://www.mixamo.com/#/?type=Character | Same as #1 | $0 | FBX | Clean reference body on the native skeleton; used to check each clip before retargeting | **P1** | Test rig only (not shipped) |
| 5 | **Soccer Outfit Kit 01** (Paradoox): shirt, shorts, socks, boots; 4K PBR | https://media.fab.com/image_previews/gallery_images/838c02c3-e486-46d7-98e5-5f416f462b02/baf56364-8682-4e1d-bffc-b9cd67e43676.jpg | https://www.fab.com/listings/29b9b98c-9e8e-4e17-abf4-b65b0afeb7a8 | Fab Standard licence, Personal **and** Professional both $0 | $0 | FBX, glTF/GLB, USDZ | Realistic kit, free on both tiers; no brand marks in the preview (to confirm after download) | **P1** | The kit worn by Hadaf players. We recolour it per team, add our own numbers and crest, and drop the textures to 1K–2K for Iris Xe. |
| 6 | **Free Pack – Male Base Mesh** (PolyOne Studio), 8.7k tris, unrigged T-pose | https://media.fab.com/image_previews/gallery_images/c86a9edc-dc65-420a-84f3-b92702c48f0e/82dd41fe-6826-4e20-a275-fb13b6ec2ef0.jpg | https://www.fab.com/listings/6ea2f53a-fe66-4c16-8a6b-7ffa2037075c | Personal $0, **Professional $0.99** | $0 (Personal) | FBX | A light realistic body (8.7k tris) under the kit; we rig it to the Mixamo skeleton with Mixamo's auto-rigger or Blender | **P2** | Player body under the kit |
| 7 | **Quaternius Universal Animation Library**: free part of 120+ (jog, sprint, 8-way locomotion), with and without root motion | https://quaternius.com/assets/images/fullres/universalanimationlibrary.jpg | https://quaternius.com/packs/universalanimationlibrary.html | CC0 | Free part $0; full kit on Patreon (not needed) | FBX/GLB, tested by the author in Unity | Fallback for locomotion if a Mixamo clip retargets badly | P3 | Fallback only |

**Rejected:** NoEdge realistic males (Professional tier $9.99–$23.99; facial rig, subsurface scattering and 6+ materials, too heavy ×22 on Iris Xe). Low Poly Soccer Player (PropShop, CC-BY): no rig is stated and the shirt carries printed text. Modular Humanoid (CC-BY): stylized, 256 px textures. Fab "59 Crowd Idle mocap": UE5 Mannequin skeleton only.

## 2. Stadium, pitch and lighting

Free stadiums on Fab are either real places (Ekana, Commerzbank Arena, Cheltenham, Nottingham, Perge: excluded by the no-real-stadiums rule), Unreal-only (OverCrowd Modular Stand, Olympic Park), or a tiny distant model. So the **stadium is an original Hadaf build** (modular stand pieces made in Blender or ProBuilder), dressed with the free pieces below.

| # | Asset | Preview | Page | Licence | Price | Unity 6 | Why | Priority | Use |
|---|---|---|---|---|---|---|---|---|---|
| 8 | **ambientCG Grass004 / Grass005** (green lawn, dense and short), plus Ground037 for the worn goalmouth | Preview on each page | https://ambientcg.com/view?id=Grass004 · https://ambientcg.com/view?id=Grass005 · https://ambientcg.com/view?id=Ground037 | CC0 (ambientCG licence page) | $0 | PNG PBR sets (pick 1K or 2K JPG) | Base for an original mowed-stripe pitch shader | **P1** | Pitch material: our own stripes, lines and wear mask on top |
| 9 | **Artificial Turf** (Quixel Megascans), three variants | https://media.fab.com/image_previews/gallery_images/66d768f8-c74a-464a-8d21-d34ef58e063c/db2fa544-56d7-4082-b988-18bd1f93e2c3.jpeg | https://www.fab.com/listings/41bf9394-8a92-49ab-bafb-82ae309e131d | Fab, Personal and Professional $0 | $0 | Texture set + glTF | Close-up detail for the camera near the ball | P2 | Detail normal for the pitch |
| 10 | **Poly Haven pure-sky HDRIs:** qwantani series (dawn, morning, noon, late afternoon, dusk 1/2, sunset, night) and kloofendal_43d_clear | Page thumbnails | https://polyhaven.com/a/qwantani_dusk_2_puresky (and the others by id) | CC0 | $0 | EXR/HDR (take 2K for the sky, 1K for ambient) | One location from day to night with no ground in the image | **P1** | Sky and ambient light presets: day, evening, night |
| 11 | **Flood light 02** (Chamod1999), PBR 1K/2K/4K | https://media.fab.com/image_previews/gallery_images/b09a4958-08f4-4102-84cc-b0229165bd0c/a20d4008-ba4e-4c4f-b25b-d3de91523aad.jpeg | https://www.fab.com/listings/391eb093-0034-41f2-b76b-4ed58d59bd40 | **CC-BY** (credit the author) | $0 | FBX | A ready floodlight head; we put it on our own masts | P2 | Floodlight heads on our masts; light comes from baked and real-time lights we set up |
| 12 | **Bleacher** (Hellz), 444 faces, 1K–4K PBR | https://media.fab.com/image_previews/gallery_images/6d9a0b9d-ee23-46e9-b09d-4eb47b5c2170/7ca6b235-ff49-4b3d-a696-8708de773571.jpeg | https://www.fab.com/listings/6250b777-5152-4661-9c86-f0950ad68273 | **CC-BY** | $0 | FBX/OBJ/GLB/Blend | Very light | P3 | Small training ground only |
| 13 | **Football stadium with surrounding area** (Myall1), 41k polys, generic oval | https://media.fab.com/image_previews/gallery_images/587f492a-8dc4-4c4a-a2e5-02726c373955/de1bd153-0dc8-4215-9d7c-273dd4cd5881.jpeg | https://www.fab.com/listings/3efb589d-748b-4428-a5c6-273dd9f216a0 | **CC-BY** | $0 | FBX | Low detail; only as a far backdrop or a layout reference | P3 | Optional backdrop outside the stadium |

## 3. Ball

| # | Asset | Preview | Page | Licence | Price | Unity 6 | Why | Priority | Use |
|---|---|---|---|---|---|---|---|---|---|
| 14 | **Generic Soccer Ball Low-poly PBR** (Max3d), 1,440 tris, 4K PBR (metallic) | https://media.fab.com/image_previews/gallery_images/1d988d0a-4166-4ce9-b4db-09547a0b2fb8/9ad784b3-d9a8-452a-8cb3-2130bb6fa221.png | https://www.fab.com/listings/c59375c6-c63e-4f23-a34b-a4cb051d47b5 | Fab, Personal and Professional $0 | $0 | FBX | Light, clean, free on both tiers; classic panels with no brand | **P1** | The match ball mesh. We make our own Hadaf panel texture on its UVs, and the 4K texture goes down to 1K. Physics stay in the simulation. |
| 15 | **Worn Football** (Quixel Megascans), scanned | https://media.fab.com/image_previews/gallery_images/0d9e179f-50f2-4f16-b3fe-0845989c9481/e0c47dee-b525-42bb-bf94-75bf1b75cdfd.jpeg | https://www.fab.com/listings/ffba6d80-3166-4648-a7e3-3f90e6a60131 | Fab, Personal and Professional $0 | $0 | FBX, glTF | Realistic leather detail for close-ups | P3 | Menu or replay close-up only |

## 4. Crowd

No free 3D crowd on Fab works in Unity: MetaHuman and City Sample are Unreal-only, and the "people ×5" packs have no stated licence detail, so they were not taken. Plan: an **original Hadaf crowd**. Mixamo characters #4 with Mixamo cheering and clapping clips are baked into a few low-poly impostor cards / GPU-instanced meshes. This is cheap on Iris Xe and has no licence risk.

| # | Asset | Page | Licence | Price | Why | Priority | Use |
|---|---|---|---|---|---|---|---|
| 16 | Mixamo cheering, clapping, idle clips (search "cheering", "clapping") | https://www.mixamo.com | Same as #1 | $0 | Same skeleton as the players | P2 | Baked into the instanced crowd |

## 5. Audio

| # | Asset | Preview | Page | Licence | Price | Why | Priority | Use |
|---|---|---|---|---|---|---|---|---|
| 17 | **Free Crowd Cheering Sounds** (Gregor Quendel), 10 recordings (strong, soft, rhythmic cheering, ambience) | https://media.fab.com/image_previews/gallery_images/47d24b72-844d-48a0-9c2b-fd016d662eaf/69b5dee0-d0f1-4627-9326-887ec4784f6a.jpg | https://www.fab.com/listings/76688ccd-ca05-44a8-a281-0053f27cc9ad | **CC-BY** | $0 | A complete crowd bed in one pack, with a Unity format listed | **P1** | Crowd loops and goal swells |
| 18 | **Freesound CC0 whistles:** "Referee whistle blow, gymnasium" (SpliceSound), "Referee whistle sound" (Rosa-Orenes256) | Player on page | https://freesound.org/people/SpliceSound/sounds/218318/ · https://freesound.org/people/Rosa-Orenes256/sounds/538422/ | CC0 (search filtered to CC0; recheck on each page) | $0 (free Freesound account needed to download) | Referee whistle | **P1** | Kick-off, foul, half-time, full-time |
| 19 | **Freesound CC0 kicks:** "Soccer Kick" (musita182), "Soccer Ball Kick" (bittermelonheart), "SoccerBallKick" (purchasing102), "Soccer kicks" (padpad) | Player | https://freesound.org/people/musita182/sounds/261267/ · https://freesound.org/people/bittermelonheart/sounds/555042/ · https://freesound.org/people/purchasing102/sounds/521825/ · https://freesound.org/people/padpad/sounds/515908/ | CC0 | $0 | Ball contact sounds | **P1** | Pass, shot and touch sounds (volume and pitch follow strike strength) |
| 20 | **Freesound CC0 crowd:** "19 Football Crowd – Reaction To Goal" (D.jones), "goalloop" (huubjeroen), "Crowd Cheer" (FoolBoyMedia) | Player | https://freesound.org/people/D.jones/sounds/528799/ · https://freesound.org/people/huubjeroen/sounds/113698/ · https://freesound.org/people/FoolBoyMedia/sounds/397434/ | CC0 | $0 | Real football goal reaction | P2 | Goal reaction layer |
| 21 | **Sonniss GameAudioGDC bundles** (2015–2024 and 2026) | — | https://sonniss.com/gameaudiogdc | Royalty-free, commercial use, no attribution; AI/ML training not allowed; raw files not redistributable | $0 | A huge pro library. Each year is 9–48 GB, so take **one part only** if needed (net impacts, body impacts, UI) | P3 | Extra impacts and UI sounds |

## 6. VFX

There are no Unity VFX on Fab that fit (most are Niagara for Unreal). VFX are **original**: Unity's built-in Particle System and VFX Graph, with CC0 textures.

| # | Asset | Preview | Page | Licence | Price | Why | Priority | Use |
|---|---|---|---|---|---|---|---|---|
| 22 | **Kenney Particle Pack**, 80 textures at 512×512 | https://kenney.nl/media/pages/assets/particle-pack/d50c7fc9b6-1677578655/preview.png | https://kenney.nl/assets/particle-pack | CC0 | $0 | Sparks, smoke, stars, flares | **P1** | Goal burst, confetti, turf kick-up, slide-tackle dust, floodlight flare |
| 23 | **Kenney Smoke Particles** (same series) | Page (linked from the Particle Pack page) | https://kenney.nl/assets/smoke-particles | CC0 | $0 | Soft smoke sheets | P3 | Night-match haze |

## 7. Original Hadaf work (not downloaded; we make these)

HUD and menus, start screen, results and statistics screens, card graphics, team crests and kits (no real teams), adboards with invented sponsors, the stadium shell and stands, the pitch shader (stripes, lines, wear), goal posts and net (cloth or a vertex shader), the crowd impostor system, the light presets, the VFX listed above, and UI sounds. Gameplay goes first: graphics read the simulation and never write to it. Every effect gets a quality setting, and the 60 FPS target on Iris Xe is checked with `run-benchmark.ps1`.

## 8. What the user downloads (short list)

| Order | What | Where | Account |
|---|---|---|---|
| 1 | Mixamo "Soccer Game Pack" + the clips in #1/#3 not in the pack, **FBX for Unity, 30 fps, "In Place" off for locomotion**, skin: Y Bot | mixamo.com | Adobe ID (free) |
| 2 | Mixamo characters Y Bot and X Bot (FBX for Unity, T-pose) | mixamo.com | Adobe ID |
| 3 | Soccer Outfit Kit 01 (FBX) | Fab | Epic account |
| 4 | Generic Soccer Ball Low-poly PBR (FBX) | Fab | Epic account |
| 5 | Free Crowd Cheering Sounds | Fab | Epic account |
| 6 | ambientCG Grass004, Grass005, Ground037 (2K JPG) | ambientcg.com | none |
| 7 | Poly Haven qwantani sky set (2K EXR) + kloofendal_43d_clear_puresky | polyhaven.com | none |
| 8 | Freesound sounds in #18–#20 | freesound.org | Freesound (free) |
| 9 | Kenney Particle Pack | kenney.nl | none |
| P2/P3 if you wish | #6, #9, #11, #12, #13, #15, #21, #23, Mixamo cheering clips | as above | |

**Delivery folder:** `Resources-M4/` (anywhere you like, outside `ressorses/`), one sub-folder per source: `Mixamo/`, `Fab/<asset name>/`, `ambientCG/`, `PolyHaven/`, `Freesound/`, `Kenney/`. Please keep the original zip files; I work on copies only.

## 9. After delivery (what I do)

1. Read each file, check the licence text in the download, and add a row to `docs/asset-licence-log.md` (CC-BY credits included).
2. Check in Blender: skeleton and bone names, scale (1 unit = 1 m), T-pose, UVs, triangle counts, texture sizes.
3. Copy into `game/Assets/ThirdParty/<source>/` (originals untouched). Import as Humanoid, check the retarget on Y Bot, then on the Hadaf body.
4. Integrate one piece at a time behind the existing presentation layer, with the simulation tests and the benchmark after each piece.
