# Backlog
_Last updated: 2026-11-27 · P0 = MVP-critical · P1 = MVP-nice / vertical slice · P2 = post-MVP_

| ID | Item | M | P | Status |
|---|---|---|---|---|
| ENV-001 | Install Android Build Support (+JDK/SDK/NDK) — user action | M0 | P0 | done 2026-11-27 |
| ENV-002 | Verify Blender MCP + MPFB bridge start procedure | M0 | P1 | todo |
| ENV-003 | Decide on git (recommended before M2) | M0 | P1 | done 2026-11-27 (repo + .gitignore) |
| PROTO-001 | Training hall blockout builder | — | P0 | done |
| PROTO-002 | Hall upgrade levels + HUD prototype | — | P0 | done |
| CORE-001 | Assembly definitions | M1 | P0 | done 2026-11-27 |
| CORE-002 | Extract simulation from TrainingHall | M1 | P0 | done 2026-11-27 |
| CORE-003 | Composition root, remove static singletons | M1 | P0 | done 2026-11-27 |
| CORE-004 | Save/load service (JSON, versioned) + autosave | M1 | P0 | done 2026-11-27 |
| TEST-001 | EditMode test suite for simulation & save | M1 | P0 | done 2026-11-27 (21 tests) |
| BUILD-001 | Placement grid + validation | M2 | P0 | done 2026-11-27 |
| BUILD-002 | Equipment definitions (table court, bench, ball basket) | M2 | P0 | done 2026-11-27 (robot → BUILD-004) |
| BUILD-003 | Shop/build UI (buy/place/move/sell) | M2 | P0 | done 2026-11-27 (mouse only) |
| BUILD-007 | Modular courts: separate tables (3 tiers + mini), separators with line tool, play zones, colours, save v3 conversion | M2.5 | P0 | done 2026-11-27 |
| BUILD-008 | Hide/merge separators visually (corner posts, auto-joined lines) | M6 | P2 | done 2026-12-02 (`SeparatorJoints`) |
| BUILD-004 | Court equipment slots (ball robot, ball basket inside a court) + training-quality effect (separator enclosure now feeds happiness, M3a) | M4 | P1 | done 2026-12-03 (DR-036; robot model → ART-004 with Codex) |
| BUILD-005 | Touch placement (drag ghost, tap confirm, rotate button) | M5 | P0 | done 2026-11-27 (touch controls build) |
| BUILD-006 | Edit-mode preview of starter layout | — | P2 | todo |
| NPC-001 | Member demand model | M3a | P0 | done 2026-11-27 (happiness-driven join/leave + visitors) |
| HAP-001 | Space tiers per table (green/yellow/orange/red), no table limit | M3a | P0 | done 2026-11-27 |
| HAP-002 | Member & visitor happiness (space, separators, comfort, value) + player-set prices | M3a | P0 | done 2026-11-27 |
| HAP-003 | Happiness history (Trends tab: members, happiness, reputation, 30 days) + "why are members leaving" alert with cause and fix | M4 | P1 | done 2026-11-29 |
| HAP-004 | Balance pass: premium pricing (1.5× fair stays stable in a maxed hall), visitor share, comfort cap | M4 | P1 | done 2026-12-02 (DR-034; comfort cap not changed) |
| HAP-005 | Personal moods with reasons: each person's face from their own situation, tap → card with reason, effect and fix (spec: Feature_PersonMoods.md) | M4+ | P1 | done 2026-11-29 (phone tap feel + fps pending) |
| HAP-006 | Admissions & crowding: player-set admission limit, optimal = capacity, court-time happiness factor, waiting places (benches 4, lounge 8), crowded fair fee, reputation penalty (spec: Feature_Admissions.md) | M4+ | P1 | done 2026-11-29 |
| EXP-001 | ~~Second hall next door~~ — replaced by LOC-001 (user, 2026-12-02) | — | — | dropped |
| LOC-001 | **Halls in other localities** (user wants it): region of localities with population / interest / rivals / prices; buy halls by size, facilities and condition; demand per locality; hall switcher; spec `Feature_ClubLocations.md` | M7 | P1 | A1 simulation done 2026-12-02; **A2 UI + 3D done 2026-12-05** (REGION, hall switcher, coach moves); **phase B in progress** (DR-038): sizes + site switching + all 10 sites built and baked 2026-12-05, ART-006 site art integrated 2026-12-09 (draw calls + phone open); A3 phone check open |
| ROOM-001 | **Build your own rooms** on a plot beside each hall (user, 2026-12-05): changing room, reception, corridor, gym, café, physio, office, storage, premium tournament hall; real effects; spec `Feature_Rooms.md` | M7 | P1 | **steps 1–3 done 2026-12-05** (simulation, runtime 3D, ROOMS UI in the first hall); **step 4 (plots at the 10 sites) done 2026-12-09** (DR-046; lighting baked); steps 6–7 next (DR-039) |
| ROOM-003 | **Place furniture easily; hall doors, rooms and room furniture in the hall** (user, 2026-12-06: "not able to place furniture anywhere… walls and doors and furniture in hall wall and in hall as well"): click-to-place / drag-to-move; own hall doors anywhere in the hall's wall; rooms inside the hall; room furniture on the hall floor via EQUIPMENT with effects; spec `Feature_Rooms.md` | M7 | P1 | **steps 1–2 done 2026-12-06** (DR-041); **steps 3–4 done 2026-12-08** (EditMode 285/285, Play Mode on a save copy); user tries it next |
| CON-001 | **(done 2026-12-13: rooms, wall runs, hall upgrades, chips, equipment pop; phone check open)** **Construction animations for everything being built** (user, 2026-12-11: "add a construction animations for every thing that is being constructed"): rooms and wall runs rise day by day behind scaffolding, fenced site with props and a progress sign, builders in hard hats hammering / plastering, dust, site sounds, a finished cue; hall upgrades get scaffolding and builders outside; placed equipment assembles with a short pop and dust. Art ART-013, sounds AUD-004 (Codex) | M7 | P1 | **proposed 2026-12-11**; handoffs Ready |
| ROOM-008 | **Ready-made rooms** (user, 2026-12-11: "build readymade room like this 8 x12 m room so that user doesnt have to count the size… in shop show models for readymade gyms halls"): furnished templates (tournament hall, gym, café, changing, showers, physio, office, storage) and empty sizes from ROOMS → Walls and SHOP → Ready-made rooms, with pictures; one price, one undo | M7 | P1 | **done 2026-12-11** (DR-060; EditMode 354/354, Play Mode on a save copy by script); user tries it by hand next |
| ROOM-007 | **Club items with real effects** (user, 2026-12-09: "add more assets like vending machines, furniture, computers, lcd screens etc"): 14 items (vending, pro shop, sofa, water cooler, TV, computer, info screen, filing cabinet, treadmill, rower, dumbbells, LED scoreboard, umpire chair) with income / happiness / visitor / office / gym effects, people use them; placeholders until ART-010 | M7 | P1 | **done 2026-12-09** (DR-049; EditMode 312/312, Play Mode on a save copy); ART-010 real models with Codex |
| ROOM-006 | **Rooms people use: café, gym, physio, office, storage, showers** (user, 2026-12-08: "label each room what it is… user labeled it cafe, then in our game logic user automatically gets to know that its cafe"): name plate purposes with required furniture, real effects (café spend per guest, gym training, physio match bonus, office coach morale, storage wear, shower happiness), people walk in and use the furniture; placeholder furniture until ART-007 | M7 | P1 | **done 2026-12-08** (DR-044; EditMode 291/291, Play Mode on a save copy); user tries it next; ART-007 real furniture integrated 2026-12-09 |
| ROOM-005 | **Walls anywhere, any door on any wall** (user, 2026-12-08: "if user blocks the way then its user fault and his earning will be gone"): walls over door fronts and table space allowed, doors of any kind on any wall, blocked doors don't count, tables with no space earn nothing | M7 | P1 | **done 2026-12-08** (DR-043; EditMode 288/288, Play Mode on a save copy); user tries it next |
| ROOM-004 | **Draw your own walls** (user, 2026-12-08: "instead of creating a rectangle room or door add option to place wall… design the shape of room on his own"): straight 1 m grid walls on the plot and the hall floor, rooms = closed areas (L, U…), $60/m wall + $30/m² floor, split / merge keep plates; spec `Feature_Rooms.md` | M7 | P1 | **done 2026-12-08** (DR-042; EditMode 287/287, Play Mode on a save copy); user tries it by hand next |
| ROOM-002 | **Design your own rooms** (user, 2026-12-05): empty shells, then player-placed doors / street doors / windows, floor and wall colour, furniture (capacity), name plate (purpose + own name); starter rooms movable and editable; spec `Feature_Rooms.md` | M7 | P1 | **done 2026-12-05** (DR-040); open: comfort from floors / windows / benches, item icons, hand / phone test |
| SPON-001 | **Sponsors** (user wants them): offers by reputation tier, daily pay, minimum reputation with warning, bonus targets (spec: Feature_Sponsors.md) | M7 (pulled forward) | P1 | **done 2026-12-02** (DR-032) |
| NPC-002 | NPC pool, spawn, NavMesh navigation | M3b | P0 | done 2026-11-27 |
| NPC-003 | Table occupancy & play state (members + visitors), bench waiting, mood bubbles | M3b | P0 | done 2026-11-27 |
| STAFF-001 | Coach hiring, wages, quality effect | M4 | P0 | done 2026-11-29 |
| PLAYER-001 | Club roster & skill progression | M4 | P0 | done 2026-11-29 |
| REP-001 | Reputation → demand | M4 | P0 | done 2026-11-29 |
| UI-001 | Finance/ledger panel | M4 | P0 | done 2026-11-29 |
| UI-002 | Tutorial (basic): 9 ordered goals with cash rewards | M4 | P0 | done 2026-11-29 |
| STAFF-002 | Coaches and squad players visible in the hall (placeholders: squad blue, coaches red) | M4/M6 | P2 | done 2026-11-29 |
| PLAYER-002 | Player ageing and morale (contract renewals done in ECO-001) | post-M4 | P2 | todo |
| ART-003 | Worn equipment looks worn (condition < 60 %) | M6 | P3 | done 2026-12-02 (`WearLook`; placeholder fade, scuff texture later) |
| ECO-001 | Late-game money sink: wear + paid maintenance, contract renewals at market wages (DR-016) | M4 balance | P1 | done 2026-11-29 |
| ECO-002 | Big long-term purchases (second hall, premium facilities) as a further money sink | later | P2 | idea |
| MOB-001 | Touch camera & input | M5 | P0 | done 2026-11-27 |
| MOB-002 | Quality tiers (Low/Medium/High) + frame rate in a SETTINGS panel; UI inside the safe area | M5 | P0 | done 2026-11-29 (device check pending) |
| MOB-003 | Android dev build + profiling | M5 | P0 | done — 60 fps full hall (2026-11-27), 20-min soak no throttling (2026-11-28) |
| UI-003 | Production UI: new skin + icons applied centrally in `UIKit` ("clean sports app": flat, rounded, navy panels, orange accent, line icons; user 2026-12-17). Not a prefab rewrite. Art: ART-019 (Codex) | M7 | P1 | skin + icons done 2026-12-17 (ART-019 integrated) + polish (pill tabs, card / toast frames); phone check open |
| CAM-001 | **Tycoon-style camera** (user, 2026-12-10: "not happy with camera navigation… easy to navigate both with mouse and also in mobile phones"): right-drag pan / middle-drag turn / scroll to cursor; one-finger grab, pinch + twist about the fingers; tilt follows zoom; glide; double-tap zoom; turn and home buttons | M7 | P1 | **done 2026-12-10** (DR-050; EditMode 327/327, Play Mode on a save copy); user checked in the editor and on the phone: looks good |
| CAM-002 | **Walk mode: third person as the club manager** (user, 2026-12-10: "roam around the game like a third person game like GTA"): walk-mode button + V; manager figure on the people's NavMesh; WASD / Shift / right-drag look; phone stick + drag look + RUN; follow camera with wall collision; back to the tycoon camera for shop / build / rooms | M7 | P1 | **done 2026-12-10** (DR-051; EditMode 336/336, Play Mode on a save copy); user: "looks good" (editor); phone not yet checked |
| CAM-003 | **Talk to members in walk mode**: TALK button near someone (E on PC), their mood card opens; each member / visitor chat adds +0.5 to the manager boost (DR-053) | M7 | P1 | **done 2026-12-10** (DR-052; EditMode 339/339, Play Mode on a save copy); waiting for the user's check |
| CAM-004 | **Coach and fix in walk mode**: COACH (C) a game for 10 s, FIX (F) worn equipment for free (+25, max 50 a day); talking and coaching build a fading manager boost (+0.5 / +1, max +4, −0.1 a day) | M7 | P1 | **done 2026-12-10** (DR-053; EditMode 343/343, Play Mode on a save copy); waiting for the user's check |
| MAINT-001 | **Maintenance staff instead of paid maintenance** (user, 2026-12-10: "There is never paid maintenance. there should be extra maintenance staff… roaming around the hall… we can fix it ourselves as a manager or call the maintenance staff"): staff − / + per hall (0–5, $45/day, 12 points/day each, called items first then the most worn); up to 3 visible workers in orange walk to worn items and work; spanner markers; CALL STAFF (G) in walk mode; old saves start with no staff | M7 | P1 | **done 2026-12-10** (DR-054; EditMode 344/344, Play Mode on a save copy); waiting for the user's check |
| MAINT-002 | **Staff fix furniture and machines, repairs look like work, talk to staff** (user, 2026-12-10): room furniture (0.1/day) and machines (0.4/day) wear; club items below 25 % are broken and stop working; staff / FIX / CALL STAFF cover them; toolbox, spanner in hand, progress bar, ratchet sound, "X repaired the Y" toast; named workers answer TALK (job, queue, "we could use another pair of hands", broken machines) | M7 | P1 | **done 2026-12-10** (DR-055; EditMode 345/345, Play Mode on a save copy); waiting for the user's check |
| MAINT-003 | **Random breakdowns** (user, 2026-12-10: "i didnt had opportunity to test F or G"): 5 % a day per hall, one item drops to 15–45 % (machines 3×, tables 2×), toast; seeded by hall + day | M7 | P1 | **done 2026-12-10** (DR-056; EditMode 347/347) |
| MAINT-004 | **Play stops during repairs** (user, 2026-12-10: "player stops playing and then staff make it looks more real"): out-of-order tables (broken / being repaired / manager fixing), pair moves or goes home, 2 warning cones, kneeling repair animation (UAL1 Fixing_Kneeling) at low items | M7 | P1 | **done 2026-12-10** (DR-057; EditMode 347/347, Play Mode on a save copy); waiting for the user's check |
| MAINT-005 | **Repair close to the table** (user, 2026-12-10): the worker steps in from the play-area edge and kneels by a table leg; the table jolts with each tool click | M7 | P1 | **done 2026-12-10** (user checked in Play Mode: "now looks good"; EditMode 349/349) |
| MAINT-006 | **Broken below 50 %** (user, 2026-12-10): tables below 50 % give no places; broken items cost happiness (−5 table, −2 other, max −20); mood lines, panel count | M7 | P1 | **done 2026-12-10** (DR-058; EditMode 349/349, Play Mode on a save copy) |
| AUD-003 | **Repair sounds** (Codex): ratchet, knocks, toolbox down / up; replaces the placeholder `Sfx.Tool` | M7 | P2 | **integrated 2026-12-10** (Play Mode on a save copy, EditMode 350/350) |
| ART-011 | **Repair props** (Codex): toolbox, spanner, warning cone; replace the code-built placeholders | M7 | P2 | **integrated 2026-12-10** (Play Mode on a save copy, EditMode 350/350) |
| CHAR-007 | **Maintenance staff bodies** (Codex): Staff_A / Staff_B in work clothes (orange-tinted top, knee pads, boots, pouch) | M7 | P2 | **integrated 2026-12-10** (Play Mode on a save copy, EditMode 350/350) |
| UI-004 | **Buy in SHOP, change in EDIT HALL** (user, 2026-12-09: "edit hall only edits the hall… buying any equipment it should come from shop… add a shop link"): every room item in SHOP → Room furniture, placed into rooms or onto the hall floor; ROOMS → Furniture only moves / turns / sells, with "Buy furniture for this room"; SHOP button in EDIT HALL; back to where you were after buying | M7 | P1 | **done 2026-12-09** (DR-045; EditMode 292/292, Play Mode on a save copy by script); user tries it |
| ART-001 | Modular hall kit (Blender) | M6 | P1 | done 2026-11-30 (Codex) |
| ART-002 | Realistic table + net + barrier (Blender) | M6 | P1 | done 2026-11-29 |
| CHAR-001 | 3–5 MPFB members + 1 coach | M6 | P1 | done 2026-11-30 (CHAR-002…005) |
| ANIM-001 | Walk + rally loop animations (licensed) | M6 | P1 | done 2026-12-01 |
| ART-003 | Reception + changing room | M6 | P1 | done 2026-12-01 (Codex) |
| AUD-001 | SFX (ball, ambience, UI) | M6 | P1 | done 2026-12-02 (+ AUD-002 music) |
| SYS-001 | Per-member satisfaction & membership types (club-wide happiness done in M3a) | M7 | P2 | todo |
| SYS-002 | Hall staff (DR-066): receptionist, cleaner, café staff, physio as named people with stars, hired per hall on CLUB → Staff; effects on visitors / joins, café guests, a clean hall, squad training + match bonus. Parts 1–3 done: rules, save, Staff tab, and the staff seen working in the hall (CHAR-008). Polish done: TALK to hall staff, café cup, cleaners stay out of rooms, CLUB window scrolls. Not yet: tapping hall staff in the tycoon view (no card for maintenance staff either) | M7 | P1 | done |
| SYS-003 | Equipment durability | M7 | P2 | todo |
| SYS-004 | Competitions, leagues, tournament sim (spec `Feature_Competitions.md`) | M7 | P1 | **phase A + tournaments done 2026-12-03** (DR-035) |
| SPON-002 | Results-driven sponsor market, 4 categories, rival transfers, sponsors on walls / separators / shirts (DR-035) | M7 | P1 | done 2026-12-03 (shirt print via CHAR-006 the same day) |
| SYS-005 | Sponsors | M7 | P2 | done → SPON-001 |
| SYS-006 | Club expansion / additional facilities | M7 | P2 | → LOC-001 (A2 done) |
| SITE-001 | Sports centre around the club: badminton wing next door, car park with cars, road, trees, sign; façade with near-wall cutaway (DR-037, Feature_SportsCentre.md) | M7 | P1 | done 2026-12-03 (blockout + ART-005 art); phone check open |
| TECH-001 | Trainoro app catalogs (54 drills, 16 serves, 12 receives, 18 skill checks, cues) exported + app ball physics ported (Feature_Coaching.md, DR-065) | M7 | P1 | done 2026-12-16 |
| TECH-002 | Varied training: session planner (warm-up, drills by need / neglect, serve & receive, game) + rally planner (serve repertoire, receive answers, reply table, fault-based errors) | M7 | P1 | done 2026-12-16 (Play Mode checked) |
| TECH-003 | Faults (12, saved for squad players, visible poses) + coach lesson: observe, diagnose, explain, demonstrate, practise, result; person card training line | M7 | P1 | done 2026-12-16 (Play Mode checked; phone open) |
| TECH-004 | Integrate ANIM-005 stroke / serve clips (Codex) into the animator and stroke mapping | M7 | P1 | done 2026-12-16 (Play Mode checked; chop / lob / high toss not seen yet) |
| TECH-005 | Player questions as MCQs (1 right of 4) + walk-mode table check (CHECK, "!" marker, Tell / Show) | M7 | P1 | done 2026-12-16 (Play Mode checked by script; Show (play) → TECH-006) |
| TECH-005b | Check shows where the fault is: ring + area label on the body (racket, arms, legs and feet, upper body, toss hand), blade arrow; options from the same area (user feedback) | M7 | P1 | done 2026-12-16 |
| TECH-006 | Manager plays table tennis in walk mode: read, choose, time; demonstrations count | M7 | P1 | done 2026-12-16 (scripted Play Mode check; hand play and phone not checked; free-table play deferred) |
| ART-016 | Codex: stroke + serve icons for the play buttons | M7 | P3 | done 2026-12-16 (phone readability not checked) |
| ANIM-006 | **Coaching gestures** (Codex): coach points at the fault area, shows knees / waist / blade / ready / toss, turns the player's racket, approves; player listens | M7 | P2 | integrated 2026-12-16 |
| TECH-007 | Integrate ANIM-006: coach and manager gestures in the lesson and the check, player listening | M7 | P2 | done 2026-12-16 (AdjustRacket wired in TECH-008) |
| TECH-008 | Coach steps up and turns the player's blade (Coach_AdjustRacket) in blade-fault lessons | M7 | P2 | done 2026-12-16 (hand 5.3 cm off the blade: ANIM-007 to make it exact) |
| ANIM-007 | Codex: player offers the racket, holding the blade still, in step with AdjustRacket | M7 | P3 | done 2026-12-16 (integrated + coach hand IK onto the real blade: wrist 6–8 cm from the blade centre) |
| ART-017 | Codex: fault icons (12) on the CHECK question options and the training card | M7 | P2 | done 2026-12-16 (on the CHECK options; training card needs a TMP sprite asset: later) |
| AUD-006 | Codex: stroke sounds (push, loop, smash, block, chop, net, edge); then Claude plays them per stroke | M7 | P2 | done 2026-12-16 (integrated; not checked by ear) |
| TECH-009 | Exact hints on the CHECK questions (what you saw, the body area; the fault's picture on the fixes) | M7 | P2 | done 2026-12-16 |
| TECH-010 | Rally ball flies straight from bat to bat (no zigzag at the bounce, smooth speed) | M7 | P1 | done 2026-12-16 |
| TECH-011 | Play a member at a free table (walk mode PLAY at an empty table invites a member; PLAY next to a waiting player invites them to the next free table) | M7 | P1 | done 2026-12-17 |
| TECH-012 | Your game as a real match: to 11 (2 clear), best of 3, 2 serves each (1 each from 10-10), game / match point, break between games, result + REMATCH, hall boost; AUD-008 sounds (Codex) | M7 | P1 | done 2026-12-17 |
| TECH-013 | Match moments in your game (ANIM-008, Codex): fist pump / frustration after every point, the opponent bounces the ball before serving, win celebration / hands on hips at the end. phase 2: the ball picked up and thrown to the server, towel break every 6 points and after each game, handshake beside the net | M7 | P1 | done 2026-12-18 |
| TECH-015 | Match polish: players change ends after each game and at 5 in the decider (walk round the table, camera swings round); GOAL panel and alert hidden while you play (they covered the opponent's words); your match record on CLUB → Reputation | M7 | P2 | done 2026-12-18 |
| TECH-014 | Members ask you for a game (walk mode): about every 2½ min a member asks ("Game?" over their head, bat held out; from a bench, or one walks in to you); TALK or PLAY says yes (the TECH-011b invite, next free table); left waiting 90 s they give up (−0.3 boost); a match +1, +0.5 more when they beat you; your won/lost record saved | M7 | P1 | done 2026-12-18 |
| AUD-007 | Feedback sounds for your own game (Codex): perfect / good / miss, points, ring tick, small applause | M7 | P2 | done 2026-12-17 (integrated, not heard by ear) |
| DEF-001 | First-person walking mode | post-launch | P2 | deferred |
| DEF-002 | iOS release (needs Mac/cloud) | M9 | P2 | deferred |
