# Status

Last updated 2026-12-09

**Current milestone:** M0 Setup (Phases 1–2)

## Done this session
- Phase 1: `docs/environment.md` written with command evidence. Hardware tier: **low** (Intel Iris Xe integrated GPU, i5-1334U, 16 GB). Version-sensitive facts re-verified (UE stable is 5.8, not 5.9; Godot 4.7.2; Unity Personal $200K; IFAB 2026/27 details).
- Phase 2 (partial): desk scores in `docs/decisions/ADR-001-engine-selection.md` (Proposed). Top two for the spike: Godot 4.7 (3.75) and Unity 6 (3.51); Unreal 2.94.
- Risk Register and Performance Budget started.
- Git repo on `main` with LFS rules (binary types lockable), first commit, backup script `tools/backup/backup.ps1` run once (bundle verified).

## In progress
- Waiting on user decisions before the spike (see blockers).

## Next three tasks
1. Install Godot 4.7.2 and build the Godot spike (pitch, custom ball integrator, rigged character run/turn/kick, Arabic/English RTL menu, profiler capture).
2. Unity 6 spike (needs user sign-in to Unity Hub).
3. Finalise ADR-001 with measured scores; propose working titles; M0 report.

## Blockers
- Which PC is the development PC (this laptop is low tier).
- Unity Hub sign-in for the second spike.
- Permission to register a nightly backup task; an off-machine backup target.

## Latest metrics
None yet.
