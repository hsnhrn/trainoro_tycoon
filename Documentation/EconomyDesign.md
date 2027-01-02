# Economy Design
_Last updated: 2026-11-27 (M3a) · Status: prototype values_

## Sources & sinks
Sources (MVP): membership fees (player-set), visitor fees (player-set, per visit), **sponsors** (DR-032, from reputation 10). Post-MVP: tournament prizes, events.
Sinks (MVP): hall upgrades, equipment purchases, upkeep, coach wages. Post-MVP: maintenance/durability, employees, travel/entry fees.

## Current parameters (prototype)
Starting money $1,000 · one free starter court · day = 60 s at 1× (DR-087; was 15 s) · member join rate 25 % of free capacity per day × happiness factor (see below) · starting members 3 · starting happiness 70.

| Lvl | Name | Upgrade cost | Days | Members/table | Fair fee/day | Fair visit price | Visitor demand | Upkeep/day |
|---|---|---|---|---|---|---|---|---|
| 1 | Community Hall | — | — | 10 | $10 | $15 | 0.60 | $25 |
| 2 | Club Hall | $2,000 | 2 | 10 | $10 | $15 | 0.65 | $60 |
| 3 | Training Center | $8,000 | 4 | 12 | $12 | $18 | 0.70 | $150 |
| 4 | Performance Center | $30,000 | 8 | 14 | $14 | $20 | 0.75 | $400 |
| 5 | Elite Academy | $100,000 | 12 | 16 | $18 | $25 | 0.80 | $1,000 |
No table limit since M3a: the hall's space limits tables (a 22 × 14 m hall fits ~9 full tables at optimal space, more when cramped; estimated from zone sizes). Fair prices are multiplied by the capacity-weighted table quality.
Time to level 5: about day 410 (simulated casual player, ECO-002).

### Equipment (M2.5 — modular courts)
Capacity = Σ floor(table capacity factor × level members/table). Fair fee = level fee × capacity-weighted average table quality (rounded); the player sets the real fee. Training quality = level quality × average table quality.

| Item | id | Price | Sell | Footprint | Space optimal / medium / small | Capacity | Quality | Comfort | Min level |
|---|---|---|---|---|---|---|---|---|---|
| Club table | `table_club` | $400 | $200 | 3 × 2 m | 7×4 / 6×3.5 / 5×3 m | 1.0× | 1.00 | – | 1 |
| Training table | `table_training` | $700 | $350 | 3 × 2 m | 7×4 / 6×3.5 / 5×3 m | 1.0× | 1.10 | – | 2 |
| Competition table | `table_competition` | $1,200 | $600 | 3 × 2 m | 7×4 / 6×3.5 / 5×3 m | 1.0× | 1.25 | – | 3 |
| Mini table | `table_mini` | $180 | $90 | 2 × 1 m | 5×3 / 4.5×2.5 / 4×2 m | 0.5× | 0.90 | – | 1 |
| Separator | `barrier` | $25 | $12 | 1.5 × 0.5 m | – | – | – | – | 1 |
| Scorer's desk | `scorer_desk` | $60 | $30 | 1 × 1 m | – | – | – | 0.5 | 1 |
| Spectator bench | `bench` | $120 | $60 | 2.5 × 0.5 m | – | – | – | 1 | 2 |
| Ball basket | `ball_basket` | $150 | $75 | 1 × 1 m | – | – | – | 1 | 3 |

**Court add-ons (BUILD-004, DR-036):** bought in the SHOP (Court add-ons tab), then tapped onto a table; one per slot, no floor space. They move and sell with the table.

| Add-on | id | Slot | Price | Sell | Training bonus (that court) | Comfort | Min level |
|---|---|---|---|---|---|---|---|
| Ball robot | `ball_robot` | Robot | $800 | $400 | +20 % | 0.5 | 2 |
| Court basket | `court_basket` | Basket | $120 | $60 | +5 % | 0.5 | 1 |

Training quality = level quality × capacity-weighted average of (table quality × (1 + Σ add-on bonuses)). The membership fee still uses table quality only. Repair cost includes the add-ons' value.
A full court (club table + 16 separators) costs $800. Colours: Blue = base price, Green ×1.1, Black ×1.2 (`EquipmentDefinition.colorPriceFactors`); repainting to a dearer colour costs the difference.

