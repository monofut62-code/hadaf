# Risk Register

Version 0.2 · Last reviewed 2026-12-11

Likelihood and impact: 1 (low) – 5 (high).

| ID | Risk | L | I | Owner | Mitigation | Trigger | Status |
|---|---|---|---|---|---|---|---|
| R1 | Low-tier PC (Iris Xe) cannot reach the "realistic broadcast" visual target | 5 | 4 | Agent | Design budgets for this tier; scalability presets; baked lighting, impostor crowds, upscaling; record target vs achieved in the Performance Budget | Spike benchmark below 60 fps on the graybox pitch | Open (graybox measured 223 fps; real art not yet measured) |
| R2 | Chosen engine lacks motion matching / warping, so animation quality needs custom work | 4 | 4 | Agent | Foundation level uses blend spaces; build contact-frame alignment and root warping ourselves; Production level adds a custom pose-search system | Engine choice is not Unreal | **Triggered** (Unity chosen). Mitigation active |
| R3 | Engine sign-in (Unity / Epic) blocks installs and CLI licence activation | 4 | 3 | User | User signs in once; agent never handles credentials | Spike of Unity or Unreal | Mitigated (user signed in once; batch mode works) |
| R4 | Slow network (≈10.5 Mbit/s) delays large downloads | 4 | 2 | Agent | Download only what is needed; prefer small engines and CC0 assets; schedule big downloads overnight | Any download > 5 GB | Open |
| R5 | No off-machine backup target | 3 | 5 | User | Local backup now; user picks an external drive or a private remote | First nightly backup | Mitigated: nightly local bundle + private GitHub remote (pushed after each verified step) |
| R6 | Arabic shaping or RTL layout broken in the chosen UI system | 3 | 4 | Agent | Measured in the spike (6% criterion); fallback text-shaping layer if needed | Spike menu screen fails shaping test | Mitigated: shaping and BiDi correct in Unity UI Toolkit; layout mirroring needs our helper |
| R7 | Laptop thermals make benchmarks noisy | 3 | 2 | Agent | Benchmarks on mains power, fixed power plan, repeated runs, report median. 2026-12-11 on AC: 3 runs within 5% (285–300 fps); one corrupt GPU timer sample found and now filtered and counted | Run-to-run variance > 10% | Open (watch over long runs, M5 soak) |
| R8 | Scope is very large for one agent on a low-tier PC | 5 | 4 | Agent | Foundation/Production/Stretch levels per system (§13); playable graybox first (M2) | Milestone slips | Open |
| R9 | Accidental use of trademarked names or likenesses from references | 2 | 5 | Agent | Reference index IP cautions; name checks in ADR; asset licence log; review before each milestone | Any real name found in data or art | Open |
| R10 | Shared memory: editor + game + Blender exceed 16 GB | 3 | 3 | Agent | Close tools not in use; asset budgets; monitor RAM in benchmarks | Paging during benchmarks | Open |
| R11 | Unity licence or pricing terms change (precedent: 2023 runtime fee) | 2 | 4 | User | Keep the simulation in engine-free C#; record the licence version accepted; review terms at each milestone | Any Unity terms update | Open |
| R12 | Unity editor batch runs are slow (1–2 min), slowing the agent loop | 4 | 2 | Agent | Engine-free simulation tested with `dotnet test`; batch editor only for integration and builds | Loop time > 5 min per change | Open |
| R13 | Eastern Arabic digits reorder next to Latin text (Unicode BiDi, both engines) | 4 | 2 | Agent | Localisation rule: wrap embedded Latin names and numbers in isolates (FSI…PDI); test strings in both digit styles. 2026-12-11: isolates verified in a player capture; one un-isolated literal range found and fixed, now caught by a test (Localisation Guide §7.1) | Any mixed string in the UI | Mitigated |
| R14 | Cross-runtime/platform float determinism (Mono vs CoreCLR vs IL2CPP) differs | 5 | 2 | Agent | Per-build determinism (ADR-003); replays tagged with build ID; maths behind Vec3 so fixed-point is a local change if online play is approved | Online play or cross-platform replays requested | Accepted |
