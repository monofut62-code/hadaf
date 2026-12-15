# Build and Release Checklist

Version 0.1 · Last reviewed 2026-12-09

Used for every milestone build, and for release candidates from M9.

## 1. Versioning

- Version `0.<milestone>.<patch>` until release (for example `0.1.0` for M1), plus the build number = short commit hash.
- Each milestone is a Git tag: `m0`, `m1`, …
- Replays and golden hashes are tied to the build ([ADR-003](decisions/ADR-003-determinism-scope.md)).

## 2. Build steps (Windows x64)

1. `main` is clean and pushed; `tools/ci/run-tests.ps1` exits 0.
2. Build the player in Unity batch mode with the project's build script. From M1, the benchmark build goes through `tools/ci/run-benchmark.ps1`.
3. Run the benchmark and compare it with the [Performance Budget](performance-budget.md).
4. Smoke test (§3).
5. Update `CHANGELOG.md`, `docs/status.md` and the roadmap; tag; push; run the backup.

## 3. Smoke test

- [ ] The game starts on a clean user account and reaches the main menu.
- [ ] A match starts from the menu and plays to full time.
- [ ] Language switch to Arabic: layout mirrored, text shaped, numbers correct.
- [ ] Controller and keyboard/mouse both navigate the menus.
- [ ] Settings persist after a restart.
- [ ] No errors in the player log.

## 4. Release-only items (M9)

- [ ] Third-party notices: the credits screen and `StreamingAssets/notices` exist since M5 P11 and are tested against the [Asset Licence Log](asset-licence-log.md). Still to do by hand: the source pages of the two sound files supplied by the user, and Unity's own notices for the player.
- [ ] No real-world trademarks, names, likenesses or licensed music (review pass).
- [ ] Crash reporting: local crash logs with the build ID; no data leaves the PC without consent.
- [ ] Installer or zip runs on a clean account; uninstall leaves no files outside the save folder.
- [ ] Store requirements reviewed (if a store is chosen).
- [ ] Final delivery checklist (Master Prompt §15) complete.
