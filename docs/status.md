# Status

Last updated 2026-12-09

**Current milestone:** M0 Setup. The report has been sent; **work is stopped until the user signs off** (user instruction).

## Done this session
- Phase 1: `docs/environment.md`, with tier **low** and the install log filled in.
- Phase 2: Godot 4.7.2 and Unity 6.6 spikes built, tested and benchmarked. ADR-001 is final: **Unity 6 URP, C#** (4.36 vs 3.81 vs 2.94).
- ADR-002: five working-title options checked. Proposed: **Hadaf / هدف**.
- Metrics (`docs/metrics/2026-12-09-spike.md`), Performance Budget v0.2, Risk Register (R11–R13 added), Decision Log, Asset Licence Log, CHANGELOG.
- Nightly backup task registered (02:00); local backups verified.

## M0 exit criteria
| Criterion | State |
|---|---|
| Environment report | Done |
| ADR-001 with spike evidence | Done (awaiting the user's sign-off) |
| Repo with LFS and locking | **Partly done**: local repo and LFS rules are ready. Locking needs the remote (private GitHub repo from the user) |
| Backup in place | Local nightly backup done; off-machine copy waits for the same repo |

## Next three tasks (after sign-off)
1. Add the GitHub remote, push with LFS, verify `git lfs lock`; tag `m0`.
2. M1: core docs (GDD, TDD, Roadmap with exit criteria), engine-free C# simulation assembly + `dotnet test` (install the .NET SDK and log it).
3. M1: Unity project skeleton (URP presets, UI Toolkit + RTL mirroring helper, localisation tables), benchmark scene as a local script.

## Blockers (need the user)
- Private GitHub repository: the user creates it and signs in.
- Confirm or change the working title (ADR-002).
- M0 sign-off.

## Latest metrics
Unity URP graybox at 1080p: 223 fps average, 1% low 149 fps, GPU 2.0 ms, simulation 0.11 ms per tick. Ball tests 7/7 (Unity), 9/9 (Godot).
