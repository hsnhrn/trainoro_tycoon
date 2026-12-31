# Feature: Transfers and training programs (REGION-001)
_Last updated: 2026-12-25 · Status: done, not checked on the phone_

## Player goal
Build a squad that wins matches, or train players and sell them at a profit.

## Transfer windows
- Two a season, 14 days each: around the season break and at half time. Messages announce the opening and the last days.
- **Value** comes from skill, potential, age and contract (`TransferMarket.Value`).
- **Sell:** Squad tab → List for transfer, with a price. Clubs that need and can afford the player bid. Bigger clubs also ask for your best players without being asked; refusing an ambitious player lowers their morale.
- **Buy:** Transfers tab → filter (would join you, talents, no club, everybody) → Buy at the asking price, or offer 85 %. The club must accept and the player must want to come.
- Computer clubs trade among themselves; notable moves are news.

## Limits against easy money
- No sale in the window a player joined.
- Scouted players' signing fee includes half of their value above $1,000.
- Buyers can't spend more than their budget. The squad limit stays 8.

## Training programs
Per player, with a squad default: Balanced, Intensive, Technique, Match preparation, Fitness, Talent camp (age 21 or under, needs a 4-star performance coach, up to +5 potential), Rest. Each has a daily cost; the talent camp only for players it can help, the others train normally, free (DR-128). **Freshness** (0–100) affects match strength and training speed.

## Code
`Simulation/TransferMarket.cs`, `Simulation/TrainingPrograms.cs`, `UI/ClubUI.Transfers.cs`; tests in `TransferTests.cs`.

## Balance (simulated, 2026-12-25)
A small club trading players about breaks even; a famous club earns about $1,700 a day from transfers. League strength after 6 seasons: 39 / 55 / 78 / 96 from Local to International.
