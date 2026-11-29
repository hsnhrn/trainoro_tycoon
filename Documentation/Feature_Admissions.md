# Feature: Admissions and crowding (HAP-006)
_Phase: 3 · Milestone: M4+ (core-loop depth) · Status: **Phases A+B done 2026-11-29** (user: go with recommendations — second hall and sponsors in M7). Deviation: members also value court time in the fair fee (DR-021)_

## Player goal
Decide **how many members to admit**. Today membership simply stops at the hall's capacity. After this change you set an **admission limit** and can go above the optimal number for more fee income. You then pay for it: people queue for tables, need somewhere to wait, get unhappier, and a badly overcrowded club loses reputation. The way out is the real one: more tables, waiting facilities or, later, a second hall.

> Your example: tables for 10 → **optimal 10**. Admit 11 → one person waits, fine if there's a bench. Admit 20 → half the club is always waiting: happiness and reputation drop, which costs money (fewer joins, lower fair fee, later fewer sponsors). The fix is more tables, a bigger hall or another hall.

## Rules / behaviour

### Numbers (all from today's systems, nothing invented)
- **Optimal members** = today's capacity: Σ tables × members per table (hall level), mini tables half. In the hall panel this becomes "optimal", not a hard limit.
- **Admission limit** (new, player-set): how many members the club accepts. Range: 0 … 2.5 × optimal. Default for new games and old saves: = optimal, so nothing changes until the player raises it. Joins stop at the limit; visitors only use places below optimal (unchanged).
- **Overflow** = members above optimal. They are the people who wait for their turn.
- **Waiting places** = bench seats, plus the new waiting lounge (Phase B). A bench gives 4 waiting places, a lounge 8 (tunable).

### New happiness factor: Court time (members only)
| Situation | Court time score |
|---|---|
| members ≤ optimal | 100 |
| overflow fully covered by waiting places | 100 − 40 × overflow share |
| overflow not covered | 100 − 100 × overflow share (floor 0) |

Overflow share = overflow ÷ optimal, so 11/10 gives 0.1 and 20/10 gives 1.0. The score blends with weight 0.20, re-balancing the other weights to keep the sum 1:
- 11 members, 10 optimal, with a bench: score 96 → about −1 happiness, so barely noticeable.
- 20 members, 10 optimal, with enough benches: score 60 → about −8 happiness.
- 20 members, 10 optimal, no benches: score 0 → about −20 happiness, so members start leaving unless everything else is excellent.

### Reputation
- Overcrowding above **30 % overflow** removes reputation-target points: −0.5 per % above 30 %, so 20/10 gives −35 points. Waiting places do **not** stop this: a club that's always full gets a bad name.
- Lower reputation already costs money today: fewer joins, fewer visitors and a lower fair fee (DR-015). Sponsors will read the same reputation when they exist (Phase C).

### What the player sees
- **Hall panel:** "Members 14 · optimal 10 · limit [−] 14 [+]" plus "Waiting 4 · seats 8". The court-time factor line names its cause and fix.
- **People (HAP-005):** more members than places means more figures waiting. **Long waits become red** now that waiting has a real cost (changes DR-020). New reason: "Club is overcrowded: I can never get a table" → fix: raise tables or lower the limit.
- **Alert bar / diagnosis (HAP-003):** court time becomes a diagnosable cause ("4 members have nowhere to wait: add benches or lower the admission limit").
- **Trends:** the members chart gets an "optimal" line.

## Phases
| Phase | Content | Size |
|---|---|---|
| **A (now)** | Admission limit, overflow, court-time factor, waiting places from benches, reputation penalty, hall panel, people waiting/red reason, diagnosis, tests, save v7 | ~1 session |
| **B (now, small)** | **Waiting lounge** item (seats + table football or TV corner; placeholder box), more waiting places than a bench, level 2 | ~½ session |
| **C (M7, needs your go)** | **Second hall**: new building/facility, members split across halls, camera switching, construction cost. **Sponsors**: income from reputation and tier, lost when reputation drops. Both are post-MVP features in the roadmap (CLAUDE.md deferred list) | multi-session each |

## Data (configurable values & where they live)
`CrowdingSettings` on `FacilityDefinition`: `maxLimitFactor 2.5`, `courtTimeWeight 0.20`, `coveredPenalty 40`, `uncoveredPenalty 100`, `waitingPlacesPerBench 4`, `waitingPlacesPerLounge 8`, `reputationFreeOverflow 0.30`, `reputationPerOverflowPct 0.5`. Lounge = new `EquipmentDefinition` (Phase B).

## Edge cases
- Selling tables / downgrading drops optimal below members: members above the limit leave (as today); members between optimal and limit stay but now wait.
- Limit below current members: nobody is thrown out, joins stop, and natural leaving brings it down.
- Old saves (v6): limit = optimal, so the same game as before.
- Visitors are unaffected by overflow (they only use places below optimal).
- Squad players stay outside member counts (DR-015).

## Acceptance criteria
- [ ] AC1: Limit = optimal reproduces today's numbers exactly (all existing tests unchanged).
- [ ] AC2: 11/10 with a bench costs ≤ 2 happiness; 20/10 without seats costs ≥ 15; 20/10 lowers the reputation target by about 35.
- [ ] AC3: Joins stop at the limit; lowering the limit never removes members directly.
- [ ] AC4: Balance run: overcrowding to 2× earns more short-term but ends with lower reputation and fewer members than staying near optimal (documents the trade-off).
- [ ] AC5: Hall panel, people, alert and Trends show crowding with a cause and fix; save v7 round trip; v6 migrates.

## Test plan
EditMode: court-time formula table, waiting places, reputation penalty, joins at limit, migration, balance run lean vs overcrowded. · Play Mode: raise the limit on the user's save, watch waiting figures, red reasons, alert. · Phone: later.

## Risks / open questions
- **Q1: Second hall: now or M7?** It's the natural fix for 20-for-10, but it's a new building, a facility split and camera work. Recommended: **M7**. Until then the answers are more tables, a hall upgrade (more members per table) and a lower limit.
- **Q2: Sponsors: now or M7?** On the deferred list. Recommended: **M7**, designed to read the reputation this feature already moves.
- **Q3: Waiting lounge item (Phase B) now?** Recommended: **yes**. It gives "add an entertainment facility" a real answer beyond benches.
- **Q4: Strength:** 20/10 without seats ≈ −20 happiness and −35 reputation target. Recommended as a start; tune after a playtest.
