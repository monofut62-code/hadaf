# M4 third-party assets (phase 1)

`*/original/` holds the files exactly as the user delivered them on 2026-12-14 (inspection: `docs/m4-asset-inspection.md`).
They are read-only and **not in git**: only this README and `SHA256SUMS` are committed.
To restore them on a new machine, copy the delivery from `C:\Users\ayoub\Documents\Claude\Football-Game-Backups\Resources-M4-2026-12-14` into the same folders (paths in `SHA256SUMS`), then check the checksums.

They are read-only. Never edit them: every change is made by scripts in `tools/blender/` and written to `art/m4-player/`.
`SHA256SUMS` lists every original; check with `sha256sum -c SHA256SUMS` from this folder.

| Folder | Asset | Author | Licence |
|---|---|---|---|
| `braingapps-male-base/` | Male Character Base – Rigged (Fab) | Braingapps | CC BY 4.0: credit required |
| `paradoox-soccer-outfit-kit-01/` | Soccer Outfit Kit 01 (Fab) | Paradoox | Fab Standard licence |
| `mixamo/` | Y Bot, Soccer Game Pack (54 clips), 15 single clips | Adobe Mixamo | Mixamo terms (royalty-free in games) |
| `gregor-quendel-crowd/` | Free Crowd Cheering Sounds (11 MP3, OpenGameArt; downloaded by the user on 2026-12-15) | Gregor Quendel | CC BY 4.0: credit required |

None of these files is shipped loose. They end up only inside the game build, as part of the player.
