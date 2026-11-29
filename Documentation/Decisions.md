# Decision Records

## DR-001: Unity 6 + URP + Input System
- **Date:** 2026-11-27 · **Status:** accepted
- **Context:** Mobile-first realistic 3D sim; project created from the Unity 6 URP template.
- **Decision:** Unity 6000.3.29f1, URP 17.3, Input System only.
- **Consequences:** Mobile/PC render assets available; must keep shaders URP-compatible.

## DR-002: Procedural blockout before Blender art
- **Date:** 2026-11-27 · **Status:** accepted
- **Context:** Gameplay not proven; Blender/MPFB servers offline.
- **Decision:** Build the hall with an editor builder script from primitives, real dimensions.
- **Consequences:** Fast iteration; modular art kit replaces pieces in M6.

## DR-003: See-through walls and ceiling (inward-facing quads)
- **Date:** 2026-11-27 · **Status:** accepted (prototype)
- **Context:** Isometric camera must see inside; realistic light should still be blocked.
- **Decision:** Walls/ceiling are inward-facing quads with two-sided shadow casting.
- **Consequences:** No wall thickness; production kit needs a cutaway toggle that also supports first-person.

## DR-004: Runtime-built HUD for the prototype
- **Date:** 2026-11-27 · **Status:** accepted (temporary)
- **Decision:** `TrainingHallUI` builds uGUI in code with legacy Text.
- **Consequences:** Replace with prefabs + TMP (UI-003).

## DR-005: Static singletons in prototype services
- **Date:** 2026-11-27 · **Status:** superseded by DR-009 (M1, 2026-11-27)
- **Decision:** `GameClock.Instance`, `Economy.Instance` for speed; to be replaced by a composition root.

## DR-006: Skill global, docs in project
- **Date:** 2026-11-27 · **Status:** accepted (user decision)
- **Decision:** `game-development-director` lives in `~/.claude/skills/`; game docs + CLAUDE.md in the Unity project root.
- **Consequences:** Skill reusable across projects; start sessions in the Unity project folder so CLAUDE.md loads.

## DR-007: No git for now
- **Date:** 2026-11-27 · **Status:** superseded 2026-11-27 — user initialised a repo; `.gitignore` added (Unity-generated folders, IDE files, builds, signing keys excluded). Claude still does not commit/push unless asked.
- **Consequences:** No history/rollback; recommend git + Unity .gitignore before larger refactors.

## DR-008: Android first, iOS deferred
- **Date:** 2026-11-27 · **Status:** accepted
- **Context:** Development host is Linux; iOS builds require macOS/Xcode.
- **Decision:** Target Android for all device testing; plan iOS via Mac or cloud build in Phase 8.

