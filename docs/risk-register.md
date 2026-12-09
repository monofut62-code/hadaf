# Risk Register

Version 0.1 · Last reviewed 2026-12-09

Likelihood and impact: 1 (low) – 5 (high).

| ID | Risk | L | I | Owner | Mitigation | Trigger | Status |
|---|---|---|---|---|---|---|---|
| R1 | Low-tier PC (Iris Xe) cannot reach the "realistic broadcast" visual target | 5 | 4 | Agent | Design budgets for this tier; scalability presets; baked lighting, impostor crowds, upscaling; record target vs achieved in the Performance Budget | Spike benchmark below 60 fps on the graybox pitch | Open |
| R2 | Chosen engine lacks motion matching / warping, so animation quality needs custom work | 4 | 4 | Agent | Foundation level uses blend spaces; build contact-frame alignment and root warping ourselves; Production level adds a custom pose-search system | Engine choice is not Unreal | Open |
| R3 | Engine sign-in (Unity / Epic) blocks installs and CLI licence activation | 4 | 3 | User | User signs in once; agent never handles credentials | Spike of Unity or Unreal | Open |
| R4 | Slow network (≈10.5 Mbit/s) delays large downloads | 4 | 2 | Agent | Download only what is needed; prefer small engines and CC0 assets; schedule big downloads overnight | Any download > 5 GB | Open |
| R5 | No off-machine backup target | 3 | 5 | User | Local backup now; user picks an external drive or a private remote | First nightly backup | Open |
| R6 | Arabic shaping or RTL layout broken in the chosen UI system | 3 | 4 | Agent | Measured in the spike (6% criterion); fallback text-shaping layer if needed | Spike menu screen fails shaping test | Open |
| R7 | Laptop thermals make benchmarks noisy | 3 | 2 | Agent | Benchmarks on mains power, fixed power plan, repeated runs, report median | Run-to-run variance > 10% | Open |
| R8 | Scope is very large for one agent on a low-tier PC | 5 | 4 | Agent | Foundation/Production/Stretch levels per system (§13); playable graybox first (M2) | Milestone slips | Open |
| R9 | Accidental use of trademarked names or likenesses from references | 2 | 5 | Agent | Reference index IP cautions; name checks in ADR; asset licence log; review before each milestone | Any real name found in data or art | Open |
| R10 | Shared memory: editor + game + Blender exceed 16 GB | 3 | 3 | Agent | Close tools not in use; asset budgets; monitor RAM in benchmarks | Paging during benchmarks | Open |
