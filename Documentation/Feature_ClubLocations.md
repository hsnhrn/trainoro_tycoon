# Feature: Halls in other localities (LOC-001)
_Phase: 5 · Milestone: M7 · Status: **agreed 2026-12-02** (user answered Q1–Q6; Q3 changed: coach lending, see below) · phase A next. Replaces EXP-001 "second hall next door" (user: skip it; buy halls in other localities instead)._

> **2026-12-25: REGION-001 replaces the buying and renting rules below** (DR-079, DR-080, DR-082). Halls already rented keep their terms; there is no new renting and no reputation lock.
>
> | Division | Clubs | Price | Net a day after 40 days (simulated before ECO-002; newer paybacks in EconomyDesign) |
> |---|---|---|---|
> | Local | 8 | $30–156k | $40–250 |
> | Regional | 8 | $210–600k | $340–700 |
> | National | 8 | $0.8–1.6M | $1,000–1,900 |
> | International | 6 | $2–3M | $3,300–4,200 |
> | Crown Bay | 1 | $25M | about $13,000–16,000 |
>
> Net leaves out staff and coach wages. Visit: look only, never saved. Selling the last hall is game over; the money is kept.

## Player goal
Grow the club from one hall into a network of halls across the region. Each locality is a market: a big town has many potential members but expensive property and rival clubs, while a small village is cheap but soon saturated. The player picks where to expand and which hall to buy there (size, facilities, condition, price), then fills it with tables and staff. The decision is about **where demand is**, not just whether the club can afford another building.

## Today (what changes)
- **Members today:** members join one hall whenever it has free places and happiness is good. There's no limit from the outside world.
- **With this feature:** every hall sits in a locality whose **population** limits how many people can become members there. A hall in a small locality fills up slowly and stops early, and rival clubs take a share.

## Rules / behaviour (recommendations; open points in Q1–Q6)

### Localities
- **The region:** about 6 fictional localities on a region map (village → city).

