# Project Football — Research Knowledge Base

Version 1.1 · Last reviewed: 9 December 2026

## How to use this document

This is Part A of the Project Football research: the knowledge base the coding agent reads, cites and keeps up to date. The Master Prompt (Part B) is in `docs/master-prompt.md`. The reference-image library is analysed in `docs/reference-index.md`.

Every link was checked by web search on 9 December 2026. Facts that change over time are dated where they appear: engine versions, prices, licence limits and the current Laws of the Game. Re-verify them in Phase 1 before relying on them.

## A1. Executive summary

A convincing football game rests on four tightly coupled systems: rules, ball aerodynamics, data-driven animation and team-level AI. All four have strong public references. The agent should build each one against a written specification and an automated test.

Ten findings shaped the Master Prompt:

1. **Rules have one authoritative source.** The IFAB *Laws of the Game* are versioned every season. The 2026/27 edition took effect on 1 July 2026. The 2025/26 edition added an eight-second limit on goalkeepers holding the ball, with a corner kick as the sanction. The rules engine must be data-driven and tagged with the edition it implements.
2. **A football is not a generic rigid body.** Its drag coefficient falls sharply above roughly 12–15 m/s (the "drag crisis"). Spin creates Magnus lift, which can reverse at high speed and spin. Low-spin shots can wobble (knuckle effect). The ball needs its own aerodynamic model on a fixed timestep.
3. **Responsive animation is data-driven.** Motion matching is now the industry standard for locomotion. Unreal Engine ships it in the Pose Search plugin, with Motion Warping and Pose Warping alongside. Epic's free Game Animation Sample (500+ animations, updated for UE 5.8 in August 2026) is a working reference. EA described warping motion-captured animation to hit a target point at a set time as far back as FIFA Soccer, which is exactly the ball-contact problem.
4. **Team AI is layered.** Proven designs split a team layer (shape, phase, pressing) from a player layer (steering, actions). Tracking-data research on pitch control scores who controls each patch of grass, which makes a strong positioning evaluator. Reinforcement learning is a later-stage tool: EA reports its FC 26 goalkeepers were trained this way.
5. **Stadiums are a GPU-budget problem.** Grass, crowds and lighting decide the frame time. Use GPU-generated grass blades, data-oriented crowds with levels of detail, and scalability groups from day one.
6. **Engine cost is not the deciding factor.** Unreal is free for games until $1M lifetime gross revenue, then 5%. Unity Personal is free below $200K revenue and funding. Godot is MIT-licensed. The decision should rest on animation tools, an AI agent's ability to edit project files, hardware and the mobile path.
7. **Original content needs a licence trail.** CC0 libraries (Poly Haven, ambientCG) and MakeHuman/MPFB character output (CC0) are safe starting points. Every asset needs an entry in a licence log.
8. **Binary assets need special version control.** Git LFS or Perforce, plus file locking, plus scheduled off-machine backups.
9. **Test gameplay, not compilation.** Both major engines ship frameworks for automated functional tests that can run a level, simulate input and compare screenshots.
10. **Mobile is a separate product phase.** Mobile GPUs are tile-based and thermally limited. Arm's GPU guide, Android's thermal APIs (ADPF) and Unreal's separate mobile renderer all assume you design for it from the start of that phase.

**Read first (in order):** Laws of the Game · Fix Your Timestep! · Game Programming Patterns · Goff, *Power and spin in the beautiful game* · Motion Matching in Unreal Engine (or Unity Animation Rigging) · Game Animation Sample docs · Reynolds, *Steering Behaviors* · Buckland, *Simple Soccer* chapter · Martens et al., *Space and Control in Soccer* · Game AI Pro · Unreal Insights or the Unity profiling guide · Scalability reference · Automation/Test Framework docs · Xbox Accessibility Guidelines · Git LFS. Links are in A2.

## A2. Source library

There are 55 sources in six groups. **Need** marks a source as Essential (E) or Optional (O). "E if UE" or "E if Unity" means it only matters once that engine is chosen. **Access** says whether it is free to read, paid or behind a GDC Vault login. **Scope** says whether it is universal or tied to one engine. Domain numbers (D1–D22) match your 22 research domains.

### Football rules, ball science and football analytics (D3, D4, D7)

