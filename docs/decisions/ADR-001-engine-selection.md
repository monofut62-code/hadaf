# ADR-001: Game engine and core technology

Version 1.0 · Last reviewed 2026-12-09 · **Status: Accepted** (user sign-off at M0, 2026-12-09)

## Decision

**Unity 6 with URP, C#.** The spike was built in Unity 6000.6.12f1 (Unity 6.6, a *Supported* release). Production moves to the next **LTS** (Unity 6.7) as soon as it ships. If 6.7 is late, production stays on 6.6, which Unity supports until 6.7. Reason: the measured weighted score is **Unity 4.36, Godot 3.81, Unreal 2.94** (desk only).

## Context

Master Prompt §5 requires a weighted evaluation of at least Unreal Engine 5, Unity 6 and Godot 4, a spike of at most one day in the top two, and a decision based on measurements. Phase 1 (`docs/environment.md`) rated this PC **low tier**: Intel Iris Xe (shared memory), i5-1334U 15 W, 16 GB RAM, download speed about 10.5 Mbit/s.

## Spike evidence (2026-12-09, same content in both engines)

The content was the same in both engines:
- 105 × 68 m pitch with Law 1 markings, goals and 4 stands;
- **20,000 crowd cards** and 22 players, using the same Blender-script character (idle, run, kick);
- our own ball integrator at 120 Hz;
- a broadcast camera;
- 1920×1080 windowed, vsync off, 30 s after a 3 s warm-up, on mains power, Balanced power plan.

Raw files are in `captures/spike-godot/` and `captures/spike-unity/`, summarised in `docs/metrics/2026-12-09-spike.md`.