## DR-009: M1 architecture — plain-C# simulation, GameBootstrap, JSON saves
- **Date:** 2026-11-27 · **Status:** accepted
- **Decision:** Simulation lives in `Trainoro.Simulation` (plain C#: `ClubSimulation`, `Ledger`, `FacilityState`, `SimulationClock`, `SaveData`); scene objects are views (`TrainingHallView`). `GameBootstrap` (composition root, execution order −100) creates services, registers views by stable `facilityId`, loads the save and injects into UI. Saves: `JsonUtility`, `version` field + migration hook, `save_<slot>.json` in `persistentDataPath`, temp-file + `File.Replace` with `.bak` fallback, autosave every in-game day + on pause/quit.
- **Consequences:** Logic is unit-testable without scenes; adding a facility = new view + stable id. `FacilityState` still references the `FacilityDefinition` ScriptableObject (fine for EditMode tests; revisit if we want engine-free simulation). Renaming `TrainingHall`→`TrainingHallView` kept the script GUID so scene refs survived.

## DR-010: Removed scripts are archived, not deleted
- **Date:** 2026-11-27 · **Status:** accepted (no git yet)
- **Decision:** Replaced code is moved to `_Archive/` in the project root (outside `Assets/`, not compiled) instead of deleted. Review screenshots go to `Captures/` (outside `Assets/`).

## DR-011: M2 placement model — hall levels set limits, 0.5 m free grid
- **Date:** 2026-11-27 · **Status:** accepted (user decision on both points)
- **Decision:** Hall level = max tables (1/2/3/4/4), which equipment can be bought, fees, upkeep, lighting. Capacity = tables placed × members/table. Placement on a 0.5 m grid (42 × 26 cells for the 22 × 14 m hall, 0.5 m wall margin), 90° rotation, footprints include clearance, no overlaps, entrance kept clear (2 × 2 m blocked zone). New games start with one free court.
- **Details:** A "Table court" is one item (table + net + barriers + scorer's desk, 9 × 5 m) rather than separate table and barrier pieces. Sell refund 50 %. Moving is free. `HallLayout` (grid rules) is separate from `FacilityState` (money/level rules). Save format v2 adds layouts; v1 saves migrate and keep the starter layout.
- **Deviation:** Ball robot not in M2 — real robots sit inside a court, which the no-overlap grid can't express. Planned as court equipment slots (BUILD-004, M4, with training quality).

## DR-012: M2.5 modular courts — free tables, separators, table variants
- **Date:** 2026-11-27 · **Status:** accepted (user request + decisions on all four points)
- **Decision:** The one-piece "Table court" is replaced by separate pieces: tables (Club / Training / Competition / Mini), 1.5 m separators (drag-to-place lines), scorer's desk, benches, baskets. Each table carries a **play zone** (full 7 × 4 m, mini 5 × 3 m): nothing physical inside, zones never overlap, touching is fine. **Colours** (blue/green/black) are a per-item choice and repainting is free. **Quality** scales the membership fee and training quality (capacity-weighted average); **size** scales capacity (mini = half). Separators are cosmetic until M4 (enclosure bonus, BUILD-004).
- **Migration:** save v3. Every `court_ittf` in a v2 save becomes a club table (keeping the court's id) and 16 separators at the same place (`CourtKitLayout`); new games start with the same kit as the starter layout.
- **Consequences:** Players can design any layout; more items per hall (≈ 17 per court) → watch renderer count (KI-013).

## DR-013: M3a — no table limit, space tiers, member & visitor happiness, player-set prices
- **Date:** 2026-11-27 · **Status:** accepted (user request; user chose player-set fees, visitors now, 7×4 m optimal)
- **Decision:** Hall levels no longer cap tables (`maxTables` removed); space is the only limit and purchases are charged only on successful placement. Each table has three zones: optimal 7×4 m / medium 6×3.5 m / small 5×3 m (mini 5×3 / 4.5×2.5 / 4×2). The **small** zone is the hard rule (red = rejected; old 7×4 zones contain it, so every saved layout stays valid). A table's tier = largest zone clear of walls, blocked cells, other footprints and other tables' zones *of the same tier* (shared space, symmetric). Ghosts and build-mode zone plates are coloured green/yellow/orange/red.
- **Happiness:** plain-C# `Happiness` (rules in `HappinessSettings` on the facility definition). Members and visitors each have 0–100 happiness drifting 25 %/day to a target = 0.25 space + 0.35 value + 0.20 separators + 0.20 comfort. Joins need ≥ 50 (normal rate at 80); below 50 at least one member leaves per day (up to 15 %/day). Visitors use free capacity, pay per visit and convert to members at ≥ 70.
- **Prices:** the player sets the member fee and the visit price ($0–100, steppers in the hall panel); the fair prices are level base × average table quality.
- **Deviation from plan (found in testing):** planned weights were space 0.30 / value 0.30 and a value score clamped at 0, which let a well-built hall charge $100/day with no one leaving (measured on the user's save: 2× fee → happiness 65, income doubled). Changed to value 0.35, value score floor −100 (2× fair = −80), joins stop at the leave threshold (otherwise leavers were instantly replaced). Result on the same save: 2× fee → happiness 37, 56 → 32 members in 16 days; 1.5× → stable ~63 (premium pricing pays off only in a well-built hall).
- **Save v4:** prices, happiness, last-day visitors/joined/left; v3 saves load at fair prices and happiness 70.

## DR-014: M3b — people as a "live picture" of the club
- **Date:** 2026-11-27 · **Status:** accepted (user: placeholder figures; live picture; walk/play/leave + bench waiting + mood bubbles)
- **Decision:** People are presentation only. `ClubLifeModel` (pure, tested) sets how many pairs are in the hall from tables, members/capacity, visitors and member happiness (more pairs than tables → they wait on benches; max 24 people). `ClubLifeDirector` pools placeholder `Person`s (capsule body, head, bat; members orange, visitors grey; no shadows), spawns pairs at the door, sends them to a free reachable table (spots 0.55 m beyond each table end) where they rally a ball for 25–45 s, or to free bench seats, then back to the door. Mood bubbles every 9–18 s: unhappy if club happiness < 50 or the table's space is small, happy if ≥ 70 and optimal. Walking runs at a natural pace (speed 1×/2×/4× → 1/1.3/1.9) independent of the 5-s game day; pause freezes them.
- **NavMesh:** baked at runtime from the hall shell only (equipment hidden during the bake, then carves via its NavMeshObstacles). Agent radius 0.25 m. Tables whose spots aren't reachable from the door (e.g. a fully enclosed court) are skipped.
- **Not saved:** people are rebuilt each session.

## DR-015: M4 — club staff, squad, reputation, finance panel, goals
- **Date:** 2026-11-29 · **Status:** accepted (user: "go ahead with M4"; details decided by Claude, open to change)
- **Decision:** New plain-C# `Club` (owned by `ClubSimulation`) holds reputation, coaches, squad players, weekly candidate pools and the goal index. Two coach roles: **Club coach** (member happiness bonus) and **Performance coach** (hall L2+, trains 4 squad players). Squad of up to 8 players (skill, potential, age), training daily from hall training quality × coach × distance to potential × age. **Reputation** (0 for new clubs, so M3 behaviour is unchanged) drifts toward a target built from hall level, size, mood, squad skill and coaches, and raises joins, visitors and fair prices. `FacilityState` receives these as `ClubEffects` (neutral by default). Squad players do not use table capacity (abstracted).
- **Money:** every ledger movement now carries a `FinanceCategory`; `FinanceHistory` keeps 30 closed days for the finance panel.
- **Tutorial:** 9 ordered goals (`Goals.cs`) with small rewards, shown top-centre; off by default in `ClubSimulation` (tests), on in the game.
- **RNG:** `SimRandom` (xorshift32) state is saved so a loaded game continues with the same rolls. New games seed from time.
- **UI:** `ClubUI` (code-built like the other HUDs; added at runtime by `GameBootstrap`, no scene change) with Staff / Squad / Finance / Reputation tabs; CLUB button and reputation in the top bar; hall panel shows coaching bonus, wages and the reputation share of the fair fee.
- **Save v5:** `hasClub`, `club`, `finance`. v4 saves start the club fresh; goals already achieved are marked done without rewards.
- **Not done:** coaches/players not visible in the hall (STAFF-002); ageing/contracts (PLAYER-002); late-game money sink (ECO-001). Optional `ClubDefinition` asset (Create → Trainoro → Club Definition) for tuning; defaults apply without it.

## DR-016: ECO-001 — running costs grow (wear & maintenance, contract renewals)
- **Date:** 2026-11-29 · **Status:** accepted (user chose "running costs grow"; values by Claude, estimated)
- **Decision:** (1) Every placed item has a **condition** 0–100. Tables lose 1 point/day in a full hall (25 % of that when idle), other items 0.1. **Maintenance** (hall panel switch, on by default) repairs the day's wear plus up to 5 points of older wear, at 4 % of the item's price per point: a club table ≈ $16/day at full use, a competition table ≈ $48. Average table condition below 80 % costs 0.5 happiness per point (members and visitors). (2) Coach and player wages are **renegotiated every 90 days** to the market rate: coaches = role wage × (1 + reputation/100), players = $2 + 0.12 × skill + 0.006 × skill² (skill 80 ≈ $50). New hires are priced the same way. A toast announces each change; the club window shows the next wage and days left.
- **Why:** money piled up late (user save $628k). Costs now scale with table count/quality, reputation and squad skill, so chasing reputation costs money; turning maintenance off is a real trade-off.
- **Save v6:** item condition, maintenance switch, contract end days; v5 loads with maintenance on, full condition and first renegotiation 90 days after loading.
- **Not done:** hall upkeep per level unchanged; no big long-term purchases (user may want them later); worn equipment doesn't look worn.

## DR-017: M5 — quality tiers relative to the mobile URP asset; safe-area HUD roots
- **Date:** 2026-11-29 · **Status:** accepted (Claude; user: "move to next")
- **Decision:** `GraphicsQuality` (added by GameBootstrap) applies a saved tier: **High** = the active URP asset as authored (mobile: render scale 0.8, shadows 25 m, point/spot lights), **Medium** = scale −0.1 and shadows ≤ 15 m, **Low** = scale −0.2, no shadows, only the directional light. Runtime changes go to the active asset and are restored on destroy so Play Mode never edits the project. A SETTINGS button (replaces the 30/60 FPS toggle) opens Quality + Frame rate; both saved in PlayerPrefs. Every HUD canvas builds under `UIKit.SafeRoot` (`SafeAreaFitter` follows `Screen.safeArea`).
- **Why:** savings measured earlier on the SM-A376B (lights −1.5 ms GPU, shadows −0.8 ms CPU, scale 0.6 −1.6 ms GPU) give low-end phones a real option without a second asset. No automatic tier detection yet.
- **Deferred:** UI-003 (prefab + TextMeshPro UI) — large rewrite, not needed for the prototype.

## DR-018: STAFF-002 — staff in the hall as part of the "live picture"
- **Date:** 2026-11-29 · **Status:** accepted (user: "go with STAFF-002"; details by Claude)
- **Decision:** Presentation only, inside `ClubLifeDirector` (same pool, NavMesh and rally code as members). Squad players (blue shirts) train in pairs: one session per two players, max 2; a lone player trains with the performance coach. Each session gets a performance coach (red, no bat) beside the table's long side while real performance coaches remain (one figure per coach). Up to 2 club coaches (red) walk between member tables and stand beside one for 30–50 s; one coach per table. Squad sessions last 1.6× longer, show no mood bubbles and never queue on benches. Pool grows by 8 (`MaxStaffShown`); shirts are two runtime material copies. Rules (`SquadSessions`, `VisibleClubCoaches`, `CoachSpot`) are pure and tested.
- **Not done:** names on tap, real coaching animation, squad players don't take member capacity (still abstract, DR-015).
