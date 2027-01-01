# Feature: Sponsors (SPON-001)
_Phase: 5 · Milestone: M7 · Status: **done 2026-12-02** (DR-032; Q1–Q4 answered by the user: recommendations accepted)_

## Player goal
Turn a good reputation into income. Companies offer sponsorship contracts that pay every day, and better offers come with a better reputation. They expect the club to stay reputable: if reputation falls below their minimum (for example through overcrowding, unhappy members or a weak squad), they warn you and then leave. This closes the loop from your admissions idea: **overcrowding → reputation down → sponsors leave → less money**.

## Rules / behaviour
- **Offers** arrive with the weekly candidate refresh: 2 offers, drawn from the tiers the club's reputation reaches.

| Tier | Needs reputation | Example sponsor (fictional) | Pays / day | Signing bonus | Contract |
|---|---|---|---|---|---|
| Local | 10 | "Riverside Sports Shop" | $30–60 | 5 days' pay | 60 days |
| Regional | 25 | "Harbor Savings Bank" | $80–140 | 5 days | 90 days |
| National | 45 | "Volt Energy Drinks" | $200–320 | 7 days | 120 days |
| International | 70 | "Apex Table Tennis Gear" | $400–600 | 10 days | 120 days |

- **Slots:** 1 sponsor at Local, 2 from Regional, 3 from National reputation, so slots grow with the club's name.
- **Minimum reputation:** each contract keeps the tier's threshold. Below it, the sponsor gives a **14-day warning** (alert bar + card). If reputation hasn't recovered by then, they leave. There's no penalty beyond the lost income.
- **Bonus target (optional, one per contract):** for example "Reach 60 members", "A squad player at skill 50" or "Reputation 50". It pays a one-off bonus of 10 days' pay when met during the contract.
- **Renewal:** at the end the sponsor offers to renew at the current tier's rate. You accept or let it lapse.
- **Brand names are fictional**, generated from word lists. No real companies, except Trainoro, the owner's own app (DR-133).
- **Money size (estimated):** at reputation 60 two national sponsors add about $500/day. That's a third on top of a well-run L4–L5 hall's fees, so reputation is worth defending.

## UI touchpoints
- Club window: new **Sponsors** tab with current contracts (pay, days left, minimum reputation, bonus target, warning state) and offers (accept with the signing bonus, or ignore).
- Finance: new income category **Sponsors**.
- Alert bar: "Harbor Savings Bank will leave in 9 days: reputation 22 is below their minimum 25".
- Hall: the existing club banner shows the main sponsor's name and colour (placeholder text banner) — optional, see Q3.
- Goals: one new goal "Sign your first sponsor" (reward $300).

## Data
`SponsorSettings` on `ClubSettings`: tiers (min reputation, pay range, bonus days, contract days), slots per tier, warning days 14, offer count 2, name word lists. Save v8: contracts + offers + RNG (already saved).

## Edge cases
- Reputation drops below several sponsors' minimums at once: each warns separately.
- Offers older than the next weekly refresh disappear.
- Old saves: no sponsors, offers start at the next refresh.
- Balance: sponsor pay must not make overcrowding worth it. The balance run checks that the ×2 policy (reputation collapses) ends with less sponsor money than the optimal policy.

## Acceptance criteria
- [x] AC1: Offers only from tiers the reputation reaches; slots enforced; signing pays the bonus once.
- [x] AC2: Daily pay in Finance "Sponsors"; contract ends after its days; renewal offer.
- [x] AC3: Below minimum → 14-day warning → leave unless recovered; recovery cancels the warning.
- [x] AC4: Bonus target pays once when met.
- [x] AC5: Balance: optimal vs ×2 overcrowding — overcrowding loses its sponsors.
- [x] AC6: Save v8 round trip; v7 migrates.

## Test plan
EditMode: offers per tier, slots, signing, daily pay, expiry, warning/leave/recover, bonus, save, balance. Play Mode: sign on the user's save, push reputation down by overcrowding → warning → leave.

## Result (2026-12-02)
- **Code:**
  - `Simulation/Sponsors.cs`: `SponsorSettings`, `SponsorBook`.
  - `Club.Sponsors`; `ClubSimulation.TrySignSponsor` / `DeclineSponsor`.
  - Finance category `Sponsors`; save v8.
  - Goal 10 "Sign your first sponsor" ($300).
  - UI: CLUB → MONEY → Sponsors tab; the alert bar; toasts; the hall banner shows the main sponsor (`SponsorBannerView`).
