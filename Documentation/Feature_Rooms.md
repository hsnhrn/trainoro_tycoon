# Feature: Design your own rooms (ROOM-001 … ROOM-004)
_Phase: 5 · Milestone: M7 · Status: **ROOM-001 steps 1–3 and ROOM-002 done 2026-12-05, ROOM-003 done 2026-12-06/08, ROOM-004 (draw your own walls) done 2026-12-08 (first hall only)**; ROOM-001 steps 4–7 open (DR-039 … DR-042)_

## Player goal
Every club had the same layout: street door → reception → changing room → hall. Now each hall has a **building plot** beside it. The player builds plain rooms on it and turns each one into what they want. They place the doors and windows, lay a floor, paint the walls, furnish it and put up a **name plate** saying what it is. No two clubs look or work the same, and the player gets to be creative.

User's choices:
- **ROOM-001 (2026-12-05):**
  - a plot next to the hall, with the hall floor kept for tables;
  - rooms: changing room, reception/foyer, gym, café/lounge, physio, office, storage, and a premium tournament hall;
  - real effects;
  - today's rooms become movable starter rooms;
  - the reception and changing room can be moved.
- **ROOM-002 (2026-12-05):**
  - "construct a normal room, then add floors, doors, windows, furniture… then label it / add a name plate";
  - the **name plate sets the purpose** and the **furniture sets the capacity**;
  - **the player places every door** (the hall door stays fixed), and a room with no door path has no effect;
  - the starter rooms stay furnished and editable.
- **ROOM-003 (2026-12-06):** "not able to place furniture anywhere… walls and doors and furniture in hall wall and in hall as well":
  - placing must be easy (click to place, drag to move);
  - the player places their own **hall doors** (the fixed one becomes one of them);
  - **rooms inside the hall** (step 3, open);
  - **room furniture on the hall floor** through the EQUIPMENT shop, with real effects (step 4, open).
- **ROOM-004 (2026-12-08):** "instead of creating a rectangle room or door add option to place wall and this way user can design the shape of room on his own". Choices:
  - straight walls on the 1 m grid (L, T, U and other shapes; no diagonals);
  - **walls only**: the rectangle tool is gone;
  - on the plot **and** the hall floor;
  - price per metre of wall + floor per m² for each closed room.

## The plot
- A 1 m grid west of the hall, touching the hall's west wall where its door is.
  - First hall: 16 × 20 m at x −27.35…−11.35, z −12…8 (hall-local).
  - **Sites (ROOM-001 step 4, built 2026-12-09, DR-046):** every site has a plot west of its hall, as deep as the hall (10 / 14 / 18 m) and **12 / 14 / 16 m wide** for Small / Medium / Large. The hall's wall runs its whole east edge (hall door mid-wall). The fixed entrance block is gone.
    - A new site hall starts with a reception and a changing room along the hall wall, like the first hall, plus the hall floor for rooms.
    - A site hall saved before this has no rooms in the save: it gets those starter rooms on load.
    - `RoomsView` builds the hall's west wall at sites too (site materials, no vents); the plot is paved and has a walkable ground collider.
- **Rooms are what walls close off (ROOM-004).** The player draws 1 m wall segments on the grid lines. After each change a flood fill finds the closed areas; an area of at least `minRoomArea` (2 m²) is a room. Doors don't break a room.
  - **Fixed walls that close rooms too:** on the plot the hall's wall (x = width along the hall); on the hall floor the hall's own outer walls. The rest of the plot border is open land.
  - **Hard rules:** walls stay inside the plot / hall floor; on the hall floor a wall can't cross equipment, a table's play space or a door's front (the 0.5 m cells either side of its line must be free).
  - Nothing has to stay at the hall; the last room may be taken down.
- Everything else is a **soft warning** shown in the editor:
  - no hall door;
  - no way in;
  - no name plate;
  - missing furniture;
  - no street door.

### Plots on the other sides (DR-048, built 2026-12-09)
- **Every side of the hall that no other building touches gets a plot.** The west / street plot keeps the starter rooms; the east, south and north plots start empty.
  - First hall: east 12 × 14 m and south 22 × 5 m (the badminton wing closes the north). Sites: four plots each: east 8 / 10 / 12 m (Small / Medium / Large), south and north 6 m (8 m on Large).
  - Each plot is its own layout (`FacilityState.SidePlots`, `RoomPlot.side`) with its own id range (east 20000, south 30000, north 40000).
