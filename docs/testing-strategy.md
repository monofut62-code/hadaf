# Testing Strategy

Version 0.1 · Last reviewed 2026-12-09

A feature is done only when it meets Master Prompt §10: implemented, integrated, tested, played, profiled and documented. This document states which tests exist, when they run, and how results are kept.

## 1. Test layers

| Layer (Master Prompt §10) | Where | Runner | State |
|---|---|---|---|
| 1. Unit (maths, rules, integrator, mappings, career) | `sim/Hadaf.Simulation.Tests` | `dotnet test` | Active |
| 2. Simulation (trajectories, offside, collisions, determinism replay) | same, plus `game/Assets/Hadaf/Tests/EditMode` (Mono golden hash) | `dotnet test`, Unity batch | Active (trajectories, collisions, determinism) |
| 3. Functional in engine (scripted input, screenshots) | Unity PlayMode / player builds | Unity batch | M2 |
| 4. Headless AI-vs-AI soak with statistics | `dotnet` console host | script | M3 |
| 5. Performance benchmark on a fixed seed | Unity player | `tools/ci/run-benchmark.ps1` | M1 |
| 6. Stability soak (4 h, memory) | Unity player | script | M8 |
| 7. Manual play sessions | recorded captures | agent | From M2 |

**Documentation tests** (`DocsTests`) also run in layer 1. They check that:
- each core document has a version line and a review date;
- relative links resolve;
- physics constants equal the data files;
- the TDD lists every assembly and event;
- the GDD's IFAB edition equals the rules data.

## 2. When tests run

| Trigger | What runs | Gate |
|---|---|---|
| Every change (inner loop) | `run-tests.ps1 -SkipUnity` (about 10 s) | Must pass before commit |
| Every commit to `main` | `run-tests.ps1` (.NET + Unity EditMode) | Must pass before push |
| Changes to rendering, UI or the benchmark scene | `run-benchmark.ps1` | Compare against the Performance Budget |
| Nightly | Backup (`tools/backup/backup.ps1`); from M3, AI soak | Report in `docs/metrics/` |
| Milestone | All of the above, plus manual play and captures | Milestone report |

There is no hosted CI. The local scripts are the CI, and their results are committed to `docs/metrics/`.

## 3. Acceptance-criteria format

Each criterion is measurable and has a named test:

> **Given** setup, **when** action (× N trials), **then** metric is inside band [a, b], at least P% of the time. *Source of the band.*

Bands are fixed from sources **before** the code is run against them. A band changes only with a cited reason in the Decision Log, never to make a failing test pass.

## 4. Benchmark protocol

- Fixed seed, fixed scripted bot, fixed scene, fixed resolution and quality preset.
- Warm-up seconds are excluded. Only frames that start after warm-up are counted.
- The player runs with `runInBackground = true`.
- Record date, build commit, power source and power plan. Report the median of 3 runs when comparing builds (risk R7: thermals).
- Output is JSON in `docs/metrics/bench/`, plus a dated summary.

## 5. Determinism policy

- Same build + same seed + same input stream = same state hash at every tick. Test: `DeterminismTests`.
- Golden hashes are per runtime (ADR-003): `golden-hash-coreclr.txt` and `golden-hash-mono.txt`. A golden hash changes only when simulation behaviour changes on purpose; the commit message must say why.
- Observer independence: running with event subscribers or path logging gives the same hash.

## 6. Bug severity

| Severity | Meaning | Rule |
|---|---|---|
| S1 | Crash or data loss | Fix before anything else; no milestone with open S1 |
| S2 | Broken feature | No milestone with open S2 |
| S3 | Wrong behaviour with a workaround | Scheduled in the backlog |
| S4 | Polish | Backlog |

Bugs are tracked in `docs/backlog.md` with severity, reproduction (seed + input stream when possible) and the test that will prove the fix.
