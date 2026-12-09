# Art Bible (draft)

Version 0.1 · Last reviewed 2026-12-09

Draft level for M1. It is expanded before mass production in M4. The target is **realistic, broadcast-style presentation**; the shipped quality is set by this laptop's measurements ([Performance Budget](performance-budget.md)).

## 1. Visual pillars

1. **Readable at broadcast distance.** Silhouettes, kit contrast and ball graphics read from the main camera first; close-up detail comes second.
2. **Light tells the time and the weather.** Four light presets (day, golden hour, night under floodlights, overcast) carry the mood more than texture detail does.
3. **Honest materials.** PBR (metal/rough), CC0 or our own textures, with no baked-in fake highlights.
4. **Our own identity.** Every logo, crest, kit, ball graphic and venue is original (Reference Index §1).

## 2. Achievable on this PC (estimates until M4 measurements)

| Element | Target | Plan for Iris Xe |
|---|---|---|
| Lighting | Real-time GI, soft shadows | Baked lighting for the stadium plus one real-time directional light; short shadow distance |
| Pitch | Per-blade grass | Textured plane with mowing stripes and a detail normal map; GPU grass near the camera only if the budget allows |
| Crowd | 3D fans | Instanced cards, then animated impostors |
| Players | Hero-quality faces | Mid-poly bodies with shape-key variety; kit templates with runtime colours |
| Resolution | Native 1080p | 0.67–0.8 render scale, upscaled |

## 3. Palette and identity

| Token | Hex | Use |
|---|---|---|
| Night pitch | `#0F1B2D` | Base background (UI and key art) |
| Deep panel | `#16263D` | Panels |
| Hadaf green | `#2BD67B` | Primary accent and positive values |
| Signal amber | `#FFB23F` | Warnings, highlights |
| Alert red | `#FF5A5F` | Negative values, red cards |
| Chalk | `#F2F5F8` | Primary text |

The shape language is a **notched corner** (one cut corner on the leading edge), mirrored in RTL. It is our own motif. The reference images' chamfers are not copied.

## 4. Do-not-copy list

Real club names, crests and kits; real player names, faces and likenesses; real stadium names and distinctive architecture; league and competition names; sponsor brands; any FC or eFootball UI layout, font or icon; licensed music. Fictional brands appear on signage.

## 5. To be added (M4)

Kit template specification, ball design sheet (high-contrast graphics so spin is readable), lighting preset values, stadium style sheets for three venues, crowd LOD rules, VFX look.