### Happiness, members and visitors (M3a, DR-013) — all values tunable in `HappinessSettings`
| Factor | Score 0–100 | Weight |
|---|---|---|
| Space | per table tier: optimal 100 · medium 70 · small 40 (capacity-weighted) | 0.25 |
| Value for money | 70 + (1 − price/fair) × 150, clamped −100…100 (fair 70, −20 % → 100, +20 % → 40, 2× → −80) | 0.35 |
| Separators | share of each zone edge with a separator or wall ≤ 1 m outside; ≥ 80 % = 100 (converted court kit = 91 %) | 0.20 |
| Comfort | 40 + 60 × min(1, comfort points per table) | 0.20 |
- Happiness moves 25 % of the gap to the target per day; members and visitors differ only in the value factor.
- **Joins/day** = ceil(free × 0.25 × clamp((H − 50)/30, 0, 1.5)) — none below 50, normal at 80.
- **Leaves/day** (H < 50) = ceil(members × 0.15 × clamp((50 − H)/30, 0, 1)) — at least 1.
- **Visitors/day** = floor(free × level demand × clamp(Hv/80, 0, 1.25) × clamp(fair/price, 0.25, 1.5)); each pays the visit price. At Hv ≥ 70, 10 % of visitors sign up (floor).
- Reference points (EditMode / editor runs): bare starter hall at fair prices = 70; user's day-609 hall (4 optimal enclosed courts, full comfort) = 89.5 target; same hall at 2× fee → 37 (members 56 → 32 in 16 days), at 1.5× → ~63 (stable, full).

- **Sponsors** (DR-032): tiers by reputation 10/25/45/70; pay $30–60 / 80–140 / 200–320 / 400–600 per day; slots 1/2/3/3; signing bonus 5–10 days' pay; bonus target 10 days' pay; 14-day warning below the minimum. Balance run (L3 hall, 120 days, measured in EditMode): optimal $21,360 / 30 days, of which sponsors $6,240 (29 %), reputation 38.6; ×2 overcrowding $15,120, sponsors $0, reputation 0.8.

- **Pricing and visitors** (DR-034, 2026-12-02): price churn 0.35 × (fee/fair − 1.2) a day; joins × (fair/fee)²; visitors ≤ 4 + 1 per member, half demand. Perfect hall over 30 days: fair $10,560, 1.2× $12,480, 1.5× $9,502, 2× $3,480. The user's day-2792 club: admit 16 at $17 → $772/day; full 64 at fair → $1,728; at 1.2× → $2,048.

## League and sponsor market (DR-035, 2026-12-03)
| Division | Entry fee | Win bonus | Prizes 1st/2nd/3rd | Tournament | Rival skill | Rival coach budget/day | Title sponsor/day | Promotion rep |
|---|---|---|---|---|---|---|---|---|
| Local | $200 | $50 | $1,000 / 500 / 250 | $600 | 12–32 | $25–60 | $60 | — |
| Regional | $800 | $150 | $4,000 / 2,000 / 1,000 | $2,400 | 28–48 | $80–170 | $160 | 25 |
| National | $3,000 | $500 | $15,000 / 8,000 / 4,000 | $9,000 | 45–66 | $260–550 | $400 | 45 |
| International | $10,000 | $1,500 | $50,000 / 25,000 / 12,000 | $30,000 | 62–84 | $800–1,600 | $900 | 70 |
- Sponsor pay = title pay × category share (Title 1 · Premium 0.5 · Partner 0.25 · Supporter 0.1); signing bonus 5 days' pay; 120-day contracts; travel = 10 % of the win bonus per away match.
- Trainoro (DR-136, DR-137): offers after the first league match, signed by the player, can be left (every sponsor: signing bonus paid back), own place, Partner pay of the division ($15 / 40 / 100 / 225 a day), signing bonus once. *Simulated* in Local on a copy of the user's club: $1,575 per 105 days, 3 to 4.5 % of the money gained.
- Match bonus: 2 per performance-coach star (ours, main club) / per $60 of rival budget (max 5 stars).
- Measured (EditMode, 2 seasons): coaching $50,554 prizes + sponsors vs no coaching $14,616. Members stay the main income (DR-034).

## Region, transfers and Crown Bay (REGION-001, 2026-12-25)
- Club prices and simulated net income: see Feature_ClubLocations. At those figures, before staff and coach wages, a normal club pays back its price in about 300–430 days.
- **Crown Bay** as main club over a year, from a new game in the Local division (simulated, all club costs included): about **$14,600 a day**, so $25M pays back in about 1,700 days. VIPs bring about half of it ($7,500), member fees $5,300. In a higher division the TV show adds up to $9,500 a day.
- New finance lines: Player transfers, Training programs, VIP members, TV show.
- Tunables: `RegionSettings`, `LeagueSettings` (Grand Masters), `RoomSettings` (VIP, TV, academy).
- **Transfer market open every day (ECO-009, 2026-12-31, simulated, 1500 days):** no trading $3.27M, selling trained players $4.73M (1.45x, before 1.6x), buying and selling $0.46M (before $0.75M). See `Feature_Transfers.md`.

## ECO-002: slower progress (2026-12-25, DR-087, in the game)
A casual simulated player with the real rules (`Tests/EditMode/BalanceRuns.cs`, explicit; reports in `Logs/Balance/`). Hours at a mixed speed of 2x. Simulated, **not playtested**; real players are slower. The simulated home hall uses the medium suburb site's floor.

