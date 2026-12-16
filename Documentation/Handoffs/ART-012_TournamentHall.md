# ART-012: Tournament hall furniture
Status: Integrated (2026-12-11; trophy cabinet 2026-12-16)

## Goal
The player can build a **tournament hall** room (ROOM-001 step 6, `Documentation/Feature_Rooms.md` → "Tournament hall"). Home league matches and club tournaments are played there in front of spectators. Spectators buy tickets and the club earns reputation. Six new furniture pieces make the room read as a competition venue: spectator stands, court barriers, a scorer's table, a team bench, a trophy cabinet and a winners' podium. Claude builds the room logic with placeholder boxes in parallel and swaps in these models afterwards.

## Where the game shows them (so you know the context)
- Inside a room on a plot beside the hall. A typical tournament hall is 10–12 m × 14 m, with one competition court (a table in a 7 × 14 m area fenced by barriers). Stands go along one or both long walls, and the trophy cabinet and podium go near the door.
- Mostly seen with the tycoon camera, 8–30 m away at 35–50° down, sometimes in walk mode at 2–5 m. Silhouette and colour matter more than small detail.
- Spectators sit on the stands, using the same sit animation as the café chairs and the sofa. Each seat needs a flat seating surface at **0.42–0.45 m above that row's step**.
- Up to about 16 barrier panels and 4 stands can be on screen at once, so keep them cheap.

## Inputs
- `AGENTS.md` (your rules). No Unity or C# changes.
- Your ART-007 / ART-010 / ART-011 pipeline in `ArtSource/ClubItems/` and `ArtSource/RepairProps/` (shared materials, build scripts, QA, render scripts).
- The existing LED scoreboard and umpire chair (ART-010) are reused in this room. Match their style.

## Outputs (all under `ArtSource/TournamentHall/`, nothing in `Assets/`)
1. `export/SpectatorStand.fbx`, `export/CourtBarrier.fbx`, `export/ScorerTable.fbx`, `export/TeamBench.fbx`, `export/TrophyCabinet.fbx` and `export/WinnersPodium.fbx`. As in ART-010, the root is named `<Model>`, with one child per material named `<Model>_<Material>`.
2. Reproducible build script(s) under `scripts/`, and the saved `TournamentHall.blend`.
3. `review/seats.json`: for `SpectatorStand`, every seat position (x, y, z of the seat surface centre, model space, metres) and the direction the sitter faces. Claude places the spectators from it.
4. Review renders in `review/`:
   - front, three-quarter and top views of each model;
   - one **game view**: a 12 × 16 m floor with one table tennis table in the middle (2.74 × 1.525 m, top at 0.76 m; a simple stand-in is fine), a 7 × 14 m ring of barrier panels around it, two stands side by side along one long side, the scorer's table and the team bench beside the court, and the cabinet and podium in a corner. Seen at 45° down from about 14 m;
   - a close-up of one stand with a 1.75 m human stand-in sitting on the front row (a capsule is fine) to show the seat height.
5. `review/qa.json`: triangles, materials, measured sizes and pivot per model.

## The 6 models
| Model | Size (m) | What | Notes |
|---|---|---|---|
| `SpectatorStand` | 3.0 W × 2.1 D × 1.4 H (top of the back row) | Modular 3-row tiered stand (bleacher) | Three steps, each 0.70 deep and rising 0.40. Each row has **5 moulded bucket seats** (`Seat`, about 0.45 wide, seat surface 0.43 above the step) on a grey stepped frame (`Metal`). The steps are dark (`Rubber`). A low handrail on both open ends and along the back. It must stand **flush side by side** with copies of itself (no rail sticking out past ±1.5 m in X). **Pivot:** floor level, centre of the footprint. **Front** (lowest row, where people face) faces −Y. |
| `CourtBarrier` | 2.0 W × 0.06 D × 0.70 H | Competition court surround panel | A flat fabric panel (`Barrier`, deep navy) on two small T-feet (`Metal`). **Leave a lighter rectangle of 1.6 × 0.35 m** centred on the front face (`White`, as a separate child) so sponsor prints can go there later. No text. **Pivot:** floor level, centre. Front faces −Y. Keep it very cheap. |
| `ScorerTable` | 1.2 W × 0.5 D × 0.75 H | Umpire / scorer's table with a flip score counter | A plain table (`Wood` top, `Metal` legs, a front modesty panel in `Barrier`). On the top, a two-sided flip score counter (about 0.35 W × 0.25 H): a black frame (`Rubber`) and blank white flip cards (`White`). **No digits or text.** **Pivot:** floor level, centre. Front (the umpire's side) faces −Y. |
| `TeamBench` | 2.0 W × 0.45 D × 0.85 H (back) | Players' bench with backrest | Seat at 0.45 m (`Barrier` cushion or `Wood`), metal frame. Three sitters. **Pivot:** floor level, centre. Front faces −Y. |
| `TrophyCabinet` | 1.2 W × 0.45 D × 1.9 H | Glass-front trophy cabinet | A wooden case (`Wood`) with a glass front (`Glass`), 3 glass shelves, and **5 trophies** of different sizes (cups and a plaque) in `Gold`. The trophies must read through the glass from 10 m. **Pivot:** floor level, centre. Front faces −Y. |
| `WinnersPodium` | 1.8 W × 0.6 D, steps 0.40 (middle) / 0.28 / 0.18 H | Three-step winners' podium | The steps are white (`White`) with a thin coloured top edge (`Accent`). Shape the numbers 1, 2 and 3 as shallow **raised geometry** on the front faces (`Gold`). This is the only "text" allowed, and no font is needed. **Pivot:** floor level, centre. Front faces −Y. |

