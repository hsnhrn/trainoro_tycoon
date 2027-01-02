# Mid-game money (ECO-010), 2027-01-02

**Status:** steps 1 and 2 built 2027-01-02 (user approved both; DR-144), committed (`ba94b59`), installed on the phone. Step 3 is not planned.

## What I found
The idea was "days 40-150 have nothing worth buying". That was true on 2026-12-29. Since ECO-007 (hall levels 4 and 5 paid in stages, advice for better tables) it is only partly true. Checked again with today's rules:

| Part of the game | Longest time without a purchase of $300 or more |
|---|---|
| Day 40 to hall level 3 ($8,000, one payment) | **23-31 days** |
| Level 3 to 4, paid in stages, with better tables | 11-14 days |
| Level 4 to day 240, paid in stages, with better tables | 23 days |

*Simulated* (`EarlyGameRuns.Money`, 240 days, not playtested). Rows 1 and 3: one club per way of playing. Row 2: four clubs. Paid coach lessons are not simulated here.

**The user's own club shows a different problem** (from the phone backups, read only):

| Day | Money | What it could have paid |
|---|---|---|
| about 307 (*calculated*) | $16,500 | everything left for level 4; it was started on day **370** |
| 325 | $24,455 | the same |
| 380-409 | $28,100-33,253 | the first two stages of level 5 ($25,000); not paid by day 420 |

There was something useful to buy, and the game never said so. The only message about an upgrade is for hall level 1. Later the button just becomes active inside the hall panel. The save can't tell whether the user saw it and waited on purpose.

## The plan
### Step 1: the game says what your money can do (recommended first)
- **A message in the hall, once per purchase,** when a stage or upgrade can be paid and five days of costs stay in the bank: "You can pay City festival ($15,000): 10 % more visitors." A tap opens the hall panel. Not paid after 15 days: one reminder, then silence.
- **"WHAT YOUR MONEY CAN DO"** on CLUB → MONEY: up to three cards with price, effect and, where it can be calculated, the days until it has paid for itself. Each has a button that leads to the place. Nothing is bought without the player.
- It only uses what exists: better tables, another table, hall stage or upgrade, a coach lesson for the player with the most room to improve, a better scouted player, and later another club.
- The MONEY tile on the CLUB page shows one short line when something is ready.
- With little money or debt it stays silent: saving is then right.

### Step 2: hall level 3 in three stages
Together still $8,000. Uses the stage system of levels 4 and 5.

| Stage | Price | Lasting benefit |
|---|---|---|
| 1 Try-out evenings | $1,500 | 5 % more visitors |
| 2 Bring-a-friend weeks | $2,500 | members join 5 % faster |
| 3 Building work | $4,000 | the work starts |

Planned were 10 %: then a fee of 1.5 × the fair one earned 2.1 % more than the fair fee (test limit 2 %), so both were halved. Halls that were already upgraded to level 3 get the two benefits too, as with levels 4 and 5.

### Step 3: something new to spend on, only if still needed
For example a season project with a choice (a youth camp, a town tournament, a better team trip). Not planned in detail: steps 1 and 2 may be enough, and every new spending item needs its own balancing.

## Built: differences from the plan and results
- The message shows for three days from the day it is first on screen, and ends with a tap. Reminder 15 days after that. More urgent messages (matches, letters, tables, members leaving) come first.
- A tap goes to the **end of the hall panel**, where the stage is paid; before, one had to scroll down to find that button.
- The button offers the whole upgrade only when five days of costs stay in the bank; otherwise the next stage.
- No message for the first upgrade (level 1 to 2): the tutorial's tip does that.
- While nothing can be paid, CLUB → MONEY says what is worth saving for.
- *Simulated* (`EarlyGameRuns.Money`, four clubs each), stages and better tables. Before: the same clubs paying level 3 at once.

| | Before | Now |
|---|---|---|
| Longest wait, day 40 to level 3 | 20-42 days | 12-18 |
| Level 3 reached | day 74-91 | day 74-91 |
| Level 4 reached | day 128-153 | day 128-153 |

  With stages but without better tables one of four clubs still waits 21 days (target 20). Nobody went bankrupt.
- Running game on the PC, copies of the user's clubs: day 421 names Video analysis ($10,000) in English and German; an early club at level 2 sees "Another table, pays off in 14 days" and the three stages; a club that loses money sees nothing. 0 exceptions. Working out the list takes about 1 ms (*measured*, PC).
- Phone (SM-A376B, 2027-01-02): in the user's club the message came on day 421, the tap went to the button, stage 1 paid, the club and money pages followed, "Show me" opened the lesson. In the test club: better tables (pays off in 8 days) and a club to buy, both opened the right place. Hall 59.9 fps, 820 MB (*measured*), 0 exceptions; saves restored with equal checksums.
- Not checked on screen: the reminder after 15 days and the message for a second hall (the reminder is covered by a test).
- Known: the club card names the cheapest club, so a very rich club is shown a tiny one.

## Not included
No new income, no changed prices or wages, no new models, nothing for real money.

## Risks
- **Nagging:** one message per purchase, one reminder. Messages wait while a window for your look is open (KI-239).
- **Bad advice:** a payback is shown only where the game can calculate it. Stages and lessons show their effect, not an invented profit.
- **Faster progress:** level 3 may not come more than 5 days earlier than today (day 71-91), level 4 not more than 10 days earlier.

## How it will be checked
- Tests: message once, one reminder, silent when money is short or while building; advice never names something that can't be bought; stages add up to $8,000; old saves load unchanged; German for every text.
- Simulation: the same runs before and after. Target: no wait over 20 days between day 40 and level 3, nobody bankrupt.
- Play Mode on the PC with a copy of the user's club: on day 420 ($18,186) the message must name stage 1 of level 5, Video analysis ($10,000).
- Phone: when the user says the game is closed, saves backed up and restored.

## Files
New `Simulation/MoneyAdvice.cs` and its tests. Changed: `ClubUI.Money.cs`, `ClubUI.Home.cs`, `TrainingHallUI.cs`, `SaveData.cs` (optional fields: what was announced), `TrainingHallDefinition.asset` (level 3 stages), `de.txt`, `EarlyGameRuns.cs`.