| Casual player reaches | Before: day (hours, 15 s day) | Now: day (hours, 60 s day) |
|---|---|---|
| Hall level 2 | - | 50 (0.4) |
| Hall level 5 | 170 (0.4) | 410 (3.4) |
| First bought club | 200 (0.4) | 430 (3.6) |
| International division | 527 (1.1) | 842 (7.0) |
| First National club | 690 (1.4) | 1,820 (15) |
| Every club but Crown Bay | 1,170 (2.4) | 3,520 (29) |
| Crown Bay | 1,540 (3.2) | 4,330 (36) |

Keen player: Crown Bay on day 3,326 (28 h). Careless but automatic fee: day 4,410 (37 h). Fee never touched ($10): level 5 on day 1,330, 25 clubs and still solvent on day 5,000.

| Setting | Before | Now |
|---|---|---|
| Day at 1x | 15 s | 60 s (user) |
| Hall upgrades (levels 2-5) | 1,500 / 4,000 / 9,000 / 20,000; 2-5 days | 2,000 / 8,000 / 30,000 / 100,000; 2 / 4 / 8 / 12 days |
| Upkeep (levels 1-5) | 20 / 45 / 80 / 130 / 200 | 25 / 60 / 150 / 400 / 1,000 |
| Skill gain, reputation drift | 0.3, 0.05 | 0.08, 0.01 |
| Reputation for National / International | 45 / 70 | 55 / 85 |
| Club prices (not Crown Bay) | 15k-1.5M | x2 |
| Head office (new; changed by ECO-003 below) | none | 1 % of running income per further club, at most 30 % |
| Player values (skill 50 / 70 / 85) | 25k / 200k / 1M | 10k / 50k / 200k |
| Computer clubs' weekly money | 150 / 1,200 / 7,000 / 35,000 | 150 / 500 / 1,800 / 7,000 |
| Member fee and visit price | stay where they were set | follow the fair price until set by hand |
Unchanged: shop and room prices, wages, Crown Bay's $25M. A first version for a 30 s day had dearer items and twice the costs; the 60 s day got half of that, so the hours stayed about the same.

