# ART-015: Tournament competition table
Status: Integrated (2026-12-16) · Owner: Codex · Written by Claude 2026-12-16

## Goal
The tournament hall (ROOM-001 step 6, ART-012) has one centrepiece: the competition table where home league matches and hosted tournaments are played in front of the crowd. In the shop it is the **"Tournament" look** of the Competition table family. It is still four grey boxes. Make it a premium arena table that clearly outclasses the hall's everyday tables. People play real rallies on it, so the playing surface must match the existing tables exactly.

## Where the game shows it (so you know the context)
- It stands in the middle of a 7 × 14 m court, ringed by ART-012 navy barriers, with stands, a scorer's table and an umpire chair beside it.
- It is mostly seen with the tycoon camera, 8–30 m away at 35–50° down, and sometimes in walk mode from 2–5 m. The silhouette of the undercarriage is what tells it apart from the other tables, so make it bold.
- The **"Classic" look** of the same family is the existing ART-002 `Table_Competition`, which has two steel T-bases. The Tournament look must look **clearly different and more premium**. A good direction is a modern arena table with a sculpted centre-base undercarriage: two angled or curved legs per half in a strong club colour, wide flat feet and a dark apron. Two cheap, non-text details help it read as a competition table: a thin coloured skirt panel along each long side, and a small black box on the net post for an electronic net-cord sensor.
- At most one or two of these tables are on screen. Several hall tables plus 30 spectators may be visible at the same time, so keep it cheap.

## Inputs
- `AGENTS.md` (your rules). No Unity or C# changes.
- **`ArtSource/Equipment/scripts/build_tables.py` and `kit.py`:** the existing ART-002 tables. **Reuse `top_slab` and `net_assembly` as they are** (or import them). The playing surface, white lines and net must be identical to the other tables, because the rally code and ball physics assume them.
- `ArtSource/Equipment/review/`: the existing table renders, for comparison.
- `ArtSource/TournamentHall/`: the ART-012 pipeline (export preset, QA, review renders) and the barrier / stand models for the game-view render.

## Outputs (all under `ArtSource/TournamentTable/`, nothing in `Assets/`)
1. `export/Table_Tournament.fbx`. The root empty is named `Table_Tournament`, with one mesh child per material named `Table_Tournament_<Material>`, the same scheme as the ART-002 tables.
2. A reproducible build script in `scripts/` that imports the ART-002 helpers instead of copying them, and the saved `TournamentTable.blend`.
3. Review renders in `review/`:
   - front (long side), end, three-quarter and top views;
   - a **side-by-side** render of `Table_Competition` (from `build_tables.py`) and `Table_Tournament` at the same scale and light;
   - one **game view**: a 12 × 16 m floor with the table in the middle, the ART-012 7 × 14 m barrier ring, one stand and the scorer's table beside the court, seen at 45° down from about 14 m;
   - a walk-mode close-up from 3 m at eye height (1.6 m).
4. `review/qa.json` with the triangle count, materials, measured size, pivot, the top height and the net height.

## Specs and budgets
- **Size, as in ITTF / ART-002:** top 2.74 × 1.525 m, upper surface at **0.760 m** (±2 mm), net 15.25 cm high and reaching 15.25 cm past each side. Reuse `top_slab` + `net_assembly` unchanged.
- **Pivot:** footprint centre on the floor. **Long side along +X.** Nothing below z = 0.
- **Undercarriage:** it must not stick out past the top's outline in X, and may stick out at most 5 cm in Y. Players stand at the ends and the AI walks around it, so no feet in the end zones.
- **Materials:** one child per material. Reuse the shared `TableTop` (it stays the colourable top, so put no other faces in it), `White`, `Metal`, `Rubber` and `Net`. **One new material at most:** `TableFrame`, the undercarriage colour (club red, about linear (0.45, 0.03, 0.04), semi-gloss painted steel, roughness about 0.35). Flat colours only, **no textures**.
- **Triangles:** ≤ 1,500 (the ART-002 Competition table is 564).
- **No logos, brands or text** (no maker names on the skirt or the apron).
- **Clean mesh:** run `blender-asset-qa`, game profile. Normals point outward; no z-fighting (the net and lines follow the ART-002 rules: lines cut into the top, the net 2 mm above it); no floating parts. Separate rubber feet resting on the floor may be flagged as "detached" like in ART-002; that is fine, just say so in the Result.
- **Process:** headless Blender, **one process at a time, and make sure it exits.** Unity is open and memory is limited (earlier runs were killed for lack of memory).

## Done when
- [ ] `export/Table_Tournament.fbx` exists, with the root and children named as above.
- [ ] Size 2.74 × 1.525 m (±1 cm), top at 0.760 m (±2 mm), and net and lines identical to ART-002 (state how you checked).
- [ ] The pivot, +X long side and undercarriage limits are measured in `qa.json`.
- [ ] Budget met: ≤ 1,500 triangles and ≤ 6 materials, all listed in the Result.
- [ ] The side-by-side render shows it clearly differs from `Table_Competition`, and the game view reads as an arena centrepiece from 14 m.
- [ ] QA is clean and every Blender process has exited.
- [ ] The Result section is filled in. Status `Done (Codex), awaiting Claude review`.

## Result (Codex fills in)

