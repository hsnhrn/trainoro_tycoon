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

## DR-019: HAP-003 — trends and the members-leaving alert
- **Date:** 2026-11-29 · **Status:** accepted (Claude; next unblocked item while M6 waits for Blender/MPFB/Git LFS)
- **Decision:** `ClubHistory` keeps 30 closed days (members, capacity, visitors, joins, leaves, member/visitor happiness, reputation), saved in `SaveData.history` (optional field, no version bump). `Happiness.Diagnose` names the biggest loss in the member target: price counted only above the fair-price score (a fair fee is never blamed), space/separators/comfort from 100, worn tables by their penalty; ≥ 2 points to count. Alert bar (top centre, under the goal) when members left yesterday or happiness < 55 and falling; text = cause + fix; tap opens the hall panel. Club window gains a **Trends** tab (three 30-day bar charts + the current biggest drag).

## DR-020: HAP-005 — personal moods; waiting stays visual
- **Date:** 2026-11-29 · **Status:** accepted (user: "go with your recommendations")
- **Decision:** Implemented per `Feature_PersonMoods.md`. Pure `PersonMoodModel.Evaluate` (worst face, then the bigger real effect via `Happiness.FactorImpact`, then personal over club-wide); director re-evaluates each person every ~1.5 s (staggered), max 6 bubbles with the last slot reserved for red. Long waits are **yellow only** (no sim cost yet; a "court time" factor would be a separate balance task). People with no table and no seat stand in the 4 entrance corners; visitors finding no room at all look in and turn away (max once per 20 s). Quits (≤ 3/day) and one sign-up per day are shown by real figures. Squad/coach figures carry real names; members/visitors random first names. Tap = nearest figure within 48 dp; card shows reason, live effect and a fix button (hall panel / SHOP / EDIT HALL / CLUB).
- **Found while testing:** pooled figures could still be read by the pair that used them before (wrong reason, risk of a stuck-guard despawning someone else) → `Person.Owner`. Agents knocked off the NavMesh by new equipment logged "Resume can only be called…" → `EnsureOnNavMesh` re-snaps or quietly despawns.

