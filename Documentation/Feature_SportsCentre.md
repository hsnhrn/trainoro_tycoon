# Feature: Sports centre and surroundings (SITE-001)
_Phase: 5 · Milestone: M7 · Status: **done 2026-12-03, ART-005 art integrated the same day** (DR-037; the user chose a sports centre next door, decoration only, a real façade with the near walls cut away, and a Claude blockout first, then Codex art in ART-005)_

## Player goal
The club should feel like part of a real place, not a box floating in grey. The hall now stands in a small sports centre: a badminton hall next door where other people play, a car park where cars come and go, a road, trees and a club sign. None of it changes the simulation; it is atmosphere.

## What's there (hall-local metres, 1 unit = 1 m)
- **Site:** grass x −75…55, z −45…60, with pavement around the building. A road runs along the south edge (z −23…−16, dashed centre line). There are hedges, about 70 trees around the edge, and 6 lamp posts.
- **Car park:** west of the annex entrance (x −38…−20, z −16…14).
  - 20 marked bays in two rows with an aisle at x −29, and kerbs.
  - 12 static parked cars.
  - Moving cars drive in from the road, park in a free bay for 40–120 s, then back out and leave: 2 at once on High, 1 on Medium, none on Low.
- **Club sign** at the car-park gate: "TRAINORO TTC" / "TABLE TENNIS · BADMINTON" (fixed text for now).
- **Entrance canopy** over the annex door, and a **glass link** between the club and the neighbour wing.
- **Neighbour wing (badminton):** x ±11, z 9…27, height 7 m, with its door on the west wall at z 12.
  - 2 badminton courts (13.4 × 6.1 m lines, posts, nets) and 2 benches.
  - Singles on both courts on High, 1 court on Medium, none on Low.
  - Players use the club's bodies with a racket placeholder and the forehand clip; a shuttle flies a high arc between them.
  - Each pair plays 90–160 s, walks out through the door and is replaced.
  - They are only shown while the camera looks into the wing.

## Façade and cutaway
- Every wing (club = hall + annex, and the neighbour wing) has an outer skin 0.35 m outside its inner walls, with a 0.6 m parapet and a flat roof.
- **A wing is open while the orbit focus is inside it.**
  - Its roof hides. The walls whose outer face points at the camera drop to 1.2 m stubs, and the far walls show only their top cap, since their inner face is the hall's own wall.
  - So you always look into the wing you're working in.
- **A closed wing** shows one combined mesh of its full walls, plus its roof. The neighbour wing's interior (floor, courts, inner walls) isn't drawn while closed.
- `FacadeCutawayModel` (plain C#, tested) holds the rules. `FacadeCutaway` applies them only when the camera or the focus moves.

## Camera
The focus bounds widened to x −32…12, z −14…25, so you can pan to the car park and the neighbour wing. The maximum distance is unchanged (28 m).

## Performance (Unity editor Stats, Game view, High tier, user's save; *measured in the editor*, phone *not measured*)
| View | Draw calls with / without surroundings | Added |
|---|---|---|
| Normal play view (looking into the club hall) | 374 / 359 | **+15** |
| Looking into the badminton wing (4 players, 2 moving cars) | 403 / 345 | +58 |

- **First version:** +34 and +84. Four cuts brought it down:
  - one combined closed-wall mesh per wing;
  - the neighbour interior hidden while its roof is on;
  - no shadows from flat ground, paint lines, glass or wheels;
  - the neighbour inner walls, sign parts and wheel material merged.
- **After the ART-005 models (same day, editor, High):** **+18** in the play view (388 vs 370), **+61** in the badminton view (407 vs 346). Two cuts came with them: car trim shares the dark glass material, and lamp heads, metal poles and benches cast no shadows. The surroundings hold about 28.6 k triangles in meshes (*measured*); in the play-view frame the delta is about 30 k triangles.
- **Phone (*estimated*):** the 2026-12-02 soak measured a median of 285 draw calls at 59.9 fps with a GPU time of 11.9 ms (MobilePerformance.md). +15 in the play view is expected to cost little. The badminton view costs more but is only a look next door. This needs the phone check.

## Not done / limits
- **Lighting baked** 2026-12-03 after the ART-005 models (KI-062 fixed): 3 lightmaps 256², 1.3 MB in the editor, 738 probes.
- The sign text is fixed, not the club's own name (the save has no club name field yet).
- **Art (ART-005, Codex, integrated 2026-12-03):** low-poly cars (3 shapes, red/blue/silver), broadleaf and conifer trees, hedge segments, lamp posts, a canopy, a sign, the glass link, a bike rack, benches, badminton nets, a racket and a shuttle. Tiled textures cover the façade, roofs, asphalt, paving, grass and the court floor. Without the files the builder falls back to the blockout shapes.
- No pedestrians walking from the car park (the plan made them optional).
- The badminton players use the table-tennis forehand clip (optional ANIM-002 later).

## Files
- **Runtime:** `Runtime/Facilities/FacadeCutaway.cs`, `Runtime/Facilities/CarParkLife.cs`, `Runtime/People/NeighbourHallLife.cs`.
- **Changed:** `ClubLifeDirector` (`LifeSpeed`, `CreateExtraPerson`) and `Person.UseRacket`.
- **Editor:**
  - `Editor/SurroundingsBuilder.cs` (menu Trainoro → Build Surroundings (sports centre, car park)). Meshes go to `Art/Meshes/Surroundings/`, and 13 site materials to `Materials/`.
  - `LightingBuilder` gained neighbour LED panels and probes.
- **Tests:** `Tests/EditMode/SurroundingsTests.cs` (4).

## Acceptance criteria
- [x] Orbiting the club hall: near walls become stubs, far walls show their caps, and nothing floats over the open wing (Play Mode screenshots).
- [x] Badminton is played next door while the wing is open, and nobody is shown while it is closed.
- [x] Cars arrive, park and leave. The tier settings give 2 / 1 / 0 moving cars (unit test).
- [x] The club's people are unaffected and the console has 0 errors (Play Mode on a copy of the user's save).
- [ ] Phone check: draw calls and fps.
- [x] Lighting re-baked (2026-12-03).
