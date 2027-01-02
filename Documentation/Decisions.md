# Decision Records

## DR-144: ECO-010 — the game says what the money can do; hall level 3 in stages
- **Date:** 2027-01-02 · **Status:** built (user approved the plan; the details are Claude's)
- **Why:** the user's own club could pay level 4 from about day 307 (*calculated*) and started it on day 370. Nothing announced it, and the button sits at the end of a long panel.
- **Advice, not automation:** `MoneyAdvice` lists only what can be paid with five days of costs left, and never buys. Silent in debt or while every day loses money. A payback is named only for tables, where the game can calculate it.
- **Once and one reminder** per stage; the days count from when it was on screen. Saved in `moneyNews`, empty in older saves.
- **Level 3 in three stages** ($1,500, $2,500, $4,000; still $8,000) with 5 % benefits. Halls already upgraded get them too, as in DR-120.

## DR-143: CHAR-011 — new heads on existing bodies, a face saved with each player
- **Date:** 2027-01-02 · **Status:** plan, trial head and the nine heads approved by the user; in the game and on the phone
- **Heads, not bodies:** a look is its base body's prefab with another body mesh and picture. Clothes, kit patterns and print places are the base body's own, so they can't differ.
- **Saved, not counted out:** the face is a place in `PlayerFaces.All`, saved with the player (optional field, no new save version). Adding looks later changes nobody; the list may only grow at its end.
- **Who gets which:** man or woman by first name, age range per look, the one fewest teammates have; whoever fits the fewest looks chooses first. In old saves the own squad keeps its faces where possible, other clubs get new ones.
- **Rejected:** whole new bodies (4 to 5 MB each and new clothes work), a face from the player's number (changes with every transfer and every added body).

## DR-142: WARN-001 — a warning sign at every place that doesn't work
- **Date:** 2027-01-01 · **Status:** asked for by the user ("always warn user when there is something not accessible … clicking on it tells what's the problem and how to fix it")
- **One list:** `ClubProblems.Find` (plain C#) collects what the hall's own rules already know; signs never have rules of their own, so they can't disagree with the game. Each entry has a place, what is wrong, how to put it right and the tool for it.
- **What it covers:** blocked doors (all things in the way, both sides), closed rooms, rooms behind closed rooms, missing purpose or furniture, tournament hall faults, furniture that can't be used or does nothing where it stands, tables without space, worn-out equipment, nets, balls, reception / café / physio without staff (from hall level 2), no entrance. `ClubLifeDirector.AddCutOff` adds what only the walkable floor knows after 5 s: tables, seats, machines and rooms nobody can walk to.
- **Red / orange:** red can't be used, orange could be better. An empty room without a purpose is orange.
- **Screen:** `ProblemSigns`: signs under the HUD, close ones share one with a number; a counter beside SHOP steps through all halls' problems; hidden in windows, matches, visits and your own game; only to look at while editing. `KeepFreeOverlay` also paints the blocked hall floor in front of a hall door red.
- **New kinds of rooms or items:** a new rule goes into `RoomStatus.Problems` / `Note(text, item)` and gets its sign by itself.

## DR-141: TRAIN-001 — 13 attributes around the unchanged skill, lessons, own challenges
- **Date:** 2027-01-01 (user's wish, plan approved; look of the player's page approved).
- **The skill stays the overall rating.** Attributes are distances from it, so wages, growth, decline and old saves need no change.
- **User's choices:** coaches get specialities; attributes also count directly in matches (small, at most 3 skill points); lessons are shown in the hall; the squad trains, everybody else shows the chart.
- **A lesson can bring nothing**, and loading again doesn't change it.
- **Own training shares the one session a day** with "Train together".
- **Saves:** optional fields, no version change.
- **Rejected:** 13 separately saved values (every change of skill would need new code); a higher wage for specialities.

## DR-140: UI-022 — CLUB window in five groups, picture home page, people as cards
- **Date:** 2027-01-01 (user's wish, plan approved; style approved on the HOME and Squad pictures).
- **Groups:** HOME · TEAM (Squad, Youth, Transfers) · MATCHES (League, Clubs) · STAFF (Coaches, Hall staff) · MONEY (Finance, Sponsors) · FAME (Goals, Trophies, Reputation, Trends). Each group remembers its last page; a red dot marks what waits. Scouted players moved from Squad to Transfers; Honours split into Goals and Trophies.
- **People** are cards with a portrait in their real clothes; a tap opens the details at the side with every button of before.
- **No rule, price or save change.** New: "Let go" asks first, because the button is now near other large ones.
- **Portraits** are kept by body, clothes and kit, not by person; taken one after the other, only for the open page. Same faces can repeat (five player bodies).
- **Long notes** stand behind an "i" button or became one line.
- **Rejected:** ten tabs with better icons only; a constant animation on the cards.

## DR-139: UI-021 — club pictures with the real kit, logo, players and manager
- **Date:** 2027-01-01 (user's wish, plan approved; style approved on the VICTORY picture). Changes DR-111: the big moments no longer show finished drawings of invented people.
- **What is real:** kit (colours, pattern, cut, logo, sponsor names), flag and background colours, the people by name (woman or man), the manager's look from walk mode. A bought club's team wears its own colours. See the table in UIDesign.
- **Background** in club colours; promotion green, relegation red, defeat darker.
- **The manager** only in fitting pictures, not after matches and tournaments.
- **Faces** stay as they are: five bodies, so two people can share a face; no fixed face per player.
- **How:** one small stage far below the hall (`ClubPicture`), people and shirts built for the picture only, so the hall's shirts never change. Full scenes are live; photos are taken once, then only the picture is left.
- **Different from the plan:** the new poses (cup, key, arms crossed, sore wrist, wave …) are not Blender clips. `PictureFigure` places the arms, so the hands meet the cup on every body. The props are built in code (`PictureProps`), no model files.
- **Posters SMASH and TEAM** show our players; made anew when kit, logo, sponsors or team change. While visiting another club: its players.
- **Old seasons** show today's squad and kit; the save doesn't keep old kits.
- **Rejected:** facial expressions, kits kept per season.

## DR-138: MATCH-009 / MATCH-010 — coach the team of your second club; choose what to say in the time-out
- **Date:** 2027-01-01 (user's wish, plan approved). Changes REGION-001: the team of a bought club no longer only trains and plays by itself.
- **Coaching a bought club's team:** its players train in its hall, you train with them in walk mode (once a day each, never past their potential), performance coaches can be hired there, you pick line-up and tactic and coach its league matches live, with its own name, logo and shirts. Every team you own can be coached in the same round. Your teams against each other: you coach the main squad; between two bought clubs, the home team.
- **Only the main squad has** contracts, wages, morale and training programmes. Halls without a team still can't hire performance coaches.
- **A coached result replaces the calculated one**, which still uses its random numbers, so all other matches stay the same.
- **Coached wins of a bought team count** for the goal "Win 3 matches as the coach at the table" and the achievements.
- **Time-out talk:** one time-out a match, four sentences. Each one helps, the one that fits the situation helps most. The effect fades over 8 points and ends with the game. It replaces the flat +6 skill points to the end of the game.
- **Balance:** see EconomyDesign. Nothing had to be lowered.
- **Rejected:** moving the main squad between halls; sentences that do harm; more than one time-out.

## DR-137: BRAND-003 — Trainoro asks to support the club; every sponsor can be left
- **Date:** 2027-01-01 (user's wish, plan approved). Replaces "signs itself, can't be left" and the barriers before the league in DR-136.
- **Decision:** after the first league match (older clubs: next game day) a front page says that Trainoro wants to support new talents and clubs of the region. Its button opens CLUB → Sponsors, where the player signs. The offer never runs out. The message bar says it too until it is answered.
- **"No thanks" or leaving:** the offer stays on the page without reminders. The signing bonus is paid only the first time.
- **Leaving any sponsor:** at once, the signing bonus is paid back; without the money it is not possible. Reached target bonuses are kept. A renewed contract had no bonus, so leaving it is free.
- **Violet barriers** in the own club only while Trainoro is signed; the three arenas keep theirs.
- **Goal** "Sign your first sponsor" counts Trainoro; the ambition and "n/10" on the page count only the others, so leaving and signing again earns nothing.
- **Start of the game** (*simulated*, 5 seeds, 120 days): no faster (first hall upgrade about a day later, similar money), so the $300 reward stays.
- **Rejected:** notice periods, reputation loss for leaving, reminders after a "No thanks".

## DR-136: BRAND-001 — Trainoro in the logo, on barriers and always a sponsor; up to four sponsors on a shirt
- **Date:** 2027-01-01 · **Status:** plan accepted by the user; built, on the phone, not yet judged
- **Decision (user):** Trainoro is always a sponsor and becomes the first one when the league starts. Other sponsors are printed on the shirts as well. Other teams wear their own sponsors. Barriers in all three arenas and in the club. "powered by Trainoro" on the start screen and the store banner, not on the app icon.
- **Trainoro as a sponsor (replaces the offer rules of DR-133):** signs itself on the league's first day, in older clubs on the next game day. Partner pay of the current league, signing bonus once, no end, no target, can't be declined. It has its own place, so the three Partner places stay free. It doesn't count for the goal "Sign your first sponsor", the tutorial tip or the ambition. It uses no luck, so the sponsor market goes on as before.
- **Shirt places:** chest = Title sponsor, until then Trainoro; front below = best-paying other; back top = Trainoro always; back below = next best. Print is white on dark and dark on light shirts.
- **Other clubs:** never Trainoro. Clubs in leagues you only watch have no sponsors in the rules; they get invented names fixed by their club id, not saved.
- **Chest name bigger (user, 2027-01-01, BRAND-002):** as large as the body, the badge and the band of cut 3 allow. 30 × 12 cm was tried and rejected: on slim bodies the name ran round the side, on cut 3 into the band.
- **Barriers:** two violet prints. In the club about every fourth separator before the league, every third while Trainoro is alone, then each sponsor's normal share.
- **Technical:** one small picture per team in the team's material, still one print texture read per pixel. Arena barriers are one added object per scene (props are lit by probes), so no new light bake.
- **Not included:** app icon, a shop item, coaches' and staff clothes, shirts while visiting another hall, new store screenshots.

## DR-135: MATCH-008 — free passes for big matches, and a watched match goes on where you left
- **Date:** 2027-01-01 · **Status:** plan accepted by the user; built, on the phone, not yet judged
- **Decision (user):** going back into a watched match always goes on where you left, after closing the app and after leaving with X. Now and then a message in the game gives a free pass, alone or with the team, at the court or in the stand, so players get to know the big halls for free. One every 3 to 5 match weeks.
- **Going on:** the place is kept before each point, so a point cut short is played again and ends the same way. The kept result never changes. A damaged place starts the match from the beginning.
- **Pass:** comes on the day after a round and ends with the match day; the best match of the International league (National for a club that plays International itself, because nobody can visit their own league). The first pass is always at the court with the team; without players it is for you alone. Its luck is its own and saved.
- **Bar at the top:** our own match first; a letter and a pass take turns every 7 seconds.
- **Rejected:** messages outside the game (permission, store declaration), adverts for passes, passes for tournaments.

## DR-134: MATCH-007 — watch matches of the other leagues as a spectator
- **Date:** 2027-01-01 · **Status:** built, on the phone; the user likes match length, cheering and prices (2027-01-01)
- **Decision (user):** the result counts in that league's table; two kinds of seat (stand = the league's ticket price $4 / 6 / 10 / 15, at the court four times that); clap, cheer, change the view, and all four extras: crowd mood, guess the winner without money, squad along, fan flag. Cheering never changes the result.
- **Match:** a `LiveMatch` between two computer clubs, fixed when the ticket is bought (start and result are saved). It has its own luck, and the calculated match still takes its random numbers, so every other match of the round stays as it would have been. Leaving early costs nothing: the same match until the match day (since DR-135 from where you left).
- **Squad:** a player who saw two games of a higher league gains one day of training and +3 mood, at most once in 7 days.
- **Mood:** clapping, cheering and the flag count just after a point, each once; noise in a rally lowers it and the umpire asks for quiet. Full = a wave.
- **Seats:** made while you watch; the arena scenes were not rebuilt.
- **Shirts:** the two teams' colours must be clearly different (distance of the colours, not only the same number); coached matches keep their rule.
- **Rejected:** bets with money (age rating), cheering that helps a team, watching other matches of the own league.

## DR-133: CLUB-LOGO — own club logo and flag, modern posters, Trainoro as a sponsor
- **Date:** 2026-12-31 · **Status:** plan accepted by the user; built, not yet judged
- **Logo:** designed from parts (6 shapes, 12 symbols, up to 3 letters, 6 flag patterns, 3 colours of the kit palette), free, changed at any time. It shows on the hall flags, the flagpole outside, the arenas, the squad's shirts and in the menus. Computer clubs' logos are made from their club id, always the same, not saved.
- **Flags:** one big flag hangs free in every hall. "Club flags" ($300, +1 happiness, both unchanged) adds the other big flags and strings in club colours; clubs that already bought it get them.
- _(Trainoro's offer rules below are replaced by DR-136.)_
- **Trainoro is the only real company in the game**, because it is the owner's own app. All other companies stay invented. It is always the first to offer, as a normal Partner (same pay, length and target), never sponsors a rival and never leaves for one. If all Partner places are taken it waits; after a "no" it asks again 28 days later.
- **Link button:** "trainoro.com" on the sponsor's row opens the home page in the phone's browser, after a question. No reward for it, no shop or payment page, no other store's badge or QR code. The game itself still has no internet access.
- **Stores (rules read 2026-12-31):** nothing found against it at Apple, Google or Steam. Not for Apple's Kids Category. Whether Google counts the button as "Contains ads" is not clearly covered: ask Play support before the release (`ReleaseChecklist.md`).
- **Shirt badge:** its place is worked out from the measured place of the sponsor's print, so it fits all bodies and all three cuts.
- **Rejected:** uploading own pictures (needs moderation and permissions), free drawing, more real companies, tapping posters in the hall.

## DR-132: TEST-001 — a test club for development builds
- **Date:** 2026-12-31 · **Status:** built on the user's request, not yet judged
- **Decision:** testing happens in a copy of the club with its own save slot (`test`), opened from the start screen; `TestTools` and `TestClubUI` give money, unlocks, matches in every league and time jumps.
- **Safety:** the own save is only read. The game always starts with the own club. All of it sits inside `#if DEVELOPMENT_BUILD || UNITY_EDITOR`, so players never get it.
- **Real rules:** a match is a normal first match of a season in that league, days are normal days, Crown Bay is bought the normal way (with gift money). What is tested is the real game.
- **Rejected:** cheats in the own club (the save would be spoiled for good), a hidden button in release builds.

## DR-131: MATCH-006 — coached league matches in 3D arenas
- **Date:** 2026-12-31 · **Status:** plan accepted by the user; all three steps built, not yet judged
- **Decision:** a coached match is played in an arena scene of its own, not in the club: Regional, National and International, by the league's division (the Local league uses the Regional one). Home and away look the same. Highlights instead of every point. You stand outside the barrier in third person and coach with buttons.
- **The score decides the picture:** `LiveMatch` works out who wins a point, then `RallyPlanner` plays a rally to that end. Both always agree, and the results stay as balanced as before.
- **Tactics are visible:** they change the choice of strokes, the distance to the table, the length of the rallies and where the ball lands. Strength unchanged (+3 / -2).
- **Opponents react (step 2):** a change of style has its own saved luck, so it doesn't move the points, and restarting changes nothing. First version (after 4 points, 35 % per point) gave 1.45 changes a game and made a good start worse than Balanced (44 against 48 %); now 5 points and 20 %: 1.08 changes, a good start alone is neutral, watching pays 11 to 13 points.
- **The sign tells the truth, late:** it is the real calculation, but only after two points, so the play and the bench come first.
- **Arena scenes** are made by `ArenaBuilder` (batch: `BuildAndBakeArenas`), loaded in addition to the club 2000 m away and unloaded afterwards. While one is loaded the club's clock stands still.
- **Crowd in the big arenas:** 24 real people in the front seats, the rest light figures of about 450 triangles, joined to three groups per stand that sit, clap or cheer (`CrowdFigures`). Real people for all would be far too heavy for the phone (estimated).
- **Why:** the drawn table did not show what a tactic does, and the user wanted a match as on TV.
- **Rejected:** matches in the club's own hall (no room for a stand in most halls), every point shown (too long), walking onto the court.

## DR-130: PERF-004 — 30 pictures a second while nothing has to be smooth
- **Date:** 2026-12-31 (user: "yes, start with battery saving").
- **Decision:** with the 60 FPS setting the game goes down to 30 after 4 seconds without a touch while it is paused, on the title screen, or while a window to read or choose in is open. The first touch, closing the window or going on playing brings 60 back at once. Matches, coaching, trophy pictures, flying banners and walk mode always keep 60.
- **Who gains:** only players who chose 60; new players start with 30, and nothing changes there.
- **How:** `Core/FrameRate.cs` (plain rules, tested; `BatterySaver` feeds them). It changes the frame rate itself, so the processor rests too, not only the graphics chip. The automatic sharpness stands still meanwhile: slowed-down frames say nothing about how hard the hall is to draw.
- **Not chosen:** slowing down the running hall when nobody touches the phone (people would walk visibly less smoothly); a switch in the settings (one more thing to understand; 30 FPS is there already).

## DR-129: ECO-009 — the transfer market is open every day
- **Date:** 2026-12-31 (user: "i always see transfer market closed. make transfer markets always open where we can sell and buy players").
- **Before:** two windows of 14 days a season; most of the time the tab only said "closed".
- **Decision:** no windows. What used to happen in a window is spread over the season: computer clubs trade weekly, free agents change every 14 days, refused prices and deal limits reset every 49 days, and clubs ask for unlisted players about as often a season as before (chance 0.12 → 0.035 a day). The 30-day and 210-day resale locks stay, so quick buying and selling is no money machine.
- **Buy list:** players you can buy right now come first (not under Everybody); before, a small club saw only players it could not pay.
- **Measured (simulated, one club, 1500 days, before → after):** no trading $3.20M → $3.27M; selling trained players $5.11M → $4.73M; buying and selling $0.75M → $0.46M; no profit from buying a club and selling its players.

## DR-128: ECO-008 — a talent camp that can't help costs nothing
- **Date:** 2026-12-31 (user: "yes, start with the Talent Camp trap").
- **Problem:** the camp only helps players of 21 or younger, below their limit, with a 4-star performance coach. It took its daily fee from everybody in it anyway: in the user's club $136 a day for nothing.
- **Decision:** whoever the camp can't help trains normally, free, until it can. The price for players it does help is unchanged. The program list says how many players it helps now and shows "–" as the price when it helps nobody; a warning shows when a program would make the club lose money.
- **Measured (simulated, copy of the user's club, nobody acting):** useless camp $136 → $0 a day, net −92 → +44 a day, first debt day 38 → 103. With a 4-star coach the camp works and costs $94 a day (first debt day 48).
- **Not chosen:** a lower price for everybody (would make the working camp too cheap); locking the button (the player would not learn what is missing).

## DR-127: STAFF-009, UI-020 — reception set at the wall, walk-mode buttons in titled groups
- **Date:** 2026-12-31 · **Status:** built (user's request), not yet judged by the user
- **Reception set:** the desk with bare floor behind it (DR-126) looked lost in the room. The item is now a set like the café counter: cabinets 0.25 m, staff floor 0.95 m, desk 0.8 m; same id, price and footprint (2.5 × 2.0 m). Saved desks of both earlier kinds are brought to the nearest free stretch of wall **once** (`PlacedItemSaveData.backed`); where a player puts the set afterwards, it stays.
- **Buttons:** one card per person, request, game, item or place, titled with what it is about; the full name is in the title, so buttons stay short and names are never cut. People and games in the lower row, items and places in the upper one, always. YES and NOT NOW share the request's card; the second PLAY button for the same person is gone. With very much at once the row gets a little smaller.
- **Rejected:** hiding buttons behind a menu (one more tap, and things get missed); a set that may only stand at a wall (the café counter may stand free too).

## DR-126: STAFF-008, CAM-006, HR-001 — staff floor behind the desk, services and computer for the manager
- **Date:** 2026-12-31 · **Status:** plan approved by the user; built, not yet judged on the phone
- **Desk:** the item is 2.5 × 2.0 m with 1 m of staff floor behind it, like the café counter (DR-076), so placing it always works. Saved desks grow on loading; where nothing fits, the old size stays (`room.desk.small`, not sold).
- **Services (user: animation plus small effect, free):** each effect once a day, for your own games and drills only: gym 5 % stronger shots, coffee 5 % more time, water/snack/lounge an earlier power shot, shower/physio keep the day's effects for the next day. Numbers in `PlaySettings`, rules in `ManagerForm`.
- **Computer (user: to-do list of real work, small daily bonus):** `ClubTasks` only collects what other systems know and acts by their rules. +0.5 happiness per task, at most +1 a day, through the manager boost with its limit of 4 (`HappinessSettings`). The same work counts once a day. Selling a player asks twice.
- **Added to the plan:** jobs nobody does (empty reception, café, physio room, no cleaner) are on the list too. Players about to leave, closed tables, missing nets and no balls come first.
- **Staff:** whoever sits there steps aside and returns once you have walked off.

## DR-125: LIFE-002 — lost balls are real, desk staff stay at their desks
- **Date:** 2026-12-31 · **Status:** built (user's request), not yet judged by the user
- **Decision:** a missed ball that has rolled away usually stays on the floor (at most 3 a table, 10 a hall). Coaches, cleaners and repair workers collect it after it has lain for 12 s; players pick up the balls round their table when their game ends. Reception, café and physio staff no longer make rounds: they serve, tidy, do desk work or sit in their room; a second receptionist without a desk stays beside the first.
- **Why:** balls that appear for someone to pick up look wrong, and every job doing the same makes the jobs meaningless.
- **Rejected:** players fetching every ball in the middle of a game (stops the rallies).

## DR-124: MAINT-011 — two workers keep a six-table hall, closed tables cost members and money
- **Date:** 2026-12-31 · **Status:** built (user's request; numbers are Claude's), not yet judged by the user
- **Context:** the user's club (day 187, 6 tables, 83 items) wore 15 points a day; a one-star worker repaired 4. Even six workers could not hold it. Staff always took the most worn item, so all tables sank together and closed within days of each other: 37 members became 17.
- **Decision:**
  - Each worker repairs 8 points a day and 4 more per star (1 star 12, 5 stars 28). Wages unchanged.
  - Order: called items, then tables near or below 50 % up to 65 %, then the rest. Too few staff keep the best tables open instead of losing all at once. Up to a quarter of the day goes into keeping old tables repairable.
  - Members without a table because tables are closed pay nothing; from the second day a fifth of them leave each day (at least one), on top of unhappy ones. Before, all members left in one night when the last table closed. Crowding by the player's own choice is not affected.
  - Closed tables are always told, with how many members can't play and how many workers are missing; the warning takes turns with a match or a letter. A message each morning when tables closed or members left for want of one.
- **Simulated on a copy of the user's save:** with 2 one-star workers all six tables are open on day 5, 30 members on day 25 (before: 12). With 1 worker all are open on day 15.

## DR-123: LIFE-001 — people come and go by car and on foot
- **Date:** 2026-12-30 · **Status:** built, looked at on the PC and the phone; no measurable cost in Crown Bay (2026-12-31, `MobilePerformance.md`)
- **Wish (user):** people get out of a car and walk to the entrance, drive home the same way, and some come on foot.
- **What:** only looks, the club's figures don't change. A pair takes its table, seat or locker when it comes through the door, not before. Up to eight extra figures are outside, so that the hall doesn't get emptier. A hall that opens is full at once; only later people come from outside.
- **How many:** at most 6 people each way and 4 cars (High), 4 and 2 (Medium), 2 and none (Low). One car moves at a time and stops for people in front of it.
- **Ways:** `ArrivalRoutes` holds bays, driving lines, foot paths and lamp posts for the twelve places, read off the built sites; `WayToDoor` finds the last part round the player's own rooms. People keep left, so those coming and going don't walk through each other. No NavMesh outside: nothing to bake, no cost in route finding.
- **Leisure centre (medium suburb hall):** cars stop at the kerb of the main road, because a lamp post stands in the narrow aisle of the car park and the scenery is baked.
- **Not included:** fans, match-day people, club coaches and robots still appear inside.

## DR-122: PLAY-003 — your own game against the ball machine
- **Date:** 2026-12-30 · **Status:** built, checked on the PC
- **Wish (user):** the manager in walk mode should be able to play at a table with a ball machine.
- **What:** PLAY at a machine table starts a short exercise with the same one-swipe control as every other game (long rally, targets, hard balls; up to 3 stars). If members are using the machine they step aside and go on afterwards.
- **Standing at the machine's playing spot** (1.5 m) PLAY means the machine, even with a waiting member next to you.

## DR-121: PERF-003 — light copies of the people for the view from above
- **Date:** 2026-12-30 · **Status:** built, looked at on the PC, measured on the phone (about 10 % less graphics work, 22 % in a full hall; surface 38.4 instead of 40.3 °C after 20 minutes)
- **Why:** measured on the SM-A376B, people were the dearest thing in Crown Bay (about 38 % of the graphics work), drawn with 7,000-9,800 triangles each while only about a tenth of the screen high.
- **What:** `FarPeopleBuilder` (**Trainoro → Build Far People**, again after every change to a character model; a test complains if it is forgotten) makes light meshes with Unity's own simplifier: bodies a quarter, sports kits half the triangles. `Person` shows them while a standing person is less than 17 % of the screen high and goes back at 19 %. Close up and in walk mode nothing changes.
- **Street clothes stay full:** the simplifier tears trousers and sleeves (seen in the comparison pictures).
- **Own meshes instead of Unity's mesh LOD:** that keeps all corners in one buffer, so moving them with the bones would cost as much as before.
- Robots keep their one model.

## DR-120: ECO-007 — dear hall upgrades in stages, better tables made easy
- **Date:** 2026-12-30 · **Status:** built (user approved both changes; the details are Claude's)
- **Stages** for levels 4 and 5, for every hall. The last one costs what is left and starts the building work. With money for everything that is left, the button upgrades at once as before.
- **Benefits last** and belong to the hall (training, visitors, joining); for sponsors the best hall counts. Paid at once or in stages gives the same, so clubs that already have level 4 or 5 get them too. A hall bought at a high level gives nothing for the levels it came with.
- **No trick with selling:** paid stages count as upgrade money when selling (only a share comes back); a hall bought back starts its stages again.
- **Stages have no picture in the hall**, so they are named after activities (open days, member campaign), not after things one would look for.
- **Better tables:** the hall panel names price and daily gain while they pay back within 45 days; EDIT HALL has a button that swaps the table in place, keeping its robot, basket and colour (undo works). Only tables on the hall floor and of the same size; mini tables stay.
- **Goal** "Put in two competition tables" ($500) after the third hall level; goal list version 3, older saves keep their place and are not paid for what they already have.
- Save: `upgradeStagesPaid`, 0 in older saves.

## DR-119: CITY-001 — futuristic city look, built as new surfaces on the same game
- **Date:** 2026-12-29 · **Status:** plan approved by the user; step 1 (first hall) built; step 2 (furniture and rooms) built and accepted; step 3 built (village, town, suburb, campus, city), measured on the phone; step 4 (Crown Bay) built, measured on the phone
- **User's choices:** every place futuristic and grander from village to Crown Bay; accents orange and blue with a little turquoise; furniture changes its look only; tables, nets, bats, robots and people stay realistic. **The hall floor is one even colour**, because tables can stand anywhere: no coloured fields.
- **Walls stay straight at ground level**, since rooms can be attached on all four sides. The curves sit above the rooms and belong to the roof, so they disappear with it when the camera looks in.
- **One shared material "City":** a 64 x 64 picture with 64 plain colours (plus shine and glow). A face picks its colour by its UV position (`CityColour`, same order as `PALETTE` in `gamekit.py`, checked by a test). So a car, a lamp or a door ring adds no materials of its own.
- **Glass outside is a shiny, solid surface**, not see-through: real glass costs too much on the phone.
- **Same names:** the 18 new models replace the old files (cars, lamp, bench, bike rack, hedge, sign, canopy, glass link, trees, separator).
- **Step by step:** `RoomsView.cityMaterial` is only set in the first hall; without it a place keeps its old look.
- **Baked light** calculated again with unchanged lamps, sun and settings (two pictures of 256 x 256, as before).
- **Furniture and rooms (step 2):** shared by all twelve places, so every place gets them at once, also where the building is still the old one. `RoomKit.city` switches the rooms' new details (rounded frames, skirting with a line in the room's accent, white wall tops); openings, colliders and wall positions are unchanged.
- **Furniture keeps its measurements** (`furnkit.py` fits each model into the old box; `CityLookTests` checks 64 items and the pivots of the gym machines). Models with moving parts are stored y-up, because Blender's baked axes turn nested parts wrongly. Parts that already fitted the style are taken from the earlier models.
- **Other places (step 3):** a `SiteTheme` with a `CityStyle` (roof shape, accent, front and floor picture) gets the new look, the others keep the old one; code in `CitySiteBuilder.cs`. Windows leave a free strip in the middle of the long walls (`freeMiddle`), where the sponsors' signs hang. Whole buildings use "CityBuilt", a copy of "City" that casts shadows. The bake sun is today's main sun (1.4; the old village bake had 1.6).
- **Crown Bay (step 4):** `CityCrownBuilder.cs`. The petal roof is laid along rays from the middle of the hall; each ray gets its own steepness, so the shell passes 0.8 m or more above the wall tops while its edge dips to 5.6 m. The sea lies 1 m below the quay, its own material "CityWater" (colour and ripple picture, no transparency, no animation). If the phone gets too slow, detail goes in this order: towers, palms, ripples.
- **Rebuild a place:** Blender with `export_buildings.py -- --write`, then **Trainoro -> City Look -> Build Village / Build Town / Build Suburb / Build Campus / Build City / Build Crown Bay (then Bake Site Lighting)**.
- **Rebuild furniture:** Blender with `export_furniture.py -- --write`, then **Trainoro -> City Look -> Build Furniture And Rooms**.
- **Rebuild:** `python3 make_textures.py`, Blender with `export_street.py -- --write`, then **Trainoro -> City Look -> Build First Hall (then Bake Lighting)**.

## DR-001: Unity 6 + URP + Input System
- **Date:** 2026-11-27 · **Status:** accepted
- **Context:** Mobile-first realistic 3D sim; project created from the Unity 6 URP template.
- **Decision:** Unity 6000.3.29f1, URP 17.3, Input System only.
- **Consequences:** Mobile/PC render assets available; must keep shaders URP-compatible.

## DR-002: Procedural blockout before Blender art
- **Date:** 2026-11-27 · **Status:** accepted
- **Context:** Gameplay not proven; Blender/MPFB servers offline.
- **Decision:** Build the hall with an editor builder script from primitives, real dimensions.
- **Consequences:** Fast iteration; modular art kit replaces pieces in M6.

## DR-003: See-through walls and ceiling (inward-facing quads)
- **Date:** 2026-11-27 · **Status:** accepted (prototype)
- **Context:** Isometric camera must see inside; realistic light should still be blocked.
- **Decision:** Walls/ceiling are inward-facing quads with two-sided shadow casting.
- **Consequences:** No wall thickness; production kit needs a cutaway toggle that also supports first-person.

## DR-004: Runtime-built HUD for the prototype
- **Date:** 2026-11-27 · **Status:** accepted (temporary)
- **Decision:** `TrainingHallUI` builds uGUI in code with legacy Text.
- **Consequences:** Replace with prefabs + TMP (UI-003).

## DR-005: Static singletons in prototype services
- **Date:** 2026-11-27 · **Status:** superseded by DR-009 (M1, 2026-11-27)
- **Decision:** `GameClock.Instance`, `Economy.Instance` for speed; to be replaced by a composition root.

## DR-006: Skill global, docs in project
- **Date:** 2026-11-27 · **Status:** accepted (user decision)
- **Decision:** `game-development-director` lives in `~/.claude/skills/`; game docs + CLAUDE.md in the Unity project root.
- **Consequences:** Skill reusable across projects; start sessions in the Unity project folder so CLAUDE.md loads.

## DR-007: No git for now
- **Date:** 2026-11-27 · **Status:** superseded 2026-11-27 — user initialised a repo; `.gitignore` added (Unity-generated folders, IDE files, builds, signing keys excluded). Claude still does not commit/push unless asked.
- **Consequences:** No history/rollback; recommend git + Unity .gitignore before larger refactors.

## DR-008: Android first, iOS deferred
- **Date:** 2026-11-27 · **Status:** accepted
- **Context:** Development host is Linux; iOS builds require macOS/Xcode.
- **Decision:** Target Android for all device testing; plan iOS via Mac or cloud build in Phase 8.

## DR-009: M1 architecture — plain-C# simulation, GameBootstrap, JSON saves
- **Date:** 2026-11-27 · **Status:** accepted
- **Decision:** Simulation lives in `Trainoro.Simulation` (plain C#: `ClubSimulation`, `Ledger`, `FacilityState`, `SimulationClock`, `SaveData`); scene objects are views (`TrainingHallView`). `GameBootstrap` (composition root, execution order −100) creates services, registers views by stable `facilityId`, loads the save and injects into UI. Saves: `JsonUtility`, `version` field + migration hook, `save_<slot>.json` in `persistentDataPath`, temp-file + `File.Replace` with `.bak` fallback, autosave every in-game day + on pause/quit.
- **Consequences:** Logic is unit-testable without scenes; adding a facility = new view + stable id. `FacilityState` still references the `FacilityDefinition` ScriptableObject (fine for EditMode tests; revisit if we want engine-free simulation). Renaming `TrainingHall`→`TrainingHallView` kept the script GUID so scene refs survived.

## DR-010: Removed scripts are archived, not deleted
- **Date:** 2026-11-27 · **Status:** accepted (no git yet)
- **Decision:** Replaced code is moved to `_Archive/` in the project root (outside `Assets/`, not compiled) instead of deleted. Review screenshots go to `Captures/` (outside `Assets/`).

## DR-011: M2 placement model — hall levels set limits, 0.5 m free grid
- **Date:** 2026-11-27 · **Status:** accepted (user decision on both points)
- **Decision:** Hall level = max tables (1/2/3/4/4), which equipment can be bought, fees, upkeep, lighting. Capacity = tables placed × members/table. Placement on a 0.5 m grid (42 × 26 cells for the 22 × 14 m hall, 0.5 m wall margin), 90° rotation, footprints include clearance, no overlaps, entrance kept clear (2 × 2 m blocked zone). New games start with one free court.
- **Details:** A "Table court" is one item (table + net + barriers + scorer's desk, 9 × 5 m) rather than separate table and barrier pieces. Sell refund 50 %. Moving is free. `HallLayout` (grid rules) is separate from `FacilityState` (money/level rules). Save format v2 adds layouts; v1 saves migrate and keep the starter layout.
- **Deviation:** Ball robot not in M2 — real robots sit inside a court, which the no-overlap grid can't express. Planned as court equipment slots (BUILD-004, M4, with training quality).

## DR-012: M2.5 modular courts — free tables, separators, table variants
- **Date:** 2026-11-27 · **Status:** accepted (user request + decisions on all four points)
- **Decision:** The one-piece "Table court" is replaced by separate pieces: tables (Club / Training / Competition / Mini), 1.5 m separators (drag-to-place lines), scorer's desk, benches, baskets. Each table carries a **play zone** (full 7 × 4 m, mini 5 × 3 m): nothing physical inside, zones never overlap, touching is fine. **Colours** (blue/green/black) are a per-item choice and repainting is free. **Quality** scales the membership fee and training quality (capacity-weighted average); **size** scales capacity (mini = half). Separators are cosmetic until M4 (enclosure bonus, BUILD-004).
- **Migration:** save v3. Every `court_ittf` in a v2 save becomes a club table (keeping the court's id) and 16 separators at the same place (`CourtKitLayout`); new games start with the same kit as the starter layout.
- **Consequences:** Players can design any layout; more items per hall (≈ 17 per court) → watch renderer count (KI-013).

## DR-013: M3a — no table limit, space tiers, member & visitor happiness, player-set prices
- **Date:** 2026-11-27 · **Status:** accepted (user request; user chose player-set fees, visitors now, 7×4 m optimal)
- **Decision:** Hall levels no longer cap tables (`maxTables` removed); space is the only limit and purchases are charged only on successful placement. Each table has three zones: optimal 7×4 m / medium 6×3.5 m / small 5×3 m (mini 5×3 / 4.5×2.5 / 4×2). The **small** zone is the hard rule (red = rejected; old 7×4 zones contain it, so every saved layout stays valid). A table's tier = largest zone clear of walls, blocked cells, other footprints and other tables' zones *of the same tier* (shared space, symmetric). Ghosts and build-mode zone plates are coloured green/yellow/orange/red.
- **Happiness:** plain-C# `Happiness` (rules in `HappinessSettings` on the facility definition). Members and visitors each have 0–100 happiness drifting 25 %/day to a target = 0.25 space + 0.35 value + 0.20 separators + 0.20 comfort. Joins need ≥ 50 (normal rate at 80); below 50 at least one member leaves per day (up to 15 %/day). Visitors use free capacity, pay per visit and convert to members at ≥ 70.
- **Prices:** the player sets the member fee and the visit price ($0–100, steppers in the hall panel); the fair prices are level base × average table quality.
- **Deviation from plan (found in testing):** planned weights were space 0.30 / value 0.30 and a value score clamped at 0, which let a well-built hall charge $100/day with no one leaving (measured on the user's save: 2× fee → happiness 65, income doubled). Changed to value 0.35, value score floor −100 (2× fair = −80), joins stop at the leave threshold (otherwise leavers were instantly replaced). Result on the same save: 2× fee → happiness 37, 56 → 32 members in 16 days; 1.5× → stable ~63 (premium pricing pays off only in a well-built hall).
- **Save v4:** prices, happiness, last-day visitors/joined/left; v3 saves load at fair prices and happiness 70.

## DR-014: M3b — people as a "live picture" of the club
- **Date:** 2026-11-27 · **Status:** accepted (user: placeholder figures; live picture; walk/play/leave + bench waiting + mood bubbles)
- **Decision:** People are presentation only. `ClubLifeModel` (pure, tested) sets how many pairs are in the hall from tables, members/capacity, visitors and member happiness (more pairs than tables → they wait on benches; max 24 people). `ClubLifeDirector` pools placeholder `Person`s (capsule body, head, bat; members orange, visitors grey; no shadows), spawns pairs at the door, sends them to a free reachable table (spots 0.55 m beyond each table end) where they rally a ball for 25–45 s, or to free bench seats, then back to the door. Mood bubbles every 9–18 s: unhappy if club happiness < 50 or the table's space is small, happy if ≥ 70 and optimal. Walking runs at a natural pace (speed 1×/2×/4× → 1/1.3/1.9) independent of the 5-s game day; pause freezes them.
- **NavMesh:** baked at runtime from the hall shell only (equipment hidden during the bake, then carves via its NavMeshObstacles). Agent radius 0.25 m. Tables whose spots aren't reachable from the door (e.g. a fully enclosed court) are skipped.
- **Not saved:** people are rebuilt each session.

## DR-015: M4 — club staff, squad, reputation, finance panel, goals
- **Date:** 2026-11-29 · **Status:** accepted (user: "go ahead with M4"; details decided by Claude, open to change)
- **Decision:** New plain-C# `Club` (owned by `ClubSimulation`) holds reputation, coaches, squad players, weekly candidate pools and the goal index. Two coach roles: **Club coach** (member happiness bonus) and **Performance coach** (hall L2+, trains 4 squad players). Squad of up to 8 players (skill, potential, age), training daily from hall training quality × coach × distance to potential × age. **Reputation** (0 for new clubs, so M3 behaviour is unchanged) drifts toward a target built from hall level, size, mood, squad skill and coaches, and raises joins, visitors and fair prices. `FacilityState` receives these as `ClubEffects` (neutral by default). Squad players do not use table capacity (abstracted).
- **Money:** every ledger movement now carries a `FinanceCategory`; `FinanceHistory` keeps 30 closed days for the finance panel.
- **Tutorial:** 9 ordered goals (`Goals.cs`) with small rewards, shown top-centre; off by default in `ClubSimulation` (tests), on in the game.
- **RNG:** `SimRandom` (xorshift32) state is saved so a loaded game continues with the same rolls. New games seed from time.
- **UI:** `ClubUI` (code-built like the other HUDs; added at runtime by `GameBootstrap`, no scene change) with Staff / Squad / Finance / Reputation tabs; CLUB button and reputation in the top bar; hall panel shows coaching bonus, wages and the reputation share of the fair fee.
- **Save v5:** `hasClub`, `club`, `finance`. v4 saves start the club fresh; goals already achieved are marked done without rewards.
- **Not done:** coaches/players not visible in the hall (STAFF-002); ageing/contracts (PLAYER-002); late-game money sink (ECO-001). Optional `ClubDefinition` asset (Create → Trainoro → Club Definition) for tuning; defaults apply without it.

## DR-016: ECO-001 — running costs grow (wear & maintenance, contract renewals)
- **Date:** 2026-11-29 · **Status:** accepted (user chose "running costs grow"; values by Claude, estimated)
- **Decision:** (1) Every placed item has a **condition** 0–100. Tables lose 1 point/day in a full hall (25 % of that when idle), other items 0.1. **Maintenance** (hall panel switch, on by default) repairs the day's wear plus up to 5 points of older wear, at 4 % of the item's price per point: a club table ≈ $16/day at full use, a competition table ≈ $48. Average table condition below 80 % costs 0.5 happiness per point (members and visitors). (2) Coach and player wages are **renegotiated every 90 days** to the market rate: coaches = role wage × (1 + reputation/100), players = $2 + 0.12 × skill + 0.006 × skill² (skill 80 ≈ $50). New hires are priced the same way. A toast announces each change; the club window shows the next wage and days left.
- **Why:** money piled up late (user save $628k). Costs now scale with table count/quality, reputation and squad skill, so chasing reputation costs money; turning maintenance off is a real trade-off.
- **Save v6:** item condition, maintenance switch, contract end days; v5 loads with maintenance on, full condition and first renegotiation 90 days after loading.
- **Not done:** hall upkeep per level unchanged; no big long-term purchases (user may want them later); worn equipment doesn't look worn.

## DR-017: M5 — quality tiers relative to the mobile URP asset; safe-area HUD roots
- **Date:** 2026-11-29 · **Status:** accepted (Claude; user: "move to next")
- **Decision:** `GraphicsQuality` (added by GameBootstrap) applies a saved tier: **High** = the active URP asset as authored (mobile: render scale 0.8, shadows 25 m, point/spot lights), **Medium** = scale −0.1 and shadows ≤ 15 m, **Low** = scale −0.2, no shadows, only the directional light. Runtime changes go to the active asset and are restored on destroy so Play Mode never edits the project. A SETTINGS button (replaces the 30/60 FPS toggle) opens Quality + Frame rate; both saved in PlayerPrefs. Every HUD canvas builds under `UIKit.SafeRoot` (`SafeAreaFitter` follows `Screen.safeArea`).
- **Why:** savings measured earlier on the SM-A376B (lights −1.5 ms GPU, shadows −0.8 ms CPU, scale 0.6 −1.6 ms GPU) give low-end phones a real option without a second asset. No automatic tier detection yet.
- **Deferred:** UI-003 (prefab + TextMeshPro UI) — large rewrite, not needed for the prototype.

## DR-018: STAFF-002 — staff in the hall as part of the "live picture"
- **Date:** 2026-11-29 · **Status:** accepted (user: "go with STAFF-002"; details by Claude)
- **Decision:** Presentation only, inside `ClubLifeDirector` (same pool, NavMesh and rally code as members). Squad players (blue shirts) train in pairs: one session per two players, max 2; a lone player trains with the performance coach. Each session gets a performance coach (red, no bat) beside the table's long side while real performance coaches remain (one figure per coach). Up to 2 club coaches (red) walk between member tables and stand beside one for 30–50 s; one coach per table. Squad sessions last 1.6× longer, show no mood bubbles and never queue on benches. Pool grows by 8 (`MaxStaffShown`); shirts are two runtime material copies. Rules (`SquadSessions`, `VisibleClubCoaches`, `CoachSpot`) are pure and tested.
- **Not done:** names on tap, real coaching animation, squad players don't take member capacity (still abstract, DR-015).

## DR-019: HAP-003 — trends and the members-leaving alert
- **Date:** 2026-11-29 · **Status:** accepted (Claude; next unblocked item while M6 waits for Blender/MPFB/Git LFS)
- **Decision:** `ClubHistory` keeps 30 closed days (members, capacity, visitors, joins, leaves, member/visitor happiness, reputation), saved in `SaveData.history` (optional field, no version bump). `Happiness.Diagnose` names the biggest loss in the member target: price counted only above the fair-price score (a fair fee is never blamed), space/separators/comfort from 100, worn tables by their penalty; ≥ 2 points to count. Alert bar (top centre, under the goal) when members left yesterday or happiness < 55 and falling; text = cause + fix; tap opens the hall panel. Club window gains a **Trends** tab (three 30-day bar charts + the current biggest drag).

## DR-020: HAP-005 — personal moods; waiting stays visual
- **Date:** 2026-11-29 · **Status:** accepted (user: "go with your recommendations")
- **Decision:** Implemented per `Feature_PersonMoods.md`. Pure `PersonMoodModel.Evaluate` (worst face, then the bigger real effect via `Happiness.FactorImpact`, then personal over club-wide); director re-evaluates each person every ~1.5 s (staggered), max 6 bubbles with the last slot reserved for red. Long waits are **yellow only** (no sim cost yet; a "court time" factor would be a separate balance task). People with no table and no seat stand in the 4 entrance corners; visitors finding no room at all look in and turn away (max once per 20 s). Quits (≤ 3/day) and one sign-up per day are shown by real figures. Squad/coach figures carry real names; members/visitors random first names. Tap = nearest figure within 48 dp; card shows reason, live effect and a fix button (hall panel / SHOP / EDIT HALL / CLUB).
- **Found while testing:** pooled figures could still be read by the pair that used them before (wrong reason, risk of a stuck-guard despawning someone else) → `Person.Owner`. Agents knocked off the NavMesh by new equipment logged "Resume can only be called…" → `EnsureOnNavMesh` re-snaps or quietly despawns.

## DR-021: HAP-006 — admissions and crowding; members pay for court time
- **Date:** 2026-11-29 · **Status:** accepted (user: "go with recommendation"; second hall and sponsors → M7)
- **Decision:** Per `Feature_Admissions.md`: optimal members = capacity; player-set **admission limit** (follows optimal until changed, max 2.5×); joins fill to the limit, visitors only below optimal; selling tables trims to the limit, lowering the limit never removes anyone. **Court time** (members only): 100 − overflow share × (40 seated … 100 unseated), penalty 0.20 × shortfall (11/10 with a bench −0.8, 20/10 seated −8, unseated −20). **Waiting places**: bench 4, new **waiting lounge** 8 (sofa + TV, $450, level 2, comfort 1.5). **Reputation**: −0.5 target point per % overflow above 30 % (20/10 = −35). Waiting becomes a real cost: long waits red when overbooked, "Club is overcrowded" reason (changes DR-020). Save v7 (`admissionLimit`, −1 = follow optimal).
- **Deviation from the spec (found before coding):** with only those penalties, doubling members doubled fee income — overcrowding would dominate. Added: overcrowded members consider a lower fee fair, × (optimal ÷ members)^0.75 (they pay for court time). Balance run (L3, 3 tables, 2 benches, 120 days at the fair fee, estimated): optimal $15,120/30 d rep 38.6 · ×1.2 $16,770 (+11 %) rep 40.4 · ×2 $15,120 (no gain) rep 0.8. On the user's save (72 optimal → 108): income +8 %, reputation target −10.
- **Tooling:** "Trainoro → Update Equipment" regenerates equipment without rewriting material assets (the full build would undo the user's zone-material tweak).

## DR-022: M6 sourcing — CC0 + hand-keyed animation, CC0 audio, small reception/changing room
- **Date:** 2026-11-29 · **Status:** accepted (user choices; order M6 before M7)
- **Decision:** Animations: CC0 pack (e.g. Quaternius) for walk/idle/sit, table-tennis loops hand-keyed in Blender on the MPFB rig. SFX: CC0 libraries only (no paid generation). Reception + changing room built in M6 as a ~6 × 14 m strip on the entrance side, visual only. One asset through the full pipeline first (table), user approves the visual bar, then the rest (`Sprint_M6.md`). Licenses recorded in AssetInventory.

## DR-023: M6 people — one skinned character, role colours on clothing, code-driven animator
_2026-11-30_ · **Context:** the capsule people (DR-014) are replaced by the MPFB member (C-001) with CC0 + own animations (DR-022). · **Decision:** one prefab for everyone; the role is a material (member orange, visitor grey, squad blue, coach red), so batching stays one material per role. One AnimatorController with no transition graph: `Person` cross-fades to Idle / Walk / Sit / Play / Talk from its state, the forehand loop (1.56 s ≈ the game's 1.6 s per own hit) is re-synced at each hit. The bat is two cubes on the right-hand bone. `ClubLifeDirector.useCharacters` (and missing art) falls back to the capsules. · **Consequences:** gameplay code and tests unchanged; the mobile cost of up to 32 skinned figures must be measured (if too slow: Low quality → capsules or fewer bones/LOD).

## DR-024: M6 annex — people enter through the annex; Codex's layout.json is the source of truth
- **Date:** 2026-12-01 · **Status:** accepted (Claude, routine; follows DR-022)
- **Decision:** People appear and leave at `Annex/EntrancePoint` on the entrance door mat. Reachability and slot checks still use the point inside the hall door. If the annex is missing or not connected on the NavMesh, people use the hall door as before. The annex is built from `ArtSource/Annex/layout.json` as delivered: no placement copies in code. Walking uses invisible box colliders, not the visual meshes. The hall door's closed leaf is removed in Unity, and the ART-001 source is not edited.
- **Why:** this keeps the hall's slot / crowding logic unchanged, and art can be re-laid out by Codex without code changes. Cost: arrivals take ~7 s longer (≈ 8.6 m walk).

## DR-025: M6 changing room — a visual stop on the way, not a mechanic
- **Date:** 2026-12-01 · **Status:** accepted (Claude, routine; DR-022 keeps the annex visual only)
- **Decision:** A changing-room visit is an *errand* on `Person`: planned before the next walk, done first (walk → sit / stand at the spot for a few seconds, scaled by game speed), then the person walks on to whatever the director last asked for. The director never waits for it. Chances and durations live in `ChangingRoomSettings` on `ClubLifeDirector`; spots come from markers the annex builder places from Codex's layout. No effect on money, happiness or crowding; moods treat a person in the changing room as walking, not waiting.
- **Why:** the table / bench / standing logic stays untouched (errands can't strand a pair), it's tunable in the inspector, and a changed layout from Codex needs no code. Cost: arrivals take ~10–20 s longer to reach their table.

## DR-026: Varied sportswear; roles by tap, not by shirt colour
- **Date:** 2026-12-01 · **Status:** accepted (user: "tap to see")
- **Decision:**
  - Members and visitors each wear their own kit colour (10 colours, `CharacterBuilder.Kits`), picked once per visit. The squad wears one uniform (blue for now; its own design later, possibly from the Trainoro app). Coaches keep their staff outfits.
  - Whether someone is a member or a visitor shows on the person card, not on the shirt.
  - Colours come from a new shader, `Trainoro/Character`: one body atlas plus a cloth mask, recoloured on the GPU. It replaces the baked per-role atlases, which are deleted. A new colour is just a material.
  - The mask's G channel is reserved for two-tone designs (CHAR-005).
- **Why:** the user wanted variety, not orange everywhere. Shader tinting adds colours without texture memory (it removes 3 atlases per body). Replaces the "role = shirt colour" part of DR-014 / DR-023 for members and visitors.

## DR-027: People change on arrival; the foyer is the queue
- **Date:** 2026-12-01 · **Status:** accepted (user: "wait in the foyer")
- **Decision:**
  - Every arriving player (members, visitors, squad) changes before playing: `arriveChance` 1.0.
  - If no changing spot is free, or someone is already waiting, they wait in the foyer, first come first served: 3 waiting-chair seats, then 5 standing spots. They move into a spot as soon as one frees up.
  - A pair only comes in when both have a changing spot or a foyer place; otherwise they arrive later.
  - Going home, 70 % change back (visitors × 0.6), but only if a spot is free right now. Nobody queues to leave.
  - Give-up timers pause while someone is changing or queueing. Queueing counts as waiting for moods (bench / standing); changing counts as walking.
  - Visual until CHAR-005 delivers street clothes: then the outfit switches when the change finishes.
- **Why:** the user asked for people to arrive in street clothes and change. Queueing keeps it believable when the club is busy, without blocking the entrance.


## DR-028: Club audio is mixed from the camera, with placeholder sounds first
- **Date:** 2026-12-01 · **Status:** accepted (Claude, M6 step 8)
- **Decision:**
  - `ClubAudio` plays every sound through a pool of 16 **2D** voices. Gain and stereo pan are computed from the camera (`AudioModel`):
    - full volume up to a reference distance, then (ref / d)^rolloff;
    - pan at most ±0.6;
    - sounds below 4 % are skipped.
  - A limiter caps starts per sound (minimum interval, maximum copies), so 4× speed and many tables don't turn into a machine-gun.
  - Sounds and their tuning live in a `SoundBank` (ScriptableObject).
  - A sound without clips uses a synthesised placeholder (`PlaceholderSounds`) until Codex's set (AUD-001) arrives.
  - Hooks:
    - every button (`UIKit.Btn`);
    - placing / moving items: place, cash, error;
    - hires / signings, goals, hall upgrades;
    - rallies: bat on each hit, table at the bounce;
    - footsteps, the entrance door, lockers;
    - a looping hall ambience.
  - Master volume: SETTINGS → SOUND Off / Low / Medium / High, saved.
- **Why:**
  - The camera looks down from 8–25 m. Unity's 3D roll-off would make the whole hall nearly equally quiet, while our own curve makes near tables clearly louder.
  - 2D voices are cheap on phones.
  - Placeholders let the system be built and tuned now (gameplay first); the real files are drop-in.

## DR-029: Quiet default mix: calm music, and world sounds only from what the player taps
- **Date:** 2026-12-02 · **Status:** accepted (user request; Claude)
- **Decision:**
  - **Normally:** calm background music (AUD-002, CC0) plus UI sounds. The hall ambience loop is off (`SoundBank` entry `enabled = false`).
  - **Tap a person:** their footsteps, locker and leaving door are heard; if they play, their table's rally too.
  - **Tap a table:** its rally (bat + table) and the people at it.
  - **Focus ends:** on a tap on empty floor, build mode, the person leaving, or the table being removed. A cyan frame (`FootprintMarker`, shared with build mode) marks the table being heard.
  - **Volume:** focused sounds are full volume up to 25 m (anywhere on screen) and only pan.
  - **SETTINGS:** SOUND (effects) and MUSIC are separate saved levels; `AudioListener.volume` stays 1.
  - **Music:** tracks play in random order, never the same twice in a row, with 2 s fades, streamed.
- **Why:**
  - The user found many tables rallying at once too busy for normal play.
  - Tapping something to "listen in" keeps the realistic sounds as a reward for looking closer.
  - Separate levels let players mute either one.

## DR-030: Baked lighting: realtime sun + baked LED panels, probes for everything that moves
- **Date:** 2026-12-02 · **Status:** accepted (Claude, M6 step 8)
- **Decision:**
  - **Sun:** Mixed, in *Baked Indirect* mode. Its direct light and shadows stay realtime, because the player moves tables and people walk; its bounce is baked.
  - **Ceiling lights:** 8 baked rectangle area lights act as ceiling LED panels: 3 × 2 over the hall at 5.8 m, plus one each over reception and the changing room. They replace the 4 realtime court spots and the point fill.
  - **What gets lightmaps:** the hall shell, floors, annex and banner. Glass doesn't (it's transparent). The outside ground gets few texels.
  - **Probes:** placed equipment and people get their light from 570 probes at foot, chest and head height.
  - **Settings** (`TrainingHall_Lighting.lighting`): Progressive GPU; 8 texels / m; max 1024²; non-directional; baked AO; 2 bounces.
  - **Lightmap UVs:** generated on the merged hall-kit / annex meshes (`MergeByMaterial(lightmapUVs: true)`), because merging made each module's UVs overlap.
  - **Repeatable:** Trainoro → Bake Lighting (also set up by Build Training Hall). Re-run it after Update Hall Shell / Update Annex.
- **Why:**
  - The mobile budget allows 1 realtime shadowed light. Per-pixel spots and the fill cost about 1.5 ms GPU on the phone (measured 2026-11-27).
  - Baking gives softer, even sports lighting with bounce light and AO for under 1 MB of lightmaps.
  - Fully baking the sun is not possible: the layout is player-built.

## DR-031: UI text is TextMeshPro (Liberation Sans), still built in code; minimum size 18
- **Date:** 2026-12-02 · **Status:** accepted (user chose "fix + readability"; Claude, M6 UI polish)
- **Decision:**
  - **Text:** `UIKit.Txt` creates TextMeshProUGUI labels (TMP Essential Resources, default font Liberation Sans SDF, SIL OFL 1.1) instead of legacy `Text` with the built-in font. The layout code is unchanged; the prefab rewrite stays UI-003.
  - **Sizes:** nothing below 18 at the 1920×1080 reference (inline detail text `<size=16>`).
  - **One-line labels** (buttons, tabs, titles): `UIKit.SingleLine` shrinks them to fit (down to 65 %) and then cuts them off, instead of wrapping mid-word. There's no "…" because the static atlas lacks it and TMP would log a warning per label.
  - **Layout fixes:** the CLUB header line (reputation · wages · money) moved under the tabs, the title got a minimum width, and wage-renewal notes go on their own line.
  - **Removed:** the TMP EmojiOne sample sprites (licence unclear; no emoji used) and emoji support in TMP Settings.
- **Why:**
  - The legacy text wrapped mid-word ("CLU/B", "Reputatio/n") and 14–17 px was small on a phone.
  - TMP renders sharp at any scale.
  - The UIKit factory keeps the change to about 30 lines across 4 files.
  - A guided tutorial waits until the UI is final (user, 2026-12-02).

## DR-032: Sponsors (SPON-001)
- **Date:** 2026-12-02 · **Status:** accepted (the user accepted the recommended answers Q1–Q4)
- **Decision:**
  - Sponsors are a `SponsorBook` owned by `Club` (plain C#, the club's RNG, settings on `ClubSettings.sponsors`).
  - **Tiers:** Local 10 / Regional 25 / National 45 / International 70 reputation, paying $30–60 / 80–140 / 200–320 / 400–600 per day. Signing bonus 5 / 5 / 7 / 10 days of pay; contracts 60 / 90 / 120 / 120 days. Slots 1 / 2 / 3 / 3.
  - **Offers:** 2 per weekly refresh, 60 % from the best tier the reputation reaches.
  - **Warning:** below the minimum, a 14-day warning (alert bar, toast, red in the tab), then the sponsor leaves; recovery lifts the warning.
  - **Bonus target:** one per contract (members, squad skill or reputation a bit above today), paying 10 days of pay once.
  - **Renewal:** at the end, a renewal offer at the tier's rate (no signing bonus, open 7 days).
  - **Names:** fictional, two word lists; no real companies (since DR-133 one exception: Trainoro, the owner's own app).
  - **Banner:** the hall banner shows the best-paying sponsor's name.
  - **Save:** v8; older saves get offers at the next refresh.
- **Why:**
  - It turns reputation into money and closes the loop: overcrowding → reputation down → sponsors leave.
  - Balance run: sponsors are about 29 % of a well-run L3 hall's income, and heavy overcrowding ends with none.

## DR-033: Halls in other localities: simulation model (LOC-001 phase A1)
- **Date:** 2026-12-02 · **Status:** accepted (user answers Q1–Q6; Claude: model and numbers)
- **Decision:**
  - **Localities** (`RegionSettings` on `ClubSettings.region`): 6 fictional ones.
    - Home town: 150 k people, can never cap an old save.
    - Willow Green village: 8 k; Millbrook small town: 20 k; Kingsmead suburb: 35 k, income ×1.3; Ashford university town: 45 k; Central District city: 120 k, 3 rivals.
    - Each has population, interest, income level, rivals, price level and minimum reputation: 25 for the cheap ones, 40 for the suburb and university town, 60 for the city.
  - **Demand:** potential members = population × interest × share, where share = (0.4 + 0.6 × reputation / 100) / (1 + 0.5 × rivals).
    - Each hall's joins stop at the locality potential minus the club's other halls there (`FacilityState.JoinLimit`).
    - **Visitors also come only from the not-yet-members**, so a full locality sends no drop-ins. (The balance test found that a second hall in a saturated village "paid back" from visitors alone.)
  - **Halls for sale:** 2 Medium listings per locality, refreshed every 30 days, at $40,000 × price level × 0.9–1.1.
    - **Buy:** the price is paid once; selling returns 60 % of it plus the equipment's sell value.
    - **Rent:** a 7-day deposit, then 1/250 of the price per day; 14 days' notice, after which the equipment is sold back.
    - The first hall can't be sold. Finance categories *Halls bought* (8) and *Rent* (9).
  - **Club-wide:** reputation uses the best hall level, all members, member-weighted happiness and total overflow (identical to the old rule with one hall). Sponsors count all members. Each hall's fair prices × the locality's income level.
  - **Coaches (Q3):** each has a home hall (default the first) and can be lent.
    - Only coaches working in a hall give it a coaching bonus.
    - A lend-out from home costs that hall −5 for 7 days. The coaching value may now be negative.
    - Morale: −15 per move, −1 a day away, +2 a day once settled at home for 7 days.
    - Below 40 → 80 % effect and +20 % at renewal. Below 20 → warning, then the coach quits after 14 days unless morale recovers above 30.
    - Only performance coaches working in the first hall train the squad.
  - **Save v9.** v8 migrates: the hall becomes the home locality's, and coaches are settled at morale 80.
- **Why:**
  - Demand per locality turns expansion into a choice of *where*.
  - Measured balance (EditMode): a small-town hall ($31,100 with 4 tables) fills to 40 members and pays back in 79 days; a second hall in an already-served village never does.

- **Phase A2 (2026-12-05, Claude): how it shows in the game.**
  - **One hall view for all halls.** The scene's `TrainingHallView` re-binds to the shown hall (`GameBootstrap.ShowHall`): it removes the old hall's items, spawns the new hall's and raises `Rebound`. Every hall is Medium in phase A, so the same shell, NavMesh and lightmaps serve them all, and draw calls stay as today.
  - The hall factory is `TrainingHallView.CreateEmptyState`: the same grid and blocked areas, empty, level 1, no members. It's set before loading, so saved halls come back.
  - **Followers of `Rebound`:** the hall panel, SHOP / EDIT HALL (`BuildUI`, build mode via `_hall.State`) and the people director. The director clears everyone and starts that hall's life fresh; the squad only trains in the first hall; coaches are drawn in the hall they work in.
  - **UI:** REGION (top bar) opens a **Region** tab in the CLUB window: your halls (Show, Sell / Give notice with a second tap to confirm), the 6 localities (potential, rivals, prices, reputation lock) and a page per locality with Buy / Rent. The top-bar hall button shows the shown hall's name; with several halls it opens a list to switch. The Staff tab shows each coach's hall and morale, with **Move** → the halls to send them to.
  - The top bar's net per day is now club-wide (every hall, rents and wages). The hall panel says "area full" when the locality caps a hall.

## DR-034: Members are the main income: price-sensitive members, fewer drop-ins (HAP-004)
- **Date:** 2026-12-02 · **Status:** accepted (user chose "members main income")
- **Problem:**
  - KI-020: a perfect hall at 1.5× the fair fee stayed full (happiness 63 > leave threshold 50): +50 % income.
  - Drop-ins also earned more per free place than members (L5: ~$25–30 vs ~$22). Pricing members out therefore still paid, and the user's own club ran 16 members + 48 visitors a day.
- **Decision** (`HappinessSettings`):
  - **Price churn:** above fair × 1.2, members leave even when happy: 0.35 × (fee/fair − 1.2) per day, with the fraction carried over (1.5× = 10.5 %/day).
  - **Price-sensitive joins:** joins × (fair/fee)²; above fair they're counted with a carry, so there's no "at least one a day" refilling the hall.
  - **Drop-ins come where people play:** visitors ≤ 4 + 1 per member a day.
  - **Fewer drop-ins:** `visitorFill` 0.5, so half the level's visitor demand turns up.
- **Result** (EditMode `PricingTests`, perfect 1-table L5 hall, income over 30 days):
  - fair: $10,560 (16 members);
  - 1.2×: $12,480 (premium stays full);
  - 1.5×: $9,502 (6 members; was +50 %);
  - 2×: $3,480.
- **The user's club** (copy of the day-2792 save, 60 days, measured in the editor):
  - today's setup (admit 16, fee $17): $772/day, down from $1,472;
  - admit 64 at the fair fee: $1,728/day; at 1.2×: $2,048/day.
- **Why:** the user wants members to be the main income. Overpricing now costs members, and a drop-in crowd only comes with members.


## DR-035: Competitive club world: league, rival clubs, results-driven sponsor market, sponsor visibility (SYS-004, SPON-002)
- **Date:** 2026-12-03 · **Status:** accepted (user, 2026-12-02: "sponsors should depend on the matches, leagues and tournaments won by the squad … squad winning depends on how much we spend on coaches")
- **Replaces:** SPON-001's random weekly offers (DR-032 stays for pay, warnings, targets, renewals).
- **League** (`League.cs`):
  - 4 divisions (Local, Regional, National, International), 8 clubs each (us + 7 fictional rivals). 14 rounds, a match every 7 days, 7-day break.
  - Match: 9 singles, first to 5. P(win) = 1 / (1 + 10^(−Δ/25)), ±4 form noise.
  - **Team strength** = the 3 best players' average skill + match bonus. Ours: 2 × the best home performance coach's stars × morale factor. Rivals: 2 × min(5, coach budget / $60).
  - **Rivals train weekly from their coach budget** (Local $25–60/day … International $800–1,600/day) up to their potential (+10…+30). A club that doesn't invest falls behind.
  - Top 2 promoted (reputation-gated: 25 / 45 / 70), bottom 2 relegated. Entry fee, win bonus, prizes, travel → finance *League* and *Prize money*.
  - **Tournaments** every 28 days (from day 14): 16-player knockout, our 2 best enter, prize for winner (+ half for runner-up).
  - **Entry division:** the first season starts in the highest division whose reputation minimum the club meets *and* whose typical rival strength (average skill + average coaching bonus) its team reaches. New games: Local. The user's save (rep 84, team 65): Regional.
  - League results feed reputation (`competition`: division points + 1.5 × form).
- **Sponsor market** (`Sponsors.cs`):
  - A fixed pool of fictional companies (9 per division level). Each sponsors one club in one **category**, or none.
  - **Categories:** Title (1 slot, pay 100 %), Premium (2, 50 %), Partner (3, 25 %), Supporter (4, 10 %) of the division's title pay {$60, $160, $400, $900}/day.
  - **Exposure** = division × 25 + points + form × 6 (+ for us: tournament points × 5 + reputation × 0.1).
  - **No random offers:** offers only after our squad has played, at most 2 a week, only for free slots, each with a reason ("Leaving Riverside Blades: impressed by 1st place, 3 of the last 3 won").
  - **Transfers both ways:** our sponsors are warned (14 days) and move to a rival whose exposure is 20+ higher, or at contract end to a better rival. Rival sponsors come to us. A rival with a full slot releases its own sponsor.
  - Pre-v10 contracts become categories by tier (3 → Title, 2 → Premium, 1 → Partner, else Supporter); pre-v10 offers are dropped.
- **Visibility** (`SponsorVisibility.cs`, `SponsorBannerView.cs`):
  - Title → main club banner. Premium → own banner high on the north wall; Partner → small wall sign; both inside the wall's open bays (x −8 / 0 / +8) so the columns never cut them.
  - **Separator boards** on both faces of every separator, allocated by `BoardShares()`: Title 40 %, Premium 20 % each, Partner 5 % each, Supporters share the rest.
  - One RenderTexture atlas (512×1024, 16 rows, rendered by a hidden camera on layer 31 when sponsors change) and **one combined mesh**: +1 draw call (*estimated*, not yet measured on the phone).
  - **Shirts:** Title sponsor printed on the squad's shirts after Codex delivers the chest print area (CHAR-006).
- **UI:** CLUB tabs Staff · Squad · League · Clubs · Sponsors · Finance · Reputation · Trends. Club pages show squad, coach budget, sponsors, form and head-to-head.
- **Save v10:** league (season, rivals, standings, results, tournaments) and market (companies, contracts, offers).
- **Measured balance** (EditMode, 2 seasons from skill 22 / potential 90): with a performance coach 12 wins, 10 sponsors, $50,554 prizes + sponsors; no coaching 3 wins, 0 sponsors, $14,616. A losing streak moves every sponsor to rivals.
- **Measured on the user's save** (copy, Play Mode, 10 weeks): Regional, 8 of 9 won, 1st, 10/10 sponsors signed ($588/day).

## DR-036: Court add-ons: ball robot and court basket on a table (BUILD-004)
- **Date:** 2026-12-03 · **Status:** accepted (user chose: add-on to a table, training + happiness effect, placeholder now with a Codex model later)
- **Context:** M2 deferred the ball robot because it sits inside a court, which the no-overlap grid can't express (DR-011).
- **Decision:** add-ons aren't placed on the grid. They are bought in the SHOP's *Court add-ons* tab and fitted by tapping a table (user, 2026-12-03; first version used buttons on a selected table) (`EquipmentCategory.Addon`, `AddonSlot` Robot / Basket, one per slot) and saved as a list of ids on the table (`PlacedItemSaveData.addons`; old saves have none, no save version bump). They move with the table, and its sale refunds them too.
- **Effects:** training bonus on that court (robot +20 %, basket +5 %) through `AverageCourtTraining`, so the squad and members train faster; comfort 0.5 each feeds happiness. Fees stay on table quality, so add-ons are a training/happiness purchase, not a fee boost.
- **Prices:** robot $800 (L2), court basket $120 (L1); 50 % refund.
- **View:** shown as children of the table view (robot clamped on one table end, basket beside the table), colliders removed. The robot is Codex's ART-004 model (integrated 2026-12-03); the court basket reuses the BallBasket model.
- **Live picture (KI-060 fix):** at a robot table the pair does a robot drill: one hits balls fed by the robot from the far end, the partner waits behind the robot end, they swap halfway.

## DR-037: Sports centre around the club: badminton wing, car park, façade cutaway (SITE-001)
- **Date:** 2026-12-03 · **Status:** accepted (user chose: sports centre next door, decoration only, real façade with near walls cut away, Claude blockout then Codex art)
- **Context:** the hall stood alone on a 60 m grey box with open walls; the user asked for "a complete hall where other games are being played" and an area around it with parking.
- **Decision:** an editor builder (`SurroundingsBuilder`) adds the site, car park, a badminton wing north of the hall and a façade skin with roofs. The façade opens the wing the orbit focus is in (near walls → 1.2 m stubs, far walls → caps, roof off); closed wings draw one combined wall mesh and hide their interior. Badminton players and moving cars are pure decoration (no save, no simulation, no economy) and scale with the quality tier (High 2/2, Medium 1/1, Low 0/0).
- **Why:** sells the place without touching the proven loop; mobile budget kept by merging, few materials, no new realtime lights and per-tier life.
- **Measured (editor, High):** +15 draw calls in the normal play view, +58 looking into the badminton wing. Phone not measured.
- **Follow-ups:** lighting re-bake (KI-062), ART-005 real models (Codex), optional ANIM-002 badminton swing, ~~the club's own name on the sign~~ (done 2026-12-03: `Club.Name`, saved, renamed in CLUB → Rename, cleaned by `ClubNames.Clean`).

## DR-038: Every locality is its own place: one additive scene per site, hall sizes (LOC-001 phase B)
- **Date:** 2026-12-05 · **Status:** accepted (user chose: one site per locality, sizes now, own interior per site, Claude blockout then Codex)
- **Context:** after A2 every bought hall re-used the first hall's building, interior and surroundings; the user wanted the other halls, clubs and their landscapes to be completely different.
- **Decision:**
  - **Sizes** in the simulation: Small 14 × 10 m, Medium 22 × 14 m, Large 30 × 18 m; price ×0.55 / 1 / 1.8, upkeep ×0.6 / 1 / 1.6; each locality offers two sizes. `FacilitySaveData.size` (empty = Medium, no version bump).
  - **One additive scene per (locality, size)** (10 sites), built by `SiteBuilder` (Trainoro → Sites). Each has its own hall view, entrance block with the same marker paths as the first hall's annex, façade cutaway, landscape, sign, bake sun (off at runtime) and lightmaps. Only the shown site is loaded; `HallStage` fades, loads, hides the first hall, re-binds and unloads the previous site. The first hall stays in `TrainingHall.unity`.
  - The site's bake uses the main scene's sun direction and sky, so the main sun (Mixed, baked indirect) lights every site at runtime.
- **Why:** distinct places without paying for ten buildings at once on a phone: memory and draw calls stay those of one site; baked lighting per site keeps the look of the first hall.
- **Measured (editor):** lightmaps Small 2 × 256², Medium 3 × 256², Large 1 × 512² (14–16 s bake each); draw calls 75–104 per empty site at the default camera (first hall with the user's tables and people: 156).
- **Rule learned:** hide the previous site's roots before presenting the next one, or its colliders join the runtime NavMesh bake.
- **Follow-ups:** the user's look at the 10 blockouts, ART-006 (Codex) for the site art, phone check.

## DR-039: Player-built rooms on a building plot beside each hall (ROOM-001)
- **Date:** 2026-12-05 · **Status:** accepted. The user chose:
  - a plot next to the hall;
  - 8 room types, including a premium tournament hall;
  - real effects;
  - today's rooms kept as starter rooms.
- **Context:** every hall had the same fixed layout (entrance → reception → changing room), baked into the scene. The user wants clubs to look different through the player's own choices.
- **Decision:**
  - **Simulation:** rooms are rectangles on a 1 m plot grid (`RoomLayout`, plain C#), and the whole set is validated after every change: inside the plot, no overlap, minimum size, hall door covered, connected through ≥ 2 m shared walls, one reception with an outside wall.
    - Doors are derived, not placed.
    - Data-driven types (`RoomSettings`) set price, upkeep, build days and capacity.
    - Saved per hall; old saves get starter rooms (no version bump).
  - **3D:** rooms are generated at runtime (`RoomsView`): merged per material, furniture from templates, people's markers generated with the old names, the NavMesh re-baked on change.
    - The rooms aren't baked; realtime sun and probes light them.
    - The first hall's baked annex was removed.
  - **UI:** a ROOMS session inside EDIT HALL. Drag a rectangle to build; tap a room to Resize, Move or Demolish. The plot and the outlines use the build-mode ghost materials.
- **Why:** gameplay first. The layout is the player's decision with costs and effects, and the runtime build keeps any layout possible without a scene per variant.
- **Measured (editor):** 4 rooms = 25 renderers, 18 materials, 13 k triangles. Phone *not measured*.
- **Follow-ups:**
  - step 4: plots at the 10 sites;
  - step 5: gym, café, physio, office, storage;
  - step 6: tournament hall;
  - step 7: balance, draw calls and ART-007 (Codex).

## DR-040: Rooms are designed by the player: empty shells, placed doors, furniture capacity, name plates (ROOM-002)
- **Date:** 2026-12-05 · **Status:** accepted. The user chose:
  - the name plate sets the purpose and the furniture sets the capacity;
  - the player places every door;
  - the starter rooms stay furnished and editable.
- **Context:** in ROOM-001 the player drew *typed* rooms, and the game furnished them and placed the doors itself. The user wants players to show creativity: build a normal room, then add floors, doors, windows and furniture, and label it.
- **Decision:**
  - **Shells:** the player builds only shells (Room, Corridor).
    - What a room *is* comes from its name plate (`Room.Purpose` + an optional `Name`).
    - How much it gives comes from its furniture: `EquipmentDefinition` category Room, with `roomRole` / `roomUnits`, in a per-room `HallLayout` at 0.5 m.
  - **Doors and windows** are placed openings on 1 m wall segments.
    - Doors join two rooms; street doors and windows go on outside walls.
    - Furniture keeps 1 m free inside doors.
    - A breadth-first search through doors from the room at the hall door decides which rooms are reached.
  - **Hard rules shrink** to the plot, overlap, minimum size and the hall door.
    - Connection, a reception, a street door and required furniture are soft warnings. A room that fails them has no effect.
    - This replaces DR-039's "connected through ≥ 2 m shared walls / one reception" hard rules.
  - **Effects read furniture:** lockers = Σ locker units in working changing rooms; the visitor cap = waiting seats × 10 (was 6 per waiting place from area; seats are scarcer).
  - **Migration** reuses ROOM-001's automatic doors and template furnishing once, then everything is the player's.
  - **Kit:** the old `RoomTemplates` were removed. The room kit gains floor finishes, wall colours, a door frame, glass, a plate and the plate font. Room item prefabs are centred on their footprint, with the back on its back edge.
- **Why:**
  - the layout and look become the player's decisions, each with a cost;
  - soft warnings keep building flexible (half-finished rooms are allowed) while effects stay honest;
  - reusing `HallLayout` and `EquipmentDefinition` keeps one placement model in the game.
- **Found on the way:** `RoomMeshes.Quad` wound its triangles backwards, so every merged room face pointed away from its normal. Floor tops were culled and the paving showed through (ROOM-001's "floors look like the paving"). Fixed.
- **Follow-ups:**
  - comfort effects of floors, windows and benches are not wired yet;
  - room item icons;
  - ROOM-001 steps 4–7 (plots at sites, new purposes and their furniture, tournament hall, balance, ART-007).

## DR-041: Hall doors are placed by the player; the hall's wall towards the plot is built at runtime (ROOM-003)
- **Date:** 2026-12-06 · **Status:** accepted (steps 1–2 built 2026-12-06; steps 3–4 built 2026-12-08).
- **Context:** the user couldn't place furniture: a click only moved the ghost and then waited for Place. They also asked for doors, walls and furniture in the hall's wall and in the hall.
- **User's choices:**
  - place your own hall doors;
  - rooms inside the hall, with the same walls, doors, furniture and plate, taking table space;
  - room furniture on the hall floor through the EQUIPMENT shop, with real effects.
- **Decision:**
  - **Placing:** on desktop a click places, a drag moves a placed item, and a click on a wall fits a door or window. Touch keeps drag + Place, because a finger hides the spot.
  - **Hall doors:** `OpeningKind.HallDoor` (2 m, $600). It goes on the plot line x = width where the hall is, from one room. Its plot rows map to hall grid rows through `RoomPlot.hallCellShift`, which the view computes at runtime. 2 m of hall floor in front stays free: `HallLayout.SetExtraBlocks` blocks it, and an existing item there refuses the door. Reachability starts at every room with a hall door.
  - **Rules dropped:** the old "a room covers the hall door" hard rule, its automatic corridor, and the last-room demolish block. Nothing has to stay at the hall; without a hall door the club gets a warning.
  - **Migration:** `RoomsSaveData.hallDoors`. Older saves get a hall door where the fixed one was.
  - **3D:** the baked west wall was stripped out of the scene by an editor step that can be re-run (the builders re-run it), and `RoomsView` builds it with the gaps.
- **Trade-offs:** the runtime wall is not lightmapped. It uses probes and looks close to the baked walls in the editor; not checked on the phone. The old door's wooden open leaf is gone; hall doors are open frames.
- **Steps 3–4 (2026-12-08):**
  - **Rooms in the hall** are a second `RoomLayout` with ids above 10000, not cells inside the plot's layout. This keeps the plot's rules (street, hall wall) separate and the saves apart.
  - A hall room takes floor that hall equipment then can't use; it never pushes existing equipment away (it is refused instead).
  - **Room items on the hall floor** are sold in the hall's shop. Lockers there count, but without a working changing room at most half the changing penalty goes away.

## DR-042: Rooms are whatever the player's walls close off (ROOM-004)
- **Date:** 2026-12-08 · **Status:** accepted (built 2026-12-08).
- **Context:** the user: "instead of creating a rectangle room or door add option to place wall and this way user can design the shape of room on his own".
- **User's choices:** straight walls on the 1 m grid; walls only (no rectangle tool); on the plot and the hall floor; price per metre of wall + floor per m².
- **Decision:**
  - The layout stores **1 m wall segments** (`WallSegment`, each with its own build days and price paid). Rooms are **derived**: a flood fill over the cells after each change; a closed area of at least 2 m² is a room. On the plot the hall's wall is a fixed wall that closes rooms; on the hall floor the hall's outer walls are, and the biggest area (the hall itself) is never a room.
  - A `Room` keeps its id, plate, finish, paid amount and furniture across edits by **largest overlap** with the old rooms (split: the bigger part keeps it; merge: the bigger room's id). It has a cell mask; `Rect` is its bounding box, so the furniture grid, reachability and views keep working (cells outside the shape are blocked in the furniture grid).
  - A new closed area becomes a room only when the walls being built touch it. Gaps that an older save's rectangles happen to enclose stay open, so a ROOM-003 save migrates to exactly the same rooms and openings. (Found in Play Mode: the user's save had a 9 m² gap that turned into an extra room and dropped two openings facing it.)
  - Every change is a **dry-run plan** (`WallPlan`) the UI shows before confirming: cost, refunds, rooms added / gone, floor gained / lost, furniture sold, openings removed. Applying checks the layout version.
  - Rooms whose shape didn't change keep their `Room` object, so views and tools holding it stay valid; the UI re-finds its selected room by id each frame.
  - Openings need one of the player's walls (the plot's hall door uses the fixed hall wall). Corridor became a name plate, not a shell type.
  - **Save:** walls + a seed cell per room (`freeWalls`); older rectangle saves become their walls on load.
- **Trade-offs:** walls are drawn one straight run at a time (an L room takes 4–6 runs). Split/merge identity can surprise a player; the bar says what will happen before confirming. Removing the rectangle tool means the old Resize / Move are gone (take walls down and draw new ones instead).

## DR-043: Walls anywhere, any door on any wall; blocking is the player's fault
- **Date:** 2026-12-08 · **Status:** accepted (built 2026-12-08).
- **Context:** the user: "walls should be able to build anywhere. currently its not allowing me where the door is. if user blocks the way then its user fault and his earning will be gone because user didnt build the club right. and let all doors be built on wall."
- **Decision:**
  - Walls are no longer refused in front of doors or across a table's play space. Only equipment footprints and fixed blocks stop a wall or a room floor on the hall floor.
  - Any opening kind goes on any player wall with a room on at least one side. What a door does follows from its position (`LeadsToHall`, `LeadsOutside`), not its kind: a 1 m door onto the street works as a street door, for example.
  - A door with furniture in its clear zone, or something in front of it in the hall, is **blocked** (`RoomLayout.IsBlocked`). It stays but doesn't count for reachability, so rooms behind it stop working.
  - A table with no space left gives 0 capacity (`FacilityState.CapacityOf`), is left out of the quality and condition averages, and is skipped by the people.
  - The status cache also keys on `FacilityState.HallStamp` (bumped by hall item and room changes), so a bench put in front of a door updates the room's status.
- **Trade-offs:** the game no longer protects the player from a bad layout; the room status, the red zone and the capacity drop are the feedback. Kind-specific prices stay (a hall door still costs $600), even though the position decides what it does.

## DR-044: Room purposes have real effects; people visit furnished rooms (ROOM-006)
- **Date:** 2026-12-08 · **Status:** accepted (built 2026-12-08).
- **Context:** the user asked what makes people enter a room, and for rooms labelled e.g. café or gym to be understood by the game. They picked café, gym, physio room, office + storage and showers, and "spend per guest" for café money.
- **Decision:**
  - The name plate stays the label. Each purpose needs one required furniture item, and its capacity comes from furniture (`RoomTypeDef`: required role, capacity role, unit name). The room bar says what's missing ("Needs a café counter").
  - Effects, all tunable in `RoomSettings`: café guests = min(seats × 6, 30 % of members + visitors), $4 each, $1 a seat upkeep, +5 happiness; gym +2 % training per machine (max +10 %); physio +1 match bonus per bed (max +2); office +1 coach morale a day and half the loss while lent; storage wear × 0.9; showers up to +8 happiness by the share of members × 15 % covered. Plot and hall-floor rooms count together.
  - **Showers are a bonus, not a penalty** (the plan said penalty): existing saves have no shower room and would lose happiness the moment they load. Lockers keep their penalty.
  - People are visual only: `RoomsView.Furnish` marks spots on furniture in working rooms, and `ClubLifeDirector` sends members, visitors, squad and coaches there by chance (`RoomVisitSettings`). Money and effects come from the simulation, not from who walked in.
  - The furniture is placeholder boxes (`Editor/RoomPlaceholderItems.cs`) until Codex delivers ART-007.
- **Trade-offs:** a café can earn ~$240 a day when full, kept below a busy hall's table income; to be tuned after the user plays. Visits don't feed back into the numbers (simpler, and the numbers stay the same at any frame rate).

## DR-045: Everything is bought in the SHOP; EDIT HALL only changes what is there
- **Date:** 2026-12-09 · **Status:** accepted (built 2026-12-09; Play Mode checked by script).
- **Context:** the user picked a room item in SHOP → Club items and pointed it into a room. It said "Doesn't fit inside the hall", because that shop only placed on the hall floor. Room furniture was bought in a second place (EDIT HALL → ROOMS → Furniture). The user: "edit hall only edits the hall like making walls, floors… moving the furniture… buying any equipment it should come from shop… add a shop link from edit hall".
- **Decision:**
  - **SHOP sells everything,** including every room item (tab "Room furniture"). A picked room item goes where you point:
    - inside a room (plot or hall floor), on the room's grid (the rooms editor's placer, `RoomsUI.Shop.cs`, without its panels);
    - on the open hall floor (build mode), if the item may stand there (`RoomSettings.FitsHallFloor`).
    - One owner a frame: `RoomsUI.ShopOwnsPointer()`; `BuildModeController.PointerElsewhere` hides its ghost meanwhile. `FacilityState.CanBuyRoomItem` locks the cards (level, money).
  - **EDIT HALL** moves, turns, sells and repaints. ROOMS → Furniture lists the room's items and has **Buy furniture for this room**, which opens the shop with what the room needs first. The SHOP button shows in both EDIT HALL views. After buying (or Cancel), the game goes back to the EDIT HALL view and room it came from.
  - The name plate's "Next: buy a café counter" opens the shop for that room.
  - In ROOMS, a tap on furniture in any room selects it from any tool (user, after trying it), switching to the Furniture tool with Move / Rotate / Sell.
  - **Walls, doors, windows and floors still cost money in ROOMS:** they are building work, not shop items.
- **Trade-offs:** two placers share the pointer during a room-item purchase. On touch, the owner follows where the finger last was down. The hall ghost and the room ghost rotate separately.

## DR-046: Every site gets a building plot; the fixed entrance block goes (ROOM-001 step 4)
- **Date:** 2026-12-09 · **Status:** accepted (Claude; the user asked for step 4).
- **Context:** only the first hall had a plot. The 10 locality sites had a fixed entrance block (reception + changing room baked into the scene), so rooms couldn't be built there and had no effect.
- **Decision:**
  - **Plot:** west of the hall's façade, as deep as the hall, 12 / 14 / 16 m wide (Small / Medium / Large; the first hall's is 16 m). The hall's wall runs its whole east edge; the starter hall door is mid-wall, where the old door was.
  - **Starter rooms:** reception + changing room along the hall wall (6 m deep, 7 m in Large halls), furnished as in the first hall.
  - **Building:** the Site builder drops the entrance block, the hall's west wall and the west façade panels. `RoomsView` builds the hall wall with the player's hall doors in the site's own wall, dado, façade and roof materials. The landscape's street front moves out to the plot's edge, the plot is paved, and a ground collider makes it walkable. The entrance canopy now comes with the street door. Light probes cover the plot.
  - **No fixed blocked patch** inside the old hall door (as in the first hall since ROOM-003): the floor in front of each hall door is kept free as doors change. A fixed patch counted as "something in front of the door" and blocked it.
  - **Catalog:** each site stores its plot and the plot's link to the hall grid (`roomPlotHallShift`); a new site hall gets the plot, the starter rooms and the hall floor for rooms.
  - **Saves:** no version bump. A site hall saved without rooms keeps the starter rooms it is created with on load.
- **Why:** same building game in every hall; the size of the plot grows with the hall.
- **Trade-offs:**
  - plots are rectangles beside the hall only (no L-shaped land);
  - landscapes moved west by 6–9 m, checked by eye in Play Mode, not on a phone;
  - the rooms are built at runtime, so they get light from probes only, not from lightmaps (as in the first hall).

## DR-047: The market offers only the designed halls, each once
- **Date:** 2026-12-09 · **Status:** accepted (the user: "only offer halls that are unique. if we have currently 4 halls designed then show only to user buy from these 4 halls").
- **Context:** the market listed one hall per locality and size every 30 days with no limit. The player could own several halls of the same site, which looked the same apart from the sign text. Listings had random names.
- **Decision:**
  - **One designed site = one hall.** Each site (locality + size) has a fixed, unique name (`LocalityDefinition.hallNames`, e.g. "Millbrook Drill Hall"). It is listed only while the club neither owns nor rents a hall there (`ClubSimulation.HasHallAt`).
  - **Prices** still change every 30 days. A sold hall, or a rental that ends, puts its site back on the market at once (`RelistSite`).
  - **Old saves** are tidied on load (`TidyListings`): owned or duplicate listings go, names are fixed, missing unowned sites are listed. Halls the player already owns twice stay and keep working; their saved names stay.
  - The listing's size is now saved (it was lost on load: KI-072).
- **Every site looks different (Phase 3, 2026-12-09):** the two halls of a locality no longer share a building or surroundings. Each site has its own theme (five new ones: Willow Green chapel hall, Millbrook drill hall, Kingsmead sports arena, Ashford university sports hall, Central tram shed; they reuse the ART-006 textures with their own tints, roofs and window rhythm) and its own landscape. New layouts: a chapel and village green with a pond; a market square by a railway; a retail park on a dual carriageway; playing fields with a running track; a tram street with a viaduct and a canal.
- **Trade-offs:** at most 10 halls besides the first one, until more sites are designed. A new site is a builder run plus a name in the region data. The new themes borrow existing textures (an ART-008 Codex task could give them their own).

## DR-048: Rooms on every free side of the hall; hall windows give way to rooms
- **Date:** 2026-12-09 · **Status:** accepted (the user: "we are able to build the room around all sides of the hall"; "when in design there is another hall then the building of new rooms should be available on other sides and not on this side"; windows: "Windows give way").
- **Decision:**
  - **A plot on each side of the hall that no other building touches.** The west / street plot stays as it is (`FacilityState.Rooms`). The east, south and north plots are extra room layouts (`FacilityState.SidePlots`, `RoomPlot.side`), each with its own id range: west 0, hall floor 10000, east 20000, south 30000, north 40000. They start empty; the starter rooms stay on the street side.
  - **The sites:** all four sides (east 8 / 10 / 12 m, south and north 6 m, 8 m in Large halls); every hall wall is built at runtime there. The landscape moved out past the plots, which are paved.
  - **The first hall:** east (12 × 14 m) and south (22 × 5 m) plots. The north is closed by the badminton wing. The paving runs over both plots, and the trees in front of the south plot went.
  - **Hall walls towards a plot are built at runtime** (`RoomsView.BuildHallWall`, per side), with the player's hall doors in them. Their windows (`RoomsView.hallWallOpenings`) **give way to plain wall wherever a room stands against them**; the rest stay glazed. Vent grilles stay baked. The first hall's baked south and east walls are taken out by `Trainoro → Rooms → Open Side Plots At The First Hall (DR-048)`.
  - **One club across its plots:** a reception may be on any plot; the warnings (no hall door, no entrance) count every plot. The floor in front of each hall door is kept free on its own wall. People's NavMesh covers every plot.
  - **Saves:** an optional `sidePlots` list (no version bump); older saves get empty side plots.
- **Trade-offs:**
  - side plots are rectangles along one hall wall; corners between two plots stay paved;
  - the runtime hall walls get light from probes, not lightmaps, so they can look a little different from the baked walls (checked by eye only).

## DR-049: Club items with real effects (ROOM-007)
- **Date:** 2026-12-09 · **Status:** accepted (the user: "add more assets like vending machines, furniture, computers, lcd screens etc… which will make this game more interesting to design"; answers: **real effects**; groups café & lounge, office & reception tech, gym & hall sport; no decor).
- **Decision:** 14 new room items. 9 new `RoomRole`s are appended (17–25); the gym machines and the filing cabinet reuse existing roles. Each item counts only where it belongs (`RoomSettings.ItemWorks`): in a **working** room of the right purpose and/or on the hall floor. Anywhere else the room gets a note ("Computer does nothing here: it works in an office"); the room still works. Caps stop spamming.
  - **Vending machine** (drinks, snacks): any working room or the hall floor. Buyers = min(15 per machine, 15 % of members + visitors) × $2, upkeep $1 a day. Booked in a new finance category **Shop & vending** (`FinanceCategory.Shop = 17`).
  - **Pro-shop rack:** reception or hall floor. min(8 per rack, 5 %) × $6, upkeep $2. Same category.
  - **Lounge sofa:** café, reception or hall floor. Members +1.5 happiness per sofa, up to 3 sofas. On the hall floor it is also a 3-seat lounge for waiting members.
  - **Water cooler:** anywhere. Members +1 per cooler, up to 2.
  - **Wall TV:** in a café. +10 % café guests (the share, not the seats) and +1 happiness.
  - **Computer:** in an office. Coaches' morale recovery × (1 + 0.25 per computer, up to 2).
  - **Info screen:** in a reception. +5 % visitors. **LED scoreboard** (hall floor or tournament hall since KI-099, one counts): +$8 a day **Sponsors** money and +3 % visitors. **Umpire chair** (hall floor or tournament hall since KI-099): +2 % visitors each, at most one per table (the match table counts). The visitor factors multiply visitor demand; the reception cap still applies.
  - **Treadmill, rowing machine, dumbbell rack:** gym machines (the existing +2 % training each, up to +10 %). **Filing cabinet:** a storage shelf.
  - All numbers are tunables in `RoomSettings` ("Club items (ROOM-007)"), balanced by feel and not yet play-tested over a season.
- **People:** they stop at vending machines, coolers and pro-shop racks ("Snack" spots, rooms and hall floor) and sit on sofas in rooms ("Lounge"). They run on the treadmill: a new "stand on" errand puts them on the belt. They row, use the dumbbells, and coaches sit at the computers (office spots). Purely visual.
- **Saves:** no format change. Items are saved like any room or hall item, and older finance days load with an empty Shop column.
- **Art:** placeholder boxes first (gameplay first); the real models are ART-010 (Codex).
- **Trade-offs:** wall items (TV, info screen) are not forced against a wall, the same as the notice board. The plan's sofa with a coffee table became a plain sofa, so the hall's waiting seats and the room seats need no walk-around.

## DR-050: Tycoon-style camera navigation (CAM-001)
- **Date:** 2026-12-10 · **Status:** accepted (the user: "not happy with camera navigation… plan a new way… easy to navigate both with mouse and also in mobile phones… research how tycoon apps normally do this"; answers: **classic PC tycoon mouse**, **free turn + tilt that follows zoom**, extras **glide after a flick, double-tap zoom, home button**; no edge scrolling).
- **Research:** PC tycoons (Two Point Hospital / Campus) keep the left button for selecting and building and move the camera with the right / middle buttons, WASD + Q/E and the scroll wheel. Mobile builders: one finger pans by grabbing the world, pinch zooms about the fingers, twist turns, tap selects; pan scaled by zoom; smooth hand-over between one and two fingers; inertia tuned per device.
- **Decision:**
  - **Mouse:** right-drag grabs the floor (the point under the cursor stays under it), middle-drag turns (sideways) and tilts (up/down), scroll zooms **towards the cursor**, double-click on the floor glides there and zooms in. WASD / arrows pan (speed scales with zoom), Q/E turn, Home key = home view. Right-click **without dragging** still cancels placing (`PointerInput.RightClicked`), so you can pan while holding a ghost.
  - **Touch:** one finger grabs the floor exactly (unless build mode claims it, as before); pinch zooms about the fingers and two-finger twist turns about them, the floor between them following; both fingers up/down tilt; a flick glides on and slows down; double-tap zooms in there.
  - **Tilt follows zoom:** 18° fully in (looking across the hall) to 50° fully out (looking down), plus the player's own tilt (±25°). The scene's start tilt is kept as the starting offset.
  - **Buttons** (right edge): + − zoom, turn 45° anticlockwise / clockwise (snaps to multiples of 45°), ⌂ back to the shown hall's start view (each site sets its own home).
  - A gesture belongs to what it started on: from UI it never moves the camera; from the world it goes on over UI. Fingers and drags move the view directly (no smoothing lag); buttons, double-tap and home glide.
  - The maths is plain C# in `CameraRigMath` (tested); `OrbitCameraController` keeps its public fields and `JumpTo` / `ZoomBy` for existing callers.
- **Trade-offs:** no edge scrolling (annoying in a window, not on phones). Laptops without a middle button turn with Q/E or the buttons. The double-tap also counts as a tap on a person under it (the person card opens and the camera zooms there). Speeds are tuned by feel and need the user's mouse / phone check.

## DR-051: Walk mode: third person as the club manager (CAM-002)
- **Date:** 2026-12-10 · **Status:** accepted (the user: "add a third person view… use current camera view and also possibility of roam around the game like a third person game like GTA"; answers: **club + grounds**, **you, the club manager**, **virtual stick + drag to look** on the phone, actions **walk, run, look, talk to members, act as a coach, act as staff to fix something**).
- **Decision:** three steps, each checked before the next:
  - **CAM-002, walk mode:**
    - A walking-figure button on top of the right-edge camera column (and the **V** key) switches between the tycoon camera and walk mode.
    - The manager is the first member body in its **street clothes**, with no bat. It reuses `Person`, its animator and footsteps, and moves with `NavMeshAgent.Move` on the people's NavMesh (hall, side rooms and their open plot ground, entrance), so walls, rooms and equipment stop it. It is not saved.
    - **PC:** WASD / arrows walk relative to the camera, Shift runs, hold the right (or middle) mouse button to look, scroll for camera distance.
    - **Phone:** a stick appears where the left thumb lands, a finger dragged elsewhere looks round, and a RUN toggle replaces the zoom / turn / home buttons.
    - **Follow camera:** over the right shoulder, 3.2 m behind (1.5–6 m), pitch −15° to 55°. A sphere cast pulls it in front of walls. The façade cut-away follows the manager (it reads the tycoon camera's focus), so roofs open when inside.
    - Opening the shop, EDIT HALL, ROOMS or another hall goes back to the tycoon camera, which glides out from where the walk camera was.
  - **CAM-003:** talk to members. **CAM-004:** coach a table, and fix worn equipment. Both need simulation hooks and balance values, decided then.
- **Trade-offs:**
  - Walk 1.4 m/s, run 2.6 m/s: the walk clip is sped up for running (no run animation yet), and that is its limit before the feet slide.
  - The manager walks through other people (`Move` does no avoidance), though they step round the manager.
  - "Grounds" are the walkable plot ground round the hall. The street and pavements beyond have no colliders and are not walkable.
  - Game time keeps running while walking.

## DR-052: Talking to people in walk mode (CAM-003)
- **Date:** 2026-12-10 · **Status:** accepted; **its effect was changed by DR-053** (a fading manager boost replaces the per-day chat bonus). It follows DR-051: the user asked for "talk to members" in walk mode, and said "looks good" to CAM-002.
- **Decision:**
  - When someone is within 2.2 m in front of the manager, a **TALK** button appears with their name (**E** on PC).
  - Talking turns the manager to them (Talk animation, 2.5 s). If they are standing about, they turn to the manager. Their mood card opens (the same card as tapping them in the tycoon view: reason and fix), and a toast says what happened.
  - **Effect:** happiness is club-wide in the simulation, not per member, so a chat lifts the **shown hall's member and visitor happiness targets** by **+0.5 for that day**. At most **6 chats a day** count (+3). Each person counts once per visit. Coaches and squad players can be talked to, but don't count. The bonus feeds the normal daily drift (25 % of the gap a day), so steady chatting nudges happiness up without replacing good facilities.
  - Tunables: `HappinessSettings.managerChatHappiness` and `managerChatMaxCounted`. The hall's chats today live in `FacilityState.ManagerChatsToday` and reset after each day.
- **Trade-offs:**
  - Not saved: a load mid-day drops that day's chats (a small loss, no exploit).
  - No reply choices yet; the planned *Reassure* reply was dropped, since the card already shows the reason and the fix.
  - Not shown as a row in the hall panel's happiness factors.

## DR-053: Repairing and coaching in walk mode; the manager boost (CAM-004)
- **Date:** 2026-12-10 · **Status:** accepted (the user: "go ahead with CAM-004"; DR-051 asked for "act as a coach, act as a staff to fix something").
- **Found while testing:** a game day is only **5 real seconds** (`GameBootstrap.secondsPerDay`). A per-day bonus (DR-052) lasted one 5-second day, and a 10-second coaching session ran past the day change and was lost.
- **Decision:**
  - **Manager boost (replaces DR-052's per-day chats):**
    - Talking to a member or visitor adds **+0.5** to the hall's member and visitor happiness targets; coaching a game adds **+1**. Each person counts once per visit.
    - The boost is capped at **+4** and **fades by 0.1 per game day**, so a full boost lasts about 40 days (about 3 minutes at 1×). Walking round now and then keeps it up.
    - It shows in the hall panel as "Manager (walk mode)". Not saved.
  - **COACH (C on PC):** shown within 3.2 m of a table with a game on. The manager stands there talking for **10 real seconds**. Walking away or the game ending cancels it without a bonus.
  - **FIX (F on PC):** shown within 1.2 m of equipment below **95 %** condition. After **3 seconds** of work (the locker animation), **+25 condition points for free**, up to 50 points per hall per day. The toast says what maintenance would have charged.
  - All tunables are in `HappinessSettings` (manager boost and coaching) and `MaintenanceSettings` (repairs).
- **Trade-offs:**
  - With paid maintenance ON (the default), equipment stays at 100 %, so there is rarely anything to fix. FIX matters when maintenance is off: the manager can then replace some of the bill by walking round. **Changed by DR-054:** paid maintenance is gone (hired maintenance staff instead), and the toast no longer mentions money.
  - Coaching gives the same boost at member and squad tables; there is no squad training effect.
  - Coaching keeps no per-day cap, because days are only a few seconds; the +4 cap and the fade limit it instead.

## DR-054: Maintenance staff replace paid maintenance (MAINT-001)
- **Date:** 2026-12-10 · **Status:** accepted. **Replaces DR-016's paid maintenance switch.** Asked by the user after CAM-004: FIX never showed, because maintenance ON kept everything at 100 %. The user: "There is never paid maintenance. there should be extra maintenance staff. that we see roaming around the hall and fix the things. and when they are busy with something then we can fix it ourselves as a manager or call the maintenance staff to fix it". The user chose a simple count per hall, and no staff in old saves.
- **Decision:**
  - **Hiring:** each hall has a **maintenance staff count** (0–5), set with − / + in the hall panel ("Maint. staff"). There are no names and no contracts.
  - **Cost:** each worker earns **$45 a day**. Wages are booked as *Maintenance* in the finance ledger ("{hall} maintenance staff"). The old per-point repair bill is gone.
  - **Repairs:** each worker repairs **12 condition points a day** (one full club table wears about 1 point a day). Every day the staff spend their points:
    - first on items the manager called them to,
    - then on the most worn items.
  - **Wear** is unchanged (ECO-001). With no staff, equipment just wears.
  - **Visible crew:** up to 3 workers in orange shirts (member bodies, no bat) walk to the worn items in repair order (below 97 %, or called), work there for 6 s (the locker animation) and wander when there is nothing to do. Worn items (below 85 %, or called) show a spanner marker: yellow when worn, red below 50 %, orange when called. The crew is presentation only; the repair happens at the day change.
  - **Walk mode:** FIX (F) is unchanged (+25 free, 50 a day). The toast no longer mentions money. A new **CALL STAFF (G)** button appears next to equipment below 95 % that isn't already called, when the hall has staff. It moves that item to the front of the queue.
  - **Saves:** a new `maintenanceStaff` field. The old `maintenance` switch is ignored, so **old saves start with no staff** (as the user chose) and their tables start wearing.
  - Tunables: `MaintenanceSettings.maxStaff`, `staffWagePerDay` and `staffRepairPerDay` (`repairCostPerPoint` and `catchUpPerDay` were removed).
- **Trade-offs:**
  - Existing saves lose their automatic upkeep. The hall panel shows "wearing" (no staff) or "too few" (staff repair less than the daily wear) until staff are hired.
  - Tests that simulate long runs (balance, crowding, pricing, locality) now hire staff, as a sensible player would.
  - With 5-second days, a table is often repaired before its worker arrives. The worker still goes there and works (it looks like that day's repair).
  - The call queue isn't saved. Workers aren't tappable and can't be talked to.
- **Fix after the user's test** ("i pressed G but i didnt see maintenance staff coming"):
  - **A call now sends a worker at once.** The nearest worker not already answering a call drops their job (idle workers first), walks to the item and works there. The marker stays orange until they finish, even if that day's repair already restored the item.
  - **Arrival:** a worker within 1 m of their spot counts as arrived. The manager who called usually stands on that spot.
  - **G with no staff** now says "This hall has no maintenance staff: hire some in the hall panel".

## DR-055: Staff repair furniture and machines; repairs look like work; talk to the staff (MAINT-002)
- **Date:** 2026-12-10 · **Status:** accepted. The user: "the staff should feel like he is fixing the stuff. The staff should also able to fix machines furniture etc. and i should also be able to talk to staff as well".
- **Decision:**
  - **Everything wears.** Before, only hall floor items (tables, separators…) wore.
    - Room furniture now wears 0.1 points a day (benches, lockers…).
    - Machines wear **0.4 a day**: vending machines, screens and TVs, computers, the water cooler, the scoreboard, gym machines, showers and the café counter.
    - Plants and door mats don't wear.
    - Tunables: `MaintenanceSettings.machineWearPerDay`, `IsMachine` and `NeverWears`.
  - **Broken:** a club item below **25 %** (`PlacedItem.BrokenBelow`) stops having its effect (`WorkingItems`) until it is repaired. For example, a broken vending machine sells nothing. Tables keep playing (they have the condition penalty instead).
  - The staff, the manager's FIX and CALL STAFF all cover room furniture and machines (`FacilityState.AllItems / RoomOfItem / BrokenItems`).
    - Room items are worked on from inside their room, so nobody repairs a wall TV from the street.
    - The manager reaches them only from inside the room.
  - **Room furniture condition is now saved.** Older saves load it as new.
  - **Repairs look like work:**
    - The worker puts a red toolbox down and holds a spanner (it replaces the bat in the hand).
    - They work 4–9 s at 1× (longer for more worn items), with the locker / hands-busy animation and a green progress bar over the item.
    - Ratchet sounds (new `Sfx.Tool`, a placeholder) play near the manager in walk mode or when the camera is close.
    - A called job ends with a toast: "Maya repaired the Wall TV".
  - **Talk to staff:** the workers have first names ("Maya · maintenance"). TALK (E) gets a reply: what they're on, how many jobs are waiting, whether they can't keep up ("We could use another pair of hands"), and how many machines are broken. An idle worker turns to the manager to talk.
- **Trade-offs:**
  - Broken only affects club items' effects (ROOM-007). Lockers, showers and seats still count for capacity, to keep this change contained.
  - The tool sound is a placeholder; a recorded one would be a Codex audio task.
  - There is no kneeling animation: the locker loop stands in for hands-on work.

## DR-056: Random breakdowns (MAINT-003)
- **Date:** 2026-12-10 · **Status:** accepted; the user confirmed on 2026-12-10 ("its fine") that breakdowns and the short upkeep stops (DR-057) stay as they are. The user: "i didnt had opportunity to test F or G. nothing should be broke". Read as: with staff, nothing ever got worn enough to fix. If the user meant items should never break, this is removed.
- **Decision:**
  - Each day, each hall has a **5 %** chance (`faultChancePerDay`) that one item breaks down to **15–45 %** (`faultCondition`).
  - The item is picked by weight: machines 3, tables 2, other items 0.5, plants and mats 0.
  - Rolled after the day's wear and repair, from a `SimRandom` seeded by the hall id and the day, so no random state is saved.
  - `FacilityState.Breakdown` raises a toast through `MaintenanceCrew.Notice`.
- **Trade-offs:** at 5-second days a hall gets about one breakdown every 100 s. One worker repairs it within a day or two.

## DR-057: Play stops while a table is repaired; cones; kneeling (MAINT-004)
- **Date:** 2026-12-10 · **Status:** accepted. The user: "player stops playing and then staff make it looks more real like he is really repairing something".
- **Decision:**
  - A table is **out of order** while broken, while a worker is working on it (or within 2.5 m of it on the way), or while the manager fixes it. Checked every 0.25 s (`ClubLifeDirector.UpdateOutOfOrder`).
  - Its pair moves to a free table (`FreeTable` skips out-of-order ones). A coached or squad session, or a pair with no free table, goes home.
  - Two procedural orange cones stand at opposite corners (`MaintenanceCrew.PlaceCones`).
  - **Kneeling** at low items: UAL1 `Fixing_Kneeling` (CC0, already imported) as the looping animator state `Fix`. Used for items under 1.3 m that are not on a wall (`MaintenanceCrew.KneelFor`). The manager's F uses it too.
- **Trade-offs:**
  - A worker visits a table from 97 %, so routine upkeep also stops play for 4–9 s. This is intended ("real life").
  - The pair that leaves is a visual only. The day's simulation numbers don't change (the wear and the condition penalty already cost the hall).
  - Machines and furniture show no cones: they have no players to move. The kneel animation shows the work there.
- **Addendum (MAINT-005, same day):** the user found the worker kneeling "a way back from the table". The repair spot was on the NavMesh, outside the table's whole play area. Now the worker steps in off the NavMesh to 0.42 m from the long edge, by a leg, and steps back out afterwards. Each tool click jolts the table (up to 1.2°). The manager's own F is unchanged: they work wherever they stand.

## DR-058: Equipment below 50 % is broken: out of use, and it costs happiness (MAINT-006)
- **Date:** 2026-12-10 · **Status:** accepted. The user: "if equipment is broken less then 50% then player dont use it and it effects the happiness".
- **Decision:**
  - `PlacedItem.BrokenBelow` is **50** for all equipment (was 25, and tables were exempt).
  - A broken table adds nothing to `Capacity`: fewer places, so court-time and overcrowding penalties follow on their own.
  - On top of that, a direct penalty, `Happiness.ApplyBroken`, on both targets: −5 per broken table (`brokenTablePenalty`), −2 per other broken item (`brokenItemPenalty`), capped at −20 (`brokenPenaltyMax`).
  - The worn-tables penalty (below 80 %) stays, so a broken table is counted twice: once for wear, once for being out of use.
- **Trade-offs:**
  - A hall with no staff now loses its tables entirely after about 50 days of full use (1 point a day). Staff are needed, which is the intent of MAINT-001.
  - Old saves with tables already near 0 % (two of the user's site halls) have no places until staff repair them. With 5 staff, 6 tables at 0 % are back in about a week.

## DR-059: Tournament hall: home matches with tickets, home advantage, hosted tournaments (ROOM-001 step 6)
- **Date:** 2026-12-11 · **Status:** accepted (the user said "ok" to the proposal in `Feature_Rooms.md` → "Tournament hall").
- **Decision:**
  - A room purpose `TournamentHall`. It needs a competition table, at least 4 court barriers (`RoomSettings.tournamentMinBarriers`) and a spectator stand (15 seats each, the room's capacity). Minimum 8 × 12 m, one per hall, 5 m walls.
  - Its furniture (stand, barrier, scorer's table, team bench, podium, competition table) only works in a tournament hall and is not sold for the hall floor.
  - **Club-wide:** the hall with the most seats is the club's venue (`Club.SetVenue`, refreshed every day before the league plays).
  - **Home matches:** +3 team strength (`venueHomeBonus`), +1 more with a scorer's table in it and an umpire chair on the hall floor or in the tournament hall (`venueOfficialsBonus`). Spectators = min(seats, division demand × (0.5 + reputation / 100)). They pay the division's ticket price (`LeagueSettings.ticketPrice` / `spectatorDemand`), booked as the new finance category `Tickets` (18).
  - **Hosted tournaments:** with a venue, every club tournament is hosted. That books the division's fee (`hostingFee`) plus 2 days of tickets at 1.5 × the crowd.
  - **Reputation:** +0.2 target points per home win and +1 per hosted tournament, added for the season (`League.SeasonVenuePoints`, saved as `venuePoints`, reset each season).
  - **Trophy cabinet:** in a working tournament hall it adds +1 to the member and visitor targets (`trophyHappiness`).
- **Trade-offs:** spectators and players are not yet shown on match days (later step). The per-division arrays live on `LeagueSettings`, so an existing settings asset picks up the code defaults.

## DR-060: Ready-made rooms (ROOM-008)
- **Date:** 2026-12-11 · **Status:** accepted (user approved the plan)
- **Decision:** the player can place a whole furnished room in one go. Templates are code defaults on `RoomSettings.Templates` (`RoomTemplate.Defaults()`): tournament hall 8 × 12 m (hand-placed layout), gym 6 × 5, café 6 × 5, changing 5 × 4, showers 4 × 3, physio 4 × 4, office 4 × 3, storage 3 × 3, and empty 4 × 4 / 6 × 5 / 8 × 12 m.
  - **Build:** `RoomTemplates.TryBuild` uses the normal rules and prices: walls (`PlanWalls` over the 4 sides), name plate, floor, a way in (a hall door on a side facing the hall or open hall floor, else a door to a reached room; a door blocked by hall equipment is refunded), then the furniture (hints turned with the room, else the nearest free spot).
  - **All or nothing:** if any step fails, the layout and the money are put back.
  - **Undo:** the build is one undo step (`FacilityState.BeginBatch/EndBatch`; the history doesn't flush mid-build).
  - **Price:** the bar shows the real total (walls already standing cost nothing); the cards show a list price (4 new walls).
  - **Reception:** not a template. It needs a street door on an outside wall, so it stays hand-built.
  - **No door fits:** the room is still built and the toast says to add a door.
- **UI:** "Ready-made rooms" cards in ROOMS → Walls; SHOP tab "Ready-made rooms" (rooms with a purpose) opens ROOMS with the outline on a free spot (a side on the hall first).
- **Pictures:** rendered in the editor from the simulation's own layout into `Resources/RoomTemplates/` (loaded by id). No Codex work needed.
- **Trade-offs:** one standard size per room type (draw walls for other shapes). The layouts are code defaults, not an asset.

## DR-061: Home matches in the tournament hall are shown as a 4-day event (MATCH-001)
- **Date:** 2026-12-15 · **Status:** accepted (user chose "4-day event" and "spectators + players")
- **Decision:**
  - A game day is 5 s at 1×, too short to show a match. A home league match at the club's venue (`ClubSimulation.Venue`, the hall with the most tournament-hall seats) is shown from the day before the match day (crowd arrives) over the match day and the 2 days after it (`MatchDayModel`: arrive 1 day, play 3 days, leave ½ day). About 17 s at 1×, about 4 s at 4×.
  - The games are revealed evenly over the play (last one at 90 %); the order is the real one (`MatchResult.Games`, not saved; a loaded result gets an even spread with the winner taking the last game).
  - The result toast for such a match waits until the day after the play (`ClubUI`), so the show isn't spoiled. Money and the table are booked on the match day as before.
  - Spectators: min(the match's ticket count, reachable stand seats, `maxSpectatorsShown` 30). Home player 1 vs the visitors' player 1 rally at the competition table; the other 2 + 2 sit on team bench seats if any can be reached.
  - Crowd: part of it claps after every rally, cheers after a home game, claps politely after an away game; murmur loop, applause and cheer (AUD-005) only while a spectator, match player or the match is tapped (DR-029).
  - Match-day people appear 7 m before their seat along the walk from the entrance and leave the same way, because the whole building can't be crossed in a game day.
- **Trade-offs:** Back-row spectators pop up onto their seat. Hosted tournaments are not shown yet.
- **Addendum 2026-12-16 (MATCH-003, user: "show hosted tournaments in the tournament hall"):** a hosted tournament is shown the same way: arrive the day before, play days D..D+3, leave. The bracket is recorded (`TournamentResult.Rounds`, not saved; after a load only the next tournament is shown). One round is revealed per quarter of the play; the table shows that round's featured game (our player's while any is still in, else the first), with names and shirts swapped (squad shirt for us, visitor shirt for others). Board: "<club> Open / Tournament tomorrow" → "<round> · <club> Open / A (club) v B (club)" → "Winner: … / club · runner-up …". The crowd cheers when our player wins the featured game, otherwise applauds; bigger for the final. Crowd size = the expected spectators for one day (`Spectators(club, hostedTournamentCrowd)`), capped by seats and 30. The tournament toast waits until the play is over. When a home league match and a hosted tournament overlap, the league match is shown.
- **Addendum 2026-12-16 (MATCH-004, user: "add players swapping between games"):** every match player is their own figure. League match: game k = home k/3 v away k%3; the two of game k walk to the table, the one going off walks back to the team bench (free seat, else standing in a row in front of it, or beside the court without a bench); the next game's players stand ready beside the table's ends on the bench side. Tournament: the featured players come to the table, players knocked out walk home, a player not yet in the hall appears 3 m from the table; the next round's featured players stand ready; a player who stays on keeps their end. Match players jog (`matchPlayerHurry` 2× walking speed) and keep pace with the game speed, because a league game lasts about 2 s at 1×. Measured in Play Mode on the user's save at 1×: both players at the table 49 % of a league match's play time (17 % at walking speed), 89 % of a tournament's.

## DR-062: A game day lasts 15 s at 1× (was 5 s); matches play 5 days; waiting players sit
- **Date:** 2026-12-16 · **Status:** accepted (user: "overall make the day changing slow. its already really fast. money paying should be the same as before for each day"; on MATCH-004: changing players "feels like a chaos", "increase the match play time", waiting players "should stand a bit far away maybe they also sit somewhere in spectator benches", players with no seat make the tournament worse)
- **Decision:**
  - `GameBootstrap.secondsPerDay` 5 → **15** (scene and default). Everything that earns or costs money is counted per game day (fees, visitors, café, shop, wages, upkeep, breakdowns, tickets), so money per day is unchanged; only real time per day is 3× longer. People in the hall run on real seconds and look the same. 4× speed is now about the old 1×.
  - Match show (DR-061): `MatchDayModel.PlayDays` 3 → **5** (arrive 1 + play 5 + leave ½ still ends before the next round's crowd arrives, rounds being 7 days apart; a test checks this). A home match plays over 75 s at 1× (about 9.6 s a game); a hosted tournament about 17 s a round. The result toast comes 5 days after the match day.
  - Waiting match players always sit: stand seats nearest the team bench are kept for them (up to 6 waiting players: with a 3-seat bench, 3 stand seats; spectators never take them and the shown crowd is capped by the remaining seats). The standing row in front of the bench is only a fallback.
  - **Revised 2026-12-16 (user: the next player standing beside the table "is wrong. people should come only after the match is over", and "both teams players should be changed"):** the shown game order is the usual 3-player team order A-X, B-Y, C-Z, B-X, A-Z, C-Y, B-Z, C-X, A-Y, so both players change after every game (`MatchDayModel.Pairing`; the simulated games don't depend on it). Nobody waits at the court: when a game ends both players walk back to their seats and the next two walk from theirs to the table; play starts when both are there. Our players sit on the team bench, visitors in the stand seats nearest the court kept for them. Tournament: the featured players come when the round starts (a winner who plays the next featured game stays at the table); players not in the hall yet appear 3 m from the table. Walking at 1.2× (was a 2× jog), times the game speed; people's acceleration scales with their walking speed (unchanged at 1×).
- **Measured** (Play Mode on the user's save, restored after each run; game seconds): with the revised rule, debug home match at 2×: both players at the table 71 % of the play (33.0 of 46.6 s), a change about 1.6–2 s (about 3–4 s at 1×), off-table players seated or walking the whole time (0 s standing); debug tournament at 2×: 79 % (36.4 of 46.4 s), 0 s standing. (Before the revision, with players waiting at the court's edge: 76 % at 1× over 3 games, 59–62 % at 2×.)
- **Trade-offs:** a season, a tournament cycle and the day bar take 3× longer in real time; the manager's walk-mode boost (DR-053, fades per day) lasts 3× longer in real time; 3 stand seats less for paying spectators to fill on screen (tickets are simulated, not affected).

## DR-063: One furniture catalogue: every item goes anywhere, each item is sold once (BUILD-010)
- **Date:** 2026-12-16 · **Status:** accepted (user: "why separators are different in shop and in edit hall? make the furniture same for everything. its upto user to be artistic… dont duplciate furniture in different sectiosn", after separators could not be placed in the new tournament hall, KI-097; choices: tables in rooms let members train there; duplicate pairs become one item with both looks)
- **Decision:**
  - **Anywhere:** every item can go on the open hall floor and in any room. Exceptions: wall items (TV, boards) need a room's wall, and court add-ons go on a table. `RoomSettings.FitsHallFloor`, `FacilityState.CanBuy / CanBuyRoomItem / CanPlaceRoomItem` and `RoomLayout.CheckItem` no longer ask whether an item is a "room item". Where an item has its *effect* is unchanged (`RoomSettings.ItemWorks`), and the shop card says so ("works in: café, reception, hall floor").
  - **Shop tabs by what an item is** (`ShopCatalog.Groups`): Tables · Barriers · Seating · Match day · Sport & gym · Café & shop · Club rooms · Decor & screens · Court add-ons, plus Ready-made rooms. There is one card per item. Its colours are swatches on the card (before, there was one card per colour).
  - **One card, two looks** (`ShopCatalog.Families`): Barrier (Separator / Court barrier), Competition table (Classic / Tournament), Scorer's table (Desk / Table), Bench (Spectator bench / Team bench), Lounge seating (Waiting lounge / Sofa).
    - Both looks keep their own ids, sizes, prices and models, so saves are unchanged.
    - Both get the data they share (`ShopCatalog.ApplyShared`, applied by the builders and by Trainoro → Sync Equipment Catalogue). Both barriers are separators that count as court barriers; both competition tables are real tables (play zones, quality 1.25) that host matches; both benches seat waiting members and teams.
  - **Tables in rooms train members:** a built, reachable room other than a tournament hall (whose table is the match table) is a *training room*.
    - Its tables count for tables, capacity, quality, court training, condition and happiness (`FacilityState.TrainingGrids / TrainingTables`). Its seats count as waiting places.
    - People play there (`ClubLifeDirector` slots keyed per room).
    - Add-ons fit such tables, are saved, and are sold with the table.
    - A room with a table needs no name plate and is titled "Training room".
  - **One lookup:** the equipment catalogue asset holds all 49 items, and `RoomSettings.FindItem` falls back to it, so a hall item saved in a room loads.
  - **Loading:** an item that only collides with a play zone (an old tournament hall whose competition table now has a play zone) is kept on load. The table then has no play space until there is room.
- **Not done:** repainting a table already standing in a room (its colour is chosen when buying); selling a single add-on off a room table (it is sold with the table); separator joints between separators in rooms; wear look on room items (as before).

## DR-064: Match day: games end only after they were played; the crowd is heard without tapping (KI-102)
- **Date:** 2026-12-16 · **Status:** accepted (user: "i played the game but didnt heard the spectators sound", "sometimes the player dont even play a single ball and players get changed")
- **Decision:**
  - **Crowd sound (exception to DR-029):** the murmur, applause and cheers play whenever the hall holding the tournament hall is shown, not only while the match is tapped. The mixer fades them with the camera's distance like every world sound (full up to 25 m).
  - **Games end after a point:** the clock still says how many games are due (`MatchDayModel.GamesShown`), but the game at the table ends only after at least `minPointsPerGame` (1) points were played in it. When play time is over the board jumps to the final, which matches the result toast.
  - **Match rallies are 1–5 hits** (training rallies stay 5–16), so a point takes about 5 s.
  - **Safety net:** a player still not at the table 12 s after being sent there (blocked, held up) is put at their end.
  - **DR-062's rule stays:** nobody waits at the court. Both players change after every game and walk from their seats.
- **Measured** (Play Mode on the user's save, 1×, game seconds): walks to the table 6.6–9 s, a game about 13–16 s, so **5 of 7 games** were played before the final (games due about every 10–13 s). At 4×: 4 of 8.
- **Trade-off / options for the user:** with walks from the seats, not every game fits the 5 play days. To show all of them: faster walking (`matchPlayerHurry`), more play days (limited by the 7-day round), or fewer games shown.


## DR-065: Training is planned from the Trainoro app; faults are real and coaches fix them (TECH-001…006)
- **Date:** 2026-12-16 · **Status:** accepted (user: "players are playing same type of serves and shots… take the mechanics physics and everything from our trainoro app… coach should be able to see that and… tell the players how to correct it… coaches could also go and show them"; plan approved; choices: own play = read, choose, time; real effects; phase 1 = variety + coaches; new clips = Codex handoff ANIM-005)
- **Decision:**
  - **The app is the source of truth:** drills, serves, receives, skill checks and cues are exported from the app's Dart catalogs (`export_coaching_catalog.py`, read only). Ball physics is a 1:1 port. Nothing about technique is invented in the game.
  - **Every visit is planned** (warm-up, drill, serve & receive, game) by need, neglect and level (`SessionPlanner`). Every ball is planned by stroke, spin, landing and outcome (`RallyPlanner`). Rallies are no longer random drive / backhand / smash.
  - **Faults have real effects:** squad players' faults are saved, slow their training (× 1 − 0.12 × total strength, floor 0.7) and raise their error rate × 1.5 on the strokes they affect. Members get a fault for one visit only.
  - **Coaches fix them:** in the hall, a coach observes → diagnoses (evidence ≥ 4) → explains → demonstrates in the player's place → watches 8 practice strokes → result (−0.5 fixed / −0.2 better). In the day simulation, the player's own coach wears the strongest fault down (0.01 × stars × morale per day). Without that, the sponsor balance test (`Balance_CoachSpending_WinsSponsorsAndMoney`) showed coached clubs falling behind.
- **Save:** no version bump. Faults and recent drills are new fields on `PlayerSaveData` with a `faultsRolled` flag; an old save rolls faults once on load (instead of the planned v10 → v11 migration).
- **Numbers changed from the plan:** good-receive chance 70 / 85 / 95 % (plan: 55 / 75 / 90). At the planned values the advanced players misread too many serves to look like advanced players. A lesson may start until 4 s before the visit ends and keeps the visit open while it runs (members visit ~60 s).
- **Trade-offs:** until ANIM-005 is integrated (TECH-004), most new strokes play the nearest existing clip, so the variety shows in ball placement, length, spin arcs and errors more than in the body. Members' faults are rolled per visit, so the same member can show a different habit next time.

## DR-066
**Hall staff (SYS-002): four jobs, named people with stars, all effects are bonuses** · 2026-12-18 · user choice + Claude
- **User:**
  - all four jobs (receptionist, cleaner, café staff, physio);
  - each hire is a named person with 1–5 stars and a matching wage, picked from candidates on CLUB → Staff.
- **Per hall:** staff work in one hall (the hall on screen when hired). Each job needs its room working in that hall; cleaners work anywhere. Limits per hall: reception 2, cleaners 4, café 2, physio 2. Candidates: 2 per job, new with the coaches every 7 days. The best stars on offer follow the coach rule (reputation).
- **Effects** (stars summed per job in the hall, each capped):
  - **receptionist:** visitors +4 % per star (max +30 %) and new members +3 % per star (max +25 %), at a working reception;
  - **café staff:** café guests +8 % per star (max +60 %);
  - **physio:** squad training +3 % per star (max +20 %) and the physio room's league-match bonus +15 % per star (max +75 %);
  - **cleaner:** each star keeps 12 visits a day clean; the members' target gets +6 × the share of the day's visits (members + visitors) covered.
- **Cleaning is a bonus, not a penalty (Claude).** Making an uncleaned hall cost happiness would have lowered every existing hall the moment the feature arrived, which breaks the promise "with none hired, nothing changes". A busy hall needs more or better cleaners for the full bonus.
- **Money:**
  - wages are $10–20 base + $5–10 per star a day, paid daily as "Hall staff wages";
  - signing fee 3 days' wage, severance 2 days';
  - staff leave with a sold or closed hall.
- **Save:** no version bump. There are new `staff` / `staffCandidates` lists on the club. An older save gets a market at once, drawn from its own random stream so the club's sequence is untouched.
- **Visible staff in the hall** need CHAR-008 (Codex: bodies, work loops, mop + bucket).

## DR-067
**Equipment durability (SYS-003): durability per item, ageing, replacing, balls and nets used up** · 2026-12-20 · user choice + Claude
- **User:** all three options: quality + ageing, consumables (balls + nets), visible wear (Codex, ART-020).
- **Durability:** each item has `durability` (wear per day ÷ it, life × it). Tables: mini 0.8, club 1.0, training 1.2, competition 1.5; everything else 1.
- **Ageing:**
  - each item has a life in days: tables 300, machines 250, other furniture 400, times its durability (game day ≈ 15 s);
  - for the first half of its life nothing changes;
  - after that, the most a repair can reach falls linearly to 40 % at the end of its life;
  - below 50 % it is **worn out**: broken for good until it is replaced.
- **Replace** (EDIT HALL → select the item, or REPLACE (F) in walk mode on a worn-out item): a new one in the same place, condition 100, age 0. It costs the price less the sell refund, so it is never dearer than selling and buying again. Booked as Maintenance, so it stays out of EDIT HALL undo.
- **Balls:**
  - a full table uses 2 a day (an idle table its idle share, mini tables half);
  - a hall starts with 72 balls and 2 spare nets;
  - a box of 72 costs $60;
  - with no balls left, nobody plays in that hall.
- **Nets:**
  - a net lasts 40 days at full use (÷ durability), then a spare from stock is fitted;
  - without a spare that table gives no places and counts as broken;
  - a net costs $15.
- **Auto-buy** is on by default, per hall and saved. It buys a box when fewer than 24 balls are left, and nets for tables that need one, as long as the money is there. A typical 6-table hall spends about $10 a day (*estimated*).
- **Save:** no version bump. New item fields `age` / `net`, new hall fields `balls` / `nets` / `manualRestock`. An older save starts with every item new (age 0), the starting stock and auto-buy on, so nothing breaks the moment the feature arrives.

## DR-068
**Membership types and per-type satisfaction (SYS-001)** · 2026-12-20 · user choice + Claude
- **User:** one base fee with fixed ratios; types with their own happiness, and people in the hall show their type and its wish.
- **Types and fees:** casual pays 70 % of the member fee, regular 100 %, competitive 150 % (rounded). Member income = Σ type count × type fee.
- **What each type cares about** (offsets on the hall's member target, `Membership.Target`):
  - casual: price +50 %, café / showers / lounge / cleaning +50 %, shrugs off 40 % of worn-table, broken and court-time penalties, values coaching half;
  - competitive: price −50 %, comfort −50 %, those penalties +50 %, coaching ×2, −8 with no club coach;
  - regular: the hall's target unchanged. Regulars use `MemberHappiness`, so a hall of regulars behaves exactly as before.
- **Daily:** each type drifts to its own target and leaves by its own happiness. Price churn is weighted (casual ×1.5, competitive ×0.5). Joins split 45 / 40 / 15 % × each type's appeal (its happiness). Visitors who sign up start casual.
- **Upgrades:** happy (≥ 70) casual members become regulars at 2 % a day; happy regulars turn competitive at 1 % a day, only with a club coach.
- **Removals** (tables sold, admission lowered) trim every type evenly.
- **People:** members in the hall draw a type from the hall's mix (staff and match players have none). The card says "Casual member · Name"; a casual or competitive member's own wish (price, café; coach, worn tables, table time) competes with their other reasons; walk-mode chat adds "Casual member: …".
- **Hall panel:** the Members bar shows the type-weighted happiness; under it each type's count and happiness, then the three fees.
- **Save:** casual / competitive counts and happiness; older saves are all regular (income unchanged on load).
- Tuning lives in `HappinessSettings.membership` (`MembershipSettings`).

## DR-069
**Club rating limits how many members join (HAP-007)** · 2026-12-20 · user request + Claude
- **User:** a club with everything it needs (tables, furniture, staff…) rates 100 % and fills to its admission limit; missing facilities keep members fewer; always hint what would bring members.
- **Rating 0–100 %**, measured for a full house (the admission limit), weighted points: table space 15, club coaches 15 (coverage of a full house), separators 10, benches & ball baskets 10, equipment condition 10 (80 % up full, 50 % nothing, halved with a broken table), cleaners 10, lounge (sofa, water cooler) 5; with rooms also changing room / lockers 10, showers 5, café 5, reception staff 5 (half for an empty reception). Halls without rooms: the rest scales to 100 %.
- **Members drawn** = admission × (20 % + 80 % × rating), at least 1. Joins and sign-ups stop there; members above it leave 10 % of the excess a day (at least 1), counted as `LastDayRatingLeft`.
- **Hints:** hall panel line "Club rating N % · draws up to X of Y" and the reason members aren't coming (rating with the biggest missing part, a full area, unhappy members with the main cause, or a high fee). Alert bar: "No new members. …" on a day nobody joined, and members leaving for the rating name the rating, not happiness.
- Tuning in `HappinessSettings.rating` (`ClubRatingSettings`, `enabled` off in the older tests' hall).
- Effect on the user's save (measured in Play Mode on a copy): the main hall rates 40 % (no cleaners, no benches / ball baskets, coaches for part of 96), so it draws 50 of 96 and its 94 members drift down (94 → 74 in 5 days).

## DR-076
**Café counter with its own staff aisle; staff kitchen and staff table (STAFF-004)** · 2026-12-24 · user request + Claude
- **User:** the café counter should bring its own space so placing it just works; the staff room needs tables, chairs and a small kitchen (microwave, stove, coffee machine…), like a real one.
- **Counter:** 2 × 2 m footprint (4 × 4 cells): back bar 0.25 m solid, aisle 0.25–1.30 m, counter 1.30–2.0 m (`EquipmentDefinition.staffAisle`, two colliders). The barista stands in the aisle, so the KI-122 "no space behind it" rule doesn't apply to it.
- **Way in:** an aisle closed at both ends is a pocket smaller than the NavMesh's minimum region, and the barista could never walk in (seen on the user's save). Rule: a 1 m wide strip, the counter's full depth, beside at least one end must be inside the room and free of standing furniture (`RoomLayout.AisleOpen`). Placing or moving the counter there, or any item that would close its last open end, is refused (`PlacementError.NoStaffWay`); a café blocked by older furniture shows the same text as a note. Loading a save doesn't enforce it (nothing is moved for it).
- **Old saves:** an item whose footprint grew and no longer fits is put at the nearest free spot (rings up to 3 m, any rotation) with a load warning, instead of being dropped.
- **Staff kitchen:** works only in a staff room; with a working staff room the staff boost is 1.15 instead of 1.10 (`staffKitchenBoost` 0.05). 1.5 m footprint: 0.70 m solid, 0.80 m of its own floor in front to stand at it (an aisle with no front part, so the way-in rule doesn't apply).
- **Staff table:** 4 chairs; counts as 4 staff chairs (rest places, the staff room's required item). Sofas in a staff room are 3 staff seats (read the paper).
- **Break:** with a kitchen, staff first stand at it for 8–12 s (TT_Staff_TidyKitchen), then sit 30–50 s (staff table: with a cup; chair / sofa: read); without, sit 40–60 s.

## DR-075
**Staff room, staff-only seats and staff idle work (STAFF-003)** · 2026-12-24 · user request + Claude
- **User:** staff do other work when nobody needs them, say what furniture they need, rest in a staff room; staff chairs placeable anywhere (staff only in staff rooms, anyone elsewhere); office tables with equipment.
- **Staff room:** new name plate (min 3 × 3 m, one per hall, needs a staff chair; rest places = staff chairs). While one works, all hall staff effects (reception visitors / joins, café, cleaning, physio match + gain bonus) ×1.1 (`StaffSettings.staffRoomBoost`); staff take one 40–60 s break every 4–6 game minutes there, one per job, cut short when customers come and nobody else covers.
- **Staff-only seats:** staff chair, computer and office tables are for staff in Reception, Café, Physio, Office and Staff room (`RoomSettings.StaffOnlySeat`); elsewhere a staff chair is a lounge seat for anyone, and on the hall floor a waiting seat.
- **Office tables:** both count as an office desk (an office works with one); the screen table also counts as a computer. Anywhere else they're decoration (no "does nothing" note).
- **Idle work:** busy = patient on the bed / café seat taken / visitor waiting in the reception; otherwise every 20–40 s a weighted pick: tidy the work place (physio bed, reception desk), desk work, read on a staff chair, or stand by.
- **Wishes:** ordered no room → no standing space → staff chair → office table → staff room; hints only, no effect.

## DR-074
**Doors between plots count as room doors (KI-121)** · 2026-12-24 · user request + Claude
- **User:** a door from a room on one plot into a room on the plot next door should be a real door.
- **Rule:** an outer door of a plot room (not a hall door) whose wall stands back to back with a room of another plot (the walls at most 0.6 m apart; the first hall's west and south plots are 0.35 m apart) joins those two rooms like any door. Rooms are reached through all the hall's plots together. Such a door is no longer a street door (a reception still needs a real one). The 1 m inside it must be free on both sides; furniture next door is named in the room's problem.
- **Where plots stand:** the hall's view gives the simulation each plot's position when it binds (`FacilityState.SetPlotOrigin`). Without positions (a hall that wasn't opened since the game started, tests) the door stays a street door.
- **3D:** the wall next door opens for the door too, colliders included, so people walk through.

## DR-070
**Choose your own walk-mode figure and clothes (CHAR-009)** · 2026-12-21 · user request + Claude
- **User:** choose your own third-person character and its outfit.
- **Choice:** any of the existing bodies (5 member bodies, then the 2 coach bodies), street clothes or one of the 3 sport designs, and one of the 10 kit colours. Coach bodies wear their own coach clothes (no outfit or colour choice). No new art: it reuses the CHAR-005 outfits and DR-026 kit materials.
- **Where:** walk mode, LOOK button (or L). The manager turns to face the camera and the figure is the preview; every change applies at once. A new body rebuilds the figure where it stands (bodies have different skeletons); clothes change in place. Not while you play at a table or a job runs.
- **Saved** with the club (`ClubSaveData.managerBody / managerOutfit / managerKit`, by prefab name). Older saves and a body that no longer exists get the first member body in street clothes, as before; no save version bump (missing fields read as defaults).

## DR-073
**Squad player ageing, retirement and morale (PLAYER-002)** · 2026-12-24 · user choices + Claude
- **User:** 1 year of age per 365 game days; very low morale → warning, then the player leaves; old players retire with a farewell.
- **Ageing:** every player has their own birthday (from their id). From 31, skill slides daily and the potential drops at each birthday by 1.5 × years past 30 (31: −1.5, 34: −6, 36: −9). From 33 a birthday may bring a retirement notice (15 % at 33, rising to certain at 38); the player leaves 30 days later. A good player gives a farewell reputation bonus of (skill − 40) × 0.1, up to +5. Rolled from the player's own numbers, so the club's random sequence is untouched.
- **Morale 0–100** (start 60) drifts 5 % a day toward a target: 50, +10 with a performance coach or −5 alone, +6 after playing a league match in the last 14 days, or −4 per league match benched in a row (down to −25). The lineup gains 3 on a win and loses 2 on a loss. The manager's **Talk** (squad row) gives +10, once in 14 days per player.
- **Effects:** below 40 the player trains ×0.85 and asks 20 % more at renewal; above 65 trains ×1.1. Match strength (league, tournaments) × (1 + (morale − 60) × 0.0033), clamped ±20 %. Below 25: a warning toast, and the player leaves after 14 days unless morale rises above 32.
- **So:** a coached regular in the lineup sits about 66 (fast training); a benched player training alone falls toward 20 and leaves unless you talk to them, play them or give them a coach.
- **Save:** new player fields with a `careerSet` flag, no version bump. Older saves start every player at 60 with a birthday from their id. All numbers are in `ClubSettings.career`.

## DR-072
**Luxury cars by club rating and site (ART-021)** · 2026-12-24 · Claude (handoff integration plan)
- **Share** of luxury cars = 10 % + 40 % × club rating (0–1) + 15 % in the city or suburb, clamped 0–1 (`LuxuryCars.Share`). The weights are fields on `CarParkLife`. Decoration only.
- **Moving cars:** each arrival is luxury with that chance (one of 4 inactive merged templates, luxury paints black / pearl / graphite / deep green). The rating is read every 20 real seconds, never per frame.
- **Parked cars:** 6 of the 12 parked bays hold a regular and a luxury car (each merged on its own, static-batched). `round(share × 12)`, at most 6, show the luxury one. The other 6 stay in the merged `ParkedCars` group. The car park went from 4 to 16 active renderers (*measured in the editor*), all on one shader and SRP-batcher friendly.
- **Site scenes:** the street cars are fixed when the site is built, with the share of a mid-rated club (0.5) for that locality.
- **New materials:** `CarChrome` (bright metal, smoothness 0.9) and 4 luxury paints.

## DR-071
**Club kit designer: squad, coach and staff clothes (CHAR-010)** · 2026-12-21 · user request + Claude
- **User:** change or design staff and squad outfits; colours + patterns; free and cosmetic; Codex wherever possible.
- **Roles:** squad, coaches, reception, cleaners, café staff, physio, maintenance. Squad: cut (sport design 1–3), main + second colour, pattern (after ART-022). Coaches: main + second (trims from ART-023 in the mask's G channel). Staff jobs: main only (their work tops have one colour area).
- **Palette** of 16 colours (`KitPalette`); its first entries are the old fixed colours, so a club that never opens the designer looks exactly as before (also older saves: no `kits` → defaults).
- **How it shows:** the director copies each body's squad / coach / staff material once at start and tints the copies from `Club.Kits` (`_ClothColor`, `_ClothColor2`). Copies replace the originals one for one: no extra materials per person, no extra draw calls. The squad cut goes on squad players in the hall at once.
- **Designer:** CLUB → Squad or Staff → DESIGN KITS. A preview figure (own camera into a 420×660 render texture, enabled only while open, 400 m under the hall with an 8 m far clip) wears the kit; drag to turn; figure stepper per role.
- **Patterns** are Codex's ART-022 masks (8 patterns baked per member body, 2 RGBA textures each) in `Resources/KitPatterns`, loaded only when a squad pattern is chosen (plain kits load nothing). The shader lerps the main cloth from main to second colour by the chosen channel (`_PatternSelect`), sampled only when a pattern is set.

## DR-077
**Keep-free floor shown in the game (KEEP-001)** · 2026-12-25 · user request + Claude
- **User:** the café counter was closed in on all sides although the counter was designed to keep its way in; anything blocked should be visible by eye, in play.
- **Why it happened:** the way-in rule (DR-076) refuses new placements and moves; the user's counter and tables were there before it, and loading doesn't enforce it. The only sign was a text note in the room panel.
- **What shows:** `RoomLayout.KeepFreeZones(room)` lists every floor patch a rule wants free, from the same rules as the notes: a door's 1 m inside (ROOM-004), the ways into a café counter's aisle (both ends when neither is free), where staff stand at a desk / bed (KI-122), each café table side (KI-081), a staff seat's front and sides (KI-124). `KeepFreeOverlay` (added by `RoomsView`) draws them on the floor: **red** = blocked, with a red frame round each piece of furniture standing in it, **always on**; **green** = free, **only while the rooms editor is open**, so a working club looks clean.
- **Cost:** one mesh per colour (2 draw calls, no shadows), rebuilt only when the rooms rebuild; cells merged per row so overlaps show one even colour (estimated, not measured on the phone).
- **Not covered:** a door blocked from the hall side (hall equipment), gym / shower / bench visit spots.
- **Ready-made rooms are all green (KI-130):** their placer only takes spots that add no blocked patch; the café is now 8 × 5 m with 2 tables (8 seats, all usable) instead of 6 × 5 m with 3 tables (12 on paper, most blocked): 5 m deep so it fits every side plot (home south plot 5 m; 7 × 6 m didn't). Tests: every template all green in both turns; every everyday room fits a 5 m deep plot.
- **KEEP-002 use sides:** every used item keeps 1 m free where people use it (front, one long side or any side, by kind). Ready-made rooms put wall rows (lockers, showers) on the template's south wall: in both turns and at any spot the door goes on another wall (`ReadyMadeRooms_KeepTheirPlannedLayout_WhereverTheDoorGoes`).

## DR-078
**2026-12-25 · Maintenance staff from the market; overhauls (MAINT-007)**
- **Context:** the user hired 5 maintenance workers, but the gym and every table stayed broken. The workers kept up with the wear; the items were past their life (SYS-003), so no repair brought them above 40–56 %.
- **Decision:**
  - Maintenance is a staff job like the others (`StaffJob.Maintenance`, max 5 per hall, $21 + $8 per star, 3 stars = the old $45). Each star repairs 4 points a day (3 stars = the old 12), times the staff-room boost. Wages are paid with the staff wages.
  - Repair points left after the day's repairs go into overhauls: 10 days of age off an ageing item per point (the one repairable least first), back to where ageing starts. Enough staff keep everything repairable to 100 %; too few, and old items still wear out (Replace stays).
  - Older saves: each hall's worker count becomes that many named 3-star staff.
- **Why:** the user's rule: hiring more maintenance must be enough. At 3 days a point, 5 workers fell behind on a 109-item hall (Play Mode check); at 10 they work off the backlog.

## DR-079
**2026-12-25 · One world: the clubs on the map are the league (REGION-001)**
- **Context:** REGION was a list of empty halls; league rivals were separate, made-up clubs. The user wanted a map of computer clubs to buy, and the same clubs in the league.
- **Decision:** 31 computer clubs (8 Local, 8 Regional, 8 National, 7 International) plus the player make 4 divisions of 8. They are light data; the hall is built from a blueprint only when visited or bought. 30 of them share the 10 existing buildings (one building is loaded at a time), Crown Bay has its own. Buying needs money only; a bought club keeps its team, name and league place, and its prize money is the player's.
- **Planner rule:** blueprints place courts with aisles between their open ends, and never put a table or furniture where it cuts off a table or door (`ClubBlueprints.Walk`, tested for all 31 clubs).

## DR-080
**2026-12-25 · Selling and game over (REGION-001)**
- Every hall can be sold, for less than it cost. The free starter kit and members bring nothing, so restarting can't be farmed.
- Leaving the last hall ends the game. The new club starts from day 1 with all the money (at least the normal $1,000). The carried money is written to its own small file before the slot is cleared, so a crash can't lose it.

## DR-081
**2026-12-25 · Transfers and training programs (REGION-001)**
- Two 14-day windows a season. Value from skill, potential, age and contract. Buyers are limited by their budgets; a player can't be sold in the window they joined; scouted players' fee includes half their value above $1,000.
- Seven programs with a daily cost and a freshness value (0–100), so constant Intensive training doesn't pay.

## DR-082
**2026-12-25 · What only Crown Bay has (REGION-001)**
- Rights follow the hall: a hall of size Grand is Crown Bay (`FacilityState.IsCrown`); `ClubSimulation.RefreshEffects` recomputes them all the time, so they end the moment it is sold.
- Star academy: 2 talents a week, potential 85–98, squad training +25 % as the main club. Grand Masters: season day 49 (moved by weeks to stay 7 days from the monthly tournament), 16 players, $150,000 prize, $100,000 fee, $60 tickets for 3 days. VIPs: 4 per lounge or spa place, 3 × the fair fee, they leave below 75 % happiness. TV studio: $500 / 1,500 / 4,000 / 10,000 a day by division, sponsors +25 %.
- The Grand Masters show has priority over a league match on the same day and starts on a match day, so it never cuts another show in half.

## DR-083
**2026-12-25 · Separators drawn as one mesh (REGION-001, helps KI-127)**
- `SeparatorJoints` also merges the separators themselves, one draw per material, rebuilt when the layout, colour or wear changes. Their own renderers only stop drawing; picking, NavMesh and saving are unchanged.

## DR-084
**2026-12-25 · Hall items drawn merged; a hall you leave is let go (KI-127)**
- `FloorItemMesh` draws all tables, machines, benches and club items on the hall floor as two merged meshes (with and without shadow), rebuilt at the end of a frame in which an item changed. An item being placed (`PlacePop`) or moved draws itself; see-through parts and text always do.
- When another site is shown, the home hall releases its items, rooms and merged meshes (`TrainingHallView.Release`) and builds them again when shown. Merged meshes keep no copy in main memory.
- Not done: lower character texture quality (only about 10 MB to win).

## DR-085
**2026-12-25 · Every hall has its own coaches (user; STAFF-006, replaces coach lending, LOC-001 Q3)**
- Coaches work like the hall staff: hired for one hall, places per hall = 1 + its level, no moving between halls. Coach morale, moving costs and the lend-out penalty are gone.
- Club coaches stay with their hall. Performance coaches train the squad, so they are hired in the main club and go along when another club becomes the main club. A bought club's performance coaches train only while it is the main club.
- The office's only use was softening lending: it now makes its own hall's coaches +10 % better (happiness bonus, squad training), 25 % more of that per computer (up to 2). First values, not balance-tested.
- Staff tab: one button per hall, so every hall's people are managed from anywhere.
- Older saves: a lent club coach belongs to the hall they were working in; coaches over a hall's places stay.

## DR-086
**2026-12-25 · The CLUB window is about the club on screen (user; UI-014, FIN-001)**
- Every tab shows the club you are in: the hall on screen, or the computer club you visit. The < > arrows next to its name go to your other clubs without leaving the hall. They replace the hall buttons of the Staff tab.
- **Main club:** your squad, league table, transfers and sponsor contracts, as before. If it is a bought club, its own team and that team's sponsors are listed below yours.
- **Another bought club:** its own league team, league place and next match, transfers with it, its team's sponsors, its books, charts and what its reputation would be alone.
- **A hall without a team** (the first hall once another club is the main one): says so and links to the main club. A separately managed squad per hall was not built: it would change the whole league.
- **Visited club:** the same tabs to look at only (no hiring, selling or kit design). Its players can be bought as in the Clubs tab. Finance is an estimate from its members, rooms and wages; there are no day charts because nobody records them.
- **Books per club:** every money movement is booked on a hall. What belongs to no single hall (squad, sponsor contracts, prizes, transfers, goal rewards) is booked on the main club, so the clubs always add up to the total. A bought team's prizes and fees are booked on its club. Selling a club closes its books.
- Older saves: the main club keeps its charts; the books of each club start with the next day.

## DR-104
**2026-12-26 · The game in German (user approved the idea; the details are Claude's; LANG-001)**
- The texts stay English in the code. `Loc` (a TextMeshPro text preprocessor, set in `UIKit.Txt` and on the texts in the hall) turns the finished text into German just before it is drawn. Table: `Assets/Trainoro/Resources/Text/de.txt`, one line per text, `english TAB german`, about 2,800 lines.
- Order of the lookup: whole text → pattern with `{0}` holes (most letters first) → the parts of a joined text (lines, dots, tags, sentences). What the table does not know stays English, so a new text never breaks anything. `{1?e:}` writes an ending when the English text has its plural "s" there.
- First start: the language of the phone. Button "Deutsch" / "English" on the start screen and in SETTINGS; works at once, without a restart.
- German uses "du", short words where the space is small (SETTINGS = OPTIONEN, EDIT HALL = EINRICHTEN). Names of clubs, towns, people and sponsors, and the money format ($1,250), stay as they are. The licences stay in English; the privacy page has a German text of its own.
- Why not Unity Localization: about 2,500 texts are joined in code; keys for all of them would have meant rewriting every window.
- **When a text is added or changed in the code, add or change its line in `de.txt`.** `LocTests` checks holes, tags, line breaks and that each pattern is found; it cannot know that a new text is missing.

## DR-103
**2026-12-26 · Youth group: children grow up in the club (user approved the idea; the details are Claude's; YOUTH-001)**
- CLUB → Squad: start it once for $1,500, then $4 a day per child, six places. Children of 9 to 11 come by themselves, learn every day and get a year older every 60 days (much faster than adults, so the player sees them grow up).
- A squad player can be the mentor (children +35 %, mentor −15 % training). The manager gives each child a lesson every five days (+1 skill).
- Every 60 days a youth cup against seven clubs with the best three.
- From 13 a child can join the squad: no signing fee, first wage 60 % of the market, good mood, "own youth" in the list. At 17 they go to another club, which pays a small fee.
- In the hall one pair of children plays now and then, smaller the younger they are. They use the adult models, only scaled; real child models would be an asset task.
- Not the same as Crown Bay's star academy, so it is called youth group everywhere. Save: `SaveData.youth`, no version bump.

## DR-102
**2026-12-26 · Hall look: floor colours, posters, flags, lamps, fan gallery (user approved the idea; the details are Claude's; DECOR-001)**
- Hall panel → HALL LOOK. A floor colour can be tried before paying; the window leaves the hall in view. Prices follow the hall's size.
- Posters +1, flags +1, bright lights +2, gallery +1 happiness for members and visitors. The gallery of the main club also gives +1 skill in home matches.
- Everything hangs above door height, so it needs no floor space and never blocks a table, a door or a room. Posters use the two side walls because no hall has windows there.
- Fans are match-day figures: a few regulars, all seats round a home match. They are never drawn from behind the wall.
- The hall's light is baked, so "bright lights" adds two to four spot lights without shadows.
- Save: `floorColour` and `extras` per hall, no version bump.

## DR-101
**2026-12-26 · Season review and club records (user approved the idea; the details are Claude's; REVIEW-001)**
- After the last match week a window sums up the season: place, matches and games, best player, best match, most improved player, members and money. It waits until no other window, build mode or own game is open.
- Six club records are kept from the first finished season on; a new one is marked in the review. CLUB → Honours shows them and opens the last reviews again.
- A season that was already running when the club was loaded for the first time only counts what was played since then.
- Save: `SaveData.seasonBook`, no version bump.

## DR-100
**2026-12-26 · Income while the game is closed (user approved the idea; the details are Claude's; AWAY-001)**
- One day's usual profit (average of the last days) per real hour, from half an hour on, for at most eight hours. Shown on the start screen; paid once (the game saves at once).
- **Only money:** no days pass, nobody joins or leaves and no match is missed, so being away is never a disadvantage. A club that makes a loss gets nothing and loses nothing.
- Setting the phone's clock forward cheats only the player's own offline game; accepted.

## DR-099
**2026-12-26 · Celebrations (user approved the idea; the details are Claude's; FX-001)**
- A win: some confetti, a cheer and a short buzz. A tournament, a top-three season, a promotion or a large goal: much confetti and a longer buzz. Deciding points buzz as well.
- SETTINGS → Vibration switches it off. The app now asks for Android's VIBRATE permission (granted without a question); the privacy text says so.

## DR-098
**2026-12-26 · People's stories (user approved the idea; the details are Claude's; STORY-001)**
- **Traits:** about two in three players have one of seven (nervous or strong in big matches, trains hard, easy-going, loyal, team spirit, hothead). Fixed by the player's id, so nothing is saved and it stays after a transfer. Small effects only.
- **Arch-rival:** one club of our league, chosen by how close the results were. It keeps the record of the matches, and a match against it is a big match (DERBY).
- **Letters:** from day 12, every 10 to 19 days one of 14 letters with two or three answers and small effects on money, mood, members or reputation. The answer screen says what came of it. Unanswered letters go away after six days.
- Off in tests, switched on in `GameBootstrap`. Save: `SaveData.stories`, no version bump.

## DR-097
**2026-12-26 · Three running goals, 36 achievements, trophies in the hall (user approved the idea; the details are Claude's; GOAL-002)**
- **Why:** the ten first goals end at the first sponsor; after that the player had nothing short-term to aim for.
- **Goals:** after the ten, a small, a medium and a large one run at the same time, from 16 kinds that fit the club's state (never the same kind twice). Reached: paid and replaced. "Another" changes one a day.
- **Rewards** follow the club's average income of the last 7 days: 0.4 / 1.2 / 4 days (at least $100 / 250 / 800), so they stay small at every size.
- **Achievements** pay nothing. An older club gets what it already did without messages; counters that did not exist before (tournaments, titles) start at 0.
- **Trophies:** seasons in the top 3 and won tournaments. The best twelve stand on a shelf on the hall's far wall, above door height, so it needs no floor space. It appears with the first trophy.
- CLUB has a tenth tab, Honours. Save: `SaveData.honours`, no version bump.

## DR-096
**2026-12-26 · Match day: tactics and a live match with the manager (user approved the idea; the details are Claude's; MATCH-005)**
- **Tactic:** Balanced, Attack, Defend, Target the backhand. Every player has a fixed style (from the id, nothing saved): Defend beats attackers, the backhand beats defenders, Attack beats all-rounders. Right +3 skill, wrong −2, Balanced 0. Chosen in CLUB → League for matches nobody watches.
- **Live match:** on the two days before a match an orange bar offers it; the club's clock stands still. The same nine singles, first to five, each as one game to 11. One time-out per match (+6 skill for the rest of that game). In a close game (from 9 points) one deciding point can be played by hand with a timing bar (85 / 65 / 30 % to win it).
- **Nothing is forced:** without the manager the match is calculated as before. A live game without help is won exactly as often as a calculated one (point chance found from the game chance); measured over 360 matches: 185 calculated, 183 live alone, 251 with a perfect tactic and good strokes.
- **No second try:** the result is saved at once and counts on the match day; leaving the window lets the team finish alone. The luck of a match is fixed, so closing the app deals the same cards.
- Save: `LeagueSaveData.tactic / liveGames / liveRound / liveSeason`, no version bump; a damaged result is ignored.

## DR-095
**2026-12-26 · Release builds can't use the internet; the privacy text is in the game (user approved the task; the way is Claude's)**
- Unity's web modules ask for INTERNET although our code never goes online. Instead of removing the modules (other packages may need them in the editor), `OfflineManifest` drops the permission in every build without development tools. Dev builds keep it for the profiler.
- If Unity changes its manifest so that the step no longer fits, the build stops instead of quietly asking for internet again.
- Ads, purchases or online play later: remove this step and rewrite the privacy text first.
- SETTINGS → Privacy shows the policy, next to Licences. It refers to the store page for the contact address.

## DR-094
**2026-12-26 · The app is called "Table Tennis Tycoon"; player icon and moving title in the game (user; ART-030)**
- **Name under the icon:** "Table Tennis Tycoon" instead of "Trainoro TTC". No game with this exact name was found by web search on 2026-12-26 (nearest: "Table Tennis Manager 27" on Steam, "Tennis Tycoon" on the App Store). This was not a trademark check. The Samsung test phone cuts it to "Table Tennis Tyc…"; the icon itself shows the full name.
- **Unchanged:** the package `com.trainoro.ttctycoon`, and "Trainoro TTC" as the default club name and hall sign (that is a club, not the app).
- **Icon:** two layers for Android 8 and later, plain and round pictures for Android 7.1. Set by menu Trainoro → Set App Name and Icon (`AppIconSetup`).
- **Start screen:** `TitleView` moves eight pieces of one texture instead of playing a video.
- **PC saves:** Unity's save folder on the PC follows the app name. The old folder `~/.config/unity3d/DefaultCompany/Trainoro TTC` was copied to `…/Table Tennis Tycoon`; the old one is still there. Phone saves depend on the package and did not move.

## DR-093
**2026-12-26 · Guided tutorial on the real buttons, then one-time hints (user approved the idea; the details are Claude's; UI-015)**
- **Nine short steps** in a new club: look around, buy and place a table, hall panel, prices, sign players, walk, talk or play, first match, end. A card says what to do and a ring pulses round the real button. Nothing is locked: the player may do something else, and a step already done is passed over.
- **Hints instead of steps** for what a new club cannot do yet: hiring a coach (too expensive at first), worn tables, upgrades, sponsors, rooms, the region, Crown Bay. Each comes once, when it fits.
- **Skip** passes one step, **End tutorial** stops it. SETTINGS has "Tips: on/off" and "Tutorial" to see it again.
- **Older clubs** get no first steps; from day 30 also no hints. A new club after GAME OVER gets neither.
- The ten goals and their rewards stay; the goal box is hidden while the card is on screen.
- The coach hint comes from 10 members: a two-table club without a coach stops at 11, so the first limit of 12 was never reached.
- Save: `SaveData.tutorial`, no version bump.

## DR-092
**2026-12-26 · Crown Bay is paid in six stages (user approved the idea; the details are Claude's; ECO-006)**
- **Why:** after the last other club, the simulated casual player saved for about 680 days with nothing to buy.
- **Stages:** $1.5M, 2.5M, 3.5M, 4.5M, 5.5M and 7.5M, together exactly the $25M price; paid in order, with own money only. The last one hands over the club exactly as buying did. Data: `MapClubDefinition.stages` (`ClubStage.CrownBay()`); any club can get stages.
- **Benefits are small** (table in EconomyDesign, ECO-006). No reputation bonus: reputation is already 100 by then, so it would do nothing.
- **While Crown Bay is owned** the benefits stay. Where Crown Bay has its own version (TV studio for sponsors, academy for training and talents) the better one counts, not both. Older saves that own it get them too.
- **Sold** (by the player or the bank): all benefits end and buying it back starts from stage 1. The stages together cost the asking price of that day, never less than $25M, so selling and rebuying always loses money.
- **Debt:** a paid stage is not a club. The bank can't sell it, it pays no debt, and it stays paid while the club lives.
- **GAME OVER:** paid stages are lost and not carried to the next club; only money in hand is. The map says so before the last club is sold.
- **Visiting** Crown Bay stays free and unchanged; the visit bar's button pays the next stage.
- `TryBuyClub` still works for Crown Bay and pays everything that is left at once (tests and tools use it; the game's buttons pay by stage).
- Save: `MapClubSaveData.stagesPaid`, no version bump (0 in older saves).

## DR-091
**2026-12-26 · The play area rule doesn't apply to the manager (user; CAM-005)**
- KI-118 carves a lane and side blocks round every table out of the NavMesh, for everyone. In walk mode the manager now leaves the NavMesh there (`Person.Drive` + `ClubLifeDirector.ManagerMayCross`) and is stopped only by solid things (colliders).
- The manager also no longer counts as someone in the ball's way: no stopped game, no lost happiness. The ball passes through the figure.
- Members, visitors and staff keep both rules.

## DR-090
**2026-12-26 · Fix and replace, by the manager and by the maintenance staff (user; the details are Claude's; MAINT-009)**
- Before, FIX was hidden on an item already as good as its age allows, which is nearly everything in an old club with enough staff.
- **Manager:** FIX works on every item below 95 %. Work beyond the age limit takes age off at the staff's overhaul rate (`overhaulDaysPerPoint`); still free, 25 points a job, 50 a day. REPLACE is a 3 s job, paid when done.
- **Staff:** a called repair counts when the worker finishes, out of the staff's points for that day. A second call (or the first, on a worn-out item) asks for a new one. The staff never buy anything unasked. A replacement still open after three day changes is done anyway (another hall is shown).
- Calls are not saved.

## DR-089
**2026-12-26 · Low-money warning and bankruptcy (user asked for it; the details are Claude's; ECO-004)**
- **Low money:** when the club loses money and what it has lasts under 14 days (from day 10): one message, and the days left under the money per day in the top bar.
- **Debt:** after 30 days in debt the bank sells clubs until the debt is paid: the smallest that covers it, else the most valuable. Days on which the debt shrinks don't count. Messages at the start and at 20, 10, 5, 3, 2 and 1 days.
- **The main club goes last.** If the other clubs don't cover the debt, it gets 30 new days. When the bank sells the last club, it is GAME OVER as in DR-080; the next club starts with what is left, at least $1,000. The old save is archived.
- No loan: the days in debt already work like one. Tunables: `BankSettings` (on `ClubSettings.bank`).

## DR-088
**2026-12-26 · The head office charges each club a share of its own income, by rank (user asked for the fix; ECO-003)**
- Before (DR-087), every further club cost 1 % of *all* clubs' income, so with many clubs a small one lost money and selling the Local clubs raised the profit.
- Now the clubs are ranked by the day's running income: the best pays nothing, the second 10 %, the third 20 %, all others 30 % of their own. One more club never costs more than 30 % of what it earns itself (test `HeadOffice_OneMoreClub_NeverCostsMoreThanItsOwnMaxShare`).
- Rates chosen by simulation to keep DR-087's pace: 3 % / 30 % was 17 % faster, 5 % / 40 % left five Local clubs losing money.

## DR-087
**2026-12-25 · A game day lasts 1 minute and progress is much slower (user; ECO-002)**
- The user wanted realistic progress (not everything after one day of play) and chose a 60 s day. Costs were retuned to it: Crown Bay after about 36 h at 2x for a casual player (simulated; before 3.2 h). Numbers: EconomyDesign, ECO-002.
- **Automatic fair prices:** the member fee and visit price follow the fair price each day. − or + sets your own price and switches that off; the button FAIR PRICES in the hall panel switches it back on. Older saves start with it on.
- **Head office** (replaced by DR-088): each club beyond the first costs 1 % of every club's running income (at most 30 %); sold items, clubs and players and goal rewards don't count.
- Matches, seasons, contracts and transfer windows still count in days, so they last four times longer in real time: a season is 105 minutes at 1x.
- A club the player sold before is never cheaper than its (new) fixed price.
- Computer clubs' own players still train at the old speed, as in the simulation.

## DR-105: STAFF-007 — nobody on the payroll just stands about
- **Date:** 2026-12-26 · **Status:** accepted (user: "they should do something but not standing"; details by Claude)
- **Decision:** A coach at a table points, shows, approves and now and then calls out (seven lines, English and German). A coach without a table of their own joins a game that already has a coach, on the other side of the table; otherwise they talk to someone waiting, make a round of the hall, or rest a little. Hall staff with nobody to serve and repair workers without a job make the same rounds: pick up a stray ball nearby or talk to the people playing. A customer, a call or a table without a coach still comes first.
- **Why:** with two coaches and one table in use, the second coach stood at the door again and again; a new hall has too few seats to rest on.
- **Picture only:** no effect on money, happiness or skill.

## DR-106: PERF-001 — phones with little memory start lighter
- **Date:** 2026-12-27 · **Status:** accepted (user: "so the game also runs well on cheaper phones"; details by Claude)
- **Decision:** Without a choice by the player, phones that report under 3,300 MB (sold with 3 GB) start on Low, under 4,500 MB (4 GB) on Medium, all others on High as before. Under 4,500 MB, and on Low everywhere, the 3D pictures load at half size (`QualitySettings.globalTextureMipmapLimit`); the interface has no smaller pictures and stays sharp. After every change of hall `Resources.UnloadUnusedAssets` runs behind the loading screen (going home has none), and also when Android reports low memory.
- **Why:** half size saves about three quarters of each such picture and is hardly visible even close up. The limits are estimates from what phones usually report; not tried on such a phone.
- **Left out:** removing the second copy of the landscape models: the phone build merges them, so they are not in it.

## DR-107: KI-179 — a live match survives an interruption
- **Date:** 2026-12-27 · **Status:** accepted (user: "yes make both improvements"; details by Claude)
- **Decision:** The save holds a match in the middle: teams, score, finished games, tactic, time-out, form and luck. The message at the top then says "MATCH PAUSED at 1 : 3 …"; a tap goes on. If the manager never comes back, the team finishes it from that score on the match day. A saved match that can't be true is ignored and a new one starts. No new save version: older saves simply have none.
- **Also:** no points are played while the game is on screen without the focus (notification panel, split screen, a full-screen call). A small call banner doesn't take the focus, so the match plays on under it.

## DR-108: UI-016 — one layout for every screen shape
- **Date:** 2026-12-27 · **Status:** accepted (user: "yes, start the check on the computer"; details by Claude)
- **Decision:** No separate tablet layout. The canvas is never narrower than 1,920 units (`ScreenFitScaler`), so squarer screens show the same layout with more height; on phones nothing changes. The live match window gets smaller where it doesn't fit (`FitWindow`), and the region map can't be zoomed out further than its window.
- **Text size:** about 1.13 pixels per unit on a 2176×1812 foldable against 1.10 on the SM-A376B, so texts should be about as large in the hand (calculated, not seen on a device).
- **Not covered:** folding while playing on a real device, split screen, touch hints (the PC shows the keyboard ones).

## DR-109: KI-181 — the figure follows the name, except for hall staff
- **Date:** 2026-12-27 · **Status:** accepted (user: names and figures must match; details by Claude)
- **Decision:** Saved names of players, coaches, youth and opponents stay; the figure is picked to fit. A fitting body matters more than the coach type's own clothes, so a male club coach wears the tracksuit figure. Alex and Sam fit both. If no fitting figure is free, any free one is used.
- **Hall staff:** reception and physio have only a woman's figure, cleaner and café only a man's (CHAR-008). There the first name is changed, also once when an older save is loaded; the last name, stars and wage stay.
- **Later, if wanted:** a second figure for each of these four jobs, then the name rule can go.

## DR-110: SHOP-001 — nine steps open the shop
- **Date:** 2026-12-27 · **Status:** accepted (user: everything listed but locked, opened by upgrades and new halls up to Crown Bay; unlocks for the whole club; existing clubs keep what they own; 12 new items. Details by Claude)
- **Decision:** One number per item, room, floor and hall look (`unlockStep`), one check (`FacilityState.Unlocked`). Steps 1-5 are the best hall level of any own hall, 6 a second club, 7 National, 8 International, 9 Crown Bay. The highest step reached is saved and never falls, also after selling a hall. Moving, selling, repairing and replacing owned things is never locked. Computer clubs ignore the lock.
- **Advice:** hints, letters and goals never name something locked; they say which upgrade opens it.
- **Changed from the plan:** the TV opens at step 2, treadmill and rower at step 3, so that every ready-made room opens together with its room type. The ice bath also trains the squad 5 % better, because a treatment bed alone gives the same recovery for much less money.
- **Rejected:** unlocks per hall (a new hall would start empty again), and hiding locked items (nothing to look forward to).

## DR-111: UI-018 — arcade look, newspaper and picture scenes
- **Date:** 2026-12-27 · **Status:** accepted (user: arcade look, 3D pictures with own players, scenes only for big moments, newspaper for club news, real letters. Details by Claude)
- **Decision:** One place decides what news becomes: `NewsDesk`. Scenes and front pages wait in a list and come one at a time, the shop's news last; two shop steps at once are one window. `ClubUI.NewsMayOpen` holds the rule when something may open.
- **Season review:** its window is gone; the season edition of the newspaper shows the same numbers (a test compares them). CLUB → Honours opens old seasons the same way.
- **"Star player":** a player bought on the market who is stronger than everybody in the squad. Other signings stay a message.
- **Pictures off:** scenes, front pages and banners become messages. NEW IN THE SHOP and letters stay, because the player chooses something there.
- **Memory:** pictures are loaded when shown and dropped when closed; at most 1600 px wide, ASTC 6x6.
- **Rejected:** a front page for every signing or win (too many interruptions), and text inside the pictures (German).

## DR-112: PERF-002 — fixed drawing order from the inside out
- **Date:** 2026-12-27 · **Status:** accepted (Claude; technical)
- **Decision:** `DrawOrder` gives the solid parts of the building sorting order 1 and the ground outside order 2; people, tables and furniture stay at 0 and are drawn first. Set when a hall is shown (`HallStage`), so halls built later get it too. Glass keeps its order.
- **Why:** with equal distance Unity sorts by numbers that change with every added asset; the same scene cost 15 to 21 ms of graphics time depending on the build.
- **Rejected:** a separate depth pass (more draw calls), a lower resolution (looks worse and hides the cause).

## DR-118: GFX-001 — better graphics within the phone's budget
- **Date:** 2026-12-29 · **Status:** built, checked on the PC; measured on the phone, costs reduced, installed; accepted by the user ("much better than before", 2026-12-29)
- **Decision:** improve what fills the picture instead of rebuilding halls or models. ACES colours, light bloom and vignette, 2x edge smoothing (4x until measured on the phone), soft sun shadows; a sky with clouds and haze; relief and shine for floors, walls and paving; one reflection picture per hall; contact shadows; a ceiling for every hall; leaves for the trees.
- **Ceiling:** the user wanted nothing hanging in the camera's way (2026-11-30). It is only drawn for a camera inside the hall and under the roof (`HallInterior`), so the view from above stays open.
- **Contact shadows instead of screen-space ambient occlusion:** SSAO needs an extra depth pass over the whole scene. The patches are two draws per hall (`ContactShadows`).
- **Trees by material, not by model:** they are merged into eleven finished scenes; new models would mean building and baking every site again. `Trainoro/Foliage` works on the existing shapes.
- **Reflection taken at runtime, once per hall shown:** it then has the hall's own colours, and no scene needs a new bake. Lamps are brighter in that picture only.
- **After the first measurement (MobilePerformance.md):** 4x smoothing cost about 5 ms GPU and 73 MB, so 2x on High and none below; narrower contact patches; site floors at smoothness 0.45 (the bright ceiling made them pale). A warm phone still fell to 56 fps, so **automatic sharpness** (`AutoSharpness`): after 10 s of missed frames caused by the graphics chip the 3D render scale drops by 0.05, at most 0.15; it comes back after 60 s with clear reserve. Menus stay sharp.
- **Tiers:** High everything; Medium no smoothing, no bloom; Low no smoothing, no bloom, no sun shadows. Colours, ceiling and contact shadows stay on all three.
- **Rejected:** free pennants under every roof (the shop sells pennants).
- **Assets:** made by **Trainoro -> Build Look** (`LookBuilder`) and `ArtSource/Look/scripts/make_textures.py`, own work, nothing downloaded.

## DR-117: PACE-002 — the scout names who to replace; goals that take luck run beside the list
- **Date:** 2026-12-29 · **Status:** built (user: "build the room fixes, squad and goal changes"); checked on the phone; not yet judged by the user
- **Why:** simulated clubs with their first squad won 6 of 36 matches, with replaced players 24, and nothing in the game said so. Goals that need luck blocked the list for up to 68 days.
- **Scout's tip:** worth = skill + a part of the skill still to come (30 % up to age 23, 20 % up to 28, then 10 %). Own youth is never named. Squad of five as the measure: three play, two as reserve.
- **Goals:** third list (24). Open goals: win, player who can reach 45, sponsor, reputation 25, 40 members, skill 40. A save of the 22-goal list keeps its place; new goals it has already reached count without a reward.
- **Running goals from hall level 3**, never the same thing as an open first goal. The goal box then shows them in place of the hint; everything is in CLUB → Honours.
- **Rejected:** replacing players automatically (the choice is the game), better starting players (the first swaps are a visible step forward).

## DR-116: PACE-001 — 22 small goals and advice that pays off
- **Date:** 2026-12-29 · **Status:** built (user: "build all three"); not yet judged by the user
- **Goals:** still one list in a fixed order, now 22. Each has an id that is saved and must never change. Two are done by hand (a match, a training session); losing counts too.
- **Older clubs:** the save says which list it counts in. What the club was paid for, or has reached already, counts as done without a reward (`goalsSettled`); a club that had finished the first ten has finished these too. "GOAL n/22" counts everything done, so it never goes backwards after loading.
- **Advice:** see EconomyDesign. Wages are compared with the fee of the members the missing rating points would draw.
- **Changed from the proposal:** no fifth-table goal (with well placed courts there is no good place for a fifth table in the starter hall, so the list could get stuck); a sofa and water cooler instead. Reputation 10 and the sponsor moved behind goals that money can reach.
- **Rejected:** parallel goals from the start (three things to follow for a beginner), paying older clubs for the new goals.

## DR-115: PLAY-002 — training with a squad player as short drills, once a day
- **Date:** 2026-12-29 · **Status:** built (user chose: short drills, once a day per player, start from CLUB and in walk mode, walk to the table automatically); not yet judged by the user
- **Decision:** a session is one of three drills with 1 to 3 stars. A star is worth 0.65 of the player's normal training days (`Club.SessionGain`), so coach, program and hall quality still count; never past the potential. Also +1 morale per star, −2 freshness. No money. STOP before the end costs nothing and leaves the day free.
- **Changed from the plan:** 0.65 instead of 1 training day per star, −2 freshness instead of −4: with the planned numbers three stars every day made a player improve 4 times as fast (goal: 3 at most) and −4 would have worn them out. *Simulated*, 90 days: 1.5 / 2.3 / 3.0 times as fast with 1 / 2 / 3 stars a day, freshness 54 instead of 85. The goals of the drills are higher too (10 / 20 / 30 hits, 5 / 8 / 12 stars, 9 / 12 / 14 balls), because the first ones were too easy. *Simulated* stars for beginner / average / good player: rally 0.7 / 1.5 / 2.7, targets 1.0 / 1.9 / 2.8, hard balls 1.1 / 1.8 / 2.5; 25 to 40 s each.
- **Players at their potential** gain mood only; the card says so.
- **Match days:** training is allowed; the hall already shows line-up players training during a match.
- **Centre line:** 10 mm instead of the real 3 mm, on purpose: 3 mm is about half a pixel on the phone.

## DR-114: PLAY-001 part B — opponents, power shot, targets and stars
- **Date:** 2026-12-29 · **Status:** built, not yet judged by the user
- **Decision:** five kinds of opponent instead of a difficulty setting; a kind is drawn for each match (the newest unbeaten one three times in four), not tied to a member. Stars unlock opponents and give no money. Numbers in `PlaySettings.styles`, rules in `SwipeRally` and `Opponents`; the best stars are saved as `managerStars` (older saves start at 0).
- **Changed from the plan:** a badly timed swipe can be an error against every opponent but the friendly one, mostly at a hard ball. Without this a well-timed player won every match, also against the champion (simulated).
- **They raise their game** (user won every point, 2026-12-29): from the second point in a row, until you lose one. This costs good players points without making the first opponent hard for beginners. Rejected: making the friendly one harder for everybody. Numbers: `push…` in `PlaySettings`.
- **Kept forgiving:** a badly timed swipe or a chop doesn't use up the flames; losing the golden point costs only one.

## DR-113: PLAY-001 — swipe rally instead of stroke buttons
- **Date:** 2026-12-28 · **Status:** accepted (user chose controls, features, match length and reward); part A built
- **Decision:** your own game is played with one swipe per ball. Your ball always goes over when you swipe in time; aim, speed and timing decide how hard it is to return. Normal speed throughout, first to 5, at 4 : 4 the next point decides. Replaces the six strokes, four serves, ring and slow motion of TECH-006 and the best of 3 to 11 of TECH-012. Numbers in `PlaySettings`, rules in `SwipeRally`, reading the finger in `SwipeReader`.
- **Side steps:** only the figure moves, the person keeps their place on the walking map, so nobody counts as pushed away and the camera stays still.
- **Why:** reading spin and picking one of six strokes under time pressure was too technical for a tycoon game (user).
- **Rejected:** keeping the old way as an expert mode (two systems to maintain), a timing ring (one more thing to read).