| Measurement | Godot 4.7.2 Forward+ | Godot Mobile | **Unity 6.6 URP (D3D11)** |
|---|---|---|---|
| Average fps (scale 1.0) | 127 | 203 | **223** |
| 1% low fps | 101 | 140 | **149** |
| GPU ms (average) | 6.90 | 3.89 | **1.99** |
| Worst frame | 12 ms | — | 49 ms (no frame > 50 ms) |
| Scale 0.67: fps / GPU ms | 142 / 5.97 | — | **296 / 1.40** |
| Simulation per 60 Hz tick (22 players + 2 ball steps) | 341 µs | — | **110 µs** |
| Ball integrator cost per step | 1.74 µs (GDScript) | — | **0.12 µs (C#)** |
| Ball tests | 9/9 pass | — | 7/7 pass (NUnit, batch mode) |
| Same ball numbers in both engines (range 32.72 m, apex 3.39 m, roll 31.0 m / 10.3 s) | yes | — | yes |
| Arabic shaping, lam-alef, mixed BiDi, Eastern digits | correct | — | correct |
| RTL layout mirroring | **automatic** (`layout_direction`) | — | manual (flex `RowReverse` + alignment per element) |
| Full CLI pipeline (create, packages, tests, build) | yes, about 5 s per run, no account | — | yes, 1–2 min per run, needs a signed-in licence (one-time GUI sign-in) |

**Limits of the comparison (honest notes):**
1. The pitch is drawn differently: a Godot shader vs a Unity baked texture. The crowd uses MultiMesh vs `RenderMeshInstanced`. The cost of both is small, but the scenes are not byte-identical.
2. Unity ran on D3D11 and Godot on Vulkan.
3. Godot's worst frame (12 ms) is better than Unity's (49 ms in one run, 32 ms in the others). Neither breaks the 50 ms rule.
4. The kick-contact error is 0 by construction in both, because the scripted run snaps to the ideal spot. It is not a test of contact alignment.
5. The two spikes are graybox scenes. Real art will cost far more GPU time, and the 7–10× headroom over 60 fps is what makes that possible.
6. Two Unity runs were invalid and were repeated after fixing the cause:
   - Frame 0 straddled the warm-up boundary. Fixed in the measurement code.
   - The player paused when its window lost focus. Fixed with `runInBackground = true`.

## Scores (1–5); **(m)** = changed by measurement

| Criterion | Weight | Unreal 5.8 (desk) | Unity 6 | Godot 4.7 | Reason |
|---|---|---|---|---|---|
| Runs well on this PC (m) | 20% | 1 | **5** | 4 | Unity GPU time 2.0 ms vs 6.9 ms (Forward+) and 3.9 ms (Mobile); both are far above 60 fps |
| Character animation tools | 15% | 5 | 3 | 2 | Unchanged. Neither has built-in motion matching; Unity has Animation Rigging and a larger tool market |
| AI-agent operability (m) | 15% | 2 | **4** | 5 | Unity ran the whole pipeline headless (create, add packages, tests, build). Godot is faster to launch and needs no account |
| Rendering quality per ms (m) | 8% | 2 | **5** | 3 | Measured GPU time above |
| Physics control (m) | 10% | 4 | 5 | 4 | Identical results in both engines; C# runs the integrator about 14× faster than GDScript |
| Automated testing and profiling (m) | 10% | 4 | **5** | 3 | Unity Test Framework in batch mode writes NUnit XML; FrameTimingManager gives CPU/GPU time in release builds. Godot tests were hand-written |
| Mobile path | 6% | 3 | 5 | 4 | Unchanged |
| Blender interop | 5% | 3 | 3 | 5 | Godot loads glTF directly. Unity needed FBX from the same script (Legacy animation import worked first time) |
| Licence and cost | 3% | 4 | 4 | 5 | Unity Personal is free below $200K revenue or funding |
| Arabic shaping and RTL UI (m) | 6% | 3 | **4** | **5** | Both shape correctly. Godot mirrors layout automatically; Unity needs our own mirroring helper |
| Docs and samples | 2% | 5 | 5 | 4 | |
| **Weighted total** | 100% | **2.94** | **4.36** | **3.81** | |

Unreal was not spiked: it ranked third even before measurement, and the download would take about 12+ hours at the measured speed. Its animation lead stays recorded as risk R2.

## Other technology decisions

| Topic | Decision | Reason |
|---|---|---|
| Language | **C#** for everything in Unity. The simulation lives in plain C# assemblies (no `UnityEngine` types in the deterministic core except math structs, to be reviewed in M1) | Testable without the engine; deterministic; fast (measured) |
| Render pipeline | **URP**, Forward+ path, quality presets Low/Medium/High; render scale with FSR upscaling | Measured headroom on Iris Xe |
| UI | **UI Toolkit**, plus our own `RtlMirror` helper and a localisation table (CSV now, Unity Localization package to be evaluated in M1) | Arabic shaping verified in UI Toolkit |
| Version control | **Git + Git LFS with file locking** on the private GitHub repository the user will create. Unity's `.meta` files are committed; `Library/` is ignored | Agent-operable; free; locking for binary assets |
| Audio | **Unity's built-in audio** for M1–M4. FMOD or Wwise free tiers only if a measured need appears, and only after the user agrees to their licence terms | No paid terms; no extra install now |
| Tests | Unity Test Framework (NUnit): EditMode for the simulation, PlayMode for integration; batch-mode runner script; benchmark player with JSON output | Proven in the spike |
| Fixed ticks | Ball 120 Hz (2 substeps of the 60 Hz gameplay tick), presentation interpolated | As in Master Prompt §6 |
| Animation | Contact data (action, contact frame, contact bone, ball offset) authored in Blender as custom properties and exported with the clip; visual pose (Animator/Playables, IK) in presentation only | Master Prompt split; the pipeline was verified in both engines |

## Consequences

- **Positive:**
  - Large GPU headroom on the target PC.
  - Fast C# simulation.
  - Mature tests and profiling.
  - Strongest mobile path.
- **Negative:**
  - Unity batch commands take 1–2 minutes each (slower agent loop). Mitigation: keep the simulation in plain C# and test most of it outside the editor with `dotnet test`. This needs the .NET SDK; install it in M1 and log it.
  - RTL layout mirroring must be our own code (a small helper plus tests).
  - Production uses a Unity account licence: the user's sign-in is required on any new machine.
  - Unity's terms can change (history of runtime-fee changes). Recorded as risk R11.
- **Revisit if:** URP cannot hold 60 fps with real art on this PC by M4, or Unity licence terms change.