| Resource | What it teaches → why it matters here | Need | Access | Scope |
| --- | --- | --- | --- | --- |
| [IFAB — Laws of the Game (current edition)](https://theifab.com/) | Laws 1–17, including field (Law 1), ball (Law 2), fouls (Law 12), offside (Law 11), set pieces and advantage → the single source for the referee, offside and set-piece systems | E | Free | Universal |
| [IFAB — Law changes 2025/26](https://www.theifab.com/law-changes/2025-26/) | Season-by-season wording changes (e.g. goalkeeper 8-second rule, dropped-ball changes) → shows why rules must be data-driven and versioned | E | Free | Universal |
| [Goff — Power and spin in the beautiful game (Physics Today, 2010)](https://physicstoday.aip.org/quick-study/power-and-spin-in-the-beautiful-game) | Drag crisis, Magnus force and spin, explained with real numbers → the core model for ball flight | E | Free | Universal |
| [Goff & Carré — Investigations into soccer aerodynamics via trajectory analysis (Procedia Eng., 2012)](https://eprints.whiterose.ac.uk/id/eprint/98035/) | Drag and lift coefficients measured from filmed ball launches → calibration data and a method for testing simulated trajectories | E | Free (CC BY-NC-ND) | Universal |
| [Carré, Goodwill & Haake — Understanding the effect of seams on the aerodynamics of an association football](https://eprints.whiterose.ac.uk/11156/1/paper_2.pdf) | Seams, transition to turbulence, reverse Magnus at high speed and spin → edge cases for free kicks | O | Free | Universal |
| [Goff, Asai & Hong — Jabulani vs Brazuca drag and knuckle-ball study](https://tsukuba.repo.nii.ac.jp/record/32041/files/JSET_228-3.pdf) | Wind-tunnel drag data, knuckle-ball instability by ball design → tuning low-spin "dipping" shots | O | Free | Universal |
| [Martens, Dick & Brefeld — Space and Control in Soccer (Frontiers, 2021)](https://www.frontiersin.org/articles/10.3389/fspor.2021.676179) | Pitch-control models (incl. Fernández & Bornn 2018) evaluated on Bundesliga tracking data → the evaluator for AI positioning and passing | E | Free | Universal |
| [Fernández & Bornn — Wide Open Spaces (summary, Barça Innovation Hub)](https://elearning.barcainnovationhub.com/?p=3170) | Space occupation vs space generation, value of space → off-ball runs and decoy movement | O | Free | Universal |
| [Kurach et al. — Google Research Football (arXiv 1907.11180)](https://arxiv.org/abs/1907.11180) | Open-source physics-based football environment for RL with benchmark scenarios → a sandbox design to copy for AI training and regression scenarios | O | Free | Universal |
| [EA — How FC creatives made the most human-like goalkeepers (Mar 2026)](https://www.ea.com/news/fc-26-goalkeepers) | Deep-RL goalkeeper positioning; 10% better save rate; overnight training; designer evaluation loop → a credible stretch goal for GK AI | O | Free | Universal |
| [McComas & Sanmiya — Animation Warping for Responsiveness in FIFA Soccer (GDC)](https://gdcvault.com/play/1012342/Animation-Warping-for-Responsiveness-in) | Warping mocap so a foot reaches a target point at a target time → ball-contact alignment | E | GDC Vault | Universal |

### Architecture, design documents, engines and production (D1, D2, D15, D22)

| Resource | What it teaches → why it matters here | Need | Access | Scope |
| --- | --- | --- | --- | --- |
| [Nystrom — Game Programming Patterns](https://gameprogrammingpatterns.com/contents.html) | Game loop, update method, component, event queue, state, object pool, spatial partition → code architecture vocabulary for the agent | E | Free | Universal |
| [Fiedler — Fix Your Timestep!](https://gafferongames.com/post/fix_your_timestep/) | Fixed simulation step, accumulator, interpolated rendering → stable ball physics and deterministic replays | E | Free | Universal |
| [Gregory — Game Engine Architecture, 4th ed. (2026)](https://www.routledge.com/Game-Engine-Architecture-Two-Volume-Set/Gregory/p/book/9781041162599) | Full engine reference; new chapters on rendering, lighting and motion matching → deep reference for every subsystem | O | Paid | Universal |
| [Ryan — The Anatomy of a Design Document, Part 1](https://www.gamedeveloper.com/design/the-anatomy-of-a-design-document-part-1-documentation-guidelines-for-the-game-concept-and-proposal) and [Part 2](https://gamedeveloper.com/design/the-anatomy-of-a-design-document-part-2-documentation-guidelines-for-the-functional-and-technical-specifications) | Concept → proposal → functional spec → technical spec split → the GDD/TDD structure | E | Free | Universal |
| [Keith — Agile Game Development, 2nd ed.](https://www.oreilly.com/library/view/agile-game-development/9780136204831/) | Sprints, acceptance criteria, "find the fun first", stage-gated production → the milestone system | O | Paid | Universal |
| [Unreal Engine licence](https://www.unrealengine.com/license) | Free for games; 5% royalty on lifetime gross above $1M → engine decision | E | Free | UE |
| [Unity plans and pricing changes 2026](https://unity.com/products/pricing-updates) | Personal free up to $200K revenue/funding; Pro $2,310/yr per seat → engine decision | E | Free | Unity |
| [Godot licence](https://godotengine.org/license/) | MIT licence; your game is yours; include the notice → engine decision | E | Free | Godot |

### Animation, characters and Blender (D5, D6, D8, D9)

| Resource | What it teaches → why it matters here | Need | Access | Scope |
| --- | --- | --- | --- | --- |
| [Motion Matching in Unreal Engine](https://dev.epicgames.com/documentation/unreal-engine/motion-matching-in-unreal-engine) | Pose Search schema, databases, trajectory and pose channels → locomotion system | E if UE | Free | UE |
| [Game Animation Sample Project](https://dev.epicgames.com/documentation/unreal-engine/game-animation-sample-project-in-unreal-engine) | Complete working motion-matching character, 500+ free animations → starting rig and data | E if UE | Free | UE |
| [Motion Warping in Unreal Engine](https://dev.epicgames.com/documentation/unreal-engine/motion-warping-in-unreal-engine) | Adjust root motion to align with a target → kicks, headers, tackles meeting the ball | E if UE | Free | UE |
| [Pose Warping in Unreal Engine](https://dev.epicgames.com/documentation/unreal-engine/pose-warping-in-unreal-engine) | Stride and orientation warping → feet that match speed and direction without foot-sliding | E if UE | Free | UE |
| [Clavet — Motion Matching and The Road to Next-Gen Animation (GDC 2016)](https://www.gdcvault.com/play/1022985/Motion-Matching-and-The-Road) | The original production talk on motion matching → the theory behind the engine tools | E | GDC Vault (listed free) | Universal |
| [Ubisoft La Forge — Introducing Learned Motion Matching](https://www.ubisoft.com/en-us/studio/laforge/news/6xXL85Q3bF2vEj76xmnmIu/introducing-learned-motion-matching) and [the paper](https://www.theorangeduck.com/page/learned-motion-matching) | How motion matching works step by step; how to cut its memory cost → scaling the animation database later | O | Free | Universal |
| [Unity Animation Rigging manual](https://docs.unity3d.com/Packages/com.unity.animation.rigging@1.3/manual/index.html) | IK and aim constraints on top of the Animator → foot planting and head look-at | E if Unity | Free | Unity |
| [Blender Manual — Rigify](https://docs.blender.org/manual/en/latest/addons/rigging/rigify) | Meta-rig → generated rig workflow → consistent player skeletons | E | Free | Blender |
| [Blender Manual — glTF 2.0 import/export](https://docs.blender.org/manual/en/dev/addons/scene_gltf2.html) | Metal/rough PBR channels, triangulation, GPU instancing extension → clean export to any engine | E | Free | Blender |
| [MakeHuman / MPFB licence](https://static.makehumancommunity.org/about/license.html) | Core assets CC0; code GPL/AGPL → legally safe base bodies for original players | O | Free | Blender |

### Football AI (D7)

| Resource | What it teaches → why it matters here | Need | Access | Scope |
| --- | --- | --- | --- | --- |
| [Reynolds — Steering Behaviors for Autonomous Characters (GDC 1999)](https://www.red3d.com/cwr/papers/1999/gdc99steer.pdf) | Seek, arrive, pursue, evade, separation; action → steering → locomotion layers → player movement layer | E | Free | Universal |
| [Buckland — Programming Game AI by Example, ch. 4 "Simple Soccer"](https://www.oreilly.com/library/view/programming-game-ai/9781556220784/chapter-70.html) | Tiered team + player AI, support-spot scoring, pass safety checks → first working football AI | E | Paid | Universal |
| [Game AI Pro (all volumes)](https://www.gameaipro.com/) | Behaviour trees, utility AI, tactics, positioning from shipped games → decision-making patterns | E | Free | Universal |
| [StateTree overview (Unreal)](https://dev.epicgames.com/documentation/unreal-engine/overview-of-state-tree-in-unreal-engine) | Hierarchical state machine with selectors and utility considerations → player and referee logic | E if UE | Free | UE |
| [Mass Gameplay overview (Unreal)](https://dev.epicgames.com/documentation/unreal-engine/overview-of-mass-gameplay-in-unreal-engine) | Data-oriented entities with LOD and instanced representation → tens of thousands of crowd members | O | Free | UE |

### Rendering, environment, UI, audio and assets (D10–D14)

| Resource | What it teaches → why it matters here | Need | Access | Scope |
| --- | --- | --- | --- | --- |
| [Wohllaib — Procedural Grass in Ghost of Tsushima (GDC 2021)](https://gdcvault.com/play/1027214/contactUs) | Per-blade GPU grass, clumping, wind, distance tricks → the pitch surface | E | GDC Vault | Universal |
| [Pharr, Jakob & Humphreys — Physically Based Rendering, 4th ed.](https://pbr-book.org/) | Theory of physically based shading and light → material and lighting correctness | O | Free (CC BY-NC-ND) | Universal |
| [Scalability Reference (Unreal)](https://dev.epicgames.com/documentation/unreal-engine/scalability-reference-for-unreal-engine) | sg.\* quality groups, resolution scaling, device profiles → graphics settings menu | E if UE | Free | UE |
| [Lumen Performance Guide (Unreal)](https://dev.epicgames.com/documentation/unreal-engine/lumen-performance-guide-for-unreal-engine) | GI quality vs fps targets, TSR upscaling → stadium lighting budget | E if UE | Free | UE |
| [Physics Sub-Stepping (Unreal)](https://dev.epicgames.com/documentation/unreal-engine/physics-sub-stepping-in-unreal-engine) | Fixed sub-steps inside a variable frame rate → ball and body-contact stability | E if UE | Free | UE |
| [NN/g — 10 Usability Heuristics Applied to Video Games](https://www.nngroup.com/articles/usability-heuristics-applied-video-games/) | Status visibility, consistency, error prevention in game UI → menu and HUD review checklist | E | Free | Universal |
| [Xbox Accessibility Guidelines](https://learn.microsoft.com/en-us/gaming/accessibility/guidelines) and [accessibility resources list](https://devdocs.xbox.com/build/game-principles/accessibility/accessibility-resources) | Text size, contrast, remapping, difficulty, subtitles; also links Game Accessibility Guidelines and AbleGamers APX → UI design system rules | E | Free | Universal |
| [Wwise pricing for games](https://audiokinetic.com/pricing/for-games) | Indie licence free below $250K production budget → adaptive crowd and commentary audio option | O | Free | Universal |
| [Poly Haven licence](https://polyhaven.com/license) and [ambientCG licence](https://docs.ambientcg.com/license) | CC0 HDRIs, textures, models → safe environment materials | E | Free | Universal |
| [Fab licences and pricing](https://dev.epicgames.com/documentation/fab/licenses-and-pricing-in-fab) | Standard vs CC-BY licences, Personal/Professional tiers → avoid accidental licence breaches | O | Free | UE/Universal |

### Version control, testing, profiling, release and mobile (D16–D21)

| Resource | What it teaches → why it matters here | Need | Access | Scope |
| --- | --- | --- | --- | --- |
| [Git LFS](https://git-lfs.github.com/) | Pointer files for large binaries → versioning meshes, textures, audio | E | Free | Universal |
| [Using Perforce as Source Control (Unreal)](https://dev.epicgames.com/documentation/unreal-engine/using-perforce-as-source-control-for-unreal-engine) | Check-out/lock workflow for binary .uasset files, typemaps → avoiding unmergeable conflicts | O | Free | UE |
| [Automation Test Framework (Unreal)](https://dev.epicgames.com/documentation/unreal-engine/automation-test-framework-in-unreal-engine) and [Functional Testing](https://dev.epicgames.com/documentation/unreal-engine/functional-testing-in-unreal-engine) | Unit, feature, level, input-simulation and screenshot-comparison tests → automated gameplay QA | E if UE | Free | UE |
| [Unity Test Framework](https://docs.unity.com/en-us/engine/current/manual/programming-environment/test-framework-introduction) | Edit Mode and Play Mode tests, command-line runs → automated gameplay QA | E if Unity | Free | Unity |
| [Unreal Insights](https://dev.epicgames.com/documentation/unreal-engine/unreal-insights-in-unreal-engine) | Timing, memory and networking traces → frame-time and memory budgets | E if UE | Free | UE |
| [Ultimate guide to profiling Unity games (Unity 6 edition)](https://unity.com/resources/ultimate-guide-to-profiling-unity-games-unity-6) | Profiler, Memory Profiler, frame budget method → frame-time and memory budgets | E if Unity | Free | Unity |
| [RenderDoc](https://github.com/baldurk/renderdoc) | Frame capture for D3D11/12, Vulkan, OpenGL → diagnosing GPU cost per pass | E | Free (MIT) | Universal |
| [Steamworks documentation](https://partner.steamgames.com/doc/home) | Builds, depots, store review, release process → PC distribution later | O | Free | Universal |
| [Performance and Optimization for Mobile (Unreal)](https://dev.epicgames.com/documentation/unreal-engine/performance-and-optimization-for-mobile-in-unreal-engine) | Separate mobile renderer, frame pacing, auto-instancing → Phase 15 | E (Phase 15) | Free | UE |
| [Arm GPU Best Practices Developer Guide](https://documentation-service.arm.com/static/67a62b17091bfc3e0a947695) | Tile-based GPU rules: bandwidth, overdraw, shaders, frame construction → Phase 15 | E (Phase 15) | Free | Universal |
| [Android Dynamic Performance Framework (ADPF)](https://developer.android.com/games/optimize/adpf) | Thermal headroom and performance hints → sustained mobile frame rate | E (Phase 15) | Free | Android |

Two gaps remain. No public, detailed technical postmortem of a modern football game's full gameplay stack was found. Treat EA's and Konami's marketing as inspiration, not specification. FMOD's Free Indie licence covers projects with a development budget under $600K from companies earning under $200K a year, with the FMOD logo shown. Its Unreal plugin listed support only up to UE 5.7 on 9 Dec 2026, so check compatibility before fixing the engine version.

## A3. Engineering principles, turned into instructions

Each rule below is written as an instruction for the development AI. Numbers marked *(tune)* are starting values to measure and adjust, not facts from a source.

### Simulation core and architecture (D1, D15)

1. Split the game into three clocks: a fixed simulation tick for ball and gameplay physics, a variable render frame, and interpolation between the two (Fiedler). Start with 120 Hz for the ball and 60 Hz for gameplay logic *(tune)*.
2. Keep the match simulation free of rendering, audio and UI. It reads input commands and produces state and events. This makes replays, automated tests and AI self-play possible.
3. Record every match as a stream of input commands plus a random seed. The same seed and inputs must reproduce the same match on the same build. Use this for replays, bug reports and regression tests.
4. Use an event bus for cross-system messages (`BallKicked`, `FoulCommitted`, `GoalScored`, `OffsideFlagged`). Presentation, audio, commentary and statistics subscribe; they never poll the simulation.
5. Prefer data-driven configuration (tables or assets) for attributes, tactics, rules, difficulty and tuning, so balance changes need no code changes.

### Rules and referee (D3)

1. Encode Laws 1–17 from the current IFAB edition as data plus small rule functions. Store the edition string (e.g. "2026/27") in the rules module and the GDD.
2. Offside is a snapshot at the moment the ball is played by a teammate. Store the positions of all players at that instant and judge later involvement against it. Never judge offside on the current frame.
3. Advantage needs a short time window and a test for whether an advantage actually happened. Call the foul back if it did not *(window: tune, about 2–3 s)*.
4. Build referee "perception": the referee AI sees from its own position and can miss events. Difficulty and realism settings scale this.
5. Take pitch, goal and ball dimensions from Laws 1 and 2, in metres. Commonly cited values: goal 7.32 × 2.44 m, penalty mark 11 m, ball circumference 68–70 cm, mass 410–450 g. Check them against the edition in force.

### Ball physics (D4)

1. Model the ball as a custom integrator, not a default rigid body: gravity, quadratic drag with a speed-dependent drag coefficient, Magnus lift proportional to spin × velocity, spin decay, and ground rolling friction.
2. Model the drag crisis: the drag coefficient drops steeply between roughly 12 and 15 m/s. That drop makes hard shots fly far and then dip. Fit the curve to published coefficients (Goff; Goff & Carré).
3. Add a low-spin instability term for knuckle shots, bounded and seeded so tests stay deterministic.
4. Bounces need normal restitution and tangential friction that can turn spin into backspin or topspin. Pitch condition (dry, wet, worn) changes these values.
5. Validate trajectories in automated tests: launch the ball at known speed, angle and spin and assert range, apex and lateral curve stay inside tolerance bands taken from the papers.
6. Use sub-stepping or continuous collision for fast shots, so the ball cannot tunnel through posts, the keeper's hands or the net.

### Movement and locomotion (D5)

1. Movement comes from a speed and turn model driven by attributes (acceleration, top speed, agility, balance), not from the animation. Animation follows the simulated root, warped to stay in sync.
2. Model momentum: turn rate falls as speed rises; sharp cuts cost speed; balance decides how long a player stumbles after contact.
3. Dribbling is touch-based: each touch pushes the ball a distance set by speed and control. The ball is a free body between touches and can be stolen.
4. Responsiveness budget: input to visible reaction within about 100 ms (6 frames at 60 fps) *(tune)*. Log this metric every build.

### Animation (D6)

1. Locomotion uses motion matching (or a blend-space fallback if the engine lacks it). Actions such as kicks, tackles, headers and saves use clips with authored contact frames.
2. Every contact clip carries metadata: contact frame, contact bone, ideal ball position relative to the root, valid speed range.
3. Before an action, choose the clip whose contact metadata best fits the predicted ball position. Then warp root motion so the contact bone meets the ball at the contact frame (Motion Warping; FIFA's animation warping talk).
4. Use IK for foot planting, head look-at toward the ball, and goalkeeper hand placement.
5. Use physics blending (partial ragdoll) only for collisions and falls, and blend back to animation quickly.
6. Measure foot-sliding and contact error in tests. Example metric: distance between the contact bone and the ball at the contact frame, in centimetres.

### Player systems (D5, D7)

1. Attributes (0–99) never act directly on outcomes. They set parameters: error cones on passes and shots, reaction delays, top speed, stamina drain. Document every mapping in the Physics Specification and the GDD.
2. Weak foot and preferred foot change error cone and power. Fatigue raises error and lowers speed over the match.
3. Personality traits bias AI choices (risk, flair, discipline) and career events. They do not change physics.
4. Injuries come from contact intensity, fatigue and an injury-proneness value, inside documented probability limits.

### Football AI (D7)

1. Use three layers. The team layer sets phase (build-up, attack, transition, defence), shape and line heights. The player-role layer picks a target position and intent. The action layer picks the on-ball action.
2. Positioning: compute each player's base slot from the formation, the ball position and the phase. Then refine it with a pitch-control or threat score, plus spacing and offside-line constraints.
3. On-ball decisions use utility scoring: estimate success probability (interception risk from opponents' time to reach the ball) and value (threat gained) for each pass, shot and dribble option.
4. Movement uses steering behaviours (arrive, pursue, separation, offside-line constraint), feeding the locomotion model.
5. Difficulty changes perception delays, decision noise and pressing intensity, never physics or attributes.
6. Run AI debugging overlays: slots, pitch-control heat map, pass-option scores and the chosen action, all toggled in development builds.
7. Build headless AI-vs-AI matches as a test harness. Track goals, shots, possession, passes and fouls per match against real-football ranges.

### Characters, Blender and assets (D8, D9, D16)

1. Use one shared skeleton for all outfield players and one for goalkeepers. Body variation comes from shape keys or morphs, not new skeletons.
2. Blender pipeline: model or generate a base body (MPFB output is CC0) → Rigify rig → game-ready deform skeleton → export glTF or FBX with fixed scale (1 unit = 1 m), +Z up in Blender and a documented axis conversion.
3. Run Blender headless from scripts so exports repeat exactly. Store export scripts in the repo.
4. Asset budgets per category, enforced by an automated validator: triangle counts per LOD, texture resolution, material count, bone count.
5. Kits are original designs on a texture template, so team colours and numbers can be swapped at runtime.
6. Every external asset gets a row in `docs/asset-licence-log.md`: source, URL, licence, date, attribution text.

### Stadium, rendering, VFX (D10, D11, D12)

1. The pitch is the hero asset. Use GPU-generated grass blades near the camera, falling back to a textured surface at distance, with mowing patterns and wear masks.
2. Crowds: animated impostors or instanced meshes with vertex-animation textures, with several LOD tiers and colour variation. Crowd reactions are driven by match events.
3. Lighting presets: day, dusk, night with floodlights, overcast, rain. Each preset is profiled separately.
4. Expose every expensive feature through scalability groups: shadows, GI, reflections, foliage density, crowd density, post-processing, resolution scaling.
5. VFX are cheap and event-driven: turf kick-up, rain splashes, net ripple, breath in cold weather, celebration pyrotechnics.

### UI/UX and audio (D13, D14)

1. Build a design system first: type scale, colour tokens, spacing grid, components, focus states. Every screen uses only these.
2. Every screen must work with a controller and with keyboard and mouse. Text scale, colour-blind modes, control remapping, subtitles and a difficulty range come from the Xbox Accessibility Guidelines.
3. Review every screen against the ten usability heuristics before marking it complete.
4. Audio is layered and event-driven: ball contacts by surface and power, player effort, referee whistle, crowd bed plus reactions tied to match tension, and stadium reverb.
5. Commentary is built from short, original phrases chosen from game events. It must never repeat the same line within a set window.

### Testing, profiling, release, mobile, production (D17–D22)

1. Every merge runs unit tests, simulation tests (ball, rules, offside), headless AI matches, and a fixed-camera benchmark that logs frame-time percentiles.
2. Profile with captures (engine profiler + RenderDoc), never by guessing. Record before and after numbers for each optimisation.
3. Track the 1% low frame time, not only average fps. Stutter matters more than average speed.
4. Commit binaries through LFS (or Perforce with locks). Tag every milestone build. Keep a nightly backup off the working disk.
5. Mobile begins only after approval. It gets its own budgets, renderer settings, touch-control design and thermal tests over long sessions (ADPF on Android).
6. Every milestone has exit criteria written before work starts, a playable build, a test report and a changelog.

## A4. How the systems interact

The ball model and the event bus are where every other system connects. A change in either one ripples through animation, AI, rules and presentation, so both get the strictest tests.

![System interaction map](../system-interaction-map.png)

Gameplay flows down the top two rows every tick. Presentation only listens to events and never changes the match. Visual pose is computed there, while contact timing stays inside the deterministic simulation. The performance budget is a limit on every box, not a running system.

| Coupling | Contract between the systems | How the agent tests it |
| --- | --- | --- |
| Ball physics × animation | Animation never moves the ball. At the clip's contact frame it reports foot speed, contact point and normal; ball physics computes velocity and spin | Contact error in cm at the contact frame; outgoing ball speed vs expected for the attribute |
| Player attributes × gameplay | Attributes only set parameters (error cones, delays, speed curves, stamina drain), each mapping written in the GDD | 1,000-trial statistical tests per action and attribute band |
| AI positioning × formations | The formation gives a base slot; phase and ball position shift it; a pitch-control score refines it inside spacing and offside limits | AI-vs-AI match statistics; slot-error and spacing checks in debug overlays |
| Animation × movement | Simulation owns position and velocity; animation is chosen and warped to follow the simulated root | Foot-sliding metric; root divergence under a set number of cm |
| Stadium rendering × GPU | Each visual feature has a ms budget per preset and a scalability switch | Fixed-camera benchmark with frame-time percentiles per preset |
| Asset quality × memory and loading | Triangle, texture and material limits per asset class; streaming and LODs | Asset validator on commit; VRAM and RAM peaks; menu-to-kick-off time |

## A5. Engine evaluation framework

The agent scores each candidate engine 1–5 on every criterion, multiplies by the weight, and records the scores and evidence in a decision record (ADR-001). It also builds a one-day spike in its top two candidates before committing. The weights below are defaults; you can change them.

| Criterion | Weight | What the agent must measure or check |
| --- | --- | --- |
| Runs well on your actual PC | 20% | Blank project and a sample scene: frame time, VRAM, RAM, editor stability on the inspected hardware |
| Character animation tools | 15% | Motion matching or equivalent, root-motion warping, IK, retargeting, animation debugging |
| AI-agent operability | 15% | Can the agent create and edit scenes, assets and settings from text files, scripts or a command line? Are project files text or binary? |
| Rendering quality per millisecond | 8% | Grass, crowds, floodlit night scene: cost in ms on your GPU |
| Physics control | 10% | Can the ball use a custom fixed-step integrator? Sub-stepping and continuous collision? |
| Automated testing and profiling | 10% | Headless runs, functional tests, profiler captures from the command line |
| Arabic shaping and RTL UI | 6% | One menu screen built in Arabic and English: correct letter shaping, mirrored layout, mixed-direction text |
| Mobile path (for Phase 15) | 6% | Mobile renderer maturity, Android/iOS build tools, thermal tooling |
| Blender interop | 5% | glTF/FBX import quality, scale and axis handling, re-import workflow |
| Licence and cost | 3% | Royalties, seat fees, splash-screen rules at your expected revenue |
| Documentation and community | 2% | Official docs depth, sample projects |

### What the research says about each candidate

| Candidate | Strengths for this project | Risks for this project |
| --- | --- | --- |
| Unreal Engine 5 (default docs are 5.9 as of Dec 2026; Epic has announced the road to UE6) | Motion matching, Motion/Pose Warping and a free 500+ clip animation sample; StateTree; Mass for crowds; Lumen, Nanite, scalability groups; Insights; Automation and Functional tests | Heavy on mid-range PCs; .uasset files are binary, so the agent must use editor Python, commandlets or C++ rather than editing text; large disk and compile times; 5% royalty above $1M lifetime gross |
| Unity 6 | C# is fast to iterate; scene and prefab files can be serialised as text (YAML); Animation Rigging; strong mobile track record; Test Framework and profiling guide | No built-in motion matching (needs a third-party or custom solution); render-pipeline choice (URP vs HDRP) must be made early; Pro seat required above $200K revenue/funding |
| Godot 4 | MIT licence, no fees; text-based scenes and resources (easy for an AI agent to edit); light editor | Fewer high-end animation tools (no motion matching built in); fewer AAA rendering features; smaller performance tooling; more systems to build yourself |
| Custom engine | Total control | Years of work before gameplay; rejected unless the other three fail the spike |

The likely outcome on a capable desktop GPU is Unreal, because the animation stack is the hardest part to build yourself. On a weaker PC, or if the agent cannot automate Unreal's editor reliably, Unity becomes the stronger choice. The agent must let the measurements decide, and must write down why.

## A6. Production documentation framework

The framework has 17 living documents: your 14, plus a research knowledge base, a decision log and an asset licence log. All of them are Markdown files in `docs/` under version control. The agent owns them and keeps them current. A document is out of date when the code no longer matches it. That counts as a bug.

| Document (file) | Created in phase | Updated when | Must contain |
| --- | --- | --- | --- |
| Research Knowledge Base (`research/knowledge-base.md`) | 1 | A new source is used; a fact is re-verified | This doc's Part A; source, date checked, what was extracted |
| Game Design Document (`gdd.md`) | 3 | Any feature, mode or rule changes | Vision, pillars, game modes, controls, attribute mappings, rules edition, career design, acceptance criteria per feature |
| Technical Design Document (`tdd.md`) | 3 | Any module boundary, data format or dependency changes | Engine choice, module map, simulation loop and tick rates, event list, save format, build targets |
| Art Bible (`art-bible.md`) | 3, expanded in 7 | A new asset category or style decision | Visual pillars, palettes, reference boards (inspiration only), kit templates, lighting presets, do-not-copy list |
| Animation Bible (`animation-bible.md`) | 5 | A clip set, skeleton or contact rule changes | Skeleton spec, clip naming, contact metadata schema, motion-matching database layout, warping rules, quality metrics |
| Physics Specification (`physics-spec.md`) | 4 | Any constant, formula or tolerance changes | Ball model equations, coefficients with sources, bounce and surface tables, tick rates, validation test cases |
| AI Architecture Document (`ai-architecture.md`) | 6 | A layer, evaluator or difficulty rule changes | Team/role/action layers, positioning evaluator, utility formulas, difficulty knobs, debug overlays, AI test harness |
| UI/UX Design System (`ui-design-system.md`) | 9 (tokens drafted in 3) | A component or screen is added | Tokens, components, screen map, navigation flows, accessibility checklist, input-device rules |
| Audio Design Document (`audio-design.md`) | 8 | An event, mix rule or bus changes | Event-to-sound table, crowd state machine, commentary system rules, mix and loudness targets |
| Asset Pipeline (`asset-pipeline.md`) | 3 | A tool, format or validator rule changes | Blender to engine steps, naming, scale/axis rules, LOD rules, export scripts, validator limits |
| Testing Strategy (`testing-strategy.md`) | 3 | A test type or gate changes | Test pyramid, what runs per merge/nightly/milestone, acceptance-criteria format, bug severity scale |
| Performance Budget (`performance-budget.md`) | 2 (after hardware inspection) | Each profiling pass; hardware or target changes | Target fps per quality preset, ms budget per system, memory and VRAM budget, load-time limits, measured values with dates |
| Production Roadmap (`roadmap.md`) | 3 | End of every milestone | Phases 1–15, milestones, exit criteria, status, next steps |
| Risk Register (`risk-register.md`) | 2 | Weekly, and whenever a risk changes | Risk, likelihood, impact, owner, mitigation, trigger, status |
| Build and Release Checklist (`release-checklist.md`) | 11 | Each release candidate | Build steps, versioning, crash reporting, licence notices, store requirements, smoke tests |
| Decision Log (`decisions/ADR-NNN.md`) | 2 | Any significant technical or design decision | Context, options compared, evidence, decision, consequences |
| Asset Licence Log (`asset-licence-log.md`) | 3 | Any external asset, font, sound or tool output enters the repo | Source, URL, licence, date, attribution text, where used |

**Maintenance rules for the agent:**

1. Update the relevant document in the same commit as the code change.
2. Each document starts with a version line and a last-reviewed date.
3. At the end of each milestone, review every document against the build. Record any drift as a task.
4. When two of your reference documents contradict each other, record the conflict and the resolution in the Decision Log. Prefer, in order: official laws or standards, official engine docs, peer-reviewed research, professional talks, everything else.
5. Never paste long copyrighted text into these documents. Summarise, link, and record the date it was checked.
