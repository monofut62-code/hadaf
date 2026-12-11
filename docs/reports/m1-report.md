# M1 Foundations: milestone report

Version 1.0 · Last reviewed 2026-12-11

Status: **closed. The user signed off on 2026-12-11** on the evidence and tests below. Tag `m1` (commit `2e87951`) marks the reviewed state and is not to be moved. Backup: `Football-Game-Backups/20261211-182449` (bundle contains `m1`; all 49 LFS objects present).

## 1. Criteria and evidence

| # | Criterion (Roadmap M1) | Evidence | How it was checked |
|---|---|---|---|
| 1 | Core documents with version line and review date; GDD with §1 decisions, IFAB 2026/27, scope levels, documents still due | `docs/*.md`; `DocsTests` (version lines, links, physics constants = data, TDD lists every assembly and event, IFAB edition = rules data, scope levels, reference index = library) | Automated; doc tests mutation-checked (wrong constant, missing event, broken link each fail) |
| 2 | Architecture skeleton compiles with the §6 modules; dependency direction enforced | 15 assembly definitions in `game/` plus 2 engine-free packages; `ArchitectureTests` | Unity compile in every test run; tests check the module list and that the simulation layer references no engine or presentation assembly |
| 3 | Deterministic core: clocks 60/120 Hz, seeded RNG, command input, typed event bus, data config; same seed and inputs → same hashes over 10 min; presentation changes nothing | `DeterminismTests` (10-minute run, observers, golden hash, PCG32); every benchmark run's headless replay matches | Automated; replay check in 3 player runs on 2026-12-11 and in the overlay run |
| 4 | Ball model v1 with surfaces; §7B trajectory bands; no tunnelling in 10,000 fast shots | `BallTrajectoryTests`, `GoalFrameTests` | Automated (range, apex, curve, topspin/backspin, FIFA roll and rebound bands; 0 of 10,000 shots tunnel) |
| 5 | `tools/ci/run-tests.ps1`: .NET + Unity EditMode, results to `docs/metrics/`, non-zero exit on failure | `docs/metrics/tests-latest.md` | Ran with a deliberate failing test: exit 1 and FAIL row; after removing it: exit 0 |
| 6 | `tools/ci/run-benchmark.ps1`: builds player, fixed seed, JSON with fps, percentiles, CPU, GPU, sim cost, memory, load time | `docs/metrics/bench/2026-12-11-1818-*.json`, `docs/metrics/bench-latest.md`, `captures/bench/latest.png` | 3 × 30 s on mains power, commit `8066914`; screenshot checked for a real URP render |
| 7 | Localisation base: string tables, RTL helper with tests, isolates, numeral setting; screenshots in en, ar, ar + Eastern digits | `captures/loc/en.png`, `ar.png`, `ar_eastern.png`, `layout-report.txt`; `LocalisationTests` (11), `RtlMirrorTests` (4), `LocalisationScreenTests` (4) | Visual review with zoomed crops plus the rendered-layout report (Localisation Guide §7.1) |
| 8 | Debug tooling: frame-time graph, ball prediction, event log | `captures/debug/overlays.png` and `.txt`; `DiagnosticsTests` (5) | Player capture with all three on; prediction equals the real free path bit for bit; replay matches with overlays on |
| 9 | Remote with LFS, locking verified, tag `m1` | `origin` = github.com/monofut62-code/hadaf (private); `lfs.locksverify = true`; `git lfs locks` answers; tag `m1` | Checked 2026-12-11 before tagging |

## 2. Test results at the tag

- .NET (`dotnet test`, net10.0): **41 passed, 0 failed**, 1 explicit diagnostic skipped.
- Unity EditMode (6000.6.12f1): **12 passed, 0 failed**, 1 explicit diagnostic skipped.
- Benchmark (mains power, graybox, 1080p Ultra, median of 3 × 30 s), against the budgets in the Performance Budget:

  | Metric | Measured | Budget |
  |---|---|---|
  | Average fps | 292.7 | ≥ 60 |
  | 1% low | 223 fps | ≥ 50 |
  | Frame time p99 | 4.48 ms | — |
  | GPU | 1.65 ms | 15 ms |
  | Simulation | 88 µs/tick | 1,500 µs |
  | Private memory | 455 MB | — |
  | Start to ready | 4.3 s | — |
  | Hitches over 50 ms | 0 | — |
  | Replay matches | in all runs | must match |

## 3. Not tested, or tested only partly

- **Full-match performance.** The benchmark scene has no animation, AI, stadium, crowd, real materials, HUD or audio, and it runs for 30 s. See Performance Budget §4.2 for what it does not prove and when each part is measured.
- **Debug overlay keys F1–F3.** Not pressed automatically. Only the `-overlays` command-line path is exercised.
- **PlayMode tests.** None yet; all Unity tests are EditMode.
- **Determinism across runtimes.** Only within one runtime (ADR-003): Mono and CoreCLR differ by 1 ULP.
- **Other hardware.** One laptop only (i5-1334U, Iris Xe).

## 4. Issues found during M1 and their state

| Found | Fix or state |
|---|---|
| First localisation capture blank (`NewScene` unloaded the PanelSettings) | Fixed; the build fails if the scene has no PanelSettings |
| Literal range "(0-9)" shown as "(9-0)" in Arabic | Fixed by an isolate in the data; a test rejects un-isolated digits in RTL text |
| Magenta render (no URP asset) gave a meaningless 265 fps | Fixed; runs without a pipeline are rejected; test added |
| One corrupt GPU timer sample (~1.2·10¹² ms) | Corrupt and zero samples are now excluded and counted per series |
| Generated scenes changed on every build and marked results as uncommitted | Scenes untracked and rebuilt from code |
| One valid benchmark run's files (18:10) deleted by mistake | Numbers recorded from the console in Performance Budget §4.1 |

## 5. Open items carried forward (none are S1/S2)

| Item | Description | Milestone |
|---|---|---|
| B-004, B-006 | Physics bands to recheck and calibration | M2, M4 |
| B-005 | AI statistic ranges | M3 |
| B-007 | Restarts awarded to the correct team | M2 |
| B-008 | Animation Bible skeleton | M2 |
| B-011 | Ask the user whether reference A3 (stadium blueprint) was removed on purpose | — |
| B-012 | HUD scores as separate elements | M2 |
| B-013 | Arabic decimal separator | M5 |
| B-014 | Placeholder kick fires twice (found by the event log) | M2 |
| B-015 | Overlay cost 0.7–0.8 ms | M2 |
