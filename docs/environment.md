# Environment Report (Phase 1)

Version 1.0 · Last reviewed 2026-12-09 · Owner: development agent

All values below come from commands run on this PC on 2026-12-09 (PowerShell `Get-CimInstance`, `dxdiag /t`, `Get-PhysicalDisk`, `Get-Volume`, tool `--version` calls, a 50 MB download test). Raw outputs are summarised; nothing was estimated unless marked **(estimate)**.

## 1. Hardware

| Item | Measured value |
|---|---|
| Machine | HP Laptop 15-fd0xxx (battery present: laptop) |
| OS | Windows 11 Home Single Language (French UI), 10.0.26300, build 26300 |
| CPU | Intel Core i5-1334U (13th gen, 15 W U-series): 10 cores (2 performance + 8 efficient), 12 threads, base 1.3 GHz |
| RAM | 15.7 GB usable: 2 × 8 GB DDR4-3200 (dual channel) |
| GPU | Intel Iris Xe Graphics (integrated). No discrete GPU. |
| GPU memory | 128 MB dedicated + up to 8,013 MB shared from system RAM (dxdiag "Display Memory: 8141 MB") |
| GPU driver | 32.0.101.7076 (dated 2025-09-12), WDDM 3.2 |
| Graphics APIs | DirectX 12, feature levels up to 12_1; Vulkan loader 1.4.313 |
| Display | 1920 × 1080 @ 60 Hz, HDR not supported |
| Storage | SK hynix BC901 512 GB NVMe SSD; C: 211 GB free of 476 GB (NTFS) |
| Other drives | D: Kingston DataTraveler USB stick, 1 GB, ~1 GB free (FAT) |
| Power plan | "Utilisation normale" (Balanced) |

## 2. Installed tools

| Tool | Version | Location / note |
|---|---|---|
| Unreal Engine | **not installed** | No Epic Games Launcher found |
| Unity / Unity Hub | **not installed** | |
| Godot | **not installed** | |
| Blender | 5.3.0 (build 2026-11-10) | `C:\Program Files\Blender Foundation\Blender 5.3\blender.exe`, not on PATH |
| CapCut (desktop) | 9.9.0.4252 | `%LOCALAPPDATA%\CapCut\Apps\CapCut.exe` |
| Git | 2.56.0.windows.1 | global user name and email are set |
| Git LFS | 3.8.0 | |
| Python | 3.12.10 (64-bit) | on PATH, with `py` launcher |
| Node.js | 24.23.0 | |
| FFmpeg | 9.0.2 full build (gyan.dev) | on PATH |
| Visual Studio Code | 1.149.0 | |
| C++ compiler / Visual Studio / Build Tools | **not installed** | Needed for Unreal C++ and Godot C++/GDExtension |
| .NET SDK | **not installed** | `dotnet --version` printed nothing; needed for Unity scripting tools / Godot C# |
| CMake, clang, gcc | not installed | |
| GitHub CLI | not installed | |
| winget | 1.29.380 | official installer channel available |
| Audio middleware (FMOD, Wwise) | not installed | |
| RenderDoc | not installed | |
| Image tools (GIMP, Krita, Inkscape) | not installed | |
| Other | Steam 2.10.91.91, Roblox Studio, VirtualBox 7.2.22 | Not used by this project |

### Automation bridges available to the agent

