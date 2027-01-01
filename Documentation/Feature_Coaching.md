# Feature: Varied training, faults and coaching (TECH-001…006)
_Spec written 2026-12-16 · Decision: DR-065 · Plan approved by the user 2026-12-16_

> Lessons for one attribute, coach specialities and the five training challenges: `Feature_Training.md` (TRAIN-001).

## Why
Every rally in the hall used to look the same: one pendulum serve, then random forehand drive / backhand / smash. The user asked for:
- players who train different drills, serves and receives, using the Trainoro app's knowledge;
- coaches who see what goes well and what doesn't, name a fault, explain the fix and show it;
- the manager spotting and correcting faults: by choosing an answer, or by playing;
- players asking questions answered as multiple-choice questions (MCQs) with one right answer;
- the manager playing in third person.

## Source of truth: the Trainoro app
`Tools/TrainoroExport/export_coaching_catalog.py` runs the app's own Dart catalogs (read only) and writes `Assets/Trainoro/Resources/Technique/coaching_catalog.json`:

| Content | Count |
|---|---|
| Drills (with focus areas, setup, stroke sequences with landings in cm, mistakes) | 54 |
| Serves (with spin and reading / return cues) | 16 |
| Receives (each with the serves it answers) | 12 |
| Skill-check MCQs | 18 |
| Metric cues ("problem → fix") | 45 |
| Labels | 24 |

Re-run the exporter when the app's catalogs change. Ball physics is ported 1:1 from the app (`BallPhysics`: drag 0.126, Magnus 3.4e-3, restitution 0.8, spin-friction bounce, spin decay, 1/480 s step).

## TECH-002: How a visit is planned (`SessionPlanner`)
- **Level:** squad players' level comes from skill (≥ 60 advanced, ≥ 30 intermediate). Members' level is rolled, weighted by reputation. Coaches play at advanced level.
- **Blocks:** warm-up (crosscourt drives, simple serve, half the error rate) → 1 main drill (2 when a coach focuses on a fault) → serve & receive → practice game. A robot table plays one multiball drill. The match table plays games only.
- **Drill choice:** candidates are drills that fit the table (partner or multiball) and are at most one level above the player. Weight = need (×3 when the drill's focus areas cover one of the players' faults) × neglect (grows with time since the drill was last done here, capped at 4) × 1.5 at the player's own level. A coach picks the best focus match outright. Recently done drills are remembered: saved per squad player, kept per hall for members.
- **Serves:** a repertoire of 2 / 3 / 5 serves for squad players (by level, seeded) and 1–3 for members. The same serve is never used 3 times in a row; about 30 % are long.
- **Receives:** the answer comes from the receive catalog for that serve. The chance of a good read is 70 / 85 / 95 % by level. A misread takes the app's outcome (net or long).
- **Rally strokes:** in a drill they follow the drill's stroke sequence and landing spots. In free play a reply table follows the incoming ball (short backspin → push / flick; long backspin → loop; topspin → block / counter / loop; high → smash).
- **Errors:** chance = stroke base × level factor (beginner 1.6, intermediate 1, advanced 0.6) × 1.5 when a fault affects the stroke.

  | Stroke | Base error rate |
  |---|---|
  | Push | 4 % |
  | Drive | 6 % |
  | Block | 6 % |
  | Loop | 10 % |
  | Flick | 14 % |
  | Smash | 18 % |
  | Serve | 3 % |

  The direction (net / long / wide) comes from the fault. Error balls fly with `BallPhysics`.

## TECH-003: Faults (`TechniqueFaults`)
12 faults, each taken from the app's metric rules or a drill's common mistakes:

| Fault | What you see on the figure |
|---|---|
| Straight legs | Knees straighten, hips lift. |
| Too upright | The spine leans back. |
| Late contact | The swing comes 0.12 s × strength late. |
| Stiff arm | The elbow straightens. |
| Arm only | The hips stay square. |
| Closed blade | The bat face tilts ±28°. |
| Open blade | The bat face tilts ±28°. |
| No recovery | Stays in the follow-through. |
| Free arm hanging | The free arm drops. |
| Low toss | The serve toss is barely thrown up. |
| Hidden ball | The serve toss goes behind the body. |
| Wrong receive | Nothing visible: it shows in the receives. |

Each fault also has a problem / fix text and a focus area. A figure shows its strongest visible fault, scaled by strength.

- **Squad players (saved):** 3 / 2 / 1 / 0–1 faults by skill (< 25, < 50, < 75, ≥ 75), strength 0.4–0.9. Training gain × (1 − 0.12 × total strength), floor 0.7. The player's coach wears the strongest fault down by 0.01 × stars × morale per day. About one new habit per player every 60 days. Old saves roll faults once (`faultsRolled`).
- **Members (one visit, not saved):** a 40 % chance of one fault.

