# Feature: Transfers and training programs (REGION-001)
_Last updated: 2026-12-31 · Status: done, not checked on the phone_

## Player goal
Build a squad that wins matches, or train players and sell them at a profit.

## The market is open every day (ECO-009, DR-129)
- No transfer windows any more: once the league has started you can buy, list and sell on any day. Older saves with a closed window are open at once.
- Computer clubs trade once a week; every 14 days some free agents leave and new ones come; every 49 days prices a club refused and the limits on its deals start afresh (`roundDays`, `tradeEveryDays`, `freeAgentDays`).
- **Value** comes from skill, potential, age and contract (`TransferMarket.Value`).
- **Since TRAIN-001** the value also counts an outstanding attribute (up to +8 %), a clear weakness (down to -5 %) and the last 10 singles in the league (7 % either way). See `Feature_Training.md`.
- **Sell:** Squad tab → List for transfer, with a price. Clubs that need and can afford the player bid. Bigger clubs also ask for your best players without being asked; refusing an ambitious player lowers their morale.
- **Buy:** Transfers tab → filter (would join you, talents, no club, everybody; players you can buy right now come first, except under Everybody) → Buy at the asking price, or offer 85 %. The club must accept and the player must want to come.
- Computer clubs trade among themselves; notable moves are news.

## Limits against easy money
- No sale for 30 days after a player joined; players from your own clubs 210 days.
- Scouted players' signing fee includes half of their value above $1,000.
- Buyers can't spend more than their budget. The squad limit stays 8.

## Training programs
Per player, with a squad default: Balanced, Intensive, Technique, Match preparation, Fitness, Talent camp (age 21 or under, needs a 4-star performance coach, up to +5 potential), Rest. Each has a daily cost; the talent camp only for players it can help, the others train normally, free (DR-128). **Freshness** (0–100) affects match strength and training speed.

## Code
`Simulation/TransferMarket.cs`, `Simulation/TrainingPrograms.cs`, `UI/ClubUI.Transfers.cs`; tests in `TransferTests.cs`.

## Balance (simulated, 2026-12-25)
A small club trading players about breaks even; a famous club earns about $1,700 a day from transfers. League strength after 6 seasons: 39 / 55 / 78 / 96 from Local to International.

**After opening the market every day (simulated, 2026-12-31, one club, 1500 days, money at the end):** without trading $3.20M → $3.27M, selling trained players $5.11M → $4.73M, buying and selling $0.75M → $0.46M. Buying a club to sell its players still loses money. League strength after 6 seasons 41 / 55 / 78 / 91.
