# Asset Pipeline

Version 0.1 · Last reviewed 2026-12-09

From Blender to Unity, reproducibly (Master Prompt §8). **Scripts in `tools/blender/` are the source of truth for every export.** Hand edits inside Unity to imported meshes are not allowed.

## 1. Steps

1. Author or generate in Blender (4.x) with a Python script in `tools/blender/`. Source `.blend` files go in `art/source/` (LFS, lockable).
2. Export headless: `blender --background --python tools/blender/<script>.py -- <out.fbx>`.
3. Write the exported file into `game/Assets/Art/<category>/` (LFS).
4. Run the validator (§5), then commit the script, source and export together, with a licence-log row if anything external was used.

The first working example is `tools/blender/make_spike_character.py`, which generates a rigged character with idle, run and kick and exports it to FBX for Unity or glTF for Godot.

## 2. Scale and axes

| Rule | Value |
|---|---|
| Unit | 1 Blender unit = 1 m (`scale_length = 1.0`) |
| Transforms | Applied before export (`transform_apply` for location, rotation and scale) |
| FBX export | `apply_scale_options = FBX_SCALE_ALL`, `axis_forward = -Z`, `axis_up = Y` |
| Result in Unity | Y up, the character faces +Z, scale 1 |
| Triangulation | Done at export |

## 3. Naming

`<category>_<name>_<variant>_<LOD>`, all in lowercase snake case. Examples:
- `char_outfield_base_lod0`;
- `stad_roof_ring_a_lod1`;
- `ball_match_01`.

Textures add a suffix for the map type: `_albedo`, `_normal`, `_mask` (metal, AO, detail, smoothness).

## 4. LODs and budgets (first draft, low-tier PC)

| Category | LOD0 triangles | LOD1 | LOD2 | Max texture | Max bones |
|---|---|---|---|---|---|
| Outfield player | 12,000 | 6,000 | 2,000 | 1024² | 75 |
| Goalkeeper | 12,000 | 6,000 | 2,000 | 1024² | 75 |
| Ball | 2,000 | 600 | 200 | 1024² | — |
| Stadium module | 20,000 | 8,000 | 2,000 | 2048² | — |
| Crowd card or impostor | 2 (quad) | — | — | 512² atlas | — |

These limits follow the [Performance Budget](performance-budget.md), with 3.0 ms GPU for players and 3.0 ms for the stadium on Iris Xe. They are re-measured in M4.

## 5. Validator (due M4, before mass production)

A script checks every asset under `game/Assets/Art/` and fails the commit when any rule is broken:
- triangles per LOD;
- texture size;
- material count (≤ 2 per mesh);
- bone count;
- naming;
- scale (bounding box in a plausible metre range);
- a matching row in the [Asset Licence Log](asset-licence-log.md).

## 6. LFS and locking

- Binary types are tracked by LFS and marked lockable in `.gitattributes`: `.blend`, `.fbx`, `.png`, `.wav` and others.
- Before editing a binary, lock it: `git lfs lock <path>`. Unlock it after pushing.
- Lock verification is on for the GitHub remote.

## 7. VFX sources

Blender produces meshes, flipbooks, baked simulations and vertex animation textures. Unity's particle system or VFX Graph plays them, triggered by simulation events (GDD §2).

## 8. Video

CapCut desktop, free features only, is used for editing milestone videos from our own captures. Project files are never uploaded to its cloud. Built-in library items are used only if marked "Commercial Use", and each one is logged.