Built a six-mesh Tournament table with four swept club-red supports, chamfered steel shoes on rubber pads, a dark apron with red side skirts, and a rubber-coloured net-cord sensor housing. The source and FBX have one material per mesh, with the original colourable playing surface in `TableTop`.

### Files

All paths below are relative to `ArtSource/TournamentTable/`.

- `TournamentTable.blend`, `export/Table_Tournament.fbx`
- `scripts/build_tournament_table.py`, `scripts/render_tournament_table.py`
- `review/Table_Tournament_front.png`, `review/Table_Tournament_end.png`, `review/Table_Tournament_three_quarter.png`, `review/Table_Tournament_top.png`
- `review/Comparison_Classic_Left_Tournament_Right.png`, `review/Game_View_14m.png`, `review/Walk_Mode_3m.png`
- `review/qa.json`

### Measurements

| Metric | Result |
| --- | --- |
| Triangles | 1,048 |
| Materials | 6 · Metal (400 triangles), Net (12), Rubber (124), TableFrame (408), TableTop (66), White (38) |
| Textures | 0 |
| Playing surface | 2.740 × 1.525 m at Z = 0.760 m |
| Overall bounds including posts and sensor | 2.740 × 1.8555 × 0.9265 m |
| Net above playing surface | 0.1525 m to the net body top, 0.1545 m to the top of the original white tape |
| Net clearance and overhang | 0.002 m gap above the surface, 0.1525 m past each side to the post centres |
| Pivot and orientation | (0, 0, 0) m, +X along the length |
| Undercarriage bounds | X ±1.280 m, Y ±0.727 m, Z 0–0.741 m. Zero overhang. Floor shoes stop at X ±0.706 m, 0.664 m in from each playing end. |
| Source and export | 116,721 B blend, 81,324 B FBX |

### Verification

- Called ART-002’s `top_slab` and `net_assembly` directly. Compared the resulting table against a fresh build of the shared assembly using exact vertex coordinates and polygon winding. Matched all 110 shared faces, including all 19 White faces and all 52 Metal faces in the net assembly.
- Ran `blender-asset-qa` with the game profile on the source and on the re-imported FBX. Both passed with zero errors, zero z-fighting pairs, zero detached parts, and zero inverted closed islands. UV checks were disabled for the flat, untextured materials. The source warning is for four 12-sided caps on the shared posts. The export triangulates those caps. The re-import warning shows three back-to-back triangle pairs within QA's 1 mm tolerance between the shared clamps and the slab underside.
- Re-imported the FBX in Blender and checked the `Table_Tournament` empty at the floor origin, all six named mesh children, material slots, triangle count, and vertex positions. The maximum measured vertex deviation was 0.000000084 m.
- The orthographic comparison uses shared directional lights and framing at the same scale. The game review places the Tournament table at the centre of a 12 × 16 m floor within the 7 × 14 m barrier ring, with one spectator stand and one scorer’s table. The camera looks down at 45° from 14 m. The walk camera is 3 m horizontally from the footprint centre at a height of 1.6 m.
- Build, re-import and render groups ran sequentially in Blender 5.2.3 with two threads. The portable MPFB add-on reported a read-only startup log path. This asset uses no MPFB data. The build and render scripts explicitly exit after writing files to avoid the headless audio teardown hang.

### Sources used

- ART-002 `ArtSource/Equipment/scripts/build_tables.py` and `kit.py` for the shared slab, painted lines, net, material definitions and mesh grouping. The comparison generates `Table_Competition` from that same builder.
- ART-012 `ArtSource/TournamentHall/TournamentHall.blend` for `CourtBarrier`, `SpectatorStand`, and `ScorerTable` in the game review.
- Procedurally modelled ART-015 undercarriage, skirts and sensor housing. Review floors and lighting are generated by the review script.

### Open items

Claude review and Unity import are pending. Review files are local under the repository’s existing `ArtSource/**/review/` ignore rule.

## Review (Claude fills in)

**Claude, 2026-12-16: accepted and integrated.**
- **Checked:** the Result and `qa.json` (1,048 tris, 6 materials, top 2.740 × 1.525 m at 0.760 m, net and lines matched face for face against ART-002), and the renders: the side-by-side clearly differs from the Classic table, the 14 m game view reads as the arena centrepiece, and the walk-mode close-up looks clean. The QA warnings (post caps, clamp near-contact) are inherited from ART-002 and can't be seen.
- **Integrated:** `Trainoro → Rooms → Build Room Kit` copies `Table_Tournament.fbx` to `Assets/Trainoro/Art/Models/TournamentHall/CompetitionTable.fbx` (`RoomPlaceholderItems.ImportTournamentTable`), so the id `room.comptable`, the kit prop key and the **6 × 4 footprint stay the same** and placed tables keep their place. Shared TableTop / White / Metal / Rubber / Net materials, plus the new `TableFrame` material (club red). The net-cord sensor made the model one-sided by 7 cm, so the competition table is now centred on its playing surface, not on its outer bounds. Verified: top centre at (0, 0.76, 0) in the prefab.
- **Verified:** console shows 0 errors / warnings after the build; EditMode **395/395**; an editor preview render next to the Classic table (`Captures/art015_unity_preview.png`).
- **Not checked:** a match in Play Mode on the new table (the playing surface is identical, so no change is expected), the phone.

