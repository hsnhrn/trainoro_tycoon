# Feature: Personal moods with reasons (HAP-005)
_Phase: 3 · Milestone: M4+ (gameplay readability) · Status: **done 2026-11-29** (user approved all recommendations: Q1 waiting stays yellow, Q2 names yes, Q3 standing yes, Q4 fix button yes)_

## Player goal
See **why each person** in the hall feels the way they do, and what to change. Today every face reflects the club's overall happiness and the table's space tier, and tapping it does nothing. Each figure gets its **own reason** from its own situation: on a bench, standing without a seat, at a cramped or worn table, overcharged, with a coach beside them. **Tapping a person (or the face)** shows that reason and the fix.

**Core rule: every face tells the truth.** Each reason maps to a real simulation factor (space, separators, comfort, condition, price, coaching, training). A red face always points at something that really costs happiness or money. Pure flavour lines are allowed only in green or yellow.

## Rules / behaviour

### Scenarios
Face: 🟢 happy · 🟡 so-so · 🔴 unhappy. "Sim factor" is what the reason really reflects. **NEW** means it has no sim effect yet (see open questions).

**Waiting**
| # | Who | Situation | Face | Bubble / card text | Fix hint | Sim factor |
|---|---|---|---|---|---|---|
| W1 | member/visitor | On a bench, every table busy, waited < 40 s | 🟡 | "Waiting for a free table" | More tables | Capacity (crowding) |
| W2 | member/visitor | On a bench and waited ≥ 40 s | 🔴 | "I've been waiting ages for a table" | More tables or a bigger hall | **NEW**: court time (see Q1) |
| W3 | member/visitor | No free table **and no free bench seat**: stands in a waiting spot near the door instead of leaving at once | 🔴 | "Nowhere to sit while I wait" | Add spectator benches (SHOP) | Comfort (benches) |
| W4 | visitor | Hall full: walks in, looks around, leaves | 🔴 | "Full today, I'll go somewhere else" | More tables / upgrade the hall | Visitors only fill free capacity (lost visit income) |

**Playing at a table**
| # | Who | Situation | Face | Text | Fix hint | Sim factor |
|---|---|---|---|---|---|---|
| P1 | any player | Table optimal space, court ≥ 80 % enclosed, condition ≥ 80 % | 🟢 | "Great court!" | — | Space + separators |
| P2 | any player | Table in medium space | 🟡 | "A bit tight here" | Give the table more room (EDIT HALL) | Space |
| P3 | any player | Table in small space | 🔴 | "Too cramped to play properly" | Move tables apart (EDIT HALL) | Space |
| P4 | any player | Own court < 50 % enclosed | 🟡 | "Our balls keep rolling into other courts" | Separators around this table | Separators (per-table coverage) |
| P5 | any player | Own table condition 60–80 % / < 60 % | 🟡 / 🔴 | "This table is getting worn" / "This table is worn out" | Turn maintenance on | Condition |
| P6 | any player | Club coach standing at their table | 🟢 | "The coach is helping us!" | — | Coaching bonus |
| P7 | any player | Hall has no ball basket and no bench at all | 🟡 | "No ball basket, we keep chasing balls" | Ball baskets / benches (SHOP) | Comfort |
| P8 | any player | Competition or Training table | 🟢 (flavour) | "Love playing on this table" | — | Table quality (fair fee) |

**Price**
| # | Who | Situation | Face | Text | Fix hint | Sim factor |
|---|---|---|---|---|---|---|
| C1 | member | Fee 15–40 % / > 40 % above fair | 🟡 / 🔴 | "The fee is getting expensive" / "Way too expensive for what we get" | Lower the member fee | Member value |
| C2 | member | Fee ≥ 10 % below fair | 🟢 | "Great value for money!" | — | Member value |
| C3 | visitor | Visit price > 15 % above fair | 🔴 | "Too pricey for a drop-in" | Lower the visit price | Visitor value |

**Joining and leaving**
| # | Who | Situation | Face | Text | Fix hint | Sim factor |
|---|---|---|---|---|---|---|
| L1 | leaving member | Club lost members yesterday: one leaving figure per real leaver (up to 3) | 🔴 | "I'm quitting: ‹club's main cause›" | Same as the alert bar | Real `LastDayLeft` + `Diagnose` |
| L2 | visitor | Visitors converted to members yesterday | 🟢 | "I'm joining the club!" | — | Real conversions |

**Squad and staff**
| # | Who | Situation | Face | Text | Fix hint | Sim factor |
|---|---|---|---|---|---|---|
| S1 | squad player | Has a performance coach | 🟢 | "Training with ‹coach›: +0.4/day" | — | Training factor |
| S2 | squad player | Trains alone | 🟡 | "Training alone, we need a coach" | Hire a performance coach (CLUB) | Training factor |
| S3 | squad player | At potential | 🟡 | "I've stopped improving" | Release, or sign better prospects | Skill = potential |
| S4 | squad player/coach | Renewal ≤ 10 days away and market wage higher | 🟡 | "Contract talks soon: I'll ask for $X" | Decide: keep or release | Contract renewal |
| K1 | club coach | Members > capacity covered by club coaches | 🔴 | "Too many members for me alone" | Hire another club coach | Coaching coverage |
| K2 | club coach | Coverage complete | 🟢 | "Good group today" | — | Coaching bonus |