| Locality (example) | Population | Table-tennis interest | Income level | Rival clubs | Property prices |
|---|---|---|---|---|---|
| Home town (today's hall) | 60,000 | 0.4 % | middle | 1 | — (owned) |
| Village | 8,000 | 0.5 % | low | 0 | low |
| Suburb | 35,000 | 0.4 % | high | 1 | high |
| Small town | 20,000 | 0.35 % | middle | 0 | middle |
| City district | 120,000 | 0.3 % | middle | 3 | very high |
| University town | 45,000 | 0.6 % | low | 2 | middle |

- **Potential members** = population × interest × the club's market share. The share grows with reputation and the hall's happiness, and shrinks with rival clubs. Joins slow down as a hall approaches its locality's potential.
- **Income level** scales the fair member fee and visit price for halls there (a rich suburb pays more).
- **Home locality:** today's hall becomes the home locality, sized so that **existing saves play as before**.

### Properties (halls for sale)
- **Listings:** each locality lists 1–3 halls, refreshed now and then.
  - **Since DR-047 (2026-12-09): only the designed halls, each once.** Each site (locality + size) has a fixed name and is listed only while the club neither owns nor rents a hall there. Prices change every 30 days; a sold or ended hall comes back on the market at once. The listing's size is saved (KI-072).
  - **Each of the 10 sites looks different (DR-047 Phase 3).** Five new hall themes with their own landscapes (village chapel hall, small-town drill hall, suburb arena, campus sports hall, city tram shed) next to the five earlier ones. Every site has room plots on all four sides of the hall.

| Size class | Floor | Fits about | Example price (small town) |
|---|---|---|---|
| Small | 14 × 10 m | 2 tables | $25,000 |
| Medium | 22 × 14 m (today's hall) | 4–6 tables | $60,000 |
| Large | 30 × 18 m | 8–10 tables | $120,000 |

- **Facilities** come with the building or can be added later: changing room, reception, parking (more visitors), café (daily income), spectator stand (later, for competitions). Each one adds comfort, visitors or income, in the same way the lounge and benches already do.
- **Condition:** some halls are cheap but run down, which lowers happiness until they're renovated (renovation is a cost plus build days).
- **Price** = size × locality price level × condition; daily upkeep scales with size.
- **Buy or rent (Q1: both):**
  - **Buy:** pay the price once, then low upkeep; the hall can be sold later for about 60 % of its value.
  - **Rent:** a deposit of 7 days' rent, then rent every day (about 1/250 of the price per day, so renting costs more after about 8 months). You can give notice at any time; the hall closes after 14 days and tables are sold back.

### Running several halls
- **Shared across the club:** money, reputation, the squad and sponsors. Reputation counts the members and happiness of all halls.
- **Per hall:** tables, members, fee, visit price, admission limit, happiness, upgrade level and maintenance. Each hall works exactly like today's hall.
- **Staff (Q3, user):**
  - **Home hall:** every coach has one. Club coaches look after that hall's members; performance coaches train the squad, which trains in the home hall.
  - > **Replaced 2026-12-25 (STAFF-006, DR-085):** no lending; every hall has its own coaches, hired there like the staff. The rules below are history.
  - **Lending:** a coach can be **lent** to another hall, and called back. It has two costs:
    - **The giving hall:** its members lose that coach's happiness bonus while the coach is away. They're also upset for a while: "our coach was taken away", −5 happiness at that hall for 7 days after each lend-out.
    - **The coach:** coaches have **morale** (0–100, starts at 80). Each move costs 15. Morale drops 1 a day while away from home and recovers 2 a day at home once they haven't moved for 7 days.
  - **Low morale:**
    - below 40, the coach works at 80 % (coaching bonus or training speed) and asks for a higher wage at the next renewal (+20 %);
    - below 20, the coach warns that they'll quit and leaves after 14 days unless morale recovers above 30 (the same warning pattern as sponsors).
  - **In the game:** the person card and the Staff tab show morale; the coach is drawn in the hall they currently work in.
- **Per-hall goals:** the tutorial goals stay; new goals "Buy your second hall" and "Members in 3 localities".

## UI touchpoints
- **REGION map** (new top-bar button): localities as pins or tiles showing population, potential members, the club's members there, rivals and price level. Tapping a locality shows its listings with **Buy**, and the halls you own there with **Go to hall**.
- **Hall switcher:** the top bar shows which hall you are looking at (e.g. "Home · Riverside Hall ▾"). Tap it to switch: the 3D view loads that hall, and SHOP, EDIT HALL and the hall panel act on it.
- **CLUB → MONEY → Finance:** income and costs per hall plus the club total. A new **Halls** overview lists every hall's members, happiness, net per day and potential.
- **Alerts** name the hall ("Village Hall: members are leaving …").

## Tech approach
- **Simulation:** `ClubSimulation` already holds a list of facilities, and the bootstrap binds every hall view.
- **New data and state:** `Locality` (data plus a demand model, plain C#, testable) and `PropertyListing`. `FacilityState` gets a locality, a size class and facilities.
- **Single-hall code:** about 21 places in the code assume the one main hall (reputation, training, goals, sponsors). These become club-wide sums or move to the home hall.
- **3D:** only **one hall is drawn at a time** (the active one); the others are simulated only. That keeps the phone cost the same as today (measured baseline: 59.9 fps, GPU 11.9 ms). The people director and build mode rebind to the active hall on switch.
- **Hall sizes:** the modular hall kit (ART-001) already builds walls from modules, so a builder makes Small, Medium and Large shells. Facilities reuse the annex pieces (ART-003). Codex is needed only for new pieces (café, parking sign, map art).
- **Save v9:** localities' state, listings and several facilities. A v8 save becomes "home locality + one hall".

## Progress
- 2026-12-02 **Phase A1 (simulation) done** (DR-033).
  - **What's in:** localities and demand, listings, buy / rent / sell / notice, club-wide reputation, coach lending and morale, save v9.
  - **Tests:** 12 new EditMode tests (`LocationTests`), 227/227 total.
  - **Balance:** a small-town hall pays back in 79 days; a second village hall doesn't (visitors now capped by the locality).
  - **Not yet in the game:** no UI, and the bootstrap doesn't set a hall factory yet. Next: A2, the REGION window, hall switcher and 3D rebinding.
- 2026-12-05 **Phase A2 (UI and 3D) done** (DR-033, A2 section).
  - **REGION** (top bar) → Region tab in CLUB: your halls (Show, Sell / Give notice, second tap confirms), localities (people, your members / potential, rivals, fees and prices, reputation lock), a page per locality with Buy and Rent.
  - **Hall switcher:** the top-bar hall button shows the shown hall's name; with several halls it opens a list. One hall view re-binds to the shown hall (items, SHOP, EDIT HALL, hall panel, people); the other halls keep running in the simulation.
  - **Staff:** each coach's hall and morale; Move → send to another hall (lend) or home. Toasts when a coach gets unhappy, stays or quits, and when a rented hall closes.
  - **Verified (Play Mode, copy of the user's save, restored):** bought Chapel Hall in Millbrook (shown empty, no people); switched with the hall list and back (17 items and people return); lent a coach (morale 80 → 65, home hall −5); save → reload kept both halls and the lent coach; sold the shown hall with two taps (+$21,000, view back to the first hall, coach back home); screenshots of every screen; 0 game errors. EditMode 261/261.
  - **Not verified yet:** placing tables in a bought hall through SHOP and members joining there in Play Mode (the simulation side is unit-tested); renting and notice in Play Mode (unit-tested); the phone (A3).
- 2026-12-05 **Phase B steps 1–2 done** (DR-038): hall sizes (Small / Medium / Large, priced and upkept by size, saved), one additive site scene per (locality, size) shown by `HallStage`, first site Millbrook Medium built and baked. Verified in Play Mode (rent → site loads, tables, members, people walk in, switch home and back). Next: the other 9 sites (village Small/Medium, small town Small, suburb, university town, city Medium/Large), then a bake and draw-call check per site, then ART-006 for Codex.
- 2026-12-05 **Phase B steps 3–5 done:** all 10 sites built (`SiteBuilder`, 5 themes × 2 sizes: village hall, town brick hall, suburban leisure centre, campus gym, city warehouse, each with its own landscape) and baked (Small 2 × 256², Medium 3 × 256², Large 1 × 512²). Play Mode: every site loads; site-to-site switching clean after `HallStage` hides the old site first. Draw calls 75–104 per empty site (*measured in the editor*). Next: the user's look, then ART-006 (Codex art for the sites).

## Phasing (each phase playable)
| Phase | Content | Owner |
|---|---|---|
| A | Localities + demand model, listings, buying, multiple halls in the simulation, region map as a simple list, hall switcher (all halls Medium for now), save v9, balance run | Claude |
| B | Small / Large hall shells from the kit; facilities as buyable extras (changing room, reception, parking, café) | Claude (+ Codex for new props) |
| C | Illustrated region map, rival clubs with names, run-down halls + renovation | Claude + Codex (map art) |

## Edge cases
- **Can't afford upkeep:** money goes negative. Halls can be **sold** (at about 60 % of their value; tables are sold back as today).
- **Saturated locality:** joins stop at the potential, and the hall panel says why ("Village: 40 / 40 potential members").
- **Old saves:** one home hall, a home locality big enough not to cap them, other localities unlocked from the start.
- **Phone:** only the active hall is drawn; the people in other halls aren't simulated as figures.

## Acceptance criteria (phase A)
- [ ] AC1: Potential members per locality = population × interest × share; joins stop at the potential.
- [ ] AC2: A listing can be bought only with enough money; it adds a working hall (tables via SHOP, members join from that locality).
- [ ] AC3: Money, reputation, squad and sponsors are club-wide; reputation counts all halls.
- [ ] AC4: The hall switcher shows one hall at a time; SHOP, EDIT and the panel act on the active hall; the phone frame rate stays at the baseline. *(Switcher done 2026-12-05; SHOP in a bought hall and the phone still to check.)*
- [ ] AC5: Balance: a second hall in a fitting locality pays for itself in about 60–120 days; a hall in a saturated or overpriced locality doesn't.
- [ ] AC6: Save v9 round trip; v8 migrates to home locality + one hall, playing as before.
- [x] AC7 (new, DR-085): coaches are hired for one hall and help only there; places per hall; club coaches stay when the main club changes, performance coaches go with the squad.

## Open questions (for the user)
- **Q1 → both** (user).
- **Q2 → 6 fictional localities, a list first, an illustrated map later** (user).
- **Q3 → coaches have a home hall and can be lent back and forth.** It costs the giving hall's member happiness and the coach's morale for every move (user; rules under *Running several halls*).
- **Q4 → a number first; named rivals later** (user).
- **Q5 → the first extra hall from reputation 25; expensive localities need more** (user).
- **Q6 → no: each hall's members come from its own locality** (user).

## Estimate
- **Phase A:** about 2–3 working sessions.
- **Phases B and C:** about 1–2 sessions each.
