# ADR-003: Scope of simulation determinism

Version 1.0 · Last reviewed 2026-12-09 · **Status: Accepted**

## Context

Master Prompt §6: "Same build + same seed + same input stream = same match." The M1 simulation core is plain C# using `float`. Its tests run under .NET 10 (CoreCLR) and inside Unity (Mono). A golden-hash test after one minute of scripted play gave:

| Runtime | Hash |
|---|---|
| .NET 10.0.405 CoreCLR (x64) | `4d2cc640a153ee6c` |
| Unity 6000.6.12f1 Mono, editor (x64) | `d9fd08fde7b75a9a` |

A per-tick trace (`DeterminismTrace`) shows the first difference at **tick 1**: player 0's heading differs by 1 ULP (`0x3e54a4d0` vs `0x3e54a4d1`). The cause is float arithmetic, not trigonometry alone: the two JITs round intermediate `float` results differently. IL2CPP builds (C++ compiled) may differ again, because compilers may contract multiply-adds.

Within one runtime the results are bit-identical:
- 10-minute runs give identical hashes under CoreCLR;
- runs with observers attached give identical hashes;
- `DeterministicWithinMono` passes.

## Decision

1. **Determinism is guaranteed per build and runtime.** This is exactly the Master Prompt requirement. Replays, bug-report input streams and regression baselines record the build ID and runtime, and are only replayed on the same build.
2. **Golden hashes are kept per runtime:** `data/tests/golden-hash-coreclr.txt` and `data/tests/golden-hash-mono.txt`. When the target player backend (Mono or IL2CPP) is chosen, a player-build golden test is added.
3. The .NET suite stays the main way to check **behaviour** (physics bands, rules, AI statistics). Bit-exact checks run in each runtime separately.
4. **Not now:** fixed-point or soft-float maths for cross-runtime and cross-platform determinism. That is only needed for lockstep online play or replays shared across platforms, both out of scope (§7G). The simulation keeps all maths behind `Vec3` and a few helpers, so a later switch stays local to the core. Recorded as risk R14.

## Consequences

- **Positive:** fast float maths; simple code; the Master Prompt requirement is met.
- **Negative:**
  - A replay file is tied to its build.
  - A Unity upgrade or backend switch changes the golden hashes. That is expected: update them in the same commit, with the trace diff as evidence.
- **Rules for simulation code:**
  - No `System.Random`.
  - No iteration over hash-ordered collections.
  - No time-of-day.
  - No multithreaded reduction of floats.
  - No engine APIs.

  These rules are checked by code review and by the architecture test (no engine references).
