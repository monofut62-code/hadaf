# Decision Log

Version 0.1 · Last reviewed 2026-12-09

Short entries for decisions and deviations. Larger decisions get an ADR.

| Date | Decision / deviation | Reason | Ref |
|---|---|---|---|
| 2026-12-09 | Decisions from Master Prompt §1 adopted as given: realistic broadcast target, simulation controls with per-action assistance (default medium), Arabic+English with full RTL from the first build, Blender for source assets and VFX sources, CapCut for video editing only under the stated rules | User decisions | master-prompt.md §1 |
| 2026-12-09 | Knowledge base corrected: Unreal Engine stable is **5.8**; 5.9 is a preview | Re-verified on the web | environment.md |
| 2026-12-09 | Development PC = this laptop (low tier) | User answer | environment.md |
| 2026-12-09 | Engine: **Unity 6 URP, C#** (4.36 vs Godot 3.81 vs Unreal 2.94) | Spike measurements | ADR-001 |
| 2026-12-09 | Spike ran on Unity **6.6** (Supported), not 6.3 LTS; production moves to 6.7 LTS | User installed the newest release; 6.6 is supported until 6.7 | ADR-001 |
| 2026-12-09 | Unreal not spiked | Ranked third before measurement; about 12+ h download at 10.5 Mbit/s | ADR-001 |
| 2026-12-09 | Spike character exported as **FBX** for Unity (glTF for Godot) from the same Blender script | Unity has no built-in glTF importer without a package | tools/blender/make_spike_character.py |
| 2026-12-09 | Working title proposed: **Hadaf / هدف** (to be confirmed by the user) | Web name checks | ADR-002 |
| 2026-12-09 | Font: IBM Plex Sans Arabic (OFL 1.1) | Covers Arabic and Latin; open licence | asset-licence-log.md |
| 2026-12-09 | Localisation rule: embedded Latin text and numbers in Arabic strings are wrapped in Unicode isolates | Eastern digits reorder next to Latin text under the BiDi algorithm (seen in both engines) | R13 |
| 2026-12-09 | Version control: Git + LFS with locking; remote = a private GitHub repo the user creates | User answer | ADR-001 |
