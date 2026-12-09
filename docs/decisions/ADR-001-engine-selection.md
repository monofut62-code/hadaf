# ADR-001: Game engine and core technology

Version 0.1 · Last reviewed 2026-12-09 · **Status: Proposed (desk scores only; spike pending)**

## Context

Master Prompt §5 requires a weighted evaluation of at least Unreal Engine 5, Unity 6 and Godot 4, then a one-day spike in the top two, and a decision based on measurements.

Phase 1 (`docs/environment.md`) found:
- the PC is **low tier**: Intel Iris Xe integrated GPU (shared memory), i5-1334U 15 W laptop CPU, 16 GB RAM;
- no engine is installed; download speed is ≈10.5 Mbit/s;
- Unity Hub and the Epic Games Launcher require the user to sign in; Godot does not.

Versions checked 2026-12-09: Unreal 5.8 stable (5.9 preview only), Unity 6.3 LTS and newer 6.x updates, Godot 4.7.2.

## Desk scores (1–5, before the spike)

Scores marked **(m)** must be replaced by spike measurements. The rest come from official docs and the knowledge base.

| Criterion | Weight | Unreal 5.8 | Unity 6 | Godot 4.7 | Evidence / reasoning |
|---|---|---|---|---|---|
| Runs well on this PC **(m)** | 20% | 1 | 3 | 4 | Epic recommends 32 GB RAM and 8 GB VRAM; Lumen and Nanite are not practical on Iris Xe. Unity URP and Godot's Forward+/Mobile renderers target low-end GPUs |
| Character animation tools | 15% | 5 | 3 | 2 | UE: Pose Search motion matching, Motion/Pose Warping, Game Animation Sample. Unity: Animation Rigging, no built-in motion matching. Godot: AnimationTree, SkeletonModifier3D/IK, no motion matching or warping (must be built) |
| AI-agent operability | 15% | 2 | 3 | 5 | UE assets are binary (.uasset); automation via editor Python. Unity scenes and prefabs serialise as YAML; batch mode needs an activated licence. Godot scenes and resources are plain text (.tscn/.tres), headless CLI, no account |
| Rendering quality per ms | 8% | 2 | 4 | 3 | On this GPU UE's flagship features are unusable. URP is mature for low-end hardware. Godot is capable but less tuned |
| Physics control | 10% | 4 | 5 | 4 | All three allow a custom fixed-step integrator in code. Unity: FixedUpdate and manual `Physics.Simulate`. Godot: configurable physics ticks, Jolt available. UE: C++ with sub-stepping |
| Automated testing and profiling (CLI) | 10% | 4 | 4 | 3 | UE: Automation, Functional tests, Insights. Unity: Test Framework in batch mode, Profiler. Godot: headless runs and community test frameworks (GUT, GdUnit4); built-in profiler is simpler |
| Mobile path | 6% | 3 | 5 | 4 | Unity has the longest mobile track record. Godot 4.7 shipped a stable Android build environment. UE mobile renderer is heavy |
| Blender interop | 5% | 3 | 3 | 5 | Godot imports glTF natively and can import .blend directly. UE and Unity rely on FBX/glTF with axis/scale rules |
| Licence and cost | 3% | 4 | 4 | 5 | UE 5% above $1M; Unity Personal free below $200K; Godot MIT |
| Arabic shaping and RTL UI **(m)** | 6% | 3 | 2 | 4 | Prior only: Godot ships a HarfBuzz/ICU text server and RTL layout direction for Controls. UE uses ICU shaping and supports RTL flow direction in UMG. Unity's Arabic support depends on the UI system used. **Must be measured** |
| Docs and samples | 2% | 5 | 5 | 4 | |
| **Weighted total** | 100% | **2.94** | **3.51** | **3.75** | |

## Provisional outcome

Top two for the spike: **Godot 4.7** and **Unity 6 (URP)**. Unreal ranks third, mainly because of this PC (the 20% criterion), the download size (≈12+ hours at the measured speed) and binary assets. Unreal remains the strongest animation stack; that gap is recorded as a risk (R2) if Godot or Unity is chosen.

## Spike plan (per engine, ≤ 1 day)

1. Correct-size pitch (105 × 68 m) with a textured surface and lines.
2. Ball with our own fixed-step integrator (gravity, quadratic drag with drag-crisis curve, Magnus), not the engine's rigid body.
3. One rigged character (made in Blender via a stored script) that can run, turn and kick, exported as glTF.
4. One menu screen in Arabic and English with a mirrored RTL layout and mixed-direction text, using an open-licence Arabic+Latin font.
5. Profiler capture: frame time (avg, 1% low), CPU/GPU time, memory, on mains power.
6. Score update: replace every **(m)** score with the measured one, then decide.

## Still to decide in the final version of this ADR

Language(s), render pipeline, version control (Git + LFS with locking, or Perforce), audio approach (engine-native or free-tier middleware), test frameworks.

## Consequences

To be written when the status changes to Accepted.