## TECH-003: A coach's lesson (`ClubLifeDirector.Coaching`)
1. **Observe:** every stroke is counted per player: played, in, net, long (`TechniqueReport`). Evidence for a fault the player really has goes up with every stroke it affects and every error it explains. Club coaches prefer tables where someone shows a habit, and stay while one is being watched.
2. **Diagnose:** between points, once a fault has evidence ≥ 4. One lesson per player per visit.
3. **Explain (3 s):** play pauses. The coach turns to the player and talks; the fix appears over the coach's head.
4. **Demonstrate:** the player steps aside; the coach takes the bat and their place and plays 4 clean strokes of the drill chosen for the fault.
5. **Practise:** they swap back; the player plays 8 strokes of that drill and the fault on the figure fades.
6. **Result:** success chance = 0.4 + 0.1 × coach stars + 0.1 × level.
   - Fixed: −0.5 strength.
   - Not fixed yet: −0.2.

   The player gets a happy face; squad faults change in the save. Wrong receive is explained and practised, with no demonstration.
- The visit stretches while a lesson runs. A lesson stops cleanly when the pair leaves or the table breaks (everyone back in their role).
- **Person card:** "Training: <drill>", stroke summary ("FH drive 11/12 in (1 net) · BH block 5/5 in"), and "Coach: working on …". During the lesson it shows "Lesson: … / Coach: <fix>"; afterwards "Coached: Too upright: 43 % → 0 % (fixed)".

## TECH-004: Own clips (ANIM-005, done 2026-12-16)
Every stroke kind has its own clip, from the app's pose data:
- 13 rally states named like the kind;
- 6 serve states (`Serve_ReversePendulum`, `Serve_Tomahawk`, `Serve_BhBackspin`, `Serve_FastLong`, `Serve_HighToss`, `Serve_SideTopspin`).

The other 10 app serves use the nearest clip: backhand serves → `Serve_BhBackspin`, reverse tomahawk → `Serve_Tomahawk`, the rest → the pendulum `Serve`. Contacts are measured per body and clip, so the ball meets the bat also on a chop 0.8 m or a lob 1.2 m behind the table. The high-toss serve's ball is drawn 2.2× higher (same release and contact times).

## TECH-005: Questions and the table check (done 2026-12-16)
**Questions (`CoachQuestions`):** 4 options, exactly 1 right, shuffled; every option has an explanation, shown after the answer with the right one.

| Kind | Share | Source | Right answer |
|---|---|---|---|
| Skill check | 35 % | the app's skill-check catalog | its correct receive (wrong ones: "into the net" / "goes long") |
| Return a serve | 25 % | serve + receive catalogs | a receive whose `answers` include the serve, explained with its answer cue |
| Read a serve | 20 % | serve reading cues | the serve's own cue (others from serves with different spin) |
| Service rule | 20 % | ITTF Law 2.6 (5 questions) | 16 cm toss, open palm, behind the end line / above the table, visible ball, hit while falling |
| Check: what is wrong | — | `TechniqueFaults` problem text | the player's strongest fault (vs 3 other visible faults) |
| Check: what do you tell them | — | the fault's fix cue | its fix (vs other faults' fixes) |

**Player questions:** every `questionDays` (3) game days one member, visitor or squad player who is in the hall (not in a lesson) gets a yellow "?" and a toast. TALK in walk mode ("ANSWER (E)") or "ANSWER ?" on the person card opens it. Right: `rightAnswerHappiness` (+1) manager boost, happy face. Wrong: −0.5 boost (`FacilityState.LowerManagerBoost`, not below 0). Closing without answering keeps the question.

**Table check (walk mode):** an orange "!" over a playing player with a visible fault within 8 m; CHECK (X) within 3.2 m (`coachRange`). The game pauses, and the pair's visit waits while the panel is open.
1. "What is <name> doing wrong?" Wrong → "Hm, I don't think that's it." and the game resumes.
2. "What do you tell <name>?" Right → the fault drops by `fixedReduce` (half; saved for squad players), +1 boost, "(by you)" on the card. Wrong → the fault gets `wrongCorrection` (10 %) worse.

One check per player per visit. If the pair leaves anyway (hall closes, broken table) the panel closes and the table resumes.

**Hint on the body (TECH-005b):** the player the manager can check gets a pulsing orange ring round the body area of the fault and a label naming the area ("look at the racket"): racket (closed / open blade, late contact), arms (stiff arm, free arm), legs and feet (straight legs, no recovery), upper body (too upright, arm only), toss hand (low toss, hidden ball). A turned blade also gets an arrow showing where its face sends the ball (down: net, up: long). The "what is wrong" options come from the same area first, so the hint says where to look, not the answer.

**Gestures (TECH-007, ANIM-006 clips):**
- In a lesson the coach points at the fault's area (high: chest and arms; middle: racket, hand and hips; low: legs and feet), then shows the fix with their own body (knees, waist, blade, recovery hop, toss), then talks. The player listens and nods. A fix that worked earns a thumbs-up.
- In a CHECK the manager points the same way and shows the fix after a right answer.

**Panel (`CoachingUI`):** keys 1–4 answer, Enter / Space continue, Esc cancels; on a phone the options are buttons. The game keeps running behind it.