- **Blender MCP bridge** (inspection, running `bpy` code in a running Blender). Export scripts in `tools/blender/` remain the source of truth.
- **Built-in browser** and **computer use** (desktop control) in the Claude app. CapCut can only be driven through desktop control.
- Roblox Studio bridge: present, unrelated to this project.
- **MCP for Unity** (CoplayDev/unity-mcp, MIT, free, no account; installed 2026-12-12 at the user's request).
  - Unity side: package `com.coplaydev.unity-mcp`, pinned to `v10.3.0` in `game/Packages/manifest.json` (git URL from the project's GitHub). Resolved and compiled cleanly in Unity 6000.6.12f1 (batch import, exit 0).
  - Server: `uvx mcpforunityserver` (Python via uv), started from the editor window *Window → MCP for Unity*; HTTP at `http://localhost:8080/mcp`. No telemetry by default (project wiki).
  - Claude Code: registered as `UnityMCP` (HTTP, local scope, stored in the user's `~/.claude.json`, not in the repository). It connects only while the Unity editor is open with the server started; its tools appear in a new Claude Code session.
  - Mostly editor code. A small runtime assembly (8 helper files: screenshots, compatibility shims, serialization converters, no networking) is included in player builds. The game code does not reference it, and tests and CI do not depend on it. Remove it from builds before release (tracked in the backlog).

## 3. Network

- Wi-Fi 6E adapter (MediaTek MT7902), link 150 Mbit/s, network profile "Public", Windows reports the connection as **not metered**.
- Measured download: 50 MB in 38.2 s ≈ **10.5 Mbit/s (≈1.3 MB/s)**.
- Consequence **(estimate from the measured rate)**: 1 GB takes ~13 minutes. Unreal Engine (~40–60 GB installed engine plus ~10 GB of Visual Studio tools) would take roughly 11–15 hours to download. Unity editor + modules (~5–8 GB): roughly 1–2 hours. Godot (~0.1 GB): about a minute.

## 4. Hardware tier: **LOW**

Reasoning:
1. The GPU is integrated (Iris Xe), shares system RAM, and has a fraction of the throughput of an entry discrete GPU. It is the deciding factor for 3D rendering.
2. The CPU is a 15 W laptop chip. It is enough for simulation and AI at 60–120 Hz, but sustained loads are limited by thermals and battery/power plan.
3. 16 GB RAM is shared with the GPU, so a heavy editor plus a game plus Blender will compete for memory.
4. Unreal's recommended spec (Epic docs, checked 2026-12-09) asks for 32 GB RAM and 8 GB of dedicated graphics memory; this PC meets neither.

What is realistic on this PC **(estimate, to be measured in the Phase 2 spike)**:
- Gameplay at 60 fps is realistic for the simulation itself (ball, 22 players, AI, rules).
- Rendering: forward or mobile-class renderer, baked or simple dynamic lighting, no real-time global illumination (no Lumen-class GI), no per-blade GPU grass at high density, crowds as instanced cards or impostors, modest shadows, 720p–900p internal resolution upscaled to 1080p.
- The target "realistic broadcast style" is reachable as composition, camera work, materials and presentation; it is not reachable at AAA geometric and lighting fidelity on this hardware. The Performance Budget records target vs achieved.
- The editor experience of heavy engines (shader compilation, lighting builds) will be slow.

## 5. Blockers and constraints found

| # | Item | Impact | Proposed handling |
|---|---|---|---|
| B1 | Integrated GPU, low tier | Caps visual quality; weighs heavily against Unreal in the 20% "runs well" criterion | Design the renderer and budgets for this tier; scalability presets let a stronger PC go higher |
| B2 | No engine installed | Phase 2 spike needs installs | Godot installs without an account. Unity Hub and Epic Games Launcher both need the user to **sign in** (the agent must not create accounts or enter passwords) |
| B3 | Slow download (≈10.5 Mbit/s) | Unreal install ≈ half a day; Unity ≈ 1–2 h | Download only what the spike needs |
| B4 | No C++ toolchain | Required for Unreal C++; optional for Godot (GDExtension) | Install Visual Studio Build Tools (free) only if the chosen engine needs it |
| B5 | No off-machine backup target | Rule 6 asks for a nightly backup outside the project folder | Local backup folder now; off-machine target (external drive or cloud remote) needs the user |
| B6 | Laptop thermals and power plan | Benchmarks vary with power mode and charger | Run all benchmarks on mains power, same power plan, and record it |

## 6. Version-sensitive facts re-verified (2026-12-09)

| Fact in knowledge base | Re-check result | Changed? |
|---|---|---|
| UE "default docs are 5.9" | UE **5.8** (released June 2026) is the latest **stable** release. 5.9 exists only as a **Preview** (docs updated 2026-11-19); final 5.9 planned for 2027. | **Yes, corrected**: pin to 5.8 if Unreal is chosen |
| UE licence: free until $1M lifetime gross, then 5% | No change found | No |
| UE recommended spec | 32 GB RAM, 8 GB+ VRAM, DX12 GPU (Epic docs) | Added |
| Unity Personal: free below $200K revenue/funding | Confirmed by Unity pricing pages (2026) | No |
| Unity current version | Unity 6.3 LTS listed on Unity's Unity 6 page; a newer 6.x update stream exists (index mentions manual 6.6). Exact latest to confirm in Unity Hub at install | To confirm at install |
| Godot latest | Godot **4.7** released 18 June 2026; maintenance releases 4.7.1 and 4.7.2 published | Added |
| Godot licence | MIT | No |
| Blender: stable 5.3, LTS 5.2 | Installed version is 5.3.0 (build 2026-11-10), matches | No (see decision below) |
| IFAB Laws 2026/27 effective 1 July 2026 | Confirmed. New items: countdown for throw-ins and goal kicks, off-field treatment protocol, timed substitution protocol, second-yellow VAR review, protest walk-off sanctions, correcting wrongly awarded corners. IFAB circular of 27 July 2026 clarifies tempo and VAR protocols | Details added; rules data must follow the 2026/27 booklet |

Blender version note: the reference index recommends pinning to 5.2 LTS, but 5.3.0 is what is installed. Proposed: use 5.3.0 for now (no extra download) and record the exact version in every export script; switch to an LTS only if a breaking change appears. To be confirmed in ADR when the asset pipeline is written (Phase 3).

Sources: [Epic hardware specs](https://dev.epicgames.com/documentation/unreal-engine/hardware-and-software-specifications-for-unreal-engine), [UE 5.9 Preview notes](https://dev.epicgames.com/documentation/unreal-engine/unreal-engine-5-9-preview-release-notes), [UE 5.8 notes](https://dev.epicgames.com/documentation/en-us/unreal-engine/unreal-engine-5-8-release-notes), [Unity pricing updates](https://unity.com/products/pricing-updates), [Unity 6 releases](https://unity.com/ja/releases/unity-6), [Godot 4.7](https://godotengine.org/releases/4.7/), [Godot 4.7.2](https://godotengine.org/article/maintenance-release-godot-4-7-2/), [IFAB law changes 26/27](https://theifab.com/law-changes/latest/), [IFAB media release](https://www.theifab.com/news/the-ifab-introduces-further-measures-to-improve-match-flow-and-player-behaviour).

## 7. Install log

| Date | Name | Version | Source | Reason |
|---|---|---|---|---|
| 2026-12-09 | Godot Engine (win64 + console) | 4.7.2-stable | github.com/godotengine/godot/releases (SHA512 verified) | Phase 2 spike. Portable, in `C:\Users\ayoub\Tools\Godot` |
| 2026-12-09 | Unity Hub | 4.0.2 (MSIX, via winget) | Unity Technologies (official package) | Needed to sign in and install the Unity editor |
| 2026-12-09 | Unity Editor (Windows, no extra modules, no Visual Studio) | 6000.6.12f1 (Unity 6.6, Supported release) | Unity Hub GUI, installed by the user after sign-in | Phase 2 spike. Not 6.3 LTS: the user picked the newest release; production moves to 6.7 LTS (ADR-001) |
| 2026-12-09 | Unity packages (project-local) | URP 17.6.0, Test Framework 1.8.0, uGUI 2.6.0 | Unity Package Manager | Spike project |
| 2026-12-09 | IBM Plex Sans Arabic font (Regular, Bold) | v1.101 | github.com/google/fonts (OFL 1.1) | Arabic+Latin UI font; logged in `asset-licence-log.md` |
| 2026-12-09 | Scheduled task "ProjectFootball-NightlyBackup" | — | Windows Task Scheduler (user approved) | Nightly local backup at 02:00 |
| 2026-12-09 | .NET SDK | 10.0.405 (LTS channel) | Microsoft `dotnet-install.ps1` from dot.net (user-level, no admin) into `C:\Users\ayoub\Tools\dotnet` | Fast engine-free tests of the simulation core (`dotnet test`). Note: the machine-wide `C:\Program Files\dotnet` on PATH has no SDK; scripts use the user-level one |
| 2026-12-09 | NuGet test packages (project-local) | Microsoft.NET.Test.Sdk 17.x, NUnit 3.14.x, NUnit3TestAdapter 5.x | nuget.org | Test runner for `sim/Hadaf.Simulation.Tests` |
| 2026-12-11 | Unity Input System package (com.unity.inputsystem) | 1.20.1 (the version Unity 6000.6.12f1 recommends) | Unity Package Manager, Unity's official registry, via game/Packages/manifest.json | M2 P8 keyboard/gamepad input (approved M2 decision). Active input handling set to Both so the legacy F1-F3 debug keys keep working |
