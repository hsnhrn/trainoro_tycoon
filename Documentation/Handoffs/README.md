# Handoffs (Claude ↔ Codex)

**Codex** makes assets and graphics; **Claude** writes the code, leads the work, reviews Codex's output and integrates it into Unity. Rules for Codex: [AGENTS.md](../../AGENTS.md).

## Flow
1. **Claude** writes `Documentation/Handoffs/<ID>_<Name>.md` from the template below (`Status: Ready`) and gives the user a ready-to-paste prompt for Codex.
2. **User** pastes the prompt into Codex.
3. **Codex** does the work under `ArtSource/` only, fills in **Result**, and sets `Status: Done (Codex), awaiting Claude review`.
4. **User** tells Claude that Codex is done.
5. **Claude** reviews: reads Result, re-runs QA and looks at the renders. It writes **Review** and sets `Reviewed` (or `Changes requested` with a follow-up prompt for Codex).
6. **Claude** integrates: copies exports into `Assets/`, sets up import/prefabs/code, tests in Play Mode and updates the docs. Status `Integrated`.

Status values: `Ready` · `In progress (Codex)` · `Done (Codex), awaiting Claude review` · `Changes requested` · `Reviewed` · `Integrated`.

## Current handoffs
| ID | Task | Status |
|---|---|---|
| [CHAR-002](CHAR-002_CharacterVariants.md) | Scripted character pipeline + 6 characters | Integrated |
| [CHAR-002b](CHAR-002b_RemoveBranding.md) | Remove MakeHuman logo/wordmark from the shirts | Integrated |
| [ART-001](ART-001_HallKit.md) | Modular sports-hall kit: walls, windows, door, ceiling lights, textures | Integrated |
| [CHAR-003](CHAR-003_SportsAndStaffClothes.md) | Sportswear for members, tracksuit / polo for the two coach types | Integrated |
| [CHAR-004](CHAR-004_ClothAndHairFixes.md) | Fix skin showing through clothes (walk/idle poses) and scalp under hair | Integrated |
| [ART-003](ART-003_ReceptionAndChangingRoom.md) | Entrance annex: reception / foyer + changing room, props, layout.json | Integrated |
| [ANIM-001](ANIM-001_ChangingRoomAnimations.md) | Changing-room clips: using a locker, changing shoes on a bench | Integrated |
| [CHAR-005](CHAR-005_StreetClothesAndKits.md) | Street clothes + 3 sportswear designs (two-tone masks) for the 5 member bodies | Integrated |
| [AUD-001](AUD-001_SoundEffects.md) | Sound effects: ball on bat / table / floor, footsteps, doors, lockers, UI, hall ambience loop (CC0 or own synthesis) | Integrated |
| [AUD-002](AUD-002_CalmMusic.md) | Calm background music: 2–3 CC0 tracks (piano / guitar / chill), −20 LUFS stereo | Integrated |
| [CHAR-006](CHAR-006_SponsorPrintArea.md) | Chest print area (mask B + UV rect JSON) on the 3 sport designs of the 5 member bodies, for the Title sponsor | Done 2026-12-03 (integrated) |
| [ART-004](ART-004_BallRobot.md) | Table-mounted ball robot model (BUILD-004 court add-on), replaces the grey placeholder | Integrated 2026-12-03 |
| [ART-005](ART-005_SportsCentreExterior.md) | Sports-centre exterior: cars, trees, hedge, lamp, bike rack, bench, canopy, sign, glass link, badminton net/racket/shuttle + 6 tileable textures (SITE-001) | Integrated 2026-12-03 |
| [ART-007](ART-007_RoomFurniture.md) | Room furniture: café counter, café table + 4 chairs, exercise bike, weight bench, gym mat, treatment bed, office desk + chair, storage shelf, shower stall (ROOM-006, replaces grey placeholders) | Integrated 2026-12-09 |
| [ART-009](ART-009_TableTennisBat.md) | Real table tennis bat held by the players (red/black rubber, wooden flared handle), replaces the grey two-box bat | Integrated 2026-12-09 |
| [ART-006](ART-006_LocalitySites.md) | Locality sites: tileable façade / roof / floor textures for the 5 hall themes, landscape textures (brick, render, window bands, glass towers, fields), terraced houses, shops, detached house, farmhouse, barn, roof units, planter, fence (LOC-001 phase B) | Integrated 2026-12-09 |
| [ART-010](ART-010_ClubItems.md) | Club items: drinks + snack vending machines, lounge sofa, wall TV, computer workstation, info screen, filing cabinet, pro-shop rack, treadmill, rowing machine, dumbbell rack, water cooler, LED scoreboard, umpire chair (ROOM-007, replaces placeholders) | Integrated 2026-12-10 |
| [AUD-003](AUD-003_RepairSounds.md) | Repair sounds: ratchet spanner (6), knocks on metal / wood (4), toolbox down / up (MAINT-002, replaces the placeholder tool click) | Integrated 2026-12-10 |
| [ART-011](ART-011_RepairProps.md) | Repair props: metal toolbox, combination spanner (held like the bat), warning cone (MAINT-002 / MAINT-004, replace code-built boxes) | Integrated 2026-12-10 |
| [CHAR-007](CHAR-007_MaintenanceStaff.md) | Two maintenance workers in work clothes: work polo / shirt (orange mask) with reflective bands, work trousers with knee pads, boots, tool pouch; kneeling pose check | Integrated 2026-12-10 |
| [CHAR-008](CHAR-008_HallStaff.md) | Hall staff (SYS-002): 4 bodies (receptionist, cleaner, café staff, physio; job-colour mask), 4 work loops (mop, desk, café serve, physio treat), mop + mop bucket | Integrated 2026-12-18 (CHAR-008b clips accepted; SYS-002 part 3) |
| [ART-012](ART-012_TournamentHall.md) | Tournament hall furniture: modular 3-row spectator stand (15 seats + seats.json), court barrier panel, scorer's table with flip counter, team bench, trophy cabinet, winners' podium (ROOM-001 step 6) | Integrated 2026-12-11 (cabinet swap open) |
| [ART-013](ART-013_ConstructionSite.md) | Construction site: stackable scaffold bay, site barrier, brick pallet, cement mixer (spinning drum), wheelbarrow, progress sign, hard hat, hammer + builder clips `TT_Build_Hammer` / `TT_Build_Plaster` (CON-001) | Reviewed 2026-12-11 |
| [ART-020](ART-020_EquipmentWear.md) | Worn looks (SYS-003): tileable scuff / scratch detail maps (light, heavy, normal) for worn equipment; new and frayed table-net textures (net UVs if needed) | Integrated 2026-12-20 |
| [ART-021](ART-021_LuxuryCars.md) | 4 original luxury cars (executive saloon, GT coupé, premium SUV, roadster), ≤ 1,800 tris, new `CarChrome` material; mixed into car parks by club rating | Integrated (Claude built it, 2026-12-24) |
| [ART-022](ART-022_KitPatterns.md) | Kit pattern masks (8 patterns: stripes, hoops, sash, halves, chevron, side panels, yoke, pinstripes) baked per member body on the sport-outfit atlas, for the club kit designer (CHAR-010) | Integrated 2026-12-21 |
| [ART-023](ART-023_CoachTrims.md) | Trim masks for the coach clothes (tracksuit stripes / cuffs / collar, polo collar / bands / placket) so the kit designer's coach second colour shows | Integrated 2026-12-21 |
| [AUD-004](AUD-004_ConstructionSounds.md) | Construction sounds: hammer (6), drill (3), saw (2), trowel (3), cement mixer loop, "finished" cue (CON-001) | Reviewed 2026-12-11 |
| [ANIM-002](ANIM-002_RallyStrokes.md) | Table tennis clips: backhand, smash, serve, ready stance, with contact frames and bat positions | Integrated 2026-12-13 |
| [ANIM-003](ANIM-003_RoomActivities.md) | People using the rooms: 10 clips (gym machines, café, desk, treatment bed, spectators) + use points in `room_anims.json` | Integrated 2026-12-15 (spectator clips not used yet) |
| [AUD-005](AUD-005_RoomAndCrowdSounds.md) | Room and crowd sounds: gym, café, shower, vending, murmur, applause, cheers | Integrated 2026-12-15 (crowd sounds not used yet) |
| [ART-014](ART-014_MovingMachineParts.md) | Gym machines with separate moving parts (crank, rower seat / handle, bar, belt) + cup and dumbbell | Integrated 2026-12-15 |
| [ART-015](ART-015_TournamentTable.md) | Tournament competition table ("Tournament" look of the Competition table family): ART-002 top + net reused, arena-style centre-base undercarriage in club red, ≤ 1,500 tris | Integrated 2026-12-16 |
| [ANIM-005](ANIM-005_StrokeVariety.md) | 13 more strokes (topspin, push, block, flick, counter, chop, lob) and 6 serves from the Trainoro app's pose data, on the ANIM-004 builder (TECH-004) | Integrated 2026-12-16 |
| [ANIM-006](ANIM-006_CoachingGestures.md) | 11 coaching gestures: point high / mid / low, show knees / waist / blade / ready / toss, adjust the racket, approve, player listening (TECH-007) | Integrated 2026-12-16 (AdjustRacket not wired yet) |
| [ART-016](ART-016_StrokeIcons.md) | Icons for the manager's 6 stroke buttons and 4 serve buttons (TECH-006 play HUD) | Integrated 2026-12-16 |
| [ANIM-007](ANIM-007_OfferRacket.md) | The player holds the racket out still for the coach's AdjustRacket, wrist turning in step (TECH-008) | Integrated 2026-12-16 |
| [ART-017](ART-017_FaultIcons.md) | 12 fault icons for the CHECK question options and the training card | Integrated 2026-12-16 (CHECK options), training card 2026-12-17 |
| [AUD-006](AUD-006_StrokeSounds.md) | Stroke sounds: push, loop, smash, block, chop contacts, ball into the net, edge ball (23 files) | Integrated 2026-12-16 |
| [AUD-007](AUD-007_PlayFeedbackSounds.md) | Feedback sounds for your own game: perfect / good / miss, your point / their point, ring tick, small applause (12 files) | Integrated 2026-12-17 |
| [ART-019](ART-019_UIKit.md) | Production UI kit (UI-003): 14 tintable 9-slice frames, 58 line icons, OFL font (3 weights), HUD style mock | Integrated |
| [AUD-008](AUD-008_MatchSounds.md) | Match sounds for your own game: game point, game won / lost, match won / lost, small cheer (7 files) | Integrated 2026-12-17 |
| [ANIM-008](ANIM-008_MatchMoments.md) | Match moments: fist pump, frustration, ball pickup, pre-serve bounce, towel wipe + towel box, handshake, match won / lost (TECH-012) | Integrated 2026-12-18 (all clips + props in use) |

## Template
```markdown
# <ID>: <Title>
Status: Ready · Owner: Codex · Written by Claude <date>

## Goal
What the player will see and why it matters (1–3 sentences).

## Inputs
Existing files, tools, reference assets.

## Outputs (exact paths, all under ArtSource/)

## Specs and budgets
Sizes, triangles, materials, textures, naming, pivots, skeleton.

## Done when
Checks that must pass (QA script, renders, numbers).

## Result (Codex fills in)

## Review (Claude fills in)
```
