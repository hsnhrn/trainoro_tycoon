# Table Tennis Club Tycoon — Game Design Document
_Status: living · Last updated: 2026-11-27_

## 1. Vision
Build a small local table tennis club into an internationally recognised academy. Players manage a realistic 3D club from an isometric view: place equipment, attract members, hire coaches, train players and grow the club's reputation and finances.

## 2. Pillars
1. **Authentic table tennis** — real equipment dimensions, believable training and club life.
2. **Satisfying growth** — every investment visibly changes the club (more tables, more people, better results).
3. **Readable management** — the player always sees why money, members and skills change.

## 3. Audience & platforms
Management/tycoon players and table tennis fans · Android first, iOS later, optional PC · landscape · offline single-player · sessions 5–20 min · premium or ad-free (monetization undecided — open question).

## 4. Core loop
**Members pay fees → money → buy equipment / upgrade hall / hire coaches → better training & more capacity → players improve & reputation rises → more members (and later competitions) → more money.**

## 5. Systems overview
| System | Purpose | MVP? |
|---|---|---|
| Time & speed | Daily ticks; pause/1×/2×/4× | Yes (exists) |
| Money/finance | Income, expenses, daily ledger | Yes (basic exists) |
| Facility upgrades | Hall levels raise members per table, fair prices, upkeep; unlock equipment (no table limit since M3a) | Yes (exists) |
| Grid placement & shop | Buy/place/move/sell tables, benches, robots | Yes |
| Members | Join/leave driven by **happiness** (space, separators, comfort, value for money); player-set fee | Yes (simulation since M3a) |
| Visitors | Drop-in players paying per visit on free tables; happy visitors sign up | Yes (simulation since M3a) |
| NPC visuals | Members walk in, play at free tables, leave | Yes |
| Coaches | Hire/fire, wages, raise training quality | Yes (1–2 types) |
| Club players & skills | Roster ~8 players, skill progression from training | Yes |
| Reputation | Drives member demand | Yes |
| Save/load | Local, versioned | Yes |
| Tutorial | Ten guided steps, then one-time hints (DR-093, DR-116) | Yes (basic) |
| Satisfaction (club-wide happiness) | See §5.1 | Done M3a |
| Membership types, per-member satisfaction | Depth for members | Post-MVP |
| Employees (cleaning, reception) | Upkeep/satisfaction | Post-MVP |
| Equipment durability | Maintenance sink | Post-MVP |
| Competitions, leagues, tournaments | Long-term goals, prize money | Post-MVP |
| Sponsors | Income source | Post-MVP |
| Multiple facilities / expansion | Late game | Post-MVP |
| Your own game at a table (PLAY-001) | Swipe matches to 5 against five kinds of opponent; happiness and stars, no money | Yes (exists) |
| Training with your squad (PLAY-002) | Short drills with one player a day each: up to three stars for skill and mood | Yes (exists) |
| First-person walking mode | Immersion | Deferred (post-launch) |

### 5.1 Space & happiness (M3a, DR-013)
- **No table limit.** Any number of tables fits as long as the space allows; nothing is paid until an item is actually placed.
- **Space tiers per table:** green *optimal* (7 × 4 m for a full table), yellow *medium* (6 × 3.5 m), orange *small* (5 × 3 m), red = too cramped (cannot be placed). The space between two tables is shared. Furniture may stand in the green/yellow area (it lowers that table's tier) but never in the small zone.
- **Happiness 0–100** for members and for visitors, moving 25 %/day toward a target made of **space** (tier per table), **separators** (how much of each court's edge is enclosed by separators or walls), **comfort** (benches, ball baskets, scorer's desks per table) and **value for money** (player price vs. the fair price = level base × table quality; far above fair is strongly negative).
- **Effects:** below 50 nobody joins and members leave every day; around 80 members join at the normal rate; visitors come more often when happy and when the price is fair; very happy visitors sometimes sign up.
- Formulas and numbers: [EconomyDesign.md](EconomyDesign.md).

## 6. Progression
Short: afford next table / upgrade (1–5 min). Medium: unlock hall levels, hire coaches, first player reaches skill milestones. Long (post-MVP): leagues, reputation tiers, new facilities, international academy.

## 7. Economy → [EconomyDesign.md](EconomyDesign.md)
## 8. UX → [UIDesign.md](UIDesign.md)

## 9. MVP
**In (one club, complete loop, Android):**
- Isometric camera with touch + mouse (pan, zoom, rotate)
- One hall with grid placement: buy, place, move, sell tables and benches
- Member NPCs: arrive (NavMesh), occupy a free table in pairs, play (placeholder animation), leave
- Membership fees, upkeep, coach wages; daily ledger
- 1–2 coach types that raise training quality
- Roster of ~8 club players with skill progression
- Reputation driving member demand
- Hall upgrade levels (existing system, adapted to placement)
- Pause and simulation speed
- Local save/load
- Basic tutorial
- 30 FPS on a mid-range Android device (measured)

**Out of MVP:** competitions/leagues/tournaments, sponsors, satisfaction & membership types, employees, durability, multiple facilities, advanced customization, relationships, realistic match simulation, first-person mode, iOS release, PC release.

## 10. Open questions
- Monetization model (premium vs free with optional purchases vs none).
- Do players control individual club players' training plans in MVP, or only coaches/quality?
- Is placement free-form on a grid or fixed "court slots"? (Recommendation: 0.5 m grid with court footprint 9×5 m incl. surround.)
