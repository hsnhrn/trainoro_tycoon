# Feature: Leagues and competitions (SYS-004)
_Phase: 5 · Milestone: M7 · Status: **agreed 2026-12-02, phase A + tournaments done 2026-12-03** (implementation and numbers: DR-035)_

> **2026-12-25 (REGION-001, DR-079, DR-082):** the league's clubs are the 31 clubs on the region map. All four divisions are played every week with real tables; the best two go up and the last two go down. We still need the next division's reputation to go up. At Crown Bay the club also hosts the **Grand Masters** once a season. Transfers: [Feature_Transfers.md](Feature_Transfers.md).

## Player goal
Give the squad a purpose. Today players train and raise reputation, but never play anyone. With this feature the club's team plays in a **league against rival clubs**: a match every week, a table of standings, promotion to a higher division, prize money and reputation for winning. Signing better players, hiring a performance coach and a good training hall now pay off on match day.

## Rules / behaviour (recommendations; open points in Q1–Q6)

### League and divisions
- **Divisions:** four, matching the reputation tiers: **Local, Regional, National, International**. A new club enters the Local division.
- **The league:** each division has **8 teams**: the club plus 7 fictional rival clubs ("Riverside TTC", "Harbour Spin"…). Their strength sits around the division's level, with a stronger and a weaker side.
- **Season:** 14 rounds (everyone plays everyone home and away), **one match every 7 game days** (about 35 s at 1×), so a season lasts 98 days. A short break follows before the next season.
- **Standings:** 2 points for a win, 1 for a draw, then match difference.
- **Promotion and relegation:** the top 2 go up; the bottom 2 go down (none below Local). Promotion needs the division's minimum reputation (Regional 25, National 55, International 85); otherwise the club stays and the next team up goes.

### Matches (statistical, not a point-by-point replay)
- **Team format:** 3 players per team; each plays each of the opponent's three, so **9 singles**. The first to 5 wins the match.
- **One game:** the win chance comes from the skill difference, with a little form luck: P(win) = 1 / (1 + 10^(−Δskill / 25)). Equal skill is 50 %; 25 points better is about 91 %.
- **Lineup:** by default the club's **3 best players** play. The player can set the lineup in the League tab (Q4).
- **Experience:** players gain a little skill from each match (about 2 days of training), more against stronger opponents.
- **Home matches** are shown in the hall: the 3 players play at a table, spectators sit on the benches, and the scoreboard shows the score (Q3).

### Money and reputation
| Division | Entry fee per season | Win bonus | Season prize (1st / 2nd / 3rd) | Reputation per win |
|---|---|---|---|---|
| Local | $200 | $50 | $1,000 / $500 / $250 | +0.5 |
| Regional | $800 | $150 | $4,000 / $2,000 / $1,000 | +0.7 |
| National | $3,000 | $500 | $15,000 / $8,000 / $4,000 | +1.0 |
| International | $10,000 | $1,500 | $50,000 / $25,000 / $12,000 | +1.5 |

- **Losses:** reputation −0.3 each. Relegation −3 reputation. Promotion +5 reputation and a toast.
- **Away matches:** travel costs 10 % of the win bonus.
- **Sponsors:** a new bonus target, "Win the division" / "Finish in the top 3".
- **Goal:** a new goal, "Win your first league match" ($300).

## UI touchpoints
- **CLUB → MATCHES → League tab:**
  - the division and standings table (club highlighted), and the next match (opponent, their strength, home or away, days to go);
  - the lineup (3 of the squad, the best by default) and the last results with game scores;
  - the season prize and promotion line.
- **Match day:** a toast with the result ("Won 5–3 at Harbour Spin: +$150, reputation +0.7").
- **Hall (home matches):** the squad plays at a table, with spectators and a scoreboard (Q3).
- **Finance:** new categories *Prize money* and *League fees*.
- **Trends:** league position over the season.

