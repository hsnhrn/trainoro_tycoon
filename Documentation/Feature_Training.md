# Feature: Player training with 13 attributes (TRAIN-001)
_Last updated: 2027-01-01 · Decision: DR-141 · Status: built on the PC, not on the phone yet_

## Player goal
Scout a player, see what they can do, train a weakness, win matches, sell at a profit.

## Attributes
- Forehand, Backhand, Topspin, Serve, Serve return, Blocking, Footwork, Speed, Reflexes, Consistency, Tactics, Stamina, Mental strength (`Simulation/PlayerAttributes.cs`).
- `Skill` is still the overall rating. An attribute is stored as its distance from it; the weighted distances add up to 0. Whatever changes the skill moves all attributes along.
- Natural strengths come from `ProfileId`, playing style and age and are never saved. Only trained distances are. A player keeps both when changing clubs.
- Ceiling: potential plus natural talent, at most 100. One point raises the overall rating by the attribute's weight (0.06 to 0.09).
- Near the limit a session brings almost nothing (below 0.05 no lesson is sold). The page then says why: rating and potential (within 5), this attribute's own limit (within 3), or another exercise.

## Lessons with a coach
- 52 exercises, four per attribute, each with a drill of the coaching catalog (`Simulation/TrainingExercises.cs`). 1 to 3 days, easy to hard, paid at the start.
- Performance coaches of the main hall give all of them, club coaches there only the easy ones (60 % effect).
- **Specialities:** each performance coach has one field, two from 4 stars, fixed by the coach's id. In the field: +35 % gain, +10 points chance. Wages are unchanged.
- The result comes at the end: nothing, better, or much better (1.6 times). The luck comes from player and day, so loading again changes nothing.
- The same exercise within 14 days brings 20 % less each time (least 30 %). Above 70 and 85 points gains shrink and fees rise steeply.
- Coach gone: fee back. Player sold or released: fee lost, the game says so before.
- **Scene:** camera to a table, the coach explains, they play the exercise, about 15 seconds, can be skipped. It is left out when there is no free table, one of the two is changing, another hall is shown or walk mode is on.

## Training with you
- "Train it yourself" on the player's page: free, in the same one session a day as "Train together". Stars decide the gain, 0 stars bring nothing. Worth 60 % of "Train together" in overall rating, but all of it in one attribute.

| Challenge | Trains | 1 / 2 / 3 stars |
|---|---|---|
| Forehand rally | Forehand, Topspin | 2 / 6 / 11 balls onto the star in one rally, 3 tries |
| Backhand rally | Backhand | the same |
| Serve accuracy | Serve | 4 / 7 / 10 of 12 serves, the zone gets smaller |
| Footwork | Footwork, Speed | 6 / 10 / 13 of 16, left and right in turn |
| Reflexes | Reflexes, Serve return | 8 / 12 / 14 of 16 quick balls hit in time (a swipe too early or too late brings the ball back, but doesn't count) |
| Hard balls, Targets, Long rally (as before) | Blocking / Tactics / Consistency, Stamina, Mental strength | as before |

The youth group's Lesson brings as much as before, most of it in the child's weakest attribute.

## In matches (`Simulation/MatchProfile.cs`)
Only distances from the own overall rating count, in skill points, together at most 3:
- serve against serve return, by who serves; mental strength from 8 points on in a close game; stamina from the fifth game on;
- Attack uses topspin and forehand, Defend blocking and consistency, Target the backhand their backhand.

Calculated league, cup and Grand Masters matches use the average. Your own swipe matches don't change. A live match begun before the update goes on without it.

## Market value
The old value times a factor: outstanding attribute up to +8 %, clear weakness down to -5 %, last 10 singles in the league up to 7 % either way.

## Measured by simulation (not playtested)
- Growth in 80 days, four players: 1.12 times with one coach, 1.15 with two, 1.23 with four, lessons all the time.
- Drills with a scripted player: beginner 0.6 to 1.2 stars, average 1.4 to 2.1, good 2.5 to 2.9, 28 to 47 seconds.
- Match effect between random players: 0.69 skill points on average. Live without help 54.4 % of games, calculated 55.2 %.
- Money: see `EconomyDesign.md`.

## Save
Optional fields only, no version change: `profileId`, `trained`, `singles`, `log`, `lesson`, and `profile` of a live match's players.

## Switch and tests
`Club.AttributesEnabled`, off in tests, on in the game. Tests: `PlayerAttributeTests`, `PlayerTrainingTests`, `SquadDrillTests`, `MatchProfileTests`, `YouthTests`; long run `BalanceRuns.Check_Lessons`.

## Not included
Focused training for bought clubs' teams, coaches getting better, new models or animations.
