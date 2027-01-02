# Feature: More player faces (CHAR-011)
_Last updated: 2027-01-02 · Status: steps 1 and 2 approved · Step 3 done, on the phone_

## Goal
Players look like different people. No more near-twins in the squad, in other clubs or at matches.

## Today
- 5 player bodies: 2 men, 3 women. 188 league and squad players share them (the user's club, day 420), so about every second man looks the same.
- One of the two men is a grey-haired man of about 55 (`Member_C`). He is also given to teenagers: Kenji Moreau is 14.
- A player who changes clubs gets a new number, and so a new face: Nora Silva looked different before she was signed.

## Idea: new heads on the bodies we have
Skin, face and hair are one mesh with one picture. Clothes are separate meshes with their own pictures. So a new look can be a new head, hairstyle and skin on an existing body, with everything from the neck down the same shape.

| | New head on an existing body | Whole new body |
|---|---|---|
| New files | 1 body mesh, 1 light mesh, 1 picture | also 4 outfits, clothes pictures, kit patterns, print and logo places |
| Size in the app, before packing | about 1 MB (*estimated*) | 4.2 to 4.6 MB (*measured in the build report*) |
| Risk | the neck, and hair against the collar | skin showing through clothes; that took several rounds before (CHAR-004, CHAR-005) |
| Different height and build | no | yes |

**Recommendation: new heads.** Whole bodies only where the build has to differ (step 4).

## New looks
9 new ones: **8 men and 6 women** in all (today 2 and 3). All invented. No face is modelled on a real person.

| # | On body | Age look | Hair | Skin and features |
|---|---|---|---|---|
| M1 | Member_B | about 20 | short04, black | East Asian |
| M2 | Member_B | about 25 | cropped, painted on the skin | Black |
| M3 | Member_B | about 18 | short03, blond | light, freckles |
| M4 | Member_B | about 28 | short01, dark brown, stubble | Mediterranean |
| M5 | Member_B | about 30 | shaved | brown, South Asian |
| M6 | Member_C | about 35 | short04, dark brown, beard | Middle Eastern |
| W1 | Member_A_v2 | about 20 | bob02, black | East Asian |
| W2 | Member_D | about 18 | ponytail01, red (long01 can't be tied back) | light, freckles |
| W3 | Member_E | about 28 | braid01, dark brown | brown, South Asian |

Hair, skins and eyebrows come from the MakeHuman pack already on this PC (CC0, free, nothing to buy). Other hair colours, freckles, stubble and beards are painted into the picture. If a hairstyle looks poor on a head, another one takes its place.

## Who gets which face
- A face is chosen once and **saved with the player**. It then stays, also after a transfer and when more faces are added later. Optional save field, no new save version; old saves get their faces when they are loaded.
- It fits man or woman, and the age: the grey-haired man only from 40, heads for about 28 and older not below 22.
- Nobody twice in a team while there are others.
- **Your squad:** whoever has a fitting face keeps it, unless a teammate has the same one. Players of other clubs get new ones.
- **Scouted players (CHAR-013):** a face of the squad only when every fitting one is in the squad; this counts more than looking like another scouted player. Test: 630 scouted players, squad double with a free face 7 before, 0 after; like another scouted one 24 before, 38 after. Not covered: players bought from other clubs and youth children keep the face they have.
- Hall members and visitors use the new looks too, and the wardrobe offers them for your own figure.

## Steps
1. **Trial:** M1 only, in Blender. Pictures from the front, the side and behind, standing, walking and playing, next to Member_B. **You say whether the quality is right.** If the neck or hair doesn't work, the plan changes here, before the other eight are made.
2. **The other 8 looks,** then one picture with all 14 in a row. **You say which ones to change.**
3. **Into the game:** import, light meshes for people far away, face rule and saving, tests, checks on copies of your club and the test club, then your phone.
4. **Only if you want it later:** a real teenage boy's body (smaller and slimmer), and more coach faces. Coaches are built differently, their clothes are part of the body.

## Result of step 1 (trial head M1, 2027-01-02)
- Same body as Member_B, 7,020 triangles without clothes (Member_B 7,270, *measured*). Largest difference below the neck 0.025 mm. Picture 0.55 MB as PNG.
- Looked at in Blender next to Member_B: front, three-quarter, side, back, standing, walking, playing; M1 alone in Sport2, Sport3 and Street. No gap at the neck, no hair through the collar.
- The first walking picture had an arm in the body (seen by the user): a fault of the review script, not of the model; corrected. Arms and hands against the upper body, all four outfits: 4 walk poses 0 points inside, 5 forehand poses at most 4 mm, the same as Member_B (*measured* in Blender).
- Not checked: Unity, phone, game lighting, kit patterns and print, the light mesh for far away.
- The dark marks at the collar and the ragged shorts hem are on Member_B too.
- Pictures (not in Git): `ArtSource/Characters/review/looks/Look_M1_heads.png`, `Look_M1_poses.png`.

## Result of step 2 (the other 8 heads, 2027-01-02)
- Triangles without clothes (*measured*): M2 and M5 5,970, M6 6,968, M3, M4, W1 and W2 7,269 to 7,395, **W3 8,134** (plait; her body Member_E was planned at up to 7,400). Largest difference below the neck 0.031 mm. All 9 pictures together 4.8 MB as PNG.
- Looked at in Blender: all from the front, three-quarter and side; 8 from behind before the last touches; whole body standing in Sport1. Hanging hair (W2, W3) also walking and playing from behind and the side in Sport1 or Sport2 and Street; W1 from the side in Sport2.
- The plait went into the street jacket: hanging hair now moves back as a whole until it clears the thickest outfit. So it stands off a little over the thin shirts.
- Arms and hands against the clothes: the same numbers as the base bodies.
- Not checked: Unity, phone, hall light, kit patterns and print, light meshes, the head turned far to the side with a plait.
- Pictures (not in Git): `ArtSource/Characters/review/looks/All_looks_heads.png`, `All_looks_bodies.png`.

## Result of step 3 (into the game, 2027-01-02)
- All nine are in the game, with a light mesh each for people far away. Kit colours, patterns, logo and sponsor print sit right on all 14 (line-up from the front and behind in the game).
- Faces are saved. User's club: Tomás Haddad and Nora Silva keep theirs; Kenji Moreau (14) and Daniel Dubois get new ones. League: 184 players, nobody twice in a team. Test club: 186 players, the same. Saved, closed and loaded again: the same faces.
- Names that fit both (Alex, Sam): in an old save they stay the man or the woman they were.
- Every known player looks like their portrait in the hall, arena, watched match, match day, tournament and visited club (EditMode 1226: 1191 passed, 0 failed, 35 long reports skipped; 0 exceptions).
- Found in the game's light and corrected: a light line along the texture seam on both cropped heads (M2, M5). The finished colours now go on beyond the seams, on all nine.
- Spectators and hall members use the new looks too; the wardrobe offers them (16 figures), the kit designer shows all 14.
- New pictures and models in the project: 10.6 MB before packing (*measured*).
- Checked on the SM-A376B 2027-01-02: 0 exceptions, 59.9 fps in the hall and in the International arena, 514 MB used there, packed content 5.5 MB more (*measured*). Seen there: squad portraits, hall, a coached match. Transfers and the other pages only on the PC.

## Coach looks (CHAR-012, 2027-01-02): in the game
- Six new heads on the two coach bodies. On Coach_B (polo): C woman about 45, Black, short natural hair; D woman about 57, silver blond bob; E woman about 35, East Asian, ponytail. On Coach_A (jacket): F man about 60, grey hair and short beard; G man about 45, Black, shaved head, beard; H man about 42, South Asian, dark hair and full beard.
- Triangles (*measured*): C, D, E about 9,030; F 8,024; G 6,974; H 8,273. Below the neck nothing moved more than 0.1 mm, except skin behind the collar on F, G, H (up to 11.5 mm): on Coach_A skin shows through the inner collar, on the new men it doesn't.
- Looked at in Blender: heads from four sides, whole body standing, walking and playing from the front. Look_W2 rebuilt with the changed script: same picture file.
- Known: C's hair shows faint grid lines close up.
- **Who gets which face:** `CoachFaces.cs` (add at the end only, the place is saved as `face` with the coach). It fits the name; in one hall nobody looks like a colleague while there are others (four men, four women). Older saves: the first man and the first woman of a hall keep their look, the others get a new one, once. New coaches on offer avoid the faces of ours. A computer club's coaches look the same on a visit and after buying the club.
- Clothes go by man or woman as before (polo or jacket), not by coach type.
- Import: one mesh and one picture per coach, a material per role with the base body's cloth mask (the clothes' place on the picture is the same). Light meshes for far away: 1,919 to 2,495 triangles. New files in the project: 9.6 MB before packing (*measured*).
- At most 10 extra coach figures (was 6), so that every face can be shown when several coaches look alike.
- The wardrobe offers the new looks too (22 figures), the kit designer shows all eight.
- Running game on the PC, copy of the test club: main hall, second hall, a visited club, coaches page, a lesson; every coach shown looks like their portrait, 0 exceptions. EditMode 1238: 1203 passed, 0 failed, 35 long reports skipped. On the phone since 2027-01-02: coaches pages, hall and a visited club seen, 0 exceptions.
- Pictures (not in Git): `ArtSource/Characters/review/looks/Coach_looks_heads.png`, `Coach_looks_bodies.png`.

## Young looks (CHAR-013, 2027-01-02): approved, in the game, installed on the phone
- Four new heads for about 14, all invented. On Member_D: W4 girl, Black, black ponytail; W5 girl, light, blond plait. On Member_B: M7 boy, South Asian, black hair; M8 boy, Black, short natural hair.
- Triangles without clothes 7,269 to 7,457; below the neck nothing moved more than 0.07 mm (*measured*). Built side by side and one by one: same picture files.
- Looked at in Blender: heads from the front, three-quarter and side; whole body standing, walking, playing (girls Sport1, boys Street); the girls' hair from behind and the side in the street jacket.
- In the game (`PlayerFaces.cs`, given up to age 21, kept when they get older): six looks for a girl under 22, five for a boy under 14, six for a boy of 14 to 21. Light meshes 1,918 to 1,920 triangles; new files 5.9 MB before packing (*measured*).
- Running game on the PC, copy of the test club: club colours, logo and print front and back, light meshes, squad cards, scout reports (the report that had two pairs now has five different faces); figures in the hall like their cards (6 of 6, the two new girls among them; the new boys not met in the hall); wardrobe lists 26 figures. Faces given before stay. 0 exceptions in the game.
- Phone (SM-A376B, test club): all four right on the squad page, hall at 59.9 fps with 859 MB (*measured*), 0 exceptions. Not checked there: the new figures close up in the hall, the wardrobe, the user's own club. Known: the boys have a grown man's body; M8's hair shows faint grid lines close up.
- Pictures (not in Git): `ArtSource/Characters/review/looks/Young_looks_heads.png`, `Young_looks_bodies.png`, `Young_looks_in_game.png`.

## Cost
- App download: at most about 9 MB more on about 120 MB for the test app (*estimated*; the real number comes after step 3).
- Speed: no change expected. Each new look has about as many triangles as its body (7,200 to 7,400 without clothes), and no more people are shown. *Measured* on the SM-A376B: 59-60 fps in the hall, memory 810-880 MB.
- Memory: about 9 MB more (*estimated*).
- Money: none.

## Done when
- 14 looks, each readable as its own person in a portrait and at the table.
- No gap at the neck, no hair through the collar, no skin through clothes, in all four outfits.
- Kit colours, patterns, sponsor names and the logo look as before on every look.
- Portrait, hall, arena and club pictures show the same face for the same player; a transfer and a saved and reloaded game keep it.
- No two alike in a team of up to 6 women or 8 men who are old enough for every head.
- All tests pass, 0 exceptions, and the phone still holds about 60 fps in the hall.

## Not included
New clothes or animations, new staff faces, choosing a player's face yourself, faces that age.

## For the builder
- A look: `blender -b -P scripts/build_look.py -- specs/looks/<Name>.json`; pictures: `scripts/render_look.py` (`OUTFIT=Sport1|Sport2|Sport3|Street`).
- `write_png` in `build_character.py` brightens see-through pixels (pale hair edges). `build_look.py` has its own writer that doesn't. The existing bodies were written with the old one; Member_C's hair edges are the palest.
- Sources: `ArtSource/Characters/` (`scripts/build_character.py`, `specs/*.json`, `<Name>.blend`). Keep the base body's macro values and change face targets only, so the vertices below the neck stay equal; check that by comparing them. Start from the finished `.blend`, because CHAR-004 and CHAR-005 fixes are in it.
- `CharacterBuilder.Bodies` and its list of women, `FarPeopleBuilder.Bodies`, `KitPatterns/<Body>` and `<Body>_PrintRects.json` go by body name: a look needs its base body's name for these. The badge and print tests list the bodies too.
- Who gets which face: `PlayerFaces.cs` (list with man or woman and ages; add at the end only, the place is saved). After a changed export: menu Trainoro → Build Player and Coach Looks with the hall scene open, then save the scene. Copying a picture by hand skips the edge filling.
- `PictureCast.BodyOf` counts with the number of bodies, so adding one reshuffles every face. The saved look has to come first. `ProfileId` stays the same in a transfer, `Id` does not.
- `WithBody` makes at most 8 extra figures. With 14 looks there are fewer figures of each: check the pool.