Checks: selling trained players earns 1.6x as much as not selling (before 6x); buying a club and selling its players returns 10-27 % of its price (before up to 339 %); clubs pay back in 410-590 days, Crown Bay in about 1,000. Rejected: wages x1.5-2 (careless beginners go into endless debt), head office 2 % / 50 % (growth stops at 26-30 clubs). Talent camp for the whole squad all the time still ended in debt (since ECO-008 / DR-128 it is free where it can't help).
**The user's own club** (copy of the phone save, day 4,363, approximate: the simulated hall dropped two rooms): about -$150 a day over 120 days with the automatic fee ($10 -> $27), about -$830 without. Its wages are $980 a day for 45 members.

## ECO-003: head office by rank (2026-12-26, DR-088)
Clubs ranked by running income pay 0 / 10 / 20 / 30 / 30 … % of their **own** income (`RegionSettings.headOfficeShare`, `headOfficeMax`). Casual player, simulated (`Check_HeadOffice`, `Logs/Balance/check_headoffice.txt`), not playtested:

| | 1 % of all clubs per club (before) | 3 % steps, max 30 % | 5 % steps, max 40 % | **10 % steps, max 30 %** |
|---|---|---|---|---|
| First National club | day 1,820 | 1,690 | 1,790 | **1,890** |
| Every club but Crown Bay | day 3,520 | 3,040 | 3,380 | **3,530** |
| Crown Bay | day 4,330 (36 h at 2x) | 3,620 (30 h) | 4,070 (34 h) | **4,210 (35 h)** |
| Clubs that lose money after head office | the Local ones (estimated) | 1 | 5 | **2 (by $9 and $13 a day)** |
The two that still lose a little barely earn anything before the head office in that month. The payback figures under ECO-002 were measured with the old rule and two clubs.

## ECO-004: low money and bankruptcy (2026-12-26, DR-089)
Warning below 14 days of money (from day 10), the bank sells after 30 counted days in debt (`BankSettings`). Simulated: the casual player and both careless players never hear from the bank. Talent camp for a new club's whole squad all the time: bankrupt on day 51 with a small debt (it used to run on to -$459k); measured before ECO-008 (DR-128), which makes the camp free for players it can't help.

## ECO-006: Crown Bay in stages (2026-12-26, DR-092)
| Stage | Price | Benefit for the player's clubs | Casual player pays it on day |
|---|---|---|---|
| 1 Survey and plans | $1.5M | 5 % more visitors | 3,290 |
| 2 Land deposit | $2.5M | members join 10 % faster | 3,360 |
| 3 Sponsor partnership | $3.5M | sponsors pay 20 % more | 3,450 |
| 4 Training partnership | $4.5M | the squad trains 10 % faster | 3,570 |
| 5 Academy partnership | $5.5M | 1 star academy talent a week to sign | 3,720 |
| 6 Final payment | $7.5M | the club | 3,920 |

- The longest wait without a purchase falls from about 690 days to about 200 (last other club on day 3,240).
- **Pace:** Crown Bay comes 0-10 days earlier than when bought at once (8 seeds of `Play_Casual`, days 3,760-4,080). Paying the stages before other clubs (`Play_StagesFirst`) comes 100-140 days later than paying them last.
- Simulated in Unity (`Play_Casual`, 2026-12-26), **not playtested**. The pace comparison with buying at once is from a plain .NET run with the rules before MAINT-009.
- After MAINT-009 the simulated player first went bankrupt on day 520: it repaired in list order, and as old items can now always be repaired, barriers used up its daily work and all tables stayed broken. It now repairs tables first, then the most worn, as a person would. The game itself warns about worn and broken tables.

## SHOP-001: the shop opens in steps (2026-12-27, DR-110)
| Step | Reached by | New items |
|---|---|---|
| 1 | start | Second-hand table |
| 2 | hall level 2 | Racket rental rack |
| 3 | hall level 3 | Court video camera |
| 4 | hall level 4 | Massage chair, ball speed display |
| 5 | hall level 5 | Champions wall |
| 6 | a second club | Fan shop, smoothie bar |
| 7 | a National club | Ice bath, reaction light wall |
| 8 | an International club | LED court boards, press wall |
| 9 | Crown Bay | its own items, rooms and floors |

The step of every older item is in `ShopStepsBuilder.cs`. The "Min level" columns above are from before SHOP-001.

| Item | Price | Effect |
|---|---|---|
| Second-hand table | $250 | quality 0.8, wears faster |
| Racket rental rack | $350 | half the visitors rent at $4, up to 12 a day per rack |
| Court video camera | $1,500 | +10 % training on its court |
| Massage chair | $1,800 | comfort +2, one waiting place |
| Ball speed display | $2,500 | visitors +3 happiness, one counts |
| Champions wall | $4,000 | members +1, +0.15 per trophy, up to +4 |
| Fan shop | $9,000 | up to 20 buyers a day at $12 (12 % of the day's people), and a quarter of the crowd at home matches |
| Smoothie bar | $12,000 | up to 35 drinks a day at $6 (20 % of the day's people) |
| Ice bath | $18,000 | squad trains 5 % better; counts like a treatment bed |
| Reaction light wall | $22,000 | training quality +5 % on top of the gym machines |
| LED court board | $2,000 each | sponsors +2 % each, up to +20 % |
| Press wall | $35,000 | sponsors +20 %, once per club |

Day reached, simulated (`BalanceRuns`), **not playtested**:

| Player | | Level 5 | First further club | First National | First International | Crown Bay |
|---|---|---|---|---|---|---|
| Casual | before | 400 | 420 | 1,690 | 2,750 | 3,920 |
| | now | 390 | 400 | 1,580 | 2,590 | 3,760 (-4 %) |
| Keen | before | 320 | 320 | 1,146 | 1,889 | 2,981 |
| | now | 330 | 353 | 1,156 | 1,915 | 3,014 (+1 %) |
| Careless | before | 520 | 530 | 1,630 | 2,670 | 3,800 |
| | now | 590 | 610 | 1,700 | 2,790 | 3,940 (+4 %) |

The careless player reaches level 5 13 % later, over the 10 % aimed for; left so, because the gap closes later on. The simulated casual player buys rental rack, speed display, champions wall, fan shop and smoothie bar. The other new items are not simulated: the press wall found no place in its small home hall. *Calculated:* with about $1,000 sponsor money a day the press wall brings about $200 a day and pays back in about 175 days. *Measured* in a Crown Bay test club with $600 a day of basic sponsor money: press wall +$120 a day (about 290 days), ten LED boards +$120 a day (about 170 days); a second press wall and boards beyond ten add nothing. The fan shop sold $84 at a home match with 30 spectators (all seats taken).

## PACE-001: the first 120 days of a new player (2026-12-29, findings; the changes are below)
Simulated beginners in the real rules (`EarlyGameRuns`, explicit; `Logs/Balance/early_*.txt`), 5 clubs each, **not playtested**. The first 23 days were compared with a new club in the game itself: 11 members in both.

- **Members stop at 11-12 of 20 around day 8.** The club rating caps them. Neither the goals nor the tutorial mention it.
- **The hall panel's advice costs more than it brings.** "Hire club coaches", cleaners, reception: about $20-30 a day each for one or two members at $10. Following it, the first upgrade comes on day 71-88; ignoring it, on day 26-30.
- **Nothing new for about 20 days** before the first upgrade (a day is 60 s at 1x), and "Reach reputation 25" stays open past day 120. Goals run one after the other, so it blocks all later ones.
- After the upgrade the goals ask for two coaches at once: about -$22 a day on day 30. One of five casual players went bankrupt within 120 days.
- Playing yourself and squad training are not part of any goal.
- **Compared: a denser list of 22 goals** (third table on day 8, separators, playing, training, reputation 10 first): first upgrade day 18-20, 22 members and about $150 a day on day 30. It became the real list, slightly changed.

### PACE-001: what was changed (DR-116)
- **22 goals** instead of 10 (`Goals.All`): things to buy, things to do yourself and club milestones in turns.
- **Advice** (`FacilityState.NextStep`): another table first when it draws more members than the best piece of furniture and there is a good place for it; staff only when the members they bring pay the wage; otherwise upgrade the hall.
- *Simulated*, 5 clubs per kind, 120 days, before → after:

| Kind | First upgrade (day) | Money per day on day 30 (one club) | Level 3 reached (after the change) |
|---|---|---|---|
| Guided (follows tutorial and goals) | 26–30 → 18–20 | -$22 → +$87 | 5 of 5 clubs, day 76–83 |
| Reader (also follows the advice) | 71–88 → 20–33 | +$21 → +$80 | 5 of 5, day 74–110 |
| Casual (every third day) | 29–32, 1 of 5 bankrupt → 20–23, none | not compared | 5 of 5, day 79–94 |
| Spender | 37–64 → 26–42 | not compared | 5 of 5, day 79–94 |
| Greedy (1.4 × the fair fee) | stuck → still stuck | | none |

- Still slow: 40 members and skill 40 are not reached in 120 days. Longest wait for something new: 15 to 38 days, all of it after day 40.

## PACE-002: days 40 to 150 (2026-12-29, findings; the changes are below)
Simulated clubs that follow the tutorial and the goals, with an extra habit from day 40 (`EarlyGameRuns.Mid`, explicit; `Logs/Balance/mid_*.txt`), 4 clubs per habit, 150 days, **not playtested**. The user's own club fits the picture: day 116, reputation 17, 32 members, best player 26, no sponsor.

| Habit from day 40 | League wins from day 80 (of 36) | Best player, day 150 | Members | Money per day, day 151 |
|---|---|---|---|---|
| Goals only | 6 | 22-28 | 35-40 | $413-438 |
| Replaces the weakest player with a better scouted one | 24 | 34-37 | 35-40 | $416-434 |
| Hires more coaches and cleaners, as the hall panel advises | 6 | 22-28 | 39 | $336-398 |
| Both | 26 | 34-40 | 39 | $352-364 |
| Buys ready-made rooms (showers, changing room, café) | 6 | 22-28 | 34-36 | $246-311 |

- **The first squad can't win.** Most starting players have a potential below 40; rivals in the lowest division average about 22. Nothing in the game says that weak players should be replaced, and it is the strongest and cheapest lever found.
- **Training one star a day** adds 1-2 skill points by day 150 and no wins.
- **Money without a use:** clubs that wait for the Sports Centre ($30,000) hold $25,000-29,000 around day 150. More staff brings about 4 members and costs about what they pay. Rooms delay the Training Center from day 76-83 to day 107-144.
- **Goals stand still:** the longest wait is 29-68 days with goals only. "Sign your first sponsor" never came for one of four clubs that kept losing, and blocks everything behind it. The three running goals start only after all 22 goals.
- "Grow to 40 members" needs level 4 in practice (rating 65-76 %, 48 admitted at level 3). "Train a player to skill 40": one of 36 clubs had such a player by day 150.
- **Two faults with ready-made rooms:** KI-197 and KI-198.

### PACE-002: what was changed (DR-117)
- **Rooms:** a green place always gives a door and never shuts another room (KI-197, KI-198).
- **Scout's tip** (`Club.ScoutTip`): the best scouted player who is clearly better than the weakest of the squad (worth = skill + 10-30 % of what is still in them, by age; margin 3; fee at most half of the money). Below five players it adds one, from five on it names who goes. One button; a message on the first four days of each scout report (the match alert can cover two of them). The skill bars say "up to 47".
- **24 goals:** new "Win a league match" and "Sign a player who can reach skill 45". Those two, sponsor, reputation 25, 40 members and skill 40 are *open goals*: they never hold up the list. The three running goals start at hall level 3.
- *Simulated*, 4 clubs, before -> after:

| | Before | After |
|---|---|---|
| Longest wait for something new, goals only | 29-68 days | 15-29 days |
| Longest wait, with the scout's tip followed | - | 14-17 days |
| League wins from day 80 (of 36), tip followed | 6 (goals only) | 23 |
| Best player on day 150, tip followed | 22-28 (goals only) | 34-36 |
| Money per day, day 151, clubs that buy ready-made rooms | $246-311 | $439-451 (goals only: $413-444) |

- Still open: $25,000-30,000 pile up before the $30,000 hall in most clubs (a use for money, point 4 of the proposals); 40 members still need level 4. The squad was not followed before day 40 in these runs.

## ECO-007: a use for the money before the $30,000 hall (2026-12-29, findings; built 2026-12-30, see below)
*Simulated* (`EarlyGameRuns.Money`, explicit; `Logs/Balance/money_*.txt`), 4 clubs each, 240 days, first hall with 4 tables, scout's tip followed; not playtested. Changes from day 40 on.

| Way to play | Hall level 4 (day) | Longest time without a purchase of $300+ between level 3 and 4 | Money per day, day 120 / 240 |
|---|---|---|---|
| As today | 140-153 | 24-49 days | $342-352 / $630-639 |
| Better tables (one step up per hall level) | 136-146 | 18-40 | $501-510 / $888-901 |
| $30,000 club (Willow Green Bats) first | 208-230 | 34-49 | $342-352 / $560-642 |
| Upgrade paid in stages | 141-155 | 13-15 | $363-373 / $595-696 |
| Stages and better tables | 133-148 | 11 | $527-536 / $952-960 |
| Ready-made showers, changing room, café | 178-200 | 21-37 | $226-323 / $607-691 |
| The same rooms and better tables | 167-179 | 16-28 | $232-476 / $917-998 |

- **Better tables are the best buy and nothing in the game says so:** the net cost of four competition tables at level 3 is $3,400 and they bring about $150 a day (higher fair fee), so about 3 weeks. Neither the hall panel's advice nor a goal names them.
- **Stages tried** (same $30,000 in total): sports floor $3,000 (training +10 %), bright lamps $4,500 (visitors +15 %), spectator stand $6,000 (sponsors +15 %), new front $7,500 (joining +20 %), rest $9,000. They bring about $20-55 a day: a reason to be pleased, not a new income.
- **The same gap comes back before the $100,000 hall:** $36,000-51,000 on day 240 as today, $81,000-98,000 with better tables and stages.

**Built (2026-12-30, DR-120).** Levels 4 and 5 are paid in five stages; together exactly the old price. Data: `FacilityLevel.stages` in `TrainingHallDefinition.asset`.

| Stage | Level 4 ($30,000) | Level 5 ($100,000) |
|---|---|---|
| 1 | Training plan $3,000: squad trains 10 % faster | Video analysis $10,000: +10 % |
| 2 | Open days $4,500: 15 % more visitors | City festival $15,000: +10 % |
| 3 | Sponsor evenings $6,000: sponsors pay 15 % more | Business club $20,000: +10 % |
| 4 | Member campaign $7,500: members join 20 % faster | School partnership $25,000: +10 % |
| 5 | Building work $9,000: the work starts | Building work $30,000 |

*Simulated with the real rules* (`EarlyGameRuns.Money`, 4 clubs each, 240 days, first hall, 4 tables; not playtested):

| Way to play | Hall level 4 (day) | Longest time without a purchase of $300+ between level 3 and 4 | Money per day, day 120 / 240 |
|---|---|---|---|
| Saves for the full price | 140-153 | 24-49 days | $342-352 / $655-696 |
| Better tables | 132-145 | 15-41 | $501-510 / $928-978 |
| Stages | 137-154 | 13-16 | $363-373 / $612-719 |
| Stages and better tables | 133-145 | 10-11 | $527-536 / $958-1,012 |

## MAINT-011: long balance check with stronger maintenance staff (2026-12-31)
Same simulated players with the old rules (`23f1ff7`) and today's, `BalanceRuns` and `EarlyGameRuns`. *Simulated, not playtested*; one club per kind in the long runs, so single days are chance. Day reached, before → after:

| Player | Level 5 started | First club | First National club | All but Crown Bay | Crown Bay |
|---|---|---|---|---|---|
| Efficient | 310 → 310 | 322 → 322 | 1,086 → 1,054 | 2,197 → 2,133 | 2,792 → 2,702 |
| Casual (acts every 10 days) | 400 → 410 | 430 → 440 | 1,440 → 1,320 | 2,880 → 2,490 | 3,540 → 3,050 |
| Careless (hires too many) | 610 → 580 | 630 → 600 | 1,580 → 1,490 | 3,060 → 2,700 | 3,680 → 3,290 |
| Careless, fee never changed | 1,110 → 1,150 | 1,130 → 1,270 | 2,480 → 2,630 | 4,130 → 4,030 | 4,790 → 4,610 |

- **First 120-150 days: practically unchanged** (25 clubs over 120 days, 16 over 150); nobody goes bankrupt.
- **Late game 3-14 % faster**, most for players who look in rarely: bought clubs keep their tables open with one or two workers (casual, day 2,000: 642 → 954 members).
- Payback of bought clubs 461-723 days, Crown Bay 748: one of the nine clubs checked changed (Millbrook, 512 → 474).
- Left as it is: no prices or wages changed. The simulated player replaces worn items and repairs by hand, so a player who does neither gains more than shown here.

## Known balance issues
- No reason to wait: income only grows; no failure risk → needs wages, reputation, satisfaction.
- ~~Members join regardless of price/quality~~ → M3a happiness (space, separators, comfort, value). Reputation still to come (M4).
- Since M2, capacity = tables placed × cap/table (the table above shows capacity with every slot filled). Each extra table costs $600 on top of the upgrade, so time-to-next-level grew by ~8 days per level (estimated, not playtested).
- Premium pricing: a maxed hall can hold ~1.5× fair price with a full club (+50 % income, measured in editor). Intended reward for now; review in HAP-004.
- Visitors only fill capacity members leave free; a full club earns nothing from visitors.

### Club: staff, squad, reputation (M4, DR-015)
- **Reputation 0–100** (new clubs 0) moves 1 %/day toward a target = 6 × hall level + size (15 at 40 members) + mood (±15 × size share, 0 at happiness 50) + 0.35 × average skill of the best 4 squad players + 1.5 per coach rating point (max 15). Titles: Unknown < 10, Local < 25, Regional < 45, National < 70, International.
- **Effects** (linear, none at 0): joins × (1 + 0.8 r), visitors × (1 + 0.6 r), fair fee and visit price × (1 + 0.5 r), with r = reputation/100. Best coach rating on the market = 1 + reputation/20.
- **Club coach:** $18 + $10/rating per day, covers 25 members; member happiness target + (covered share × rating/5 × 15). **Performance coach** (hall L2+): $25 + $15/rating, trains 4 squad players. Signing fee 5 days of wage, severance 3 days. Coach slots = 1 + hall level, per hall (DR-085).
- **Squad:** max 8. Wage = $2 + 0.12 × skill (fixed at signing), signing fee 10 days. Skill/day = 0.08 × hall training quality × (coach 0.6 + 0.2 × rating, or 0.4 alone) × min(1, (potential − skill)/25) × age (≤17 1.3, ≤23 1.0, ≤28 0.8, else 0.6).
- **Candidates** refresh every 7 days: 2 club + 2 performance coaches, 3 players (skill 8…20 + 0.45 × rep, potential + 10…25 + 0.3 × rep, max 98).
- **ECO-001 running costs (DR-016):** table wear 1.0/day at full use (0.25 idle), other items 0.1; maintenance repairs it at 4 % of price per point (+5 points/day catch-up); table condition < 80 % → −0.5 happiness per point. Contracts renegotiate every 90 days: coach = role wage × (1 + rep/100), player = 2 + 0.12 s + 0.006 s².
- **HAP-006 admissions & crowding (DR-021):** optimal = capacity; admission limit up to 2.5×; court time 100 − overflow share × (40 seated … 100 unseated), weight 0.20 on the member target; waiting places bench 4, lounge 8 ($450, L2); fair fee × (optimal/members)^0.75 when overbooked; reputation −0.5 per % overflow above 30 %. Balance run (estimated): optimal $15,120/30 d · ×1.2 +11 % · ×2 no gain, reputation collapses.
- **Goals** (tutorial): 9 steps, rewards $100–$1,000 (total $3,300).
- **Balance run** (EditMode, estimated not playtested; fair prices, max 6 tables, up to L4, 1 club + 1 performance coach, 4 players): day 26 $3.5k L2 41 members rep 19 · day 51 $11.6k L4 83 members rep 42 · day 151 $141k rep 58, best player skill 42, net ≈ $1,300/day. Solvent throughout. Finding: staff costs barely matter late; money needs a sink (ECO-001).
- **Balance run after ECO-001** (EditMode, estimated): lean staff (2 coaches, 4 players) day 151 $121k, net ≈ $1,130/day, wages $157/day, maintenance $96/day. Full staff (5 coaches, 8 players) day 151 $104k, rep 72, net ≈ $906/day, wages $464/day and rising with squad skill. User's save (6 tables, no staff): maintenance $82/day vs $1,224 fees; 40 days without maintenance → tables 60 %, −10 happiness (92 → 84).

## Balance process
Every change: update this table, run EditMode balance simulation (M1+), note reason in the change log.

## Change log
| Date | Change | Reason |
|---|---|---|
| 2027-01-02 | Hall level 3 paid in three stages (5 % more visitors, 5 % faster joining); money advice (ECO-010, `Feature_MidGameMoney.md`) | DR-144: 20-42 days without a bigger purchase before level 3 |
| 2026-12-30 | Hall levels 4 and 5 paid in stages with lasting benefits; advice, goal and one-tap swap for better tables (ECO-007) | DR-120: 24-49 days with nothing to buy before the $30,000 hall |
| 2026-12-27 | The shop opens in nine steps; 12 new items (SHOP-001) | DR-110: upgrading the hall offered little |
| 2026-12-26 | Crown Bay is paid in six stages with small benefits (ECO-006) | DR-092: about 680 days with nothing to buy |
| 2026-12-26 | Low-money warning, bankruptcy after 30 days in debt (ECO-004) | DR-089: debt had no end and no warning |
| 2026-12-26 | Head office: a share of each club's own income, by rank (ECO-003) | DR-088: small clubs lost money in a big empire |
| 2026-12-25 | Slower progress, 60 s day, head office, automatic fair prices (ECO-002) | DR-087: everything could be owned in ~1.6 h at 4x |
| 2026-12-02 | Price-sensitive members + fewer drop-ins (HAP-004) | DR-034: 1.5× fair paid +50 %; drop-ins out-earned members; the user chose members as the main income |
| 2026-12-02 | Sponsors (SPON-001) | DR-032. Reputation becomes money; overcrowding now also costs sponsor income. Tune after a playtest (Q1) |
| 2026-11-27 | Initial 5-level hall progression | Prototype |
| 2026-11-27 | Equipment prices: Table court $600 (L1), Spectator bench $120 (L2), Ball basket $150 (L3); sell refund 50 %. Levels now give table *slots*. | M2 placement (DR-011). Prototype values, tune after M3/M4 playtest |
| 2026-11-27 | Table colours priced: Blue = base, Green ×1.1, Black ×1.2 (Club $400/$440/$480, Training $700/$770/$840, Competition $1,200/$1,320/$1,440, Mini $180/$198/$216); sell refund = half of the colour's price; repainting to a dearer colour costs the difference, to a cheaper one is free | User request (shop shows each colour as its own card). Estimated, not playtested |
| 2026-11-29 | HAP-006: admission limit, court time, waiting lounge, crowded fair fee, overcrowding reputation | DR-021. Mild overbooking with seats pays a little; heavy overcrowding doesn't |
| 2026-11-29 | ECO-001: wear + maintenance, 90-day contract renewals at market wages | DR-016. Moderate sink; still clearly profitable late. Further levers if wanted: hall upkeep per level, big purchases |
| 2026-11-29 | M4 club: reputation, coaches, squad, goals (values above) | DR-015. Estimated; balance run shows late-game money surplus (ECO-001) |
| 2026-11-27 | M3a: no table limit; space tiers; happiness (weights 0.25/0.35/0.20/0.20); player-set fee + visit price (fair = level base × table quality); visitors (demand 0.6–0.8); comfort bench 1 / basket 1 / desk 0.5 | DR-013. Value floor −100 added after measuring that a perfect hall could overcharge with no penalty. All numbers estimated, not playtested |
| 2026-11-27 | Modular courts: tables $400/$700/$1,200 (quality 1.0/1.1/1.25), mini $180 (half capacity, 0.9), separator $25, scorer desk $60; fee and training quality scale with table quality | DR-012. Estimated (not playtested): a Training table repays its +$300 over a Club table in ~30 days at L2 (+0.1 × $10 × 10 members), a Competition table its +$800 in ~22 days at L3 (+0.25 × $12 × 12); fee rounding to whole dollars blurs small differences. Check in an M4 balance sim |

## Watching other leagues (MATCH-007, 2027-01-01)
- Ticket: `ticketPrice` of the league ($4 / 6 / 10 / 15), at the court × `courtSeatFactor` (4): $16 / 24 / 40 / 60. Each squad player who comes along pays the same seat. Booked under League.
- Squad: `watchGames` 2 games seen in a higher league = `watchDays` 1 day of training and `watchMorale` +3, once in `watchPauseDays` 7 days. *Simulated*, 14 weeks, a visit every week: 13.4 instead of 12.0 skill points for three players together (+12 %).
- Free passes (MATCH-008): worth $15 to $240 each, 3 to 5 in a season of 14 weeks. *Simulated*, every pass used: 12.3 instead of 12.0 skill points for three players together (+2 %), money practically the same.
- The guess has no stake and no reward.

## Player training (TRAIN-001, 2027-01-01)
One club, 1500 days, two seeds, *simulated* (`BalanceRuns.Check_Lessons`, lessons for everybody without a break):

| | money, seed 7 | money, seed 11 |
|---|---|---|
| without attributes | $3.97M | $3.47M |
| with attributes, no lessons | $4.27M | $3.71M |
| lessons, nobody sold | $2.66M | $2.80M |
| selling, without attributes | $4.24M | $4.38M |
| selling and lessons | $4.24M | $3.89M |

- No easy money: selling with lessons earns 0.99 to 1.05 times as much as keeping everybody without lessons (limit 1.6).
- Lessons for top players are the expensive ones: $1.0M to 1.4M in four years when nobody is sold, $0.15M when players are sold young.
- Strength of the other clubs per division stays in the same range as before.

## Second team and time-out talk (MATCH-009 / MATCH-010, 2027-01-01)
- Prizes of a coached match are the normal ones of that league. A performance coach costs the same as in the main club.
- *Simulated*, 4 seasons each (56 matches), win bonus per season: Crown Bay wins 49 alone and 54 coached, $18,375 against $20,250. A weak bought team wins 2 alone and 15 coached, $750 against $5,625.
- *Simulated*, 360 matches over mixed teams, coached with the right tactic and the fitting sentence: 247 wins, 185 when the live match is left alone, 178 calculated. That is 19 percentage points more than calculated; the test limit is 35.
- Time-out between equal teams (*simulated*, 6000 matches): none 49.4 %, other sentence 50.3 %, fitting sentence 51.1 %. The next point goes from about 50 % to 60 % (fitting) or 56 % (other), *calculated*.