## DR-021: HAP-006 — admissions and crowding; members pay for court time
- **Date:** 2026-11-29 · **Status:** accepted (user: "go with recommendation"; second hall and sponsors → M7)
- **Decision:** Per `Feature_Admissions.md`: optimal members = capacity; player-set **admission limit** (follows optimal until changed, max 2.5×); joins fill to the limit, visitors only below optimal; selling tables trims to the limit, lowering the limit never removes anyone. **Court time** (members only): 100 − overflow share × (40 seated … 100 unseated), penalty 0.20 × shortfall (11/10 with a bench −0.8, 20/10 seated −8, unseated −20). **Waiting places**: bench 4, new **waiting lounge** 8 (sofa + TV, $450, level 2, comfort 1.5). **Reputation**: −0.5 target point per % overflow above 30 % (20/10 = −35). Waiting becomes a real cost: long waits red when overbooked, "Club is overcrowded" reason (changes DR-020). Save v7 (`admissionLimit`, −1 = follow optimal).
- **Deviation from the spec (found before coding):** with only those penalties, doubling members doubled fee income — overcrowding would dominate. Added: overcrowded members consider a lower fee fair, × (optimal ÷ members)^0.75 (they pay for court time). Balance run (L3, 3 tables, 2 benches, 120 days at the fair fee, estimated): optimal $15,120/30 d rep 38.6 · ×1.2 $16,770 (+11 %) rep 40.4 · ×2 $15,120 (no gain) rep 0.8. On the user's save (72 optimal → 108): income +8 %, reputation target −10.
- **Tooling:** "Trainoro → Update Equipment" regenerates equipment without rewriting material assets (the full build would undo the user's zone-material tweak).

## DR-022: M6 sourcing — CC0 + hand-keyed animation, CC0 audio, small reception/changing room
- **Date:** 2026-11-29 · **Status:** accepted (user choices; order M6 before M7)
- **Decision:** Animations: CC0 pack (e.g. Quaternius) for walk/idle/sit, table-tennis loops hand-keyed in Blender on the MPFB rig. SFX: CC0 libraries only (no paid generation). Reception + changing room built in M6 as a ~6 × 14 m strip on the entrance side, visual only. One asset through the full pipeline first (table), user approves the visual bar, then the rest (`Sprint_M6.md`). Licenses recorded in AssetInventory.

## DR-023: M6 people — one skinned character, role colours on clothing, code-driven animator
_2026-11-30_ · **Context:** the capsule people (DR-014) are replaced by the MPFB member (C-001) with CC0 + own animations (DR-022). · **Decision:** one prefab for everyone; the role is a material (member orange, visitor grey, squad blue, coach red), so batching stays one material per role. One AnimatorController with no transition graph: `Person` cross-fades to Idle / Walk / Sit / Play / Talk from its state, the forehand loop (1.56 s ≈ the game's 1.6 s per own hit) is re-synced at each hit. The bat is two cubes on the right-hand bone. `ClubLifeDirector.useCharacters` (and missing art) falls back to the capsules. · **Consequences:** gameplay code and tests unchanged; the mobile cost of up to 32 skinned figures must be measured (if too slow: Low quality → capsules or fewer bones/LOD).

## DR-024: M6 annex — people enter through the annex; Codex's layout.json is the source of truth
- **Date:** 2026-12-01 · **Status:** accepted (Claude, routine; follows DR-022)
- **Decision:** People appear and leave at `Annex/EntrancePoint` on the entrance door mat. Reachability and slot checks still use the point inside the hall door. If the annex is missing or not connected on the NavMesh, people use the hall door as before. The annex is built from `ArtSource/Annex/layout.json` as delivered: no placement copies in code. Walking uses invisible box colliders, not the visual meshes. The hall door's closed leaf is removed in Unity, and the ART-001 source is not edited.
- **Why:** this keeps the hall's slot / crowding logic unchanged, and art can be re-laid out by Codex without code changes. Cost: arrivals take ~7 s longer (≈ 8.6 m walk).

## DR-025: M6 changing room — a visual stop on the way, not a mechanic
- **Date:** 2026-12-01 · **Status:** accepted (Claude, routine; DR-022 keeps the annex visual only)
- **Decision:** A changing-room visit is an *errand* on `Person`: planned before the next walk, done first (walk → sit / stand at the spot for a few seconds, scaled by game speed), then the person walks on to whatever the director last asked for. The director never waits for it. Chances and durations live in `ChangingRoomSettings` on `ClubLifeDirector`; spots come from markers the annex builder places from Codex's layout. No effect on money, happiness or crowding; moods treat a person in the changing room as walking, not waiting.
- **Why:** the table / bench / standing logic stays untouched (errands can't strand a pair), it's tunable in the inspector, and a changed layout from Codex needs no code. Cost: arrivals take ~10–20 s longer to reach their table.

## DR-026: Varied sportswear; roles by tap, not by shirt colour
- **Date:** 2026-12-01 · **Status:** accepted (user: "tap to see")
- **Decision:**
  - Members and visitors each wear their own kit colour (10 colours, `CharacterBuilder.Kits`), picked once per visit. The squad wears one uniform (blue for now; its own design later, possibly from the Trainoro app). Coaches keep their staff outfits.
  - Whether someone is a member or a visitor shows on the person card, not on the shirt.
  - Colours come from a new shader, `Trainoro/Character`: one body atlas plus a cloth mask, recoloured on the GPU. It replaces the baked per-role atlases, which are deleted. A new colour is just a material.
  - The mask's G channel is reserved for two-tone designs (CHAR-005).
- **Why:** the user wanted variety, not orange everywhere. Shader tinting adds colours without texture memory (it removes 3 atlases per body). Replaces the "role = shirt colour" part of DR-014 / DR-023 for members and visitors.

## DR-027: People change on arrival; the foyer is the queue
- **Date:** 2026-12-01 · **Status:** accepted (user: "wait in the foyer")
- **Decision:**
  - Every arriving player (members, visitors, squad) changes before playing: `arriveChance` 1.0.
  - If no changing spot is free, or someone is already waiting, they wait in the foyer, first come first served: 3 waiting-chair seats, then 5 standing spots. They move into a spot as soon as one frees up.
  - A pair only comes in when both have a changing spot or a foyer place; otherwise they arrive later.
  - Going home, 70 % change back (visitors × 0.6), but only if a spot is free right now. Nobody queues to leave.
  - Give-up timers pause while someone is changing or queueing. Queueing counts as waiting for moods (bench / standing); changing counts as walking.
  - Visual until CHAR-005 delivers street clothes: then the outfit switches when the change finishes.
- **Why:** the user asked for people to arrive in street clothes and change. Queueing keeps it believable when the club is busy, without blocking the entrance.


## DR-028: Club audio is mixed from the camera, with placeholder sounds first
- **Date:** 2026-12-01 · **Status:** accepted (Claude, M6 step 8)
- **Decision:**
  - `ClubAudio` plays every sound through a pool of 16 **2D** voices. Gain and stereo pan are computed from the camera (`AudioModel`):
    - full volume up to a reference distance, then (ref / d)^rolloff;
    - pan at most ±0.6;
    - sounds below 4 % are skipped.
  - A limiter caps starts per sound (minimum interval, maximum copies), so 4× speed and many tables don't turn into a machine-gun.
  - Sounds and their tuning live in a `SoundBank` (ScriptableObject).
  - A sound without clips uses a synthesised placeholder (`PlaceholderSounds`) until Codex's set (AUD-001) arrives.
  - Hooks:
    - every button (`UIKit.Btn`);
    - placing / moving items: place, cash, error;
    - hires / signings, goals, hall upgrades;
    - rallies: bat on each hit, table at the bounce;
    - footsteps, the entrance door, lockers;
    - a looping hall ambience.
  - Master volume: SETTINGS → SOUND Off / Low / Medium / High, saved.
- **Why:**
  - The camera looks down from 8–25 m. Unity's 3D roll-off would make the whole hall nearly equally quiet, while our own curve makes near tables clearly louder.
  - 2D voices are cheap on phones.
  - Placeholders let the system be built and tuned now (gameplay first); the real files are drop-in.

## DR-029: Quiet default mix: calm music, and world sounds only from what the player taps
- **Date:** 2026-12-02 · **Status:** accepted (user request; Claude)
- **Decision:**
  - **Normally:** calm background music (AUD-002, CC0) plus UI sounds. The hall ambience loop is off (`SoundBank` entry `enabled = false`).
  - **Tap a person:** their footsteps, locker and leaving door are heard; if they play, their table's rally too.
  - **Tap a table:** its rally (bat + table) and the people at it.
  - **Focus ends:** on a tap on empty floor, build mode, the person leaving, or the table being removed. A cyan frame (`FootprintMarker`, shared with build mode) marks the table being heard.
  - **Volume:** focused sounds are full volume up to 25 m (anywhere on screen) and only pan.
  - **SETTINGS:** SOUND (effects) and MUSIC are separate saved levels; `AudioListener.volume` stays 1.
  - **Music:** tracks play in random order, never the same twice in a row, with 2 s fades, streamed.
- **Why:**
  - The user found many tables rallying at once too busy for normal play.
  - Tapping something to "listen in" keeps the realistic sounds as a reward for looking closer.
  - Separate levels let players mute either one.

## DR-030: Baked lighting: realtime sun + baked LED panels, probes for everything that moves
- **Date:** 2026-12-02 · **Status:** accepted (Claude, M6 step 8)
- **Decision:**
  - **Sun:** Mixed, in *Baked Indirect* mode. Its direct light and shadows stay realtime, because the player moves tables and people walk; its bounce is baked.
  - **Ceiling lights:** 8 baked rectangle area lights act as ceiling LED panels: 3 × 2 over the hall at 5.8 m, plus one each over reception and the changing room. They replace the 4 realtime court spots and the point fill.
  - **What gets lightmaps:** the hall shell, floors, annex and banner. Glass doesn't (it's transparent). The outside ground gets few texels.
  - **Probes:** placed equipment and people get their light from 570 probes at foot, chest and head height.
  - **Settings** (`TrainingHall_Lighting.lighting`): Progressive GPU; 8 texels / m; max 1024²; non-directional; baked AO; 2 bounces.
  - **Lightmap UVs:** generated on the merged hall-kit / annex meshes (`MergeByMaterial(lightmapUVs: true)`), because merging made each module's UVs overlap.
  - **Repeatable:** Trainoro → Bake Lighting (also set up by Build Training Hall). Re-run it after Update Hall Shell / Update Annex.
- **Why:**
  - The mobile budget allows 1 realtime shadowed light. Per-pixel spots and the fill cost about 1.5 ms GPU on the phone (measured 2026-11-27).
  - Baking gives softer, even sports lighting with bounce light and AO for under 1 MB of lightmaps.
  - Fully baking the sun is not possible: the layout is player-built.

## DR-031: UI text is TextMeshPro (Liberation Sans), still built in code; minimum size 18
- **Date:** 2026-12-02 · **Status:** accepted (user chose "fix + readability"; Claude, M6 UI polish)
- **Decision:**
  - **Text:** `UIKit.Txt` creates TextMeshProUGUI labels (TMP Essential Resources, default font Liberation Sans SDF, SIL OFL 1.1) instead of legacy `Text` with the built-in font. The layout code is unchanged; the prefab rewrite stays UI-003.
  - **Sizes:** nothing below 18 at the 1920×1080 reference (inline detail text `<size=16>`).
  - **One-line labels** (buttons, tabs, titles): `UIKit.SingleLine` shrinks them to fit (down to 65 %) and then cuts them off, instead of wrapping mid-word. There's no "…" because the static atlas lacks it and TMP would log a warning per label.
  - **Layout fixes:** the CLUB header line (reputation · wages · money) moved under the tabs, the title got a minimum width, and wage-renewal notes go on their own line.
  - **Removed:** the TMP EmojiOne sample sprites (licence unclear; no emoji used) and emoji support in TMP Settings.
- **Why:**
  - The legacy text wrapped mid-word ("CLU/B", "Reputatio/n") and 14–17 px was small on a phone.
  - TMP renders sharp at any scale.
  - The UIKit factory keeps the change to about 30 lines across 4 files.
  - A guided tutorial waits until the UI is final (user, 2026-12-02).

## DR-032: Sponsors (SPON-001)
- **Date:** 2026-12-02 · **Status:** accepted (the user accepted the recommended answers Q1–Q4)
- **Decision:**
  - Sponsors are a `SponsorBook` owned by `Club` (plain C#, the club's RNG, settings on `ClubSettings.sponsors`).
  - **Tiers:** Local 10 / Regional 25 / National 45 / International 70 reputation, paying $30–60 / 80–140 / 200–320 / 400–600 per day. Signing bonus 5 / 5 / 7 / 10 days of pay; contracts 60 / 90 / 120 / 120 days. Slots 1 / 2 / 3 / 3.
  - **Offers:** 2 per weekly refresh, 60 % from the best tier the reputation reaches.
  - **Warning:** below the minimum, a 14-day warning (alert bar, toast, red in the tab), then the sponsor leaves; recovery lifts the warning.
  - **Bonus target:** one per contract (members, squad skill or reputation a bit above today), paying 10 days of pay once.
  - **Renewal:** at the end, a renewal offer at the tier's rate (no signing bonus, open 7 days).
  - **Names:** fictional, two word lists; no real companies.
  - **Banner:** the hall banner shows the best-paying sponsor's name.
  - **Save:** v8; older saves get offers at the next refresh.
- **Why:**
  - It turns reputation into money and closes the loop: overcrowding → reputation down → sponsors leave.
  - Balance run: sponsors are about 29 % of a well-run L3 hall's income, and heavy overcrowding ends with none.

## DR-033: Halls in other localities: simulation model (LOC-001 phase A1)
- **Date:** 2026-12-02 · **Status:** accepted (user answers Q1–Q6; Claude: model and numbers)
- **Decision:**
  - **Localities** (`RegionSettings` on `ClubSettings.region`): 6 fictional ones.
    - Home town: 150 k people, can never cap an old save.
    - Willow Green village: 8 k; Millbrook small town: 20 k; Kingsmead suburb: 35 k, income ×1.3; Ashford university town: 45 k; Central District city: 120 k, 3 rivals.
    - Each has population, interest, income level, rivals, price level and minimum reputation: 25 for the cheap ones, 40 for the suburb and university town, 60 for the city.
  - **Demand:** potential members = population × interest × share, where share = (0.4 + 0.6 × reputation / 100) / (1 + 0.5 × rivals).
    - Each hall's joins stop at the locality potential minus the club's other halls there (`FacilityState.JoinLimit`).
    - **Visitors also come only from the not-yet-members**, so a full locality sends no drop-ins. (The balance test found that a second hall in a saturated village "paid back" from visitors alone.)
  - **Halls for sale:** 2 Medium listings per locality, refreshed every 30 days, at $40,000 × price level × 0.9–1.1.
    - **Buy:** the price is paid once; selling returns 60 % of it plus the equipment's sell value.
    - **Rent:** a 7-day deposit, then 1/250 of the price per day; 14 days' notice, after which the equipment is sold back.
    - The first hall can't be sold. Finance categories *Halls bought* (8) and *Rent* (9).
  - **Club-wide:** reputation uses the best hall level, all members, member-weighted happiness and total overflow (identical to the old rule with one hall). Sponsors count all members. Each hall's fair prices × the locality's income level.
  - **Coaches (Q3):** each has a home hall (default the first) and can be lent.
    - Only coaches working in a hall give it a coaching bonus.
    - A lend-out from home costs that hall −5 for 7 days. The coaching value may now be negative.
    - Morale: −15 per move, −1 a day away, +2 a day once settled at home for 7 days.
    - Below 40 → 80 % effect and +20 % at renewal. Below 20 → warning, then the coach quits after 14 days unless morale recovers above 30.
    - Only performance coaches working in the first hall train the squad.
  - **Save v9.** v8 migrates: the hall becomes the home locality's, and coaches are settled at morale 80.
- **Why:**
  - Demand per locality turns expansion into a choice of *where*.
  - Measured balance (EditMode): a small-town hall ($31,100 with 4 tables) fills to 40 members and pays back in 79 days; a second hall in an already-served village never does.

## DR-034: Members are the main income: price-sensitive members, fewer drop-ins (HAP-004)
- **Date:** 2026-12-02 · **Status:** accepted (user chose "members main income")
- **Problem:**
  - KI-020: a perfect hall at 1.5× the fair fee stayed full (happiness 63 > leave threshold 50): +50 % income.
  - Drop-ins also earned more per free place than members (L5: ~$25–30 vs ~$22). Pricing members out therefore still paid, and the user's own club ran 16 members + 48 visitors a day.
- **Decision** (`HappinessSettings`):
  - **Price churn:** above fair × 1.2, members leave even when happy: 0.35 × (fee/fair − 1.2) per day, with the fraction carried over (1.5× = 10.5 %/day).
  - **Price-sensitive joins:** joins × (fair/fee)²; above fair they're counted with a carry, so there's no "at least one a day" refilling the hall.
  - **Drop-ins come where people play:** visitors ≤ 4 + 1 per member a day.
  - **Fewer drop-ins:** `visitorFill` 0.5, so half the level's visitor demand turns up.
- **Result** (EditMode `PricingTests`, perfect 1-table L5 hall, income over 30 days):
  - fair: $10,560 (16 members);
  - 1.2×: $12,480 (premium stays full);
  - 1.5×: $9,502 (6 members; was +50 %);
  - 2×: $3,480.
- **The user's club** (copy of the day-2792 save, 60 days, measured in the editor):
  - today's setup (admit 16, fee $17): $772/day, down from $1,472;
  - admit 64 at the fair fee: $1,728/day; at 1.2×: $2,048/day.
- **Why:** the user wants members to be the main income. Overpricing now costs members, and a drop-in crowd only comes with members.


## DR-035: Competitive club world: league, rival clubs, results-driven sponsor market, sponsor visibility (SYS-004, SPON-002)
- **Date:** 2026-12-03 · **Status:** accepted (user, 2026-12-02: "sponsors should depend on the matches, leagues and tournaments won by the squad … squad winning depends on how much we spend on coaches")
- **Replaces:** SPON-001's random weekly offers (DR-032 stays for pay, warnings, targets, renewals).
- **League** (`League.cs`):
  - 4 divisions (Local, Regional, National, International), 8 clubs each (us + 7 fictional rivals). 14 rounds, a match every 7 days, 7-day break.
  - Match: 9 singles, first to 5. P(win) = 1 / (1 + 10^(−Δ/25)), ±4 form noise.
  - **Team strength** = the 3 best players' average skill + match bonus. Ours: 2 × the best home performance coach's stars × morale factor. Rivals: 2 × min(5, coach budget / $60).
  - **Rivals train weekly from their coach budget** (Local $25–60/day … International $800–1,600/day) up to their potential (+10…+30). A club that doesn't invest falls behind.
  - Top 2 promoted (reputation-gated: 25 / 45 / 70), bottom 2 relegated. Entry fee, win bonus, prizes, travel → finance *League* and *Prize money*.
  - **Tournaments** every 28 days (from day 14): 16-player knockout, our 2 best enter, prize for winner (+ half for runner-up).
  - **Entry division:** the first season starts in the highest division whose reputation minimum the club meets *and* whose typical rival strength (average skill + average coaching bonus) its team reaches. New games: Local. The user's save (rep 84, team 65): Regional.
  - League results feed reputation (`competition`: division points + 1.5 × form).
- **Sponsor market** (`Sponsors.cs`):
  - A fixed pool of fictional companies (9 per division level). Each sponsors one club in one **category**, or none.
  - **Categories:** Title (1 slot, pay 100 %), Premium (2, 50 %), Partner (3, 25 %), Supporter (4, 10 %) of the division's title pay {$60, $160, $400, $900}/day.
  - **Exposure** = division × 25 + points + form × 6 (+ for us: tournament points × 5 + reputation × 0.1).
  - **No random offers:** offers only after our squad has played, at most 2 a week, only for free slots, each with a reason ("Leaving Riverside Blades: impressed by 1st place, 3 of the last 3 won").
  - **Transfers both ways:** our sponsors are warned (14 days) and move to a rival whose exposure is 20+ higher, or at contract end to a better rival. Rival sponsors come to us. A rival with a full slot releases its own sponsor.
  - Pre-v10 contracts become categories by tier (3 → Title, 2 → Premium, 1 → Partner, else Supporter); pre-v10 offers are dropped.
- **Visibility** (`SponsorVisibility.cs`, `SponsorBannerView.cs`):
  - Title → main club banner. Premium → own banner high on the north wall; Partner → small wall sign; both inside the wall's open bays (x −8 / 0 / +8) so the columns never cut them.
  - **Separator boards** on both faces of every separator, allocated by `BoardShares()`: Title 40 %, Premium 20 % each, Partner 5 % each, Supporters share the rest.
  - One RenderTexture atlas (512×1024, 16 rows, rendered by a hidden camera on layer 31 when sponsors change) and **one combined mesh**: +1 draw call (*estimated*, not yet measured on the phone).
  - **Shirts:** Title sponsor printed on the squad's shirts after Codex delivers the chest print area (CHAR-006).
- **UI:** CLUB tabs Staff · Squad · League · Clubs · Sponsors · Finance · Reputation · Trends. Club pages show squad, coach budget, sponsors, form and head-to-head.
- **Save v10:** league (season, rivals, standings, results, tournaments) and market (companies, contracts, offers).
- **Measured balance** (EditMode, 2 seasons from skill 22 / potential 90): with a performance coach 12 wins, 10 sponsors, $50,554 prizes + sponsors; no coaching 3 wins, 0 sponsors, $14,616. A losing streak moves every sponsor to rivals.
- **Measured on the user's save** (copy, Play Mode, 10 weeks): Regional, 8 of 9 won, 1st, 10/10 sponsors signed ($588/day).

## DR-036: Court add-ons: ball robot and court basket on a table (BUILD-004)
- **Date:** 2026-12-03 · **Status:** accepted (user chose: add-on to a table, training + happiness effect, placeholder now with a Codex model later)
- **Context:** M2 deferred the ball robot because it sits inside a court, which the no-overlap grid can't express (DR-011).
- **Decision:** add-ons aren't placed on the grid. They are bought in the SHOP's *Court add-ons* tab and fitted by tapping a table (user, 2026-12-03; first version used buttons on a selected table) (`EquipmentCategory.Addon`, `AddonSlot` Robot / Basket, one per slot) and saved as a list of ids on the table (`PlacedItemSaveData.addons`; old saves have none, no save version bump). They move with the table, and its sale refunds them too.
- **Effects:** training bonus on that court (robot +20 %, basket +5 %) through `AverageCourtTraining`, so the squad and members train faster; comfort 0.5 each feeds happiness. Fees stay on table quality, so add-ons are a training/happiness purchase, not a fee boost.
- **Prices:** robot $800 (L2), court basket $120 (L1); 50 % refund.
- **View:** shown as children of the table view (robot clamped on one table end, basket beside the table), colliders removed. The robot is Codex's ART-004 model (integrated 2026-12-03); the court basket reuses the BallBasket model.
- **Live picture (KI-060 fix):** at a robot table the pair does a robot drill: one hits balls fed by the robot from the far end, the partner waits behind the robot end, they swap halfway.

## DR-037: Sports centre around the club: badminton wing, car park, façade cutaway (SITE-001)
- **Date:** 2026-12-03 · **Status:** accepted (user chose: sports centre next door, decoration only, real façade with near walls cut away, Claude blockout then Codex art)
- **Context:** the hall stood alone on a 60 m grey box with open walls; the user asked for "a complete hall where other games are being played" and an area around it with parking.
- **Decision:** an editor builder (`SurroundingsBuilder`) adds the site, car park, a badminton wing north of the hall and a façade skin with roofs. The façade opens the wing the orbit focus is in (near walls → 1.2 m stubs, far walls → caps, roof off); closed wings draw one combined wall mesh and hide their interior. Badminton players and moving cars are pure decoration (no save, no simulation, no economy) and scale with the quality tier (High 2/2, Medium 1/1, Low 0/0).
- **Why:** sells the place without touching the proven loop; mobile budget kept by merging, few materials, no new realtime lights and per-tier life.
- **Measured (editor, High):** +15 draw calls in the normal play view, +58 looking into the badminton wing. Phone not measured.
- **Follow-ups:** lighting re-bake (KI-062), ART-005 real models (Codex), optional ANIM-002 badminton swing, ~~the club's own name on the sign~~ (done 2026-12-03: `Club.Name`, saved, renamed in CLUB → Rename, cleaned by `ClubNames.Clean`).