- **Hall doors** go in the hall's wall along each plot. The floor in front is kept free along that wall (`FacilityState.HallDoorFront(plot, along, length)`).
- **Windows give way:** `RoomsView` builds the hall's wall along each plot at runtime. Its windows (`hallWallOpenings`) are glazed, except where a room stands against them: there the wall is plain. Reveals and frames show only while the camera is on the hall side of that wall (`HallWallDetail`), so a wall the façade cutaway drops leaves nothing standing.
- **One club:** a reception can be on any plot. The warnings count every plot. People's NavMesh covers them all. EDIT HALL → ROOMS picks the plot (or the hall floor) under the pointer.
- **Save:** `FacilitySaveData.sidePlots` (optional; older saves get empty side plots).

## Building blocks
- **Walls** (`RoomSettings`): **$60 per metre** (`wallPricePerM`), built at **8 m a day** per run (`wallMetresPerDay`; a run takes at least a day). A room works once every wall around it is built; until then its floor is a building site.
- **Floor:** **$30 per m²** (`floorPricePerM2`) for every square metre that becomes room when a run closes it.
- **Café seats (KI-081, 2026-12-09):** each café table seats one person per side. A side needs 1 m of free floor (no wall, no other furniture) or nobody can reach that seat; the room's status warns with the number of unusable seats, and the café keeps working.
- **Where the name plate hangs (KI-080, 2026-12-09):** always on the outside of the room, over the door people come in by: on the neighbour's side of an inner door, on the hall's own wall face over a hall door, and for the entrance (reception) over its street door, standing on the front edge of the entrance canopy, facing the street. The canopy stays visible when the façade cutaway drops the street wall to a stub; a plain wall face would not.
- **Room identity across edits:** each new area inherits the old room it overlaps most (largest overlap first): id, name plate, floor and wall colour, paid amount and its furniture.
  - **Split** by a wall: the bigger part keeps the room; the other part is a new, unnamed room.
  - **Merge** (a wall taken down): the bigger room's id survives.
  - Furniture moves to the room its centre stands in; what no longer fits is sold at its sell value.
  - An area that was no room before only becomes one when **the walls you build now** touch it. Spaces left between rooms of an older save stay open courtyards (taking a wall down never makes a new room).
- **Corridor** is a name plate now (no shell type). `RoomType.Room` means "no name plate yet".

- **Doors and windows** go on 1 m wall segments. Removing one refunds 50 %.

  | Opening | Width | Price | Where |
  |---|---|---|---|
  | Door | 1 m | $300 | any wall with a room on at least one side |
  | Street door | 2 m | $900 | any wall with a room on at least one side |
  | Window | 2 m | $400 | any wall with a room on at least one side, including walls between rooms (not the plot's hall wall) |
  | Hall door | 2 m | $600 | any wall with a room on at least one side; on the plot also the hall's wall (ROOM-003) |

  **Any door on any wall (DR-043, 2026-12-08):** the kind is the player's choice. What a door *does* follows from where it is: a door onto the hall (the plot's hall wall, or room ↔ hall floor) leads to the hall, a door onto open land is a door to the street, a door between two rooms joins them.
  - Furniture should keep **1 m free inside each door**, and a door onto the hall needs its **hall floor front** free. Neither is refused any more: a door with furniture in its clear zone, or a wall, room or equipment in front of it in the hall, is **blocked**. It is still there, but reachability ignores it ("No way in: a door is blocked…"). If that cuts a room off, it stops working and its effect and earnings are gone.
  - Hall equipment still can't be placed in front of a hall door (it stays a hall extra block).
  - **ROOM-004:** every opening needs one of the player's walls under it (the plot's hall door uses the fixed hall wall). A wall change that removes that wall removes the opening with a 50 % refund. The plan shows it before you confirm.
