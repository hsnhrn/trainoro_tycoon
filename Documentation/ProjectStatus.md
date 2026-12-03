# Project Status
_Last updated: 2026-12-03 (club name: asked at New game, shown in the top bar, on the sign and in the league)_

**Phase:** 4 (vertical slice) done → 5 — Production (M7 next)
**Milestone:** M0 partial · M1–M3b done · M4 done (core loop complete) · ECO-001 done · **M5 — Mobile prototype done** (UI-003 moved later) · STAFF-002 done · HAP-003 done · HAP-005 done · HAP-006 done · **M6 — Vertical slice done 2026-12-02** (visual bar approved on the phone) · **M7 in progress**: SPON-001 sponsors done · SYS-004 league phase A + tournaments done · SPON-002 sponsor market done · CHAR-006 shirt print done · BUILD-004 court add-ons done · SITE-001 sports centre blockout done

## Done
- 2026-12-03 **Club name: your own name on the sign** (Claude, user request; DR-037 follow-up).
  - **How:** CLUB → **Rename** (next to the subtitle) opens a "Club name" dialog. Type 2–24 characters and press Save (or Enter). Line breaks become spaces, angle brackets are removed (no rich-text tags), and extra spaces are collapsed.
  - **Shows on:** the club sign by the car park (upper case, auto-sized), the CLUB subtitle and our row in the league table. The top bar's "TRAINORO TTC" stays as the game title.
  - **Save:** a new `name` field in the club save; older saves load as "Trainoro TTC" (no version bump).
  - **Typing:** while the text field has focus, the camera keys and Space (pause) are ignored.
  - **Verified:**
    - EditMode 261/261 (3 new `ClubNameTests`);
    - Play Mode on the user's save (backed up and restored byte-for-byte afterwards): renamed to "  Harbour   Spin Club " → "Harbour Spin Club" on the sign, in the subtitle and in the league table, checked by screenshot; 0 errors or warnings.
  - **New game asks for the name (user request, same day):** a new club (first launch or after New game) stops on the start screen with "First, name your club:", a text field and START. START refuses names outside 2–24 characters with a red message; the name is saved at once. New game used to skip the start screen; a new club now always shows it.
    - **Top bar:** shows the club's name in upper case instead of "TRAINORO TTC"; long names wrap to two lines (16–24 pt).
    - **Continue screen:** the summary starts with the club's name. The big "TRAINORO TTC" heading stays as the game title.
    - `UIKit.InputField` builds the text field for both the start screen and Rename.
    - **Verified:** EditMode 261/261; Play Mode on a copy of the user's saves (all four files restored byte-for-byte): New game → name screen at day 1 with the clock paused; an empty name is refused; "Riverside Spin" → START → the clock runs, the top bar reads RIVERSIDE SPIN and the save file holds the name; a 24-character name wraps in the top bar; the Continue screen shows the club's name; all checked by screenshot; 0 errors or warnings.
  - **Not verified:** the phone keyboard (the dialogs sit at the top of the screen so the keyboard shouldn't cover them, *not tested on a device*).
- 2026-12-03 **SITE-001: sports centre around the club (blockout)** (Claude, DR-037, [Feature_SportsCentre.md](Feature_SportsCentre.md); the user chose a sports centre next door, decoration only, a real façade with near walls cut away, and a Claude blockout first, then Codex).
  - **What's there:**
    - a badminton wing north of the hall (2 courts, singles played while you look in);
    - a car park west of the entrance (20 bays, 12 parked cars, cars driving in, parking and leaving);
    - a road, pavement, hedges, ~70 trees, 6 lamps, the club sign, an entrance canopy and a glass link.
  - **Façade:** every wing has outer walls and a roof. The wing the camera focuses on opens: roof off, near walls become 1.2 m stubs, far walls show their caps. The other wing stays closed and its inside isn't drawn.
  - **Camera:** you can pan to x −32…12, z −14…25.
  - **Quality tiers:** High 2 courts / 2 moving cars, Medium 1 / 1, Low none. Nothing is saved or simulated.
  - **Verified:**
    - EditMode 258/258 (4 new);
    - Play Mode on a copy of the user's save (restored), checked by screenshot: badminton on both courts, cars parked, the club hall open, the badminton wing open, the car park and an overview;
    - 0 errors.
  - **Fixed during the check (KI-061):** a grey bar floated over the open wing (the shared wall-top cap).
  - **Draw calls (*measured in the editor*, High):** +15 in the normal play view, +58 looking into the badminton wing (first version +34 / +84). Phone *not measured*.
  - **Not done:**
    - ~~lighting bake~~ done later the same day (KI-062 fixed);
    - phone check;
    - ~~the sign shows fixed text, not the club's name~~ (done the same day: CLUB → Rename).
  - **ART-005 integrated (same day):** Codex's 16 models and 6 textures replace the blockout ([review](Handoffs/ART-005_SportsCentreExterior.md)).
    - Textured façade, roofs, ground and court floor.
    - 3 car shapes, trees, hedges, lamps, canopy, sign, glass link, bike rack, benches, nets.
    - The players hold the racket model, and the shuttle flies cork first.
    - **Verified:** EditMode 258/258; Play Mode on a copy of the user's save (restored), checked by screenshot (car park, entrance, badminton wing, racket close-up); 0 game errors.
    - **Draw calls (editor, High):** +18 in the play view, +61 in the badminton view.
    - **Fixed:** the racket prefab lost its string mesh on a rebuild.
- 2026-12-03 **BUILD-004: court add-ons (ball robot, court basket)** (Claude, DR-036; the user chose add-on to a table, training + happiness, placeholder now).
  - **How it works (user request: buy in the shop):** SHOP → **Court add-ons** tab → Ball robot $800 (L2) / Court basket $120 (L1) → tap (click) tables to fit it; it stays armed while another table can take one (mouse: a green/red preview on the hovered table). One of each per table. They move with the table; selling the table refunds them too; a selected table shows "Sell ball robot".
  - **Effect:** +20 % (robot) / +5 % (basket) training on that court, so the squad and members train faster; comfort 0.5 each for happiness. Fees unchanged.
  - **Look:** the robot clamps on one table end (Codex model [ART-004](Handoffs/ART-004_BallRobot.md), integrated 2026-12-03); the basket stands beside the table (BallBasket model).
  - **Save:** a list of add-on ids per table; old saves load with none (no version bump).
  - **Verified:** 253/253 EditMode (7 new). Play Mode on a copy of the user's save (restored): bought both on a competition and a rotated mini table, training quality 1.868 → 2.059, buttons and close-ups by screenshot, 0 game errors.
  - **Robot drill (KI-060, user report):** at a robot table one person plays against the robot (balls come from its nozzle) while the partner waits behind the robot end; they swap halfway. Play Mode: 4 robot tables, drills and swaps seen, close-up checked, 0 errors; EditMode 253/253.
  - **Not verified:** the phone; save/load in Play Mode (unit test only).
- 2026-12-03 **League, rival clubs, results-driven sponsor market, sponsors on walls and separators** (Claude; SYS-004, SPON-002, DR-035).
  - **League:** 4 divisions × 8 clubs, 14 rounds (a match every 7 days), 9 singles per match, promotion / relegation, prizes. Rivals train weekly from their coach budget, so the squad must keep up through performance coaches (match bonus + training).
  - **Tournaments** every 28 days: 16-player knockout, our 2 best enter.
  - **Sponsors:** 4 categories (Title 1 · Premium 2 · Partner 3 · Supporter 4). No random offers: offers come from results, with a reason. Sponsors move between clubs both ways.
  - **Visible:** Title on the main banner; Premium banners and Partner signs on the north wall (inside the bays, clear of the columns); boards on both faces of every separator by share (Title 40 %, Premium 20 %, Partner 5 %, Supporters the rest). One atlas + one combined mesh.
  - **UI:** new League and Clubs tabs (club page: squad, coach budget, sponsors, head-to-head); Sponsors tab grouped by category; toasts for matches, tournaments, offers and moves.
  - **Save v10.** v9 saves: old contracts become categories, old random offers are dropped. A club joining the league starts in the highest division its reputation and team fit (the user's save → Regional).
  - **Tests:** 244/244 EditMode (12 league + 8 sponsor tests, 1 entry-division test). Balance (2 seasons): coaching 12 wins, 10 sponsors, $50,554 vs no coaching 3 wins, 0 sponsors, $14,616.
  - **Play Mode on a copy of the user's save** (restored afterwards, day 3053 v9): Regional, 8 of 9 won, 1st, 10 sponsors signed; banners, signs and boards render; League, Clubs, club page and Sponsors tabs checked by screenshot; 0 game errors (the only errors came from the MCP screenshot tool).
  - Fixed during the check: entry division (the user's club started in Local and won 10 of 10), old random offer migrated with no company ($411 Title), banners cut by the wall columns, long names touching the banner edge.
  - **Shirt print (2026-12-03):** Codex [CHAR-006](Handoffs/CHAR-006_SponsorPrintArea.md) reviewed and integrated. The squad kits print the Title sponsor on the chest: a print rect per body from JSON, the name from a 3:1 slot in the sponsor atlas, the `Trainoro/Character` shader. Verified in Play Mode (A_v2/B/C). KI-057: a squeeze on A_v2/D/E.
  - **Open:** phone check (draw calls *estimated* +1; shirt print *estimated* +1 texture sample per character pixel).
- 2026-12-02 **New game menu (KI-009) + pricing balance (HAP-004)** (Claude).
  - **Start screen:** Continue (club summary: day, money, reputation, members) or New game; the clock is paused until you choose. A new club only gets START.
  - **New game:** asks first, keeps the old club as `save_main_previous.json`, then reloads into a fresh club ($1,000, one table). Also in SETTINGS → GAME → New game…
  - **Pricing (DR-034, the user chose "members main income"):** overpricing loses members even in a perfect hall (1.5×: −10 % instead of +50 %); joins fall with price; drop-ins ≤ 4 + 1 per member, at half demand.
  - **Your club** (copy of the day-2792 save, simulated): admit 16 at $17 → $772/day (was $1,472). Fill to 64 at the fair fee → $1,728, or at 1.2× → $2,048.
  - **Verified:**
    - 234/234 EditMode tests (4 new; the visitor test now expects 2 visitors, as intended);
    - Play Mode on the user's save (backed up, restored): start screen → Continue → SETTINGS → New game → confirm → day 1 / $1,000 / 1 table, backup written; 0 errors;
    - one engine assertion after the reload (KI-054).
- 2026-12-02 **M6 leftovers** (Claude).
  - **KI-050 doorway:** every walking agent had the same avoidance priority, so two people meeting in the 0.9 m changing-room door each waited for the other. Priorities are now distinct (20–79). Play Mode, 3 min at 4×: 37 passes through the door, nobody stood still in it.
  - **Unused sounds wired:**
    - *Back*: close (X) buttons, Cancel, "No thanks";
    - *Confirm*: DONE and a started hall upgrade (*Error* when it can't start);
    - *Ball on the floor*: when a rally ends at the table you're listening to.
    - `UIKit.Btn` takes the sound (null = silent), so no double sounds; checked: closing CLUB plays only `ui_back`.
  - **Verified:** 230/230 EditMode tests; 0 errors.
- 2026-12-02 **M6 polish: separators and worn look** (Claude, user request).
  - **BUILD-008 separators** (`SeparatorJoints`): one joint post with a base where separators meet in line (no more double posts), plus a corner post and short filler panels where they meet at a right angle (corners were 25 cm open). Measured on the user's save: 42 joints and 14 corners closed. One combined mesh in the separators' 3 materials (+3 draw calls, 3.7 k vertices), rebuilt on layout changes. Walkway gaps stay open; visual only.
  - **ART-003 worn look** (`WearLook`, KI-037): below 60 % condition the materials fade and lose gloss; below 30 % more so. Shared variants (batching kept), restored on repair or repaint. It only shows with maintenance off.
  - **Verified:** 230/230 EditMode tests (3 new); Play Mode close-ups `Assets/Screenshots/sep_before.png` → `sep_after.png`, `sep_after_corner.png`, `wear_table1.png`, `wear_table9.png` (wear faked on a backed-up save, restored afterwards); 0 errors.
  - **Not verified:** the phone.
- 2026-12-02 **SPON-001: sponsors** (Claude, DR-032, Feature_Sponsors.md; the user accepted the recommended answers).
  - **How they work:** companies offer contracts by reputation tier (Local 10 → International 70) and pay every day. Slots grow with reputation (1 / 2 / 3). Below a sponsor's minimum, it warns for 14 days, then leaves.
  - **Extras:** one-off bonus targets; renewal offers; fictional names; the main sponsor's name on the hall banner.
  - **UI:** CLUB → Sponsors tab; Finance category "Sponsors"; alert bar and toasts; goal 10 "Sign your first sponsor" ($300). Save v8 (v7 migrates).
  - **Also fixed:** the alert bar's text was shrunk by the new one-line button rule; it now wraps to two lines and is wider.
  - **Verified:** 215/215 EditMode tests (11 new). Balance run: optimal 29 % of income from sponsors, ×2 overcrowding loses them all.
  - **Play Mode** on the user's save: migration, offers, signing through the buttons, goal, warning → alert → recovery, banner, save/load; 0 errors. The save was backed up and restored.
  - **Not verified:** the phone; amounts tuned by a real playtest (Q1).
- 2026-12-02 **M6 UI polish** (Claude, DR-031; user chose "fix + readability", tutorial later).
  - **Text:** all UI text is TextMeshPro with Liberation Sans (SIL OFL); nothing below 18 at the reference resolution. Buttons, tabs and titles shrink to fit instead of wrapping mid-word.
  - **Fixed:** "CLU/B" and "Reputatio/n" in the CLUB window (the header line moved under the tabs); wage renewals now sit on their own line.
  - **Removed:** the TMP EmojiOne sample (licence unclear).
  - **Verified:**
    - 204/204 EditMode tests;
    - Play Mode: HUD, hall panel, all 5 CLUB tabs, person card and edit bar opened with 0 errors / 0 warnings;
    - screenshots `Assets/Screenshots/ui_tmp_*.png`.
  - **Phone:** the user checked the new APK and approved it ("looks good", 2026-12-02).
- 2026-12-02 **M6 step 9: device baseline** (measured, SM-A376B; MobilePerformance.md). Dev APK 59.8 MB; 20-min soak on the phone's own save at 60 fps, nobody touching the phone.
  - **Frame rate:** 59.9 median; 4 hitches of 42–50 ms in 20 min.
  - **Timings:** GPU 11.9 ms median, 2.2 ms less than with the realtime spots. CPU main 9.0 / render 1.6 ms. Draw calls median 285.
  - **Memory:** Unity 191 → 206 MB (flat).
  - **Heat:** thermal status 0; battery 24.4 → 27.1 °C (charging).
  - **Errors:** 0.
  - **Phone save:** the game played 20 min on it as normal; backup from before at `_Archive/phone/save_main_2026-12-02_pre_baseline.json`. The stay-awake setting was turned on for the test and set back to off.
- 2026-12-02 **M6 step 8: baked lighting** (Claude, DR-030).
  - **Setup:** the sun stays realtime for direct light and shadows (tables and people move) and its bounce is baked. 8 baked LED panels (6 over the hall, 1 in reception, 1 in the changing room) replace the 4 realtime court spots and the fill light.
  - **What's baked:** lightmaps with AO on the floors, walls and annex. People and placed equipment get their light from 570 light probes.
  - **Repeatable:** Trainoro → Bake Lighting, 5–13 s on the RTX 3070: 3 lightmaps (256², 256², 128²), about 0.9 MB in the editor.
  - **Fixed on the way:** the merged hall-kit / annex meshes had overlapping lightmap UVs (the annex had none). They now get fresh lightmap UVs when merged.
  - **Look:** even, brighter sports lighting with soft bounce and AO instead of 4 bright pools (`Assets/Screenshots/m6_light_before.png` → `m6_light_after.png`, `m6_light_after_annex.png`).
  - **Verified:** 204/204 EditMode tests; Play Mode 0 errors. Realtime lights left: the sun only.
  - **Not measured:** phone fps / GPU. The expected gain is about 1.5 ms GPU, from the 2026-11-27 experiment: no point/spot lights −1.5 ms (*estimated* here). Re-bake after shell/annex rebuilds (KI-053).
- 2026-12-02 **Calm music** ([AUD-002](Handoffs/AUD-002_CalmMusic.md), found by Codex, reviewed and integrated by Claude): 2 CC0 guitar tracks by Alex McCulloch (OpenGameArt; Claude checked the licence on the saved pages), −20 LUFS stereo, streamed Vorbis. They play in turn with 2 s fades at MUSIC Medium by default. 204/204 EditMode tests; Play Mode: music plays and switches tracks, 0 errors. **User listened and approved (2026-12-02)**; mix may be tuned later.
- 2026-12-02 **Quiet mix: tap to listen** (Claude, DR-029, user request).
  - **Normal play:** the hall is silent except for UI sounds and music. The music is still missing: [AUD-002](Handoffs/AUD-002_CalmMusic.md) has been handed to Codex. The ambience loop is off.
  - **Tap a person:** their steps, locker and leaving door play, plus their table's rally if they're playing.
  - **Tap a table:** its rally and the people at it. A cyan frame marks the table being heard (`FootprintMarker`, now shared with build mode). The focus ends on a tap on empty floor, build mode, the person leaving, or the table being removed.
  - **SETTINGS:** separate SOUND and MUSIC levels (Off / Low / Medium / High, saved), plus the hint "Tap a player or a table to hear them play."
  - **Music player:** random order without repeats, 2 s fades, streamed stereo Vorbis import.
  - **Verified:** 203/203 EditMode tests. Play Mode, focus driven from code because MCP can't tap:
    - nothing focused with 4 tables rallying and 12 people: 0 sounds;
    - focused player: their table's bat sound and the marker (screenshot `Assets/Screenshots/dr029_listening_marker.png`);
    - focused table 82: only its sounds (pan matched);
    - focused walker: only their steps;
    - leaving person: the door sound, then the focus cleared;
    - build mode: the focus cleared;
    - the real `TableAt` raycast found all 5 tables and ignored benches, barriers and baskets;
    - the SETTINGS panel fits (581 of 988 px);
    - 0 game errors (only KI-036 warnings from the MCP screenshot tool).
  - **Not verified:**
    - a real finger tap / mouse click (the tap path is unchanged; only the focus is set there);
    - music (no tracks yet);
    - listening;
    - the phone.
  - Your saved SOUND level is still Off (restored after the test); MUSIC defaults to Medium.
- 2026-12-02 **Real sound set** ([AUD-001](Handoffs/AUD-001_SoundEffects.md) by Codex, reviewed and integrated by Claude): 35 sounds of Codex's own synthesis (CC0) replace the placeholders.
  - **Unity:** the files are in `Art/Audio/`. Import preset: mono; one-shots ADPCM, decompressed on load; ambience Vorbis.
  - **Trainoro → Update Audio** builds `Resources/SoundBank.asset` (all 35 clips mapped, none unused) and keeps the mix tuning. `ClubAudio` loads it, with the placeholders as fallback.
  - **Verified:** 200/200 EditMode tests. Play Mode ~35 s: ambience loop, steps, bat and table sounds play from the real clips with distance gain and pan; 0 errors.
  - **Not verified:** nobody has listened yet (no audio check possible here); the phone isn't tested; `ball_floor` is not used yet. The saved SOUND setting on this PC was **Off**, so it was turned on only for the test and set back to Off.
- 2026-12-01 **Club audio system** (Claude, DR-028): `ClubAudio` plays every sound through 16 pooled 2D voices, with gain and pan computed from the camera (`AudioModel`). A limiter caps how often and how many copies of each sound play. Tuning lives in a `SoundBank`. Synthesised placeholders (`PlaceholderSounds`) stand in until Codex's files arrive ([AUD-001](Handoffs/AUD-001_SoundEffects.md)).
  - **Hooked up:** button clicks; build place / cash / error; hires and signings; goals and hall upgrades; rallies (bat on every hit, table at the bounce); footsteps; entrance door; lockers; looping hall ambience. SETTINGS → SOUND Off / Low / Medium / High (saved).
  - **Verified:** 199/199 EditMode tests (7 new). Play Mode ~40 s: ambience looping; bat, table, steps, door and locker sounds firing with distance gain and pan; 0 errors. A broken `if/else` in `Person.Update` from the footstep insert was fixed before compiling.
  - **Not verified:** nobody listened (no audio check possible here); phone not tested. With the default camera, footsteps play at ~1 % volume (practically silent). Tune that once the real sounds are in.
- 2026-12-01 **Street clothes and sport designs** ([CHAR-005](Handoffs/CHAR-005_StreetClothesAndKits.md) by Codex, one rework round, reviewed and integrated by Claude):
  - **Bodies:** the 5 member bodies are now a body mesh + 4 outfits on one skeleton: street clothes (4 zip jackets, 1 jumper, with jeans / chinos) and 3 sport designs (plain, shoulder panels, raglan + chest band).
  - **Changing:** arrivals who will change (or queue in the foyer) come in wearing street clothes and switch halfway through their changing stop (at the latest when they give up). Changing on the way out puts the street clothes back on.
  - **Designs and colours:** members and visitors pick 1 of 3 designs × 10 two-tone colour pairs. The squad wears design 1 in blue; coaches are unchanged.
  - **Rendering:** 2 materials per member (body + outfit, all `Trainoro/Character`), so draw calls per member go from 1 to 2. The outfit atlas + mask are padded 32 px in Unity (KI-047).
  - **Verified:** 192/192 EditMode tests. Play Mode tracker: arrivals in street clothes, all changed within ~20 s, nobody playing in street clothes, 0 errors. In-game screenshots of the designs and of the street look.
  - **Phone check pending.**
- 2026-12-01 **Nobody plays alone** (KI-052): the first to reach a table waits there until the partner arrives (the rally starts with both); people waiting at the entrance standing spots stand instead of swinging; a pair whose partner vanished goes home at once. Play Mode ~135 s with fast turnover: 0 lone players, 0 errors.
- 2026-12-01 **Coaches, changing, kit colours** (Claude, user bug report):
  - Coaches only coach tables where both players are present. Otherwise they talk to someone waiting, rest on a seat, or stand aside (KI-051). The squad coach comes once the players are at the table.
  - Every player changes on arrival. When the room is full, they wait in the foyer (3 chairs + 5 standing spots, first come first served), and pairs only come in when both have a place (DR-027).
  - Members and visitors wear 10 kit colours via the new `Trainoro/Character` shader; the baked role atlases are gone. The squad has one blue uniform, and coaches are unchanged (DR-026).
  - Play Mode 0 errors; 191/191 tests. Street clothes and more designs handed to Codex ([CHAR-005](Handoffs/CHAR-005_StreetClothesAndKits.md)): delivered and reviewed. Sport1–3 accepted; Street changes requested (ballooned trousers on A/B/D, T-shirt tops). Unity integration (outfit switching) can proceed against the current FBX layout. Phone check pending.
- 2026-12-01 **Changing-room animations** (ANIM-001 by Codex, reviewed and integrated by Claude): people at a locker reach into it (TT_Locker_Use, 5 s loop), people on a changing bench tie their shoes (TT_Bench_ChangeShoes, 7 s loop); bat put away meanwhile. Humanoid, retargeted to every body. Play Mode 0 errors, 186/186 tests. Phone (measured, ~45 s): 59.9 fps, GPU 13.2–14.2 ms, Unity 216 MB, 0 errors, thermal 0.
- 2026-12-01 **M6 step 8 — changing room in use** (Claude): after coming in, members and squad players (75 %) and visitors (45 %) first stop at a locker (5–9 s) or sit on a changing bench (8–14 s); before going home 45 % stop again. Coaches skip it. 11 spots from the annex layout (6 bench seats, 5 locker spots), never shared; full room = walk straight on. Visual only (DR-025). Play Mode ~200 s: 0 errors, no stuck spots; 186/186 tests. Current animations: sit / idle facing the locker; own clips handed to Codex (ANIM-001).
- 2026-12-01 **M6 step 7 — entrance annex** (ART-003 by Codex, reviewed and integrated by Claude): glass entrance, reception / foyer (desk, waiting chairs, trophy cabinet, notice board, plant) and changing room (lockers, benches, coat rail) west of the hall, built from Codex's `layout.json` (`AnnexBuilder`). People now walk in through the glass doors and leave the same way; hall door fully open. 7.2k tris in 14 merged meshes. Play Mode 0 errors, 181/181 tests. Phone (measured, ~45 s): 59.9 fps, GPU 12.5–13.9 ms, 230–281 draw calls, Unity 217 MB, 0 errors, thermal 0.
- 2026-11-30 **Sportswear + staff outfits** (CHAR-003 by Codex, integrated by Claude): members in sports shirts, shorts / track pants and trainers; performance coach Coach_A in jacket + track pants; new club coach Coach_B in polo + track pants. Sofa sitting fixed (KI-045). 181/181 tests, Play Mode 0 errors.
- 2026-11-30 **M6 step 6 — modular hall kit** (ART-001 by Codex, integrated by Claude): textured block walls with padded wainscot, window wall, double doors, open at the top (ceiling and hanging lights removed at the user's request: they blocked the camera view); same layout, colliders and camera see-through; 2.1k tris in 5 merged meshes. Play Mode 0 errors, 175/175 tests. Phone fps pending.
- 2026-11-30 **M6 step 5 — six club characters** (CHAR-002/002b by Codex, reviewed and integrated by Claude): men and women aged ~15–55, coach in a jacket, full shirts without branding; role colour through per-character shirt masks; each person keeps one body, coaches use Coach_A. Play Mode 0 errors, 175/175 tests. Phone check pending.
- 2026-11-30 **M6 steps 3–4 — animated people** (DR-023): MPFB member (9.2 k tris, 1 atlas) with role-coloured clothing replaces the capsules for everyone; Quaternius UAL1 (CC0) idle/walk/sit/talk + own TT_Rally_Forehand synced to ball hits; bat in hand. Play Mode with 20 people, 0 errors, 170/170 tests. Phone fps not measured yet.
- 2026-11-29 **M6 steps 1–2 — realistic equipment** (DR-022, visual bar approved by the user): 4 tables + separator, bench, ball basket, scorer's desk, lounge modelled in Blender (headless, scripted in `ArtSource/Equipment/scripts/`), QA'd, exported to `Art/Models/Equipment/`, used by the builder via **Trainoro → Update Equipment** (keeps materials). Fixed a builder bug that left stale meshes (KI-043). 170/170 tests.
- 2026-11-29 **HAP-006 — admissions & crowding** (DR-021, `Feature_Admissions.md`): "Admit up to" stepper (optimal = capacity, up to 2.5×), members above optimal wait for court time (happiness, less with benches / the new **waiting lounge**), pay less (court-time fair fee) and overcrowding lowers reputation; people show it ("Club is overcrowded…"), Trends shows the optimal line. Save v7. **170/170 EditMode tests**; Play Mode on the user's save. Second hall (EXP-001) and sponsors (SPON-001) planned for M7.
- 2026-11-29 **HAP-005 — personal moods** (DR-020, `Feature_PersonMoods.md`): every person shows their own reason (waiting, standing with no seat, turned away, cramped/open/worn table, coach at table, prices, quitting, joining, squad training, contract talks, coach overload); tap anyone → card with reason, why it matters and a fix button. People stand by the door when benches are full. **155/155 EditMode tests**; Play Mode verified on the user's save; 2 people-system bugs fixed (KI-040, KI-041).
- 2026-11-29 **HAP-003 — trends + "why are members leaving"** (DR-019): 30-day history (saved), Trends tab with members / happiness / reputation charts, alert bar naming the main cause and fix (tap → hall panel). **129/129 EditMode tests**; Play Mode overcharging test showed the alert and charts.
- 2026-11-29 **STAFF-002 — staff in the hall** (DR-018): squad players (blue) train in pairs with their performance coach (red, no bat) beside the table; club coaches (red) visit member tables; figures follow hires, signings and dismissals. Legend in the club window. **122/122 EditMode tests**; Play Mode with 3 coaches + 5 players, dismissal, 60 s at 4×: no errors.
- 2026-11-29 **M5 finish (MOB-002)** (DR-017): SETTINGS panel (replaces the FPS button) with Graphics quality Low/Medium/High and 30/60 FPS, saved; tiers scale the mobile URP asset (restored after Play Mode); all HUDs inside the screen's safe area. **114/114 EditMode tests**; Play Mode verified tier switching and the panel.
- 2026-11-29 **ECO-001 — running costs grow** (DR-016): equipment wear + maintenance switch (on by default, repairs cost 4 % of price per point; worn tables lower happiness), coach/player contracts renegotiated every 90 days at market wages (coaches scale with reputation, players steeply with skill), save v6. Hall panel: maintenance row; club window: next wage + days left; toast on renewal. **111/111 EditMode tests**; Play Mode on the user's save verified wear, penalty, catch-up and renewals.
- 2026-11-29 **M4 — Club (code)** (DR-015): reputation (0–100, drives joins, visitors, fair prices), club & performance coaches (ratings 1–5, wages, signing/severance, slots by hall level), squad of 8 with skill/potential/age and daily training, weekly candidates, finance history by category (30 days), 9 tutorial goals with rewards, save v5 (v4 migrates). UI: CLUB window (Staff / Squad / Finance / Reputation), reputation + CLUB button in the top bar, goal widget top-centre, coaching/wages in the hall panel. **100/100 EditMode tests pass in Unity**; Play Mode on the user's day-870 save: v4→v5 migration, hire/sign, save reload, 41 game days at 4× with 0 errors, all four tabs screenshotted. 4 bugs found and fixed (see Testing.md).
- 2026-11-27 **M3a — Space tiers & happiness** (DR-013): no table limit (space is the limit; charged only on successful placement); per-table space tiers green/yellow/orange/red with coloured ghosts, zone plates and hints ("reduces the space of 1 nearby table"); member + visitor happiness from space, separators, comfort and value for money; player-set member fee and visit price; drop-in visitors (pay per visit, convert when happy); hall panel shows happiness bars, causes and price steppers. Save v4. **72/72 EditMode tests pass.** Play Mode on the user's day-609 save: loads with all 4 tables optimal, happiness target 89.5; ghosts captured in all four colours; 2× fee → members leave, lowering it → recovery. A balance exploit found in that test (perfect hall could overcharge freely) was fixed. Save backed up to `_Archive/save_main_pre_m3a_backup.json` and restored afterwards.
- 2026-11-27 **M2.5 — Modular courts** (DR-012): players build their own courts from separate tables (Club/Training/Competition + Mini; colours blue/green/black; quality scales fees + training quality, mini = half capacity), separators placed by click-drag lines, scorer's desk; play zones keep space around tables. Save v3 converts old one-piece courts into table + 16 separators. **45/45 EditMode tests pass**; verified in Play Mode on the user's own day-320 save (backed up to `_Archive/`, restored afterwards).
- 2026-11-27 **M2 — Placement & shop** (DR-011: hall levels set limits, 0.5 m free grid). `HallLayout` grid + `FacilityState` buy/move/sell rules; equipment ScriptableObjects + catalog (Table court $600, Bench $120 L2, Ball basket $150 L3); prefabs generated by the builder; `BuildModeController` (ghost green/red, R rotate, select, move, sell) + `BuildUI` shop; hall courts/furniture are now player-placed (starter court for new games); save v2 with layouts, v1 migration. **34/34 EditMode tests pass**; scripted Play Mode with real Input System mouse events verified buy/place/reject/move/sell/save-load (one selection bug found and fixed). Ball robot deferred to BUILD-004. Not done: hands-on mouse playtest, touch.
- 2026-11-27 `.gitignore` for the user's new git repo (no commits made by Claude).
- 2026-11-27 **M1 — Foundations.** Asmdefs (`Trainoro.Runtime`, `Trainoro.Editor`, `Trainoro.Tests.EditMode`); simulation extracted to plain C# (`ClubSimulation`, `Ledger`, `FacilityState`, `SimulationClock`); `TrainingHall` → `TrainingHallView` (GUID kept); `GameBootstrap` composition root replaces `GameClock`/`Economy` singletons (old scripts archived in `_Archive/`); `SaveService` (JSON v1, stable ids, atomic write + .bak, autosave daily + on pause/quit, load on start). **21/21 EditMode tests pass**; Play Mode save→exit→load→continue verified in editor. Scene rebuilt via builder.
- 2026-11-27 Training hall blockout scene (`Assets/Trainoro/Scenes/TrainingHall.unity`) generated by `Trainoro → Build Training Hall` editor builder: 22×14×6 m hall, 4 ITTF-size tables, barriers, benches, ball robot, scoreboards, see-through walls/ceiling, lighting.
- 2026-11-27 Early prototype tycoon loop (ahead of phase): GameClock, Economy, TrainingHall facility with 5 upgrade levels (cost + construction days), member growth, daily fees/upkeep, runtime HUD (money, day, speed, hall panel), orbit camera (mouse/keyboard).
- 2026-11-27 Pre-production docs, MVP, roadmap, backlog, readiness report (this folder). Global skill `game-development-director` created.

## In progress
- **LOC-001 halls in other localities: paused after A1** (user, 2026-12-02: "keep this in plan for some next time"; M7; spec `Feature_ClubLocations.md`, DR-033).
  - **A1 simulation done 2026-12-02:**
    - 6 localities with a demand cap on joins and visitors;
    - listings; buy, rent, sell and notice;
    - club-wide reputation and sponsors;
    - coach lending (−5 for 7 days at the giving hall) and morale (−15 per move, quitting below 20);
    - save v9.
  - **Tests:** 227/227 EditMode (12 new); balance: a small-town hall pays back in 79 days, a saturated one never.
  - **Next, A2 (not yet visible in the game):** the REGION window, a hall switcher in the top bar, the 3D hall view / people / build mode rebinding to the active hall, coach lending and morale in the Staff tab, and the bootstrap's hall factory. **Then A3:** Play Mode on the user's save, phone check.
- **M6 — Vertical slice (art)**: steps 1–7 done (equipment, characters, animations, hall kit, entrance annex; 5–7 via Codex). Sofa sitting fixed (KI-045). CHAR-003 sportswear + staff outfits done (Codex + Claude; club coaches Coach_B, performance coaches Coach_A). Phone check 2026-11-30 (measured): 60 fps steady, GPU 12.9 ms, 211–217 draw calls, Unity 195 MB. User found torn-looking clothes / scalp showing: texture side fixed (KI-047, KI-048), mesh side fixed by Codex (CHAR-004: hidden body removed, scalps painted), and characters no longer receive the low-res sun shadows that looked like tears (KI-049). Verified in Play Mode; phone check pending. Step 7 reception/changing room **done 2026-12-01** ([ART-003](Handoffs/ART-003_ReceptionAndChangingRoom.md)): built from `layout.json`; people enter and leave through the annex entrance. Step 8 (2026-12-01): members use the changing room; own locker / shoe-tying clips by Codex integrated ([ANIM-001](Handoffs/ANIM-001_ChangingRoomAnimations.md)). Audio system done with placeholders (DR-028); real sounds with Codex (AUD-001). Then lighting, device baseline.

## Next task
-1. **SITE-001:**
    - User approved the look ("looks good", 2026-12-03). Still open: a measured phone run (fps, draw calls) for the badminton view.
0. **User:** play the league on your save (Regional) and look at the squad shirts; give feedback on balance. Then Claude: phone check (draw calls, shirt print readability).
0b. **LOC-001 paused** (user): resume later with A2 (REGION window, hall switcher, 3D rebinding, coach lending UI, bootstrap hall factory), then A3. The A1 simulation is in the code and tested; the game plays as before because no hall factory is set.
1. **User (later):** phone check of ECO-001, M5 (SETTINGS, quality tiers, safe area), STAFF-002 and HAP-005 — fps with a full hall plus staff and bubbles (KI-038), tapping people with a finger.
2. Commit (user asks).

## Blockers / user actions needed
2. For art milestones (M6): start Blender with the MCP addon and the MPFB Bridge server.
3. Decide on iOS build route (Mac or cloud build) before Phase 8.
4. Test device: Samsung SM-A376B connected via USB (more devices welcome later).

## Environment readiness (checked 2026-11-27)
| Item | Status | Detail | Action |
|---|---|---|---|
| Unity Editor | OK | 6000.3.29f1 (Unity 6.3), Linux | — |
| Packages | OK | URP 17.3.0, Input System 1.20.1, AI Navigation 2.0.16, Test Framework 1.6.0, uGUI 2.0, Timeline, MCP for Unity 10.3.0 | TMP essentials when production UI starts |
| Unity build modules | OK | Linux + Android (OpenJDK, SDK, NDK) installed 2026-11-27 | — |
| iOS | **Not possible on Linux** | Requires macOS + Xcode | Mac or cloud build later |
| Android tools | Partial | `adb` present; no system Java (Unity ships its own JDK with the module) | Comes with Android module |
| Unity MCP | **Connected** | HTTP 127.0.0.1:8080; scripts, scenes, menu items, execute_code, screenshots, play mode verified working | — |
| Blender | Installed, not running | 5.2.3 at AI_Tools/Blender (not on PATH) | Start when art work begins |
| Blender MCP | **Offline** | localhost:9876 refused | Start addon server in Blender |
| MPFB MCP | **Offline** | Bridge 127.0.0.1:9877 refused | Enable MPFB Bridge + start server |
| Git | Repo initialised by user (no commits yet) | `.gitignore` added 2026-11-27; ~186 files / 5.8 MB tracked | Consider Git LFS before Blender/FBX art (M6) |
| GPU | OK | NVIDIA RTX 3070 Laptop, 8 GB VRAM, driver 580 | — |
| CPU / RAM | OK / tight | Ryzen 5 5600H (12 threads) / 13 GB RAM (Unity + Blender together will be tight) | Close one app when baking |
| Disk | OK | Project drive 37 GB free; AI_Tools drive 167 GB free | Keep ArtSource lean |
| Stale workspace copy | **Mostly removed** | 101 MB deleted from `trainoro_ttc-tycoon/TrainoroUnity`; 5 corrupt NTFS entries remain (`Assets/Editor`, `Library/PackageCache`, `Library/ScriptAssemblies`, `Packages/manifest.json`, `UserSettings/Search.settings`: "Invalid argument"/"Stale file handle") | Run `sudo ntfsfix /dev/sda2` while unmounted, or `chkdsk /f` from Windows, then delete the folder |

## Change log
| Date | Summary |
|---|---|
| 2026-12-03 | User on SITE-001 + ART-005 (cc6babd): "looks good". Device fps / draw calls not measured |
| 2026-12-03 | Lighting re-baked for SITE-001 (KI-062 fixed: 3 × 256² lightmaps, 1.3 MB editor, 738 probes) |
| 2026-12-03 | ART-005 Codex site art reviewed + integrated (16 models, 6 tiled textures, racket/shuttle prefabs); editor draw calls +18 play view / +61 badminton view; EditMode 258/258 + Play Mode |
| 2026-12-03 | SITE-001 sports centre blockout: badminton wing with players, car park with moving cars, road, trees, sign, façade cutaway; DR-037; KI-061 fixed; editor draw calls +15 play view / +58 badminton view; EditMode 258/258 + Play Mode; bake pending (KI-062); ART-005 handoff |
| 2026-12-03 | User phone check of the 838b15b build: "looks good" (KI-058 sponsors, KI-059 league, court add-ons, robot drill). Draw calls not measured |
| 2026-12-03 | ART-004 Codex ball robot reviewed + integrated (builder keeps FBX root rotation, yaw 0, shared orange balls); Play Mode close-ups; EditMode 254/254 |
| 2026-12-03 | Court add-ons moved into the SHOP (Court add-ons tab → tap a table to fit); selected tables only offer Sell; EditMode 254/254 + Play Mode |
| 2026-12-03 | KI-060: robot drill at robot tables (one hits, partner waits, swap halfway); Play Mode checked |
| 2026-12-03 | BUILD-004 court add-ons: ball robot ($800, +20 % training) and court basket ($120, +5 %) on a selected table; DR-036; ART-004 handoff for Codex; EditMode 253/253 + Play Mode on a save copy |
| 2026-12-03 | KI-059 fix: league stuck after the first season (RoundsPlayed not reset); stuck saves repaired on load; 2 new tests; EditMode 246/246. Phone re-test pending |
| 2026-12-03 | KI-058 fix: phone errors after signing a sponsor (URP Unlit stripped from the build); SponsorVisibility now uses Resources/SponsorUnlit.mat (loads with URP Unlit in the editor). Phone re-test pending |
| 2026-12-03 | CHAR-006 reviewed + integrated: Title sponsor printed on squad shirts (print rects from JSON, atlas slot, shader); B stripped from the game mask (ASTC outline), branch-free gradient sample; KI-057; 244 EditMode tests |
| 2026-12-03 | League + tournaments + rival clubs (SYS-004), results-driven sponsor market with categories and wall/separator visibility (SPON-002, DR-035), save v10; CHAR-006 handoff; 244 EditMode tests |
| 2026-12-02 | Start screen / New game (KI-009); price-sensitive members + fewer drop-ins (HAP-004, DR-034); 234 EditMode tests |
| 2026-12-02 | KI-050 doorway fixed (avoidance priorities); Back / Confirm / ball-floor sounds wired; 230 EditMode tests |
| 2026-12-02 | BUILD-008 separator joints/corners + ART-003 worn look; 230 EditMode tests |
| 2026-12-02 | LOC-001 A1: localities + demand, buy/rent/sell halls, club-wide reputation, coach lending + morale, save v9; 227 EditMode tests |
| 2026-12-02 | SPON-001 sponsors: tiers, slots, daily pay, warnings, bonus targets, renewals, banner; save v8; 215 EditMode tests |
| 2026-12-02 | **M6 vertical slice done**: user approved the visual bar on the phone |
| 2026-12-02 | M6 UI polish: TextMeshPro (Liberation Sans), min text 18, CLUB header/tab wrap fixes, EmojiOne removed; 204 tests |
| 2026-12-02 | M6 step 9 device baseline: 20-min soak 59.9 fps, GPU 11.9 ms (−2.2 ms from baked lighting), 206 MB, thermal 0, APK 59.8 MB |
| 2026-12-02 | M6 step 8 lighting: baked LED panels + probes, realtime sun only; Trainoro → Bake Lighting; lightmap UV fix for merged meshes |
| 2026-12-02 | AUD-002: 2 CC0 calm guitar tracks reviewed and integrated; music fade unit-tested; 204 EditMode tests |
| 2026-12-02 | DR-029: tap a person/table to hear it, otherwise quiet; MUSIC setting + music player; AUD-002 calm music handed to Codex; 203 EditMode tests |
| 2026-12-02 | AUD-001 sound set (Codex, own synthesis, CC0) reviewed, integrated (Update Audio → SoundBank); 200 EditMode tests |
| 2026-12-01 | Club audio system (pooled 2D voices, camera mix, limiter, SETTINGS sound level) with placeholder sounds; 199 EditMode tests |
| 2026-11-30 | M6 step 6: modular hall kit made by Codex, integrated by Claude |
| 2026-11-30 | M6 step 5: six characters made by Codex (first handoff), reviewed and integrated |
| 2026-11-30 | M6 steps 3–4: MPFB member with role colours + CC0/own animations replace the capsules |
| 2026-11-29 | M6 steps 1–2: Blender tables and equipment in the game (approved look); builder mesh fix |
| 2026-11-29 | HAP-006: admission limit, court time, waiting lounge, crowded fee, overcrowding reputation; save v7; 170 EditMode tests |
| 2026-11-29 | HAP-005: personal moods with reasons, tap-a-person card, standing at the door; 155 EditMode tests |
| 2026-11-29 | HAP-003: Trends tab, members-leaving alert with cause/fix, 30-day history; 129 EditMode tests |
| 2026-11-29 | STAFF-002: squad sessions and coaches visible in the hall; 122 EditMode tests |
| 2026-11-29 | M5 finish: SETTINGS panel, quality tiers, frame rate, safe-area HUD; 114 EditMode tests |
| 2026-11-29 | ECO-001: equipment wear + maintenance, 90-day contract renewals, save v6; 111 EditMode tests |
| 2026-11-29 | M4 club: reputation, coaches, squad, finance panel, goals, save v5; 100/100 EditMode tests in Unity, 41-day Play Mode run clean |
| 2026-11-28 | 20-min device soak (SM-A376B): 30 fps steady, 28→31.8 °C, thermal status 0, memory flat 163 MB, 0 errors (measured) |
| 2026-11-28 | Distinct table models (Club / Training / Competition) in hall and shop; 80 EditMode tests; APK rebuilt |
| 2026-11-27 | M3b people: placeholder members/visitors walk in, play rallies in pairs, wait on benches, mood bubbles, leave; runtime NavMesh; 80 EditMode tests; phone 59.9 fps with ~14 people (measured) |
| 2026-11-27 | Mobile performance: prefab meshes merged per material, separator shadows off, mobile HDR off, shadow distance 25 m → full hall 1,139 → 336 draw calls, **59.9 fps at 60 cap** on SM-A376B (measured); DevStats CPU/GPU timings + experiments |
| 2026-11-27 | Selection marker (cyan frame + pointer); shop cards per table colour with own picture + price (Green +10 %, Black +20 %); paid repaint; 74 EditMode tests |
| 2026-11-27 | Touch controls (pan/pinch/twist/tilt, tap/drag), picture shop window, SHOP (top-right) vs EDIT HALL (bottom-right), zoom buttons, 30/60 FPS toggle, zone plate fix; save folder now `…/DefaultCompany/Trainoro TTC/` |
| 2026-11-27 | First Android dev build on a real phone (Samsung SM-A376B): runs, 30 fps capped, ~250 draw calls, 131 MB; DevStats logger; app id com.trainoro.ttctycoon (placeholder), landscape |
| 2026-11-27 | Build mode: click to select, press-and-drag to move (Move button removed), R rotates selection in place |
| 2026-11-27 | M3a: no table limit, space tiers (green/yellow/orange/red), member & visitor happiness, player-set prices, visitors, save v4, 72 tests |
| 2026-11-27 | M2.5 Modular courts: free tables, separators (line tool), play zones, colours/tiers/sizes, save v3, 45 tests |
| 2026-11-27 | M2 Placement & shop: grid, equipment, build mode + shop UI, save v2, 34 EditMode tests |
| 2026-11-27 | M1 Foundations: asmdefs, plain-C# simulation, GameBootstrap, JSON save/load, 21 EditMode tests |
| 2026-11-27 | Hall blockout, tycoon upgrade prototype, pre-production docs, skill created |