- **Tests:** 11 new EditMode tests (`SponsorTests`), 215/215 total.
- **Balance run** (L3 hall, 120 days, sign everything):
  - optimal: $21,360 / 30 days, of which sponsors $6,240 (29 %), reputation 38.6;
  - ×2 overcrowding: $15,120, sponsors $0, reputation 0.8.
- **Play Mode** on the user's day-2583 save:
  - v7 → v8 migration; 2 offers at the weekly refresh;
  - both signed through the buttons (bonuses paid, $762/day); the goal completed;
  - warning → alert bar → recovery toast; banner text;
  - save/load kept both contracts; 0 errors.
  - The save was backed up first and restored afterwards.

## Risks / open questions (answered 2026-12-02: all recommendations)
- **Q1: Amounts.** Is "two national sponsors ≈ +⅓ income" the right weight? Recommended as a start; tune after a playtest.
- **Q2: Warning time:** 14 game days (≈ 70 s at 1×) before a sponsor leaves? Recommended.
- **Q3: Sponsor banner in the hall** (name on the existing banner, placeholder)? Recommended: yes, small and cheap.
- **Q4: Bonus targets:** include them now (more goals to chase) or keep contracts plain? Recommended: include.
- Estimate: about one working session.


## Rework 2026-12-03 (SPON-002, DR-035)
The user asked: show every sponsor (walls, separators, squad shirts), more pay = more visibility by category, no random offers, sponsors follow the squad's results, rival clubs with their own sponsors, and transfers both ways.
- **Categories:** Title 1 (main banner, 40 % of separator boards, shirts after CHAR-006) · Premium 2 (own wall banner, 20 % each) · Partner 3 (small wall sign, 5 % each) · Supporter 4 (boards only).
- **Offers only from results** (at most 2 a week, each with a reason); sponsors move to better rivals and back. Pay by division and category.
- Details and measured balance: DR-035. Q1–Q4 above are superseded where they differ.

## Trainoro (BRAND-001, DR-136; signing and leaving since BRAND-003, DR-137)
- **Asks first:** after the first league match (older clubs: next game day) a front page (`NewsDesk.TrainoroAsks`, picture `UI/Scenes/trainoro.jpg`) leads to its offer on the sponsor page; the message bar says it too until it is answered. Partner pay of the current league ($15 / 40 / 100 / 225 a day), signing bonus once, no end, no target.
- **"No thanks" or leaving:** the offer stays on the page (`Sponsor.Quiet`), no reminder, no second bonus after leaving.
- **Own place:** the three Partner places stay free. `OthersCount` leaves Trainoro out (page "n/10", ambition, tutorial); the goal "Sign your first sponsor" counts it.
- Never sponsors a rival. Boards and wall sign show its logo on violet (`Resources/Decor/TrainoroSign.png`). A "trainoro.com" button on its row opens the home page in the browser after a question.
- **Separators:** prints from `Resources/Decor/TrainoroBarrier.png`; none without the contract, 1 in 3 while it is the only sponsor (`trainoroAloneShare`), then the normal share.

## Leaving a sponsor (BRAND-003, DR-137)
Every signed sponsor has a **Leave** button with a question. The contract ends at once and the signing bonus is paid back (`SponsorBook.CanLeave` / `TryLeave`); without that money it is refused. The place and the company are free again.

## Shirts (BRAND-001, DR-136)
| Place | Who |
|---|---|
| Chest | Title sponsor; until one is signed Trainoro |
| Front, below the chest | best-paying other sponsor |
| Back, top | Trainoro, while it is signed |
| Back, below | next best-paying sponsor |

- Code: `SponsorBook.ShirtNames(clubId, league)` → `UI/ShirtPrints.cs` (one picture per team) → `Shaders/Character.shader`. Places per body: `*_PrintRects.json` (`ArtSource/Characters/scripts/brand001_print_places.py`), into the materials with `CharacterBuilder`.
- **Chest (BRAND-002, 2027-01-01):** 25 to 28 cm wide and 9 to 10 cm high depending on the body (before 24 × 8), every name of two words in two lines. It ends below the badge and above the band of shirt cut 3. The badge keeps its place (`_BadgePlace`, from the first CHAR-006 rectangle).
- Other clubs wear their own sponsors; clubs in leagues you only watch get invented names fixed by club id.