- **Floor:** concrete (free), tiles $25/m², sports vinyl $30/m², wood $40/m², carpet $20/m². **Wall colour:** 8 colours, free.
- **Furniture** (ART-003 props, 0.5 m grid inside the room; place, rotate, move, sell at 50 %):

  | Item | Price | Gives |
  |---|---|---|
  | Locker bank | $300 | 2 lockers |
  | Changing bench | $150 | 3 seats |
  | Coat rail | $120 | |
  | Reception desk | $800 | needed by a reception |
  | Waiting chairs | $250 | 3 waiting places |
  | Trophy cabinet | $600 | |
  | Notice board | $80 | on a wall |
  | Plant | $60 | |
  | Door mat | $40 | |

- **Name plate:** sets the purpose and an optional own name (2–24 characters, cleaned like the club name). Changing it is free and the furniture stays.
  - Only one reception per club.

## When a room works
A room works when:
- it is **built**;
- it is **reached** through doors from a room with a hall door;
- it **has a name plate**;
- it **has its required furniture**.

A reception also needs an unblocked **door to the street** (any door on an outside wall).

| Purpose | Needs | Capacity | Effect |
|---|---|---|---|
| Changing room | a locker bank | lockers | Members want a locker at the busiest time: lockers needed = members × 25 %. Happiness factor "Changing room": penalty (1 − lockers ÷ needed) × 20, or the full 20 with no working changing room. |
| Reception | a reception desk + street door | waiting places | Visitors a day are capped at waiting places × 10. With no working reception, few visitors come. |
| Corridor | — | — | joins rooms |
| Café (ROOM-006) | a café counter | seats (café table = 4) | Guests a day = min(seats × 6, 30 % of yesterday's members + visitors). Income = guests × $4 (ledger line "Café"); upkeep $1 per seat a day. Happiness: +5 while a café works. |
| Gym (ROOM-006) | 1+ gym machine (bike, weight bench, mat) | machines | Training quality × (1 + 2 % per machine, max +10 %): squad skill grows faster. |
| Physio room (ROOM-006) | a treatment bed | beds | Match bonus +1 per bed, max +2 (league / tournament matches). |
| Office (ROOM-006) | an office desk | desks | Coach morale: +1 a day extra recovery, loss while lent away halved. |
| Storage (ROOM-006) | a storage shelf | shelves | Equipment wear × 0.9. One storage counts. |
| Shower room (ROOM-006) | a shower stall | stalls | Showers wanted = members × 15 %. Happiness bonus up to +8 by the share covered. A bonus, not a penalty, so older clubs lose nothing (DR-044). |

All numbers are in `RoomSettings` (tunable). Purposes and effects combine the plot and the hall-floor rooms.

**What makes people go in (ROOM-006):** `RoomsView.Furnish` puts marker spots (`Annex/RoomSpots`) on furniture in working rooms. `ClubLifeDirector` sends people there now and then: purely visual, the money and effects come from the simulation (chances in `RoomVisitSettings`).

| Room | Who | When | Chance |
|---|---|---|---|
| Café | members, visitors | after playing | 30 % |
| Shower room | members, squad | after playing, before changing | 35 % |
| Gym | members 15 %, squad 30 % | after playing | see "Who" |
| Physio | squad | after playing | 20 % |
| Office | coach | while idle | 40 % |

Stops last 20–45 s. Only reachable spots are used.

## Tournament hall (ROOM-001 step 6): accepted 2026-12-11 (DR-059), simulation built
- **What it is:** a room labelled "Tournament hall" (name plate), at least **8 × 12 m** of floor, with a table tennis table, at least 4 barrier panels and at least 1 spectator stand. Plots beside the hall are 8–12 m wide, so it fits on the east plot of the first hall and on the bigger site plots. Furniture (art in ART-012, placeholder boxes until then): spectator stand (15 seats), court barrier, scorer's table, team bench, trophy cabinet, winners' podium. The LED scoreboard and the umpire chair (ROOM-007) count here too.
- **Home league matches** are played in it instead of on the hall floor:
  - **Tickets:** spectators = min(seats, demand), where demand grows with reputation and division (Local about 10, International about 120). $4 / $6 / $10 / $15 a ticket by division. New finance row "Tickets".
  - **Home advantage:** +3 team strength, +1 more with the scorer's table and the umpire chair.
  - **Reputation:** +0.2 more for each home win.
- **Club tournaments** (every 28 days, DR-035): with a tournament hall the club **hosts** them. It earns a hosting fee ($500 Local up to $8,000 International), ticket money for 2 days and +1 reputation. Without one, tournaments stay away events as today.
- **Every day:** the trophy cabinet adds +1 happiness for members and visitors (only in the tournament hall). The podium is decorative.
- **People:** on match and tournament days, spectators come and sit on the stands, the 3 home players play at its table, and the scoreboard shows the score.
- **Cost:** standard room prices, plus the furniture (stand about $2,400, barrier panel $120, scorer's table $400, bench $250, cabinet $900, podium $600). Upkeep is per m² as other rooms.
- All numbers live in `RoomSettings` / the competition settings and are tuned in the balance step (step 7).

## Money
- **Building a run:** metres × $60, plus $30 per m² of floor it closes off. Every change is planned first (`RoomLayout.PlanWalls` → `WallPlan`: cost, refunds, rooms added / gone, floor gained / lost, furniture sold, openings removed, build days) and applied only if the layout hasn't changed since.
- **Taking walls down:** 50 % of each wall's price back, 50 % of the floor that stops being room, the sell value of furniture that no longer has a room, and 50 % of the openings that go.
- **Demolish room:** takes down its own walls (those with no other room on the other side), with the same refunds. Shared walls stay.
- **Upkeep** is per m² per day. The starter rooms' upkeep is already included in the hall's.

## 3D (`RoomsView`)
- Rooms are built at runtime from the layout and rebuilt the frame after any change.
- **ROOM-004:** each room's walls follow its outline (its cell mask), side by side in runs of the same neighbour (another room = partition, the hall's wall = inner skin, outside = thick outer wall with corner posts at convex corners). Floors are one box per row strip of the shape; roofs one quad per square metre with the overhang only where the room ends. Walls that close no room (free-standing, or standing inside one room) are plain thin walls. Doors and windows sit on their own wall line (`RoomDoor.line`).
- Each room gets:
  - its floor finish;
  - its wall colour (each room paints its own half of a partition);
  - door and window gaps with frames and glass;
  - a roof;
  - its placed furniture, merged per material, with colliders for solid items;
  - a **name plate** (dark sign, TMP text) over the door people come in by (the neighbour nearest a hall door), or over its hall or street door.
- **The hall's wall towards the plot** (ROOM-003) is built here too, because hall doors can go anywhere in it:
  - the inner face, wainscot and skirting, with a gap, frame and reveal at each hall door and holes for the two baked vent grilles;
  - the façade face (part of the wing's closed walls);
  - low stubs where no room stands in front;
  - colliders.

  The baked wall was taken out by `Trainoro → Rooms → Open Hall Wall Towards The Plot (ROOM-003)` (`Editor/HallWallOpener.cs`); the hall-kit, annex and surroundings builders re-run it. `RoomsView.buildHallWall` turns the runtime wall on. It is not lightmapped (probes).
- **People's markers** come from the furniture of rooms that **work**:
  - 2 per locker bank;
  - 3 per bench;
  - 3 per waiting chairs;
  - the entrance at the reception's street door;
  - standing places on free wall space.

  The marker names are the same as before, so `ClubLifeDirector` is unchanged.
- The NavMesh is re-baked after each change. The rooms aren't baked: they get realtime sun and probes.

## UI: EDIT HALL → ROOMS
- The **tool strip** (left): Build · Doors · Windows · Floor & walls · Furniture · Name plate. A **SHOP** button (top right) opens the shop from here.
  - **Walls** (ROOM-004): pick **Build walls** or **Take walls down** (E switches) and drag along a grid line; the run snaps to its longer axis. The ghost is green or red with the reason, and the bar shows metres, price, build days and what it does ("closes 1 new room · +18 m² floor $540", "1 room opens up", "2 items sold", "1 door or window removed"). With a mouse, releasing builds; on touch, drag then Build / Take down. Tap a room for Demolish.
  - **Doors / Windows:** pick Hall door, Door or Street door, then tap a wall. The snap goes to the nearest real wall within 0.6 m, and a ghost shows green or red with the reason and price. With a mouse the click fits it; on touch, Place. Tap a placed one to Remove it.
  - **Floor & walls:** tap a room; floor cards show their price, and there are 8 colour swatches.
  - **Any tool:** a tap on furniture in a room selects it (the Furniture tool comes on) for Move / Rotate / Sell.
  - **Furniture** (DR-045: no buying here): tap a room (the camera goes to it). Its items are listed; tap one (or the item in the room) to Move, Rotate or Sell it, or drag it to move it (it snaps back with the reason if the spot is wrong). **Buy furniture for this room** opens the SHOP on Room furniture, with what the room's name plate needs first; afterwards the game comes back here.
- **Buying furniture (SHOP → Room furniture, DR-045):** pick an item, then point into any built room (plot or hall floor) or, for items that may stand there, onto the open hall floor. The bar says where it goes ("→ into Café", "→ on the hall floor").
  - **Mouse:** the item follows the pointer and a click places it. R rotates; right click or Esc stops.
  - **Touch:** drag, then Place. The item stays picked so you can place another; Cancel stops.
  - Room-only items (reception desk, notice board) only go into rooms.
  - **Name plate:** tap a room, pick the purpose (locked ones say why), type a name, then Put up.
- The **bar** shows the room's name, size and state: "Works · 4 lockers here · all changing rooms 16 · 14 needed", or what it's missing. With nothing selected, it lists the club-wide warnings.
- **Desktop:** Esc cancels, Enter confirms, Del removes / sells / demolishes, R rotates, E switches build / take down.

- **A plot room's hall door into a hall room:** the plot's hall doors go through the hall's west wall. If a room built on the hall floor covers a door's front, the door leads into that room. It works as a way through when:
  - the whole front is inside that room and clear of its furniture;
  - the room is built and has an unblocked door onto the hall floor (`FacilityState.HallRoomOpen`).

  Otherwise it is blocked. The hall room's lining on the west wall leaves the door's opening.
- **Placing doors and windows** aims at the wall the pointer is over: the pointer ray is followed down from the wall's height and the first wall it enters is used. On the plot, only up to the 1.2 m cutaway stubs. Before, the ray only hit the floor, so a click on a wall's face landed up to ~3 m behind it ("Put it on a wall").

## Save
- `FacilitySaveData.rooms` (`RoomsSaveData`) holds:
  - `designed = true`;
  - per room: shell type, purpose, name, floor, wall colour, rect, days left, paid, and furniture items (id, x, y, rotation, colour);
  - the openings.
- **ROOM-004 saves** (`freeWalls` = true): the walls (x, y, vertical, days left, paid), and per room a **seed cell** (`seedX`, `seedY`) plus plate, finish and items. On load the walls are laid, a placeholder on each seed carries the id and plate, the rooms are found again, then the furniture is put back. A saved room whose walls no longer close it is dropped with a warning.
- **Migration:**
  - ROOM-003 saves (rectangles, no `freeWalls`): each rectangle's sides become walls (shared sides once), the rooms are found again with the same ids, plates, furniture and openings. Gaps the rectangles happen to close stay open ground (they never were rooms).
  - ROOM-002 saves (`hallDoors` false) get a hall door where the fixed one was. ROOM-001 saves (`designed` false) and older ones are converted. The type becomes the purpose; the old automatic doors become placed doors; the rooms are furnished like the old annex; the floor is set to tiles.
- If saved rooms don't fit the plot, the starter rooms are used and a warning is logged. No version bump.

## Code
- **Simulation:** `Simulation/RoomSettings.cs` (wall / floor prices, purposes, floors, opening prices, furniture list) and `Simulation/RoomLayout.cs` (`WallSegment`, `WallPlan`, `Room` with a cell mask, regions and room identity, openings, door reachability, status, furniture, migration). `FacilityState`: `PlanWalls`, `TryApplyWalls`, `TryWalls`, `PlanDemolishRoom`, `TryDemolishRoom`. Rooms live in `FacilityState` (money); also `Happiness.ApplyRooms`. Furniture uses `EquipmentDefinition` with `category = Room`, `roomRole`, `roomUnits` and `onWall`.
- **3D:** `Rooms/RoomsView.cs`, `RoomMeshes.cs`, `RoomKit.cs` (floors, wall colours, frame, glass, plate and font).
- **UI:** `UI/RoomsUI.cs` (tools, Walls) and `UI/RoomsUI.Design.cs` (doors, windows, finish, furniture, name plate).
- **Editor:** `Editor/RoomKitBuilder.cs` (Trainoro → Rooms → Build Room Kit). It builds:
  - the room item definitions `Data/Equipment/Equipment_room.*`;
  - the centred prefabs in `Prefabs/Rooms`;
  - the floor and wall materials;
  - the hall definition's room types and furniture list.
- **Tests:** `Tests/EditMode/RoomTests.cs` (22; rewritten around walls in ROOM-004).

## Rooms inside the hall (ROOM-003 step 3, built 2026-12-08)
- **Where:** a second `RoomLayout` on the hall floor, `RoomPlot.HallFloor(w, d)`. It is a 1 m grid from the hall grid's origin (first hall: 21 × 13 m), with `inHall` = true. Room and opening ids start above `RoomLayout.HallIdBase` (10000), so `FacilityState.LayoutOf(id)` knows the zone.
- **Same building blocks:** walls (the hall's outer walls close rooms too, so a corner room needs only two runs), name plate, floor and walls, furniture and windows. On the hall floor the biggest open area is the hall itself, never a room.
  - A **Hall door** in a hall room is a door from the room onto the hall floor. Its 1 m in front stays free of equipment (`HallFloorDoorClearDepth`).
  - **No street doors** in the hall.
  - **No reception** in the hall: it needs a street door.
- **Floor space (DR-043):** a wall or a closed room's floor can't go through hall equipment itself or a fixed block ("Hall equipment is in the way", `WallError.HallFloorTaken`). It **may** cross a table's play space or a door's front, which is the player's call:
  - the table drops a space tier, and at no space (`SpaceTier.None`) it gives **0 capacity**: no members' places, out of the quality averages, nobody plays there, and its zone shows red;
  - the door is blocked (see above).
  - A table whose space is under a wall is kept on load (runtime blocks don't refuse saved items). Once built, its floor, its wall lines and its doors' fronts block hall equipment (`HallLayout` extra blocks). A hall door's own wall doesn't block its front.
- **Effects:** combined with the plot. Lockers count in `RoomCapacity`, rooms count in `RoomCount`, upkeep is summed. A hall room works when it is reached through its own hall door.
- **3D:** the floor, walls in the room's colour inside and the hall's wall material outside, door gaps and frames, windows, furniture and the name plate. No roof.
  - The hall's real walls stand 0.5 m beyond the hall-floor grid. Room floors and walls that reach the grid's edge run on to the hall's wall. A room side along the hall's wall is drawn as the room's colour on that wall (up to the partition height), not as a second wall. So a corner room uses the hall's two walls (fixed 2026-12-08; the room used to stand 0.5 m off the walls as a closed box).
- **UI:** EDIT HALL → ROOMS chooses the zone from where you point (plot or hall floor). The selected room's zone stays until you deselect it.
- **Save:** `FacilitySaveData.hallRooms`.

## Room items on the hall floor (ROOM-003 step 4, built 2026-12-08)
- **SHOP → Club items:** the room items that can stand on the hall floor. That is every room item except the reception desk and wall items (`RoomSettings.FitsHallFloor`). They are bought, placed, moved and sold like hall furniture. The shop pictures come from `Trainoro → Rooms → Render Room Item Icons`, which the room-kit build runs too.
- **Effects:**
  - **Locker banks** count their lockers.
    - With a working changing room they simply add to it.
    - Without one, people change in the open: the changing penalty stays at least `hallLockerPenaltyFloor` (50 %) of the full one.
  - **Comfort:**
    - changing bench +1 (3 waiting places);
    - waiting chairs +0.5 (3 waiting places);
    - trophy cabinet +1.5;
    - plant +0.5;
    - coat rail +0.5.
- **Save:** hall layout items whose id isn't in the equipment catalog are looked up in the hall's room furniture list.

## Club items (ROOM-007, built 2026-12-09, DR-049)
Items with their own effect. Each counts only where it belongs; anywhere else the room gets a note saying where it works (the room still works). Tunables: `RoomSettings` → "Club items (ROOM-007)".

| Item | Works in | Effect | Cap |
|---|---|---|---|
| Drinks / snack vending machine | any working room, hall floor | min(15 / machine, 15 % of members + visitors) buyers × $2 → **Shop & vending**; $1 / day upkeep | by people |
| Pro-shop rack | reception, hall floor | min(8 / rack, 5 %) buyers × $6 → **Shop & vending**; $2 / day | by people |
| Lounge sofa (3 seats) | café, reception, hall floor | members +1.5 each; on the hall floor also 3 waiting places | 3 sofas |
| Water cooler | any working room, hall floor | members +1 each | 2 |
| Wall TV (wall) | café | +10 % café guest share; members +1 | 1 |
| Computer workstation | office | coach morale recovery × (1 + 0.25 each) | 2 |
| Info screen (wall) | reception | visitors +5 % | 1 |
| LED scoreboard | hall floor | +$8 / day **Sponsors**; visitors +3 % | 1 |
| Umpire chair | hall floor | visitors +2 % each | 1 per table |
| Treadmill, rowing machine, dumbbell rack | gym | gym machines (+2 % training each, up to +10 %) | gym cap |
| Filing cabinet | storage | a storage shelf | — |

- **Where it shows:** the room status line lists what each room's items add. The happiness panel (HALL) has a line for sofas, coolers and the café TV. The finance panel has a "Shop & vending" row. Shop entries are highlighted for rooms they suit (`RoomsUI.Suits`).
- **People:**
  - "Snack" spots 0.45 m in front of vending machines, coolers and racks, in rooms (`RoomsView.VisitSpots`) and on the hall floor (`ClubLifeDirector.RefreshHallVisitSpots`);
  - "Lounge" seats on sofas in rooms;
  - treadmill: people stand on the belt (`Errand.standOn`, marker `Gym_On`, lifted 0.26 m);
  - rower seat, dumbbell rack, computers (office seat);
  - chances are in `RoomVisitSettings` (memberSnack, visitorSnack, squadSnack, memberLounge, visitorLounge).
- **Models:** ART-010 (Codex, integrated 2026-12-10). "Build Room Kit" copies them from `ArtSource/ClubItems/export` into `Art/Models/ClubItems/`. The placeholder boxes in `RoomPlaceholderItems.ClubPlaceholderItems` are the fallback if an FBX is missing.
- **Wall items** (TV, info screen, notice board) hang only on a wall: their back must be on the room's outline, not over a door or window. While dragging, they snap along the walls, facing into the room. On an outer wall they belong to that wall, so they hide when the camera cuts it down (KI-082).

## Ready-made rooms (ROOM-008, built 2026-12-11, DR-060)
- **What:** a furnished room in one go: walls, a way in, name plate, floor and furniture, for one price, so the player doesn't count grid cells or plan furniture.

  | Template | Size | Contents |
  |---|---|---|
  | Tournament hall | 8 × 12 m | competition table, 12 barriers, 2 stands (30 seats), scorer's table, team bench, trophy cabinet, podium |
  | Gym | 6 × 5 m | treadmill, bike, rower, weight bench, dumbbells, mat, water cooler |
  | Café | 6 × 5 m | counter, 3 tables, TV, water cooler |
  | Changing room | 5 × 4 m | 4 lockers, 2 benches, coat rail |
  | Shower room | 4 × 3 m | 3 showers |
  | Physio room | 4 × 4 m | 2 treatment beds |
  | Office | 4 × 3 m | desk, computer, filing cabinet |
  | Storage | 3 × 3 m | 2 shelves |
  | Empty room | 4 × 4, 6 × 5, 8 × 12 m | walls and a door |

- **Where:** EDIT HALL → ROOMS → Walls (cards under the wall cards, with pictures). SHOP → **Ready-made rooms** (furnished ones) opens ROOMS with the outline already on a free spot, a side on the hall first.
- **Placing:**
  - Mouse: the outline follows the pointer (green = OK, red + reason), **R** turns it, a click builds.
  - Touch: a tap moves it, then **Rotate** and **Build**.
  - The bar shows the total and the wall days.
- **Rules:** the room's usual limits apply (one tournament hall, hall level, free floor, no hall equipment in the way). The way in is a hall door if a side faces the hall (or open hall floor); otherwise a door to a reached room. If none fits, the room is built and the toast says to add a door. Walls take their usual days; the room works when they're up.
- **Undo:** one step takes the whole room back with all its money.
- **Pictures:** `Trainoro → Rooms → Render Ready-made Room Pictures` (also part of Build Room Kit).