### Choosing a person's reason
1. Collect every reason that applies to that person: their own spot (bench, table, waiting area), their role and the club-wide price.
2. Pick the **worst face**. Among equals, pick the reason with the **biggest real effect** (the factor's points in `HappinessBreakdown`). Personal situations beat club-wide ones when the effect is the same.
3. Keep the reason until the situation changes (no flicker). Re-evaluate on a slow tick (every 1.5 s, staggered), not every frame.

### Showing it
- **Bubbles:** red every 6–10 s, yellow every 10–18 s, green every 15–25 s. At most **6 bubbles on screen**, red first, so the hall doesn't fill with icons.
- **Tap a person** (or their bubble) at any time, even when paused and with no bubble showing. A **person card** opens at the bottom centre:
  - face + "Member · Mia" (random first name, see Q2)
  - the reason line
  - "Why it matters: Space costs every member −8 happiness"
  - a **fix button** (Q4) that opens the right place: hall panel, SHOP, EDIT HALL or CLUB.
  - The card closes when you tap elsewhere, after 6 s, or when the person leaves.
- **Picking:** the nearest visible person within 48 px of the tap, in screen space. That gives forgiving touch targets on the phone. Taps go through only when not over UI and not in build mode. A tap on the hall away from people only closes the hall panel; the panel opens from its button (KI-077, 2026-12-09).

## Data (configurable values & where they live)
New `MoodSettings` (serializable, on `FacilityDefinition` like `HappinessSettings`):
- Waiting: `longWaitSeconds 40`; waiting spots near the door (from the layout).
- Condition: yellow below 80 %, red below 60 %.
- Price: yellow +15 %, red +40 %, "great value" −10 %.
- Enclosure: yellow below 50 % per-table coverage.
- Bubble intervals per face, `maxBubbles 6`, re-evaluation tick 1.5 s, tap radius 48 px.
- All texts in one table (`MoodTexts`) so translation is easy later.

## UI touchpoints
- Person bubbles (existing sprites).
- New **person card** (code-built like the other HUDs, bottom centre, above EDIT HALL).
- Optional later: a mood summary line in the hall panel ("In the hall now: 9 happy · 4 waiting · 2 cramped").

## Edge cases
- Person still walking: no reason yet (card says "On the way to a table").
- Layout edit mid-session (table moved or sold): the reason is re-evaluated at once, the card updates or closes.
- Paused game: tapping still works; bubbles freeze.
- Overlapping people: the nearest to the tap point wins; ties go to the one closer to the camera.
- Squad and visitors: no member fee reasons; visitors use the visit price.
- No benches and a full hall (W3): waiting spots must stay off table zones and the entrance. Max 4 standing; anyone beyond that turns away (W4).
- Very low-end phones: the 1.5 s staggered tick and the bubble cap keep the cost flat.

## Acceptance criteria
- [ ] AC1: Each scenario W1–K2 produces the listed face and text in a pure, EditMode-tested `PersonMoodModel.Evaluate(context)`.
- [ ] AC2: A red face never appears without a matching real sim cost: tested by checking each red reason maps to a factor with impact > 0.
- [ ] AC3: Tapping a person opens a card with reason, effect and fix within one frame, with a 48 px touch radius. Works paused, blocked over UI and in build mode.
- [ ] AC4: The fix button opens the right panel for each reason type.
- [ ] AC5: At most 6 bubbles visible at once, red first.
- [ ] AC6: No people get stuck in the new waiting spots (2-minute guard, as today). 20-minute soak with no errors.
- [ ] AC7: Phone: no measurable fps loss vs today with a full hall (measured on the SM-A376B).

## Test plan
EditMode: scenario table → `Evaluate` (one test case per row), priority rules, bubble cap ordering, waiting-spot placement. · PlayMode / scripted: overcharge → C1/C3 faces; sell benches → W3 standing; maintenance off → P5; hire coach → P6/K2; tap simulation → card text. · Manual/visual: screenshots of each face type; phone tap feel.

## Assets
| Asset | Placeholder or final | Tool |
|---|---|---|
| Mood face sprites (have 3) | placeholder, runtime-drawn | Unity (code) |
| Person card panel | placeholder, code-built uGUI | Unity (code) |
| Waiting-spot markers | none needed (invisible) | — |

## Tool routing & dependencies
Unity + C# only. Builds on `ClubLifeDirector` / `ClubLifeModel` (people), `Happiness` (factors, `Diagnose`), `FacilityState` (condition, coverage, prices) and `Club` (coaches, squad). No Blender/MPFB needed.

## Risks / open questions
- **Q1: Should waiting become a real simulation factor?** Today waiting on benches is only visual: the sim limits members by capacity, not court time. Options: (a) W2 stays yellow flavour; (b) add a "court time" factor (members per table above a comfortable level lowers happiness), making more tables matter beyond capacity. Recommended: (a) now, (b) as a separate balance task.
- **Q2:** Random first names on the card ("Mia, member")? Cheap and makes people feel real. Recommended: yes.
- **Q3:** W3 changes behaviour: people with no table and no seat stand and wait instead of turning back at the door. Recommended: yes, it makes "no benches" visible.
- **Q4:** Fix button on the card that jumps to the right panel? Recommended: yes.
- Risk: bubble clutter on a small screen → bubble cap + red priority; check on the phone.
- Risk: a reason disagreeing with the hall panel numbers → both read the same `HappinessBreakdown`; AC2 test.
- Estimate: one working session for model + tests + card; half a session for the waiting spots (W3/W4) and the phone check.