## Data
- `LeagueSettings` on `ClubSettings`: divisions (rival strength range, fees, prizes, reputation), the season format, the game-win formula constant (25), experience and rival-club names.
- `League` (plain C#, testable): the season, fixtures, standings, match simulation, promotion and relegation.
- **Save v10:** division, season day, standings, results and rivals.

## Edge cases
- **Fewer than 3 squad players:** the club plays with empty slots, which lose their games. A warning shows before match day ("Sign at least 3 players").
- **A player released mid-season:** the lineup refills from the squad.
- **Old saves:** the club enters the Local division at the start of the next week.
- **Money:** if the club can't afford the entry fee at season start, it sits the season out, with a notice.

## Acceptance criteria
- [ ] AC1: Win chance per game follows the formula (tested). A stronger team wins more often over many matches (seeded test).
- [ ] AC2: A season is 14 rounds, one every 7 days; standings are correct (points, match difference); fixtures are home and away.
- [ ] AC3: Promotion and relegation work, including the reputation requirement.
- [ ] AC4: Money and reputation are booked per match and season (fees, bonuses, prizes, travel).
- [ ] AC5: Balance: a well-trained squad (best 3 around the division level) finishes mid-table to top; prizes are a meaningful but secondary income (under 25 % of a well-run club's income).
- [ ] AC6: Save v10 round trip; v9 migrates.

## Open questions (for the user)
- **Q1: Team format:** 3 players, 9 singles, first to 5? Recommended: **yes**; simple and close to real club leagues.
- **Q2: Pace:** a match every 7 game days, 14-round seasons (98 days)? Recommended: **yes**.
- **Q3: Home matches in the hall:** show them now (the squad plays at a table, spectators, scoreboard), or only as results first? Recommended: **results first (phase A), the hall view in phase B**.
- **Q4: Lineup:** automatic (best 3) with an optional manual choice? Recommended: **automatic, with manual choice in the League tab**.
- **Q5: Individual tournaments:** weekend tournaments where single squad players win prize money and reputation, alongside the league? Recommended: **later (phase C)**.
- **Q6: Money scale:** fees and prizes as in the table above (prizes under 25 % of income)? Recommended: **yes, tune after a playtest**.

## Phasing
| Phase | Content |
|---|---|
| A | League simulation (divisions, rivals, fixtures, match sim, standings, promotion / relegation, money, reputation, experience), League tab, toasts, goal, save v10, balance tests |
| B | Home matches shown in the hall (squad at a table, spectators, scoreboard), match-day sounds |
| C | Individual tournaments; named rivals linked to localities (LOC-001) |

## Estimate
- **Phase A:** about 1–2 working sessions.
- **Phases B and C:** about 1 session each.

## Coached match in the arena (MATCH-006, DR-131)
- COACH THE MATCH LIVE loads the arena of your division: Local 14 and Regional 28 spectators (Regional arena), National 120, International 380 with a light show in the opening shot.
- Shown (`MatchHighlights`): the first two points of a game, two after a new tactic or a time-out, close scores from 8 on (two a game), the deciding point, the last point of a game, and one after six points in a row that only passed. "Shown: little" shows fewer.
- Tactics in the picture (`RallyPlanner`): Attack = more topspins, flicks and smashes, short rallies; Defend = a step back, chops, blocks, lobs, long rallies; Target the backhand = nine balls in ten to the opponent's backhand corner. Opponents play the way their style says.
- **Opponents react:** everybody starts a game in their usual way. When your tactic has beaten them for 5 points, or they are 4 points down, they may change (20 % per point, at most twice a game), never into a way your tactic beats too. About 1 change a game. A team that finishes alone meets opponents who keep their way.
- **You notice:** the next two points are shown, then your bench calls what the opponent does now and the match waits 2.8 s. A sign over the buttons says after two points whether the tactic works, has no effect or doesn't work. The line with the answers is gone; the rules stand in CLUB → MATCHES → League.
- **What coaching is worth** (*simulated*, 3000 matches between equal teams, no time-out, no deciding point by hand): always wrong 38 %, always Balanced 49 %, right at the start and never changed 50 %, only following the sign 61 %, reacting to the bench 62 %, always right at once 66 %.
- Camera: turns to the table again 2.5 s after you have looked round.
- The match counts in the league as before; leaving early lets the team finish without you.

## Time-out talk (MATCH-010, DR-138)
- TIME-OUT: the player comes to you, the match waits, you choose one of four sentences. It counts as used only when you choose.

| Sentence | Fits when |
|---|---|
| Forget the score. One point at a time. | behind |
| You are the better player today. Keep going! | leading |
| Breathe. Play safe and let them make the mistake. | close score, 8 points or more; also level early in the game |
| Be brave: attack the first ball! | 3 or more points lost in a row |

- If more than one fits: lost in a row, close late score, behind, leading.
- Effect on the next point: +18 skill points for the fitting sentence, +10 for the others, fading over 8 points of that game (`LiveMatch.TalkFits`, `TalkOther`, `TalkPoints`). A main squad player also gets +2 morale (`ClubSettings.timeoutTalk`).
- The player's answer shows how well it worked.

## Coaching a bought club's team (MATCH-009, DR-138)
- **Hall:** the team trains there in its own shirts, the performance coach comes once both players are at the table. TALK, TRAIN, PLAY, COACH THEM, FIX, USE and WORK as in the main hall.
- **CLUB window of that club:** Squad (line-up, TRAIN TOGETHER), Staff (performance coaches: "Training n/4 players here"), League (tactic, COACH THE MATCH LIVE in the last two days).
- **Message bar** names the club; with several matches the messages take turns. A match left in the middle goes on later, for each team.
- Your own team's match can't be watched with a ticket any more; the button says COACH.
- In the test club: TEST → My second team.
- **Code:** `League.Teams.cs` (record per team, `Trainee`), `LiveMatchUI.cs`, `ClubLifeDirector.SquadTraining.cs`, `.Kits.cs`, `.Arena.cs`. Tests: `TeamCoachingTests`, `LiveMatchTests`.

## Watching other leagues (MATCH-007, DR-134)
- **Where:** CLUB → MATCHES → League → another league. Leagues above yours show WHAT WAITS FOR YOU HERE; every other league shows its four next matches.
- **Ticket:** for one match until its match day; one per match. Seat, team to cheer for, guess, squad (the line-up, one seat each).
- **Arena:** the same three as for coached matches. Stand: your seat, from above. Court: your seat, behind the table, from above. A drag looks round. No coaching, no deciding point by hand.
- **Mood** (`CrowdMood`): starts at 0.3; clap +0.09, cheer +0.13, flag +0.11, × 1.5 for your team's point, × 1.5 at the end of a game; within 3 s after a point; noise in a rally −0.15; full = wave, back to 0.4. It changes how many join in and how loud the hall is, nothing else.
- **Going on (MATCH-008, DR-135):** the ticket keeps the place; the button on the league page says GO ON at 2 : 1. Games seen before and after a break count together for the squad.
- **Free pass (MATCH-008):** every 3 to 5 match weeks (`passWeeksMin`, `passWeeksMax`), on the day after a round, for the strongest match of the highest league that isn't ours. Shown in the bar at the top and as a golden button on the league page; you still choose the team you cheer for and a guess. Code: `League.Pass.cs`. In the test club: TEST → Free pass now.
- **Code:** `League.Watch.cs` (tickets, results), `ClubUI.Watch.cs` (page, ticket window), `WatchMatchUI.cs` (screen), `WatchSeats.cs` (seats, views), `ClubLifeDirector.Watch.cs` (you, squad, wave, flag), `MatchScoreBar.cs` (score line shared with the coached match).