## The coach turns the racket (TECH-008)
- In a lesson on a blade-angle fault the coach points at the racket, the player holds the bat out, and the coach steps up and turns the blade right by hand (`Coach_AdjustRacket`). The player's blade goes from the faulty angle to the right one between grab and release. Then the coach steps back and the lesson goes on.
- The coach's spot comes from the player's real blade (`CharacterKit.AdjustSpot`). ANIM-007 (Codex) will make the player hold the blade still.
- **ANIM-007 (2026-12-16):** if the player has the `Player_OfferRacket` state, they hold the racket out still with that clip instead of the ready stance. During the grip (0.3 s ramp in before 0.92 s, held to 1.72 s, 0.3 s ramp out) the coach's left hand is pulled by IK onto the real blade (`Person.ReachLeftHand`, `CharacterKit.AdjustReach`); the wrist stops 6 cm short, toward the coach. Retargeted bodies hold the blade at 0.75–0.80 m, so the clip alone missed by 11–17 cm.

## The ball's path (TECH-010)
- Seen from above, a planned rally ball flies straight from the hitter's bat to where the receiver's bat was at the hit. It bounces on that line at the shot's length (short / long from the planner), keeps 85 % of its speed through the bounce (`FlightPath`), and clips the edge if it is aimed at the very side. Error balls keep the app's physics.

## You play (PLAY-001, replaces TECH-006 and TECH-012)
- **PLAY (P)** in walk mode near a game: you take the nearer player's place; they watch from the side. **STOP (P)** hands it back.
- **One swipe per ball**, once it has bounced on your side (the ball glows). Sideways aims, fast hits harder, down is a chop, a tap goes to the middle. Your figure moves and picks forehand or backhand alone. Normal speed, no stroke or serve buttons. On a PC: drag, or arrow keys / Space.
- **Match:** first to 5, at 4 : 4 the next point decides, the serve changes every point. A win takes about a minute.
- **Timing** (`SwipeRally.Judge`): perfect, good, too early, too late. Badly timed balls are soft; against every opponent but the Friendly One they can be errors.
- **Opponents** (`Opponents`, `PlaySettings.styles`): Friendly, Wall, Smasher, Trickster, Champion; a win unlocks the next one. 1 star for a win, 2 by three points or more, 3 for losing one point at most. Saved per club (`managerStars`), shown in CLUB → Reputation.
- **They raise their game** from the second point you win in a row, until you lose one; after two lost points in a row your time windows are wider.
- **Extras:** 6 flames make a power shot; an orange star on their half gives 3 flames, the golden one (once a match) a double point; a rally of 8 or more won gives 2 flames.
- **First time:** a HOW TO PLAY card before the first serve and a help line for the first balls, until you have won your first star.
- **After the match:** handshake, stars, REMATCH (R). The hall's happiness rises by `matchHappiness`, won or lost. No money.
- **Show by playing:** in a CHECK's fix question, SHOW BY PLAYING (P): 3 good shots of 5 lower the fault by `fixedReduce`. No flames or stars there.
- Code: rules `SwipeRally`, reading the finger `SwipeReader`, numbers `PlaySettings`, ball and figures `ClubLifeDirector.SwipePlay`, display `ManagerPlayUI`, score `TableMatch`.

## Going to the table together (PLAY-002)
- After a yes (PLAY, TALK to the one who asked, TRAIN) the manager walks to the table alone. Moving the stick takes over; WALK THERE lets them walk again; CANCEL calls it off. All tables busy: you both wait beside the one marked NEXT. Not moving for 5 s: walking stops and a message says so.
- After a game or drill in someone's place, the manager steps back 1.3 m so they can return (`WalkModeController.ClearStep`).
- Code: `WalkModeController.WalkAlong`, `ClubLifeDirector.MpWalkGoal`.

## Training with a squad player (PLAY-002)
- **Start:** CLUB → TEAM → Squad → Train together (goes to the first hall in walk mode), or TRAIN (T) next to a squad player. Already training at a table: you take their partner's place. Otherwise they come to a free table; someone changing or in another room finishes that first.
- **Drills:** long rally (best of 3 tries), targets (15 balls, a star every time), hard balls (15 attacks). You always serve. The better the player, the faster their balls.
- **Result:** 1 to 3 stars, skill per star, mood, a little freshness; once a day per player. Not possible below 20 freshness. STOP before the end changes nothing.
- Code: rules `SquadDrill`, numbers `PlaySettings.drill…` and `ClubSettings.managerTraining`, hall `ClubLifeDirector.SquadTraining`, display `ManagerPlayUI`, club `Club.TrainWith`.

## Playing a member at a free table (TECH-011)
**Inviting a waiting member:** PLAY within 2.2 m of a member waiting for a table (bench, standing spot, or at their table while the partner is changing) shows "PLAY with <name>". Their partner goes home; the next free table is theirs and yours (`FreeTable()` gives nobody else one meanwhile); they walk to its far end and the game starts when you are within 3.5 m of it. PLAY again cancels (they go home); 4 min without a table also cancels.

PLAY with no game in reach but an empty table nearby: a member comes in from the hall door to the far end and plays you there (a new pair of you + them; you are the pair's member until STOP, as when you take a place). You serve first, once they are in place. STOP or the end of their visit sends them home. Robot, broken, reserved, match, checked and coached tables are not used.

## Still to do