## Materials and budgets
- **Reuse the shared materials:** `Metal`, `Rubber`, `White`, `Wood`, `Glass` and `Accent` (club red).
- **New materials (3):** `Seat` (stadium blue, about linear (0.03, 0.12, 0.45)), `Barrier` (deep navy, about linear (0.02, 0.03, 0.10), slightly rough fabric) and `Gold` (metallic, about linear (0.85, 0.60, 0.15), roughness about 0.3).
- **No textures** (flat colours only). Name each child by its material suffix exactly (`_Seat`, `_Barrier`…).
- **Triangles:**

  | Model | Budget |
  |---|---|
  | `SpectatorStand` | ≤ 2,000 |
  | `CourtBarrier` | ≤ 150 |
  | `ScorerTable` | ≤ 600 |
  | `TeamBench` | ≤ 500 |
  | `TrophyCabinet` | ≤ 2,500 |
  | `WinnersPodium` | ≤ 600 |

- **No logos, no real brands, no text** (except the podium's 1, 2 and 3).
- **Clean mesh:** run `blender-asset-qa`. Normals point outward; no floating parts and no z-fighting (the barrier's white panel sits 2 mm proud of its face); closed shapes; nothing below the floor (z ≥ 0).
- **Process:** headless Blender, **one process at a time, and make sure it exits.** Unity is open and memory is limited (earlier runs were killed for lack of memory).

## Done when
- [ ] 6 FBX files in `ArtSource/TournamentHall/export/`, with roots and children named as above.
- [ ] Sizes within ±2 cm, and the pivots and front directions as specified (measured in `qa.json`).
- [ ] `seats.json` lists 15 seats for the stand, with seat surfaces 0.42–0.45 m above their step.
- [ ] Two stands stand flush side by side with no overlap (shown in the game view).
- [ ] Budgets met (triangles and materials per model listed in the Result).
- [ ] The renders read clearly: a venue with stands and a fenced court from 14 m, and trophies visible through the glass.
- [ ] QA clean; every Blender process exited.
- [ ] Result section filled. Status `Done (Codex), awaiting Claude review`.

## Result (Codex fills in)

### Files written

- [TournamentHall.blend](../../ArtSource/TournamentHall/TournamentHall.blend) contains six collections at their authored origins and opens with SpectatorStand visible. The file is 182,351 bytes.
- [SpectatorStand.fbx](../../ArtSource/TournamentHall/export/SpectatorStand.fbx), [CourtBarrier.fbx](../../ArtSource/TournamentHall/export/CourtBarrier.fbx), [ScorerTable.fbx](../../ArtSource/TournamentHall/export/ScorerTable.fbx), [TeamBench.fbx](../../ArtSource/TournamentHall/export/TeamBench.fbx), [TrophyCabinet.fbx](../../ArtSource/TournamentHall/export/TrophyCabinet.fbx) and [WinnersPodium.fbx](../../ArtSource/TournamentHall/export/WinnersPodium.fbx) use the ART-010 Unity static export preset. Each FBX has one empty named for the model and one mesh child per material.
- [Build script](../../ArtSource/TournamentHall/scripts/build_tournament_hall.py), [FBX check script](../../ArtSource/TournamentHall/scripts/check_fbx.py) and [review render script](../../ArtSource/TournamentHall/scripts/render_hall_reviews.py).
- [seats.json](../../ArtSource/TournamentHall/review/seats.json) gives all 15 seat surface centres in Blender model-space metres and their −Y facing vectors. [qa.json](../../ArtSource/TournamentHall/review/qa.json) gives the measured bounds, pivots, budgets, materials and both QA passes.
- The [review folder](../../ArtSource/TournamentHall/review/) contains `<Model>_front.png`, `<Model>_three_quarter.png` and `<Model>_top.png` for each of the six models, plus the [game view](../../ArtSource/TournamentHall/review/Game_View_14m.png) and [seated close-up](../../ArtSource/TournamentHall/review/SpectatorStand_Seated_Closeup.png). The repository's existing ignore rule covers the review folder. The JSON files and PNGs are present locally.

### Measured budgets

Dimensions are Blender X × Y × Z in metres. All six pivots are at the footprint centre on the floor, with model fronts facing −Y. All materials use flat colours and zero textures.

| Model | Measured size (m) | Triangles / budget | Materials | FBX bytes |
|---|---:|---:|---|---:|
| SpectatorStand | 3.000 × 2.100 × 1.40032 | 1,872 / 2,000 | 3 · Metal, Rubber, Seat | 48,012 |
| CourtBarrier | 2.000 × 0.060 × 0.6965 | 72 / 150 | 3 · Barrier, Metal, White | 22,764 |
| ScorerTable | 1.200 × 0.500 × 0.997 overall | 336 / 600 | 5 · Barrier, Metal, Rubber, White, Wood | 32,956 |
| TeamBench | 2.000 × 0.450 × 0.850 | 352 / 500 | 2 · Barrier, Metal | 23,724 |
| TrophyCabinet | 1.200 × 0.450 × 1.900 | 2,068 / 2,500 | 4 · Glass, Gold, Metal, Wood | 63,100 |
| WinnersPodium | 1.800 × 0.600 × 0.400 | 568 / 600 | 3 · Accent, Gold, White | 30,700 |
| **Total** | | **5,268** | **20 mesh children** | **221,256** |

- The scorer's tabletop is 0.750 m high. The flip counter rises another 0.247 m.
- The barrier's 1.60 × 0.35 m White child sits 2 mm proud of the navy fabric. The podium steps are 0.28 m on the left, 0.40 m in the centre and 0.18 m on the right, with raised Gold digits 2, 1 and 3.
- Ray casts against the stand meshes measured the three tread heights at 0.02, 0.42 and 0.82 m and all 15 seat surfaces at 0.43 m above their own tread. The stand and rails fit within X = ±1.50 m. The two game-view instances join at 3.00 m centre spacing.

### QA and review

- The `blender-asset-qa` game profile passed 6/6 source models and 6/6 re-imported FBXs with zero errors, warnings, boundary or non-manifold edges, inverted or inconsistent normals, duplicate vertices, flagged detached parts, or z-fighting pairs. UV checks were disabled for the flat, untextured models. The FBX check matched every root and child name, triangle count, pivot and measured bounds. The greatest vertex position difference was 0.000000169 m.
- The final game scene uses a 12 × 16 m floor, a 7 × 14 m barrier ring and a centred 2.74 × 1.525 m table with a 0.76 m top. The ring uses 20 full-width panels and two 1 m end fillers made by scaling the modular barrier in the review scene. The camera is 14 m from its target at 45° down.
- Decoded and visually reviewed all 20 PNGs (10,119,951 bytes total). The 18 individual model views are 760 × 660, the game view is 1,280 × 1,086, and the seated close-up is 1,050 × 900. The two stands meet flush in the game view, all five trophies are visible through the glazing, and the seated 1.75 m mannequin shows the front-row seat height.
- The final runs used one headless Blender 5.2.3 job at a time with two threads. An earlier check stopped at a helper import error and stalled in Blender teardown. I interrupted that process (exit 130) and the corrected check exited 0. Two larger final game render attempts ended with exit 143. The standalone 1,280 × 1,086 render at 8 Cycles samples exited 0. All Blender jobs have exited. Portable Blender also reported a read-only MPFB log and a desktop thumbnail-cache write failure.

### Sources and open checks

- The six furniture meshes and the seated mannequin were modelled procedurally for this handoff. The build reuses the ART-010 palette and builder in `ArtSource/ClubItems/scripts/build_club_items.py` and its ART-007 and Annex mesh helpers. Review lighting, the review-only table stand-in and FBX comparison helpers come from the ART-011 scripts under `ArtSource/RepairProps/scripts/`. No external model, image or texture assets were used.
- Unity import, in-game sit animation placement and phone checks remain for Claude review.

## Review (Claude fills in)

**Claude, 2026-12-11: accepted and integrated.**
- **Checked:** the Result, the budgets (5,268 triangles for all six), the game-view and cabinet renders. Stands meet flush, the court ring reads at 14 m, the trophies show through the glass, and seat heights are measured at 0.43 m.
- **Integrated:** `Trainoro → Rooms → Build Room Kit` imported the FBXs into `Assets/Trainoro/Art/Models/TournamentHall/` (new materials `Seat`, `Barrier`, `Gold`). Stand, barrier, scorer's table, team bench and podium are now room items. Footprints: stand 6 × 5 cells (15 seats), barrier 4 × 1, scorer 3 × 1, bench 4 × 1, podium 4 × 2. An editor-scene preview of all of them looked right (`Captures/art012_unity_preview.png`). Console: 0 errors.
- **Open:**
  - ~~**TrophyCabinet:**~~ **integrated 2026-12-16:** `room.trophies` now uses this model (`Assets/Trainoro/Art/Models/TournamentHall/TrophyCabinet.fbx`, built in `RoomPlaceholderItems.BuildPlaceholderItems`). Same id, price, comfort and 3 × 1 footprint, so cabinets already placed stay put. Checked in Play Mode on the user's save: in the tournament hall and a reception, trophies read through the glass (`Captures/art012_trophy_tournament.png`, `art012_trophy_reception.png`), 0 console errors. The ART-003 cabinet remains only in the annex scene build.
  - **Competition table:** still a placeholder; it may reuse the hall table model later.
  - **Seats:** spectators sitting on `seats.json` positions comes with the match-day people step.
  - **Phone:** not checked.
