# Changelog

## [M1] - 2026-12-11 (signed off by the user 2026-12-11; tag m1)

### Added
- Deterministic simulation core (`packages/com.hadaf.simulation`), with:
  - ball model v1;
  - event bus;
  - data-driven config;
  - scripted bot.
- Unity project `game/` with 15 module assemblies and EditMode tests.
- Local CI scripts:
  - `run-tests.ps1`;
  - `run-benchmark.ps1`;
  - `run-loc-shots.ps1`;
  - `run-overlay-shot.ps1`.
- Core documents with `DocsTests`, which tie them to code and data.
- Localisation package with:
  - string tables;
  - isolates;
  - numerals;
  - `RtlMirror`;
  - a localised test screen and three screenshots.
- Debug overlays (frame-time graph, ball prediction, event log) and `Hadaf.Sim.Diagnostics`.
- Benchmark on mains power with full conditions and limits (Performance Budget §4.1–4.2).
- M1 report: `docs/reports/m1-report.md`.

### Changed
- Reference index re-keyed to the user's reorganised `ressorses/images/`. A3 is missing.
- Generated scenes are no longer tracked.

## [M0] - 2026-12-09 (awaiting the user's sign-off)

### Added
- Environment report with hardware tier (low) and install log (`docs/environment.md`).
- ADR-001 (engine: Unity 6 URP, C#) with spike evidence; ADR-002 (working title, proposed).
- Godot 4.7.2 spike and Unity 6.6 spike. Each has:
  - a pitch to regulation size;
  - our own ball integrator, with tests;
  - a Blender-script character that runs, turns and kicks;
  - an Arabic/English RTL menu;
  - a benchmark.
- Metrics in `docs/metrics/`; captures in `captures/`.
- Risk Register, Performance Budget, Decision Log, Asset Licence Log, Status.
- Git + LFS rules (lockable binary types), backup script and a nightly backup task.
