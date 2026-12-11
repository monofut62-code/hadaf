# Project Football — Reference Index

Version 1.1 · Last reviewed 2026-12-11 · Source folder: `ressorses/` (read-only, never modified)

**2026-12-11:** the user reorganised `ressorses/images/` into `Ball/`, `References/`, `Stadium/` and `Ui/` and renamed the files. Each image was matched to its old entry by SHA-256 of its content (24 byte-identical; `Stadium4.jpg` and `Stadium6.jpg` re-saved, matched by content and by eye). 26 images are present; A3 is missing (see the table). Paths below are relative to `ressorses/images/`; the old name follows each one.

This index describes every file in the reference library: 26 images in `ressorses/images/` (27 inspected on 9 December 2026; one is no longer in the library) and 5 link files in `ressorses/links/`. Each image was opened and examined individually. The coding agent must read this index before designing art, UI or stadiums, and must treat every reference as **inspiration only**.

---

## 1. Rules for using these references

1. **Inspiration, not copying.** No logo, crest, kit, ball graphic, player face, stadium name, card design or screen layout may be reproduced. Extract principles (proportion, hierarchy, colour logic, materials, structure) and build original work.
2. **Trademarks seen in this library — never use in the game:** Paris Saint-Germain, Real Madrid, Arsenal, Manchester City, Chelsea, Liverpool, Premier League, FIFA / World Cup, EA SPORTS / FC / FIFA game branding and "Team of the Year" card art, adidas, PUMA, Nitro, Trionda, Wembley, MetLife, Santiago Bernabéu, Parc des Princes, Dream League Soccer, PlayStation/PS5, Steam, plus non-football brands (Harry Potter, Disney, Minecraft, Marvel's Spider-Man, Clash of Clans, real musicians). Real player faces and names also appear and must not be used.
3. **Low-resolution files.** Four images are 235 px wide thumbnails. They are useful for layout only, not for detail.
4. **Do not modify `ressorses/`.** All analysis lives in `docs/`.

---

## 2. Library at a glance

| Category | Images | What the category is for |
|---|---|---|
| A. Stadiums and venues | 7 (6 present; A3 missing) | Stadium architecture, roof types, bowl layouts, modular construction, menu dioramas |
| B. Match balls | 4 | Ball model, materials, panel design, spin readability |
| C. Front-end menus and console UI | 4 | Main menu, hub navigation, controller-first layouts |
| D. Squad, team and player-card UI | 5 | Squad management, formation display, player info, card collections |
| E. Career and club management | 2 | Career dashboard, stadium upgrade, transfers, objectives |
| F. Match HUD and results | 1 | Full-time result and statistics screen |
| G. General UI style (non-football) | 4 | Visual language: glass panels, bento grids, carousels, mobile patterns |
| **Total** | **27 analysed, 26 present** | |

---

## 3. Image catalogue

### A. Stadiums and venues (7)

| # | File | What it shows | Use in our game | IP caution |
|---|---|---|---|---|
| A1 | `Stadium/Stadium2.jpg` *(was `(2) Instagram.jpg`)* | Stylised isometric diorama of an oval stadium on a blue background: repeated concrete ribs (radial buttresses) around the bowl, two-tier stands with crowd mosaic, buses and fans on the plaza, title text with capacity number. | Style for a **stadium-selection screen** (isometric diorama + name + capacity). Structural idea: rhythmic external ribs as a modular facade element. | Parc des Princes and PSG crest/text. Do not reproduce the rib count/shape or the crowd mosaic. |
| A2 | `Stadium/Stadium1.jpg` *(was `662803270209024591.jpg`)* | Clean architectural render of an oval stadium with a glazed diagrid facade and a ring roof of repeated white membrane panels; small open oculus over the pitch. | Reference for a **futuristic venue**: glass/diagrid facade material, membrane roof built from one repeated panel (ideal for instancing). | No identifiable branding; still design our own geometry. |
| A3 | **Temporarily missing** (user, 2026-12-11: not removed on purpose as far as known; the user will check). Was `Blueprint vs 3D result of a football stadium_ GPT Image 2.0 Prompt_ { _objective_` (no extension, JPEG). The entry and its analysis stay; no substitute is to be chosen. The original bytes remain in Git history (commit `f2dfb8c`) | Top half: navy technical blueprint of a stadium (field, tunnels, general seating, VIP boxes, concourse, four gates N/S/E/W). Bottom half: matching aerial 3D render with trees and plaza. | **Most useful stadium reference.** Shows a plan-first workflow: a 2D layout (zones, gates, tunnels, VIP) drives the 3D build. Template for our **procedural/modular stadium generator** and for a stadium map in career mode. | AI-generated concept image; generic, no brand. Still design our own layouts. |
| A4 | `Stadium/Stadium4.jpg` *(was `Conjunto isométrico del estadio de fútbol _ Vector gratuito.jpg`)* | Set of 12 isometric vector stadium icons with different shells: oval, rectangular, cable-stayed roof, dome-like, saddle roof, coloured facade patterns (orange, red pixel pattern, blue/white diamonds). | **Silhouette library** for planning 3–6 distinct venues; style reference for icons in tournament/league menus. | Stock vector ("free vector" sites usually require attribution and forbid redistribution). Several resemble real World Cup venues — use only as silhouette ideas. |
| A5 | `Stadium/Stadium3.jpg` *(was `MetLife Stadium - New York - Jets Giants - USA 3D model.jpg`)* | Neutral grey/white 3D model of a large closed-bowl stadium: louvred metal facade, multi-tier stands, ramp structures, roof edge lighting ring. | Reference for **large-capacity bowl structure** (tier stacking, ramps, facade louvres) and for clay-render previews of our own stadium kit. | Real NFL stadium (American football markings). Do not model it. |
| A6 | `Stadium/Stadium5.jpg` *(was `Real Madrid stadium papercraft.jpg`)* | Papercraft template of a rectangular stadium: unfolded top view, facade strips, corner towers, roof ring, base with trees, 6-step assembly diagram and front/side/back views. | Shows the stadium broken into **modular parts** (base, outer walls, corner towers, inner stands, roof ring) — the same breakdown our Blender stadium kit needs. | Santiago Bernabéu name and Real Madrid crest. Do not reproduce. |
| A7 | `Stadium/Stadium6.jpg` *(was `Wembley Stadium_ I am making 3D Printed Trophies….jpg`)* | White untextured 3D model of a stadium with a large signature arch holding the roof by cables. | Idea of a **signature landmark element** (arch, mast, tower) that makes a venue recognisable from the broadcast camera. Clay-model look for silhouette checks. | Wembley's arch is iconic: invent our own landmark, do not copy the arch. |

### B. Match balls (4)

| # | File | What it shows | Use in our game | IP caution |
|---|---|---|---|---|
| B1 | `Ball/Ball 3.jpg` *(was `FIFA 2026 World Cup FINAL Ball 3D Model _ Final Match Ball Asset.jpg`)* | Studio render of a white/black/gold ball: large curved panels with deep seams, typographic pattern fill, gold accents; soft directional light with long shadow on a beige floor. | Material reference (glossy coating, embossed micro-texture, gold metallic print), **studio lighting setup for ball-showcase screens**. | adidas, FIFA, Trionda, trophy graphic. Do not copy panel shape or graphics. |
| B2 | `Ball/Ball 2-2.jpg` *(was `Puma 2026 Stellar Nitro Match Ball 3D Model (1).jpg`)* | White ball with lime-yellow gradient, sweeping debossed groove lines, fine woven micro-texture, logo; dark gradient background. | **Micro-texture and groove detail** for normal maps; high-contrast graphic helps players read spin in motion. | PUMA cat logo, NITRO wordmark. |
| B3 | `Ball/Ball 2-1.jpg` *(was `Puma 2026 Stellar Nitro Match Ball 3D Model.jpg`)* | Same ball from another angle, showing seams, valve, printed spec text and the curved groove network. | Shows **panel/groove continuity around the sphere** and the valve detail. Useful for UV layout planning. | Same as B2. |
| B4 | `Ball/ball1.jpg` *(was `STELLAR Pro Premier League Reactivity Ball FIFA 26_27.jpg`)* | White ball with magenta/teal/navy curved shapes, grooves, printed specification text (pressure range), league logo; pink/white gradient backdrop. | Colour-blocking idea for **seasonal ball variants**; printed small text adds realism at close range. | Premier League lion, PUMA. Also note the title mentions "FIFA 26/27" — not a licence. |

### C. Front-end menus and console UI (4)

| # | File | What it shows | Use in our game | IP caution |
|---|---|---|---|---|
| C1 | `References/Reference6.jpg` *(was `EA FIFA UI.jpg`)* | Mobile-style football game hub: hero player centre, left column of angled tiles (News, Rewards, Star Pass), right column (Live Events, My Team with formation and rating, large Kick-Off tile), bottom nav (Shop, Leagues, Market, Exchange), currency counters top right. | **Hub layout logic**: hero in the middle, primary action (Kick-Off) largest, secondary modes as tiles, persistent currency/profile bar. Angled tile corners give a "sport" feel. | EA/FIFA/FC branding, Chelsea and Man City crests, real player, sponsor logos. Our hub must have its own shape language. |
| C2 | `References/Reference4.jpg` *(was `FIFA 21 review.jpg`)* *(235 px thumbnail)* | Console main menu: large "PLAY" panel with mode description and hero player on the left; tab row along the bottom; promo tile on the right. | Confirms **tab-row + big primary panel** pattern for controller navigation. | EA FIFA branding, real player. |
| C3 | `Ui/ui3.jpg` *(was `PlayStation website design.jpg`)* | Console-store concept: full-bleed blurred key art background, horizontal carousel of game covers with the focused item enlarged, title + description + price button. | **Focus-state pattern** for controller UI (selected item scales up and outlines), blurred hero background — good for stadium/team/mode select. | PS5 branding and third-party game art. |
| C4 | `Ui/ui1.jpg` *(was `Valve Has Finally Reworked the Steam Big Picture___.jpg`)* *(235 px thumbnail)* | Steam Big Picture "Recent Games" row with large focused tile, tabs, and controller button prompts in a bottom bar. | **Controller button-hint bar** at the bottom of every screen; "10-foot UI" sizing for TV/couch play. | Steam and game art. |

### D. Squad, team and player-card UI (5)

| # | File | What it shows | Use in our game | IP caution |
|---|---|---|---|---|
| D1 | `References/Reference8.jpg` *(was `811070214186565573.jpg`)* | Console-style Team Management screen: top-down pitch with 11 player heads, rating and form deltas (+4, green), substitutes grid below, right panel with large player info (energy, sharpness, morale, foot, role, height, weight; pace/shooting/passing/dribbling/defending/physical with deltas; skill-move and weak-foot stars; PlayStyles icons), button hints bottom. | **Primary reference for our squad screen.** Pitch-as-canvas, colour-coded deltas, compact stat rows, "Without Ball / With Ball" view switch, quick-sub actions. Maps directly to our attribute system. | EA FC layout and terminology ("PlayStyles"), real player faces. Build our own grid, icons, terms. |
| D2 | `References/References5.jpg` *(was `EA Sports FC 24_ Best Eredivisie Players To Sign___.jpg`)* *(235 px thumbnail)* | Squad screen with red-kit players on a pitch, substitutes row, right panel "Player Info Comparison" with paired bars. | **Side-by-side player comparison** pattern for transfers and substitutions. | EA FC. |
| D3 | `References/Reference7.jpg` *(was `954340977315914736.jpg`)* | Mobile "My Team" screen: player cards on a stadium pitch background, left panel with club crest, team rating badge, coins, formation (4-3-3), buttons (Game Plans, Auto Build, Reserves, Team Editing), bench card strip at bottom. | **Auto-build and game-plan shortcuts**; team-rating badge; bench strip. Useful later for the mobile adaptation layout. | EA FC Mobile cards, Liverpool crest, real players. Do not copy card frames. |
| D4 | `References/Reference2.jpg` *(was `Gaming.jpg`)* | Promotional "Team of the Year" graphic: 11 player cards in a 3-3-4-1 pitch arrangement with "??" ratings, gold-and-blue trophy room backdrop. | Idea for an **end-of-season "best XI" award screen** in career mode, presented in formation shape. | EA FIFA 20 TOTY branding, card design and real players. |
| D5 | `References/Reference9.jpg` *(was `685039793298768198.jpg`)* | Dark fantasy-football dashboard: 3D-perspective pitch with "+" slots for picking players, formation picker icons, player list with stats table on the right, tournament/prize panel left, fixtures strip at the bottom. | **Squad-builder with perspective pitch and slot "+" buttons**; formation selector as a row of mini-diagrams; fixtures carousel. Good for team/player selection before Exhibition and for the formation editor. | Generic concept with placeholder names; still original styling required. |

### E. Career and club management (2)

| # | File | What it shows | Use in our game | IP caution |
|---|---|---|---|---|
| E1 | `References/Reference3.jpg` *(was `Football Dashboard Game.jpg`)* | UI template (two pages + laptop mockup) for a manager-career hub: top bar with club, manager name, XP, currency; tabs (Central, Squad, Transfers, Office, Season); tiles for Play Match (next fixture), news headline, Global Transfer Network map, Objectives with progress bars (avg rating, goals, assists, shot target), league table; Squad page with 3D pitch (5-3-2) and tiles (Club Squad, National Squad, Squad Report, Team Sheets, Kit Numbers). Grass texture runs along the bottom. | **Primary reference for our career dashboard**: tabbed hub, next-match tile, news, objectives with progress bars, transfer map, mini league table, squad sub-hub. | Real club crests (Arsenal, Real Madrid, Man Utd, etc.), real players, sponsor logos. Template is a commercial UI kit — do not reuse its assets. |
| E2 | `References/References10.jpg` *(was `8 Beginner Tips for the Dream League Soccer Game,___.jpg`)* *(235 px thumbnail)* | Mobile stadium-upgrade screen: 3D stadium with a "Build List" of upgrades (stands, facilities), capacity and bonus counters, accommodation centre. | Idea for **stadium expansion in Manager Career** (finances → capacity → matchday revenue). | Dream League Soccer branding. |

### F. Match HUD and results (1)

| # | File | What it shows | Use in our game | IP caution |
|---|---|---|---|---|
| F1 | `References/Reference1.jpg` *(was `Manchester city.jpg`)* | Full-time results screen over a blurred stadium: score 5-0 with club badges, competition and round, scorers with minutes, possession bar, mirrored team stat bars (shots, tackles, passes, corners, fouls, bookings, offsides), circular gauges (pass completion, shot accuracy, tackle success), Player of the Match card with rating, match rating, buttons (Highlights, Team Recovery, Continue). | **Primary reference for our results screen**: mirrored stat bars in team colours, radial percentage gauges, Player of the Match, "Highlights" entry to replays. | Man City name and crest, real players' names and faces. |

### G. General UI style references, non-football (4)

| # | File | What it shows | Use in our game | IP caution |
|---|---|---|---|---|
| G1 | `Ui/ui4.jpg` *(was `1088956384924316415.jpg`)* | Reading-app dashboard: dark glass panels over a blurred background, bento grid of rounded colourful stat tiles (progress, time, level, streak, badges), leaderboard, activity feed. | **Bento-tile stats** for player career progress (level, streak, badges) and a **leaderboard** pattern. | Harry Potter cover and character names. |
| G2 | `Ui/ui6.jpg` *(was `693413673911330489.jpg`)* | Streaming app: frosted-glass container, segmented top tabs, two hero banners, category chips with icons, poster carousel with ratings. | **Category chips** for filtering (positions, leagues), **hero banner** for featured modes/events, frosted-glass container. | Disney and third-party artwork. |
| G3 | `Ui/ui5.jpg` *(was `891431319995897703.jpg`)* | VR concert app (visionOS style): translucent glass window in a real room, left icon rail, genre chips, featured banner, artist list, ticket cards with price pills, bottom segmented control. | Glassmorphism depth and **floating panel** style; left icon rail for navigation; pill-shaped primary buttons. | Real musicians' likenesses. |
| G4 | `Ui/ui2.jpg` *(was `Put Your Content Center Stage with Free Streaming App UI Kits.jpg`)* | Mobile game-library UI (two phones): dark theme, search with filter, category tabs, large rounded game card with play button, detail page with stats row (achievements, hours, last played), "Play Now" pill, similar-games row, floating "+" in bottom nav. | **Mobile-adaptation reference** (Phase 15): bottom navigation, thumb-reachable primary buttons, stat row on detail pages. | Minecraft, Clash of Clans artwork. |

---

## 4. Design principles extracted

### 4.1 UI and UX (from C, D, E, F, G)

1. **Dark base, one saturated accent per context.** Almost every football reference uses deep navy/charcoal with a single bright accent (yellow, lime, cyan). Define accent tokens per state: primary action, positive delta, negative delta, warning.
2. **Pitch as the canvas.** Squad, formation and team-select screens place players on a pitch (top-down or 3D perspective). Information sits in side panels; the pitch stays readable.
3. **Primary action dominates.** Kick-Off / Play Match is the largest, brightest tile on every hub.
4. **Numbers carry colour meaning.** Attribute deltas: green up, red down; stars for skill/weak foot; progress bars for objectives. Use colour + symbol (▲▼) so it works for colour-blind players.
5. **Mirrored comparison bars** for team stats and player comparisons, in each team's colour.
6. **Bento tiles** for dashboards: different-sized rounded tiles grouped by importance.
7. **Controller-first navigation:** visible focus state (scale + outline), tab rows, bottom button-hint bar. Keep 10-foot readability (large type, high contrast).
8. **Depth through blur and translucency.** Frosted panels over a blurred stadium or key art; never let blur reduce text contrast below the accessibility target.
9. **Persistent top bar** with profile, currency/budget, notifications.
10. **Angled or chamfered corners** give a sports identity in C1 — invent our own distinctive shape language rather than copying.

### 4.2 Stadiums (from A)

1. **Plan first, then build.** A3 shows a 2D plan (field, tunnels, seating, VIP, concourse, gates) that the 3D model follows. Our stadium generator should take a plan file as input.
2. **Modular kit.** A6 breaks a stadium into base/plaza, outer facade, corner towers, inner stand tiers, roof ring. Build these as reusable Blender modules with consistent snapping dimensions.
3. **Silhouette variety.** A4 shows how roof form (ring, saddle, cable, dome, arch) and facade pattern make each venue recognisable. Plan 3–6 venues that differ mainly in roof and facade.
4. **Repetition = performance.** Ribs (A1), membrane panels (A2) and louvres (A5) are repeated elements — perfect for instancing and LODs.
5. **One landmark per venue** (A7 arch idea): a tower, mast, arch or unique roof that reads from the broadcast camera.
6. **Clay renders for review.** A5 and A7 are untextured models — we should review every stadium as a clay render before texturing.
7. **Menu dioramas.** A1's isometric miniature is a strong look for stadium-select and career stadium-upgrade screens (E2).

### 4.3 Match balls (from B)

1. **Grooves and seams are both visual and aerodynamic.** Modern balls have deep curved grooves; model them in the normal map and record seam depth in the Physics Specification (seam roughness affects drag).
2. **Micro-texture** (fine woven/embossed pattern) needs a tiling detail normal map for close-ups.
3. **High-contrast graphics make spin readable** in motion — a gameplay requirement, not only cosmetic.
4. **Glossy coating:** use a clearcoat layer over the base material, with slight wear/dirt masks per match condition.
5. **Showcase lighting:** single soft key light, dark or gradient backdrop, contact shadow — reuse for the ball-select and equipment screens.

### 4.4 Career and progression (from D4, E1, E2, F1)

1. A career hub shows **next match, news, objectives, transfers, table** on one screen.
2. **Objectives as progress bars** with numeric targets.
3. **Stadium expansion** tied to finances (E2).
4. **Season awards** shown as an XI in formation (D4).
5. Results feed **Player of the Match** and a **Highlights** button into the replay system (F1).

---

## 5. Link files and documentation status

| Link file | URL(s) | Checked 9 Dec 2026 | What it is for in this project |
|---|---|---|---|
| `Blender Manuel.txt` | https://docs.blender.org/manual/en/latest/ | The manual site blocks automated fetching, so pages must be opened in a browser or through Blender's own help. Current stable Blender is 5.3 (10 Nov 2026); current LTS is 5.2 (supported until July 2028). | Modelling, UVs, rigging (Rigify), animation, Geometry Nodes for procedural stadium parts, Python for headless exports, glTF/FBX export. **Recommendation: pin the project to Blender 5.2 LTS.** |
| `Fmod Documentation.txt` | https://www.fmod.com/docs/ | The landing page needs JavaScript; the versioned docs (2.03) are readable. FMOD for Unreal currently lists compatibility up to UE 5.7, while Epic's default docs are now UE 5.9. Free Indie licence: development budget under $600K and company revenue under $200K/year; FMOD logo and credit required. | Adaptive crowd, commentary, ball/body audio with parameters and mixing. **Check FMOD's supported engine versions before locking the engine version.** |
| `Game Programing Patterns.txt` | https://gameprogrammingpatterns.com/ | Free full book online. | Architecture patterns: game loop, update method, component, event queue, state, object pool, spatial partition. |
| `Unity Manual.txt` | https://docs.unity3d.com/Manual/index.html (redirects to Unity 6.6 / 6000.6 manual) and https://docs.unity.com/ (docs hub) | Current manual is Unity 6.6. | Animation, physics, render pipelines (URP/HDRP), UI Toolkit, audio, optimisation and profiling, platform (mobile) development. |
| `Unreal Engine documentation.txt` | https://dev.epicgames.com/documentation/en-us/unreal-engine | Default docs are now Unreal Engine 5.9. | Animation (motion matching, warping), AI (StateTree, Mass), rendering, UI (UMG), audio, testing and optimisation, mobile, release. |

---

## 6. Technical documentation per category

| Category | Documentation the agent should use |
|---|---|
| A. Stadiums | Blender Manual (modelling, Geometry Nodes, instancing, glTF export); engine docs on LODs/HLODs, instancing, lighting, scalability; Poly Haven / ambientCG (CC0 materials, HDRIs); Ghost of Tsushima grass talk for the pitch |
| B. Balls | Blender Manual (UV, normal baking, materials); glTF PBR channels; ball-aerodynamics papers in `research/knowledge-base.md` (Goff; Goff & Carré; Carré et al. on seams) |
| C. Menus | Unreal UMG / Unity UI Toolkit; Xbox Accessibility Guidelines; NN/g usability heuristics for games |
| D. Squad UI | Same as C, plus the attribute mappings in the GDD |
| E. Career | GDD career section; Game Programming Patterns (state, event queue); save-system docs of the chosen engine |
| F. Results/HUD | UI docs; replay system design (deterministic input recording, Fix Your Timestep!) |
| G. Style | UI/UX Design System; accessibility contrast rules |
| Audio (no images) | FMOD 2.03 docs, or engine-native audio; Audio Design Document |

---

## 7. Gaps — references and documents still missing

### Visual references missing

1. **In-match gameplay screenshots** — broadcast camera framing, in-play HUD (score/clock, radar/minimap, player indicator, stamina, power bar), set-piece aiming UI. None are in the library.
2. **Player appearance and character design** — body types, faces, hair, kits, boots, gloves, goalkeeper outfits. The folder description mentions them, but no image shows a character model; only real players on cards.
3. **Pitch close-ups** — grass blades, mowing stripes, line paint, wear, wet pitch.
4. **Crowd, lighting and weather** — floodlit night match, rain, snow, fog, crowd close-ups, tifos.
5. **Goal, net, corner flags, dugouts, advertising boards, tunnel.**
6. **Animation references** — video of real football movement (turns, shielding, shots, saves, celebrations). Images cannot convey motion.
7. **Replay and broadcast graphics** — goal replay overlays, lower thirds, line-ups, half-time stats.
8. **Screens not covered** — tactics editor detail, transfer market/negotiation, contract screens, press conference, training drills, settings and accessibility menus, loading screens, pause menu.
9. **Original identity** — mood board for *our own* colour palette, typography and logo direction (all current UI references belong to other brands).

### Documentation missing from `ressorses/links/`

Already researched and listed in `research/knowledge-base.md`; add link files if you want them in this folder:
- IFAB Laws of the Game (rules, offside, ball and pitch dimensions)
- Unreal Motion Matching, Motion Warping, Game Animation Sample; or Unity Animation Rigging
- Unreal StateTree / Mass; Game AI Pro; Reynolds steering behaviours; Buckland "Simple Soccer"
- Ball aerodynamics papers (Goff; Goff & Carré)
- Unreal Insights or Unity profiling guide; RenderDoc
- Unreal Automation/Functional testing or Unity Test Framework
- Git LFS; Blender Python API reference
- Xbox Accessibility Guidelines
- FMOD licensing page (https://fmod.com/licensing) and FMOD for Unreal/Unity compatibility pages

---

## 8. Environment note

The Claude desktop app on this PC has local **Blender** and **Roblox Studio** automation servers running. The Blender connection can be used later to inspect scenes and run export scripts; the Roblox one is unrelated to this project.
