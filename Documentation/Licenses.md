# Licences
_Last updated: 2026-12-26. Checked against `Assets/`, `Packages/` and `AssetInventory.md`. Not legal advice._

"Unclear" means the proof is missing or the answer is not known. It does not mean there is a problem.

## What the game must show
There is no licence screen yet. Add one, for example SETTINGS → Licences, with:

1. **Noto Sans:** the copyright line and the full SIL Open Font License 1.1, from `Assets/Trainoro/Fonts/NotoSans/LICENSE.txt`.
2. **Liberation Sans:** the same, from `Assets/TextMesh Pro/Fonts/LiberationSans - OFL.txt`.
3. **MIT licence texts** for any MIT package that is really in the release build (see "Packages").
4. **Thanks (optional):** Quaternius, Alex McCulloch (Pro Sensory), MakeHuman Community. CC0 does not ask for credit.

The font licence can also be shipped as a text file, but a screen is the simplest proof. The two licence files in `Assets/` are not loaded by the game, so do not count on them being in the build.

## Third-party work in the game
| What | Where | Source | Licence | Credit needed | Proof in the repo |
|---|---|---|---|---|---|
| Noto Sans Regular, Medium, Bold (main font) | `Assets/Trainoro/Fonts/NotoSans/` | Google Noto fonts 2.004. Two signs were added; Medium was made from Regular | SIL OFL 1.1 | Yes: copyright line and licence text | `LICENSE.txt`, `README.md` in that folder |
| Liberation Sans (backup font) | `Assets/TextMesh Pro/Fonts/` | TextMeshPro Essential Resources | SIL OFL 1.1 | Yes: copyright line and licence text | `LiberationSans - OFL.txt` |
| TextMeshPro shaders and settings | `Assets/TextMesh Pro/` | Unity | Unity Companion License | No, as listed in AssetInventory | Unclear: no licence text in the repo |
| Universal Animation Library 1 (idle, walk, sit, talk …) | `Assets/Trainoro/Art/Animations/UAL1/` | Quaternius | CC0 1.0 | No | `License_UAL1_CC0.txt` |
| Music "Serenade Guitar" and "Just you and me Guitar" | `Assets/Trainoro/Art/Audio/Music/` | Alex McCulloch (Pro Sensory), OpenGameArt | CC0 1.0 | No (author likes a mention) | Saved web pages and file checksums in `ArtSource/Audio/music/sources/` |
| Parts of all people: body, skin, hair, eyes, eyebrows, shoes, base clothes | `Assets/Trainoro/Art/Characters/` | MakeHuman system assets, through MPFB | CC0 1.0, also stated by the MakeHuman project [1] | No | Asset names per person in handoffs CHAR-002 to CHAR-008. **Unclear:** the licence file of the asset pack is not in the repo |
| URP template files, input actions | `Assets/Settings/`, `Assets/InputSystem_Actions.inputactions`, `Assets/TutorialInfo/`, `Assets/Readme.asset` | Unity project template | Unity Companion License, as listed in AssetInventory | No | Unclear: no licence text in the repo |

## Made for this project
None of these list outside material, except the MakeHuman and Quaternius parts named above. The handoffs and `ArtSource/` scripts are the proof.

| What | Made by | Note |
|---|---|---|
| Halls, sites, furniture, tables, cars, trees, robot, props | Codex and Claude, with Blender scripts | `ArtSource/*/scripts/` |
| Clothes, kit patterns, sponsor print areas | Codex | Based partly on the MakeHuman clothes. MakeHuman logos were removed (CHAR-002b) |
| Own animations (`Art/Animations/Own/`) | Codex and Claude | Hand-set key poses made by scripts |
| Sound effects (all except the two songs) | Codex | Calculated by scripts, no recordings. Every file is listed in `ArtSource/Audio/sources/licences.md` as CC0 |
| Icons, frames, region map, item pictures | Codex and Claude | Drawn or rendered by scripts. The fault icons are also marked CC0 (ART-017) |
| Coaching texts and drills (`Resources/Technique/coaching_catalog.json`) | Exported from the owner's own Trainoro app | **Owner to confirm:** all texts there are your own, or you may use them here |
| Game code | Claude and the owner | |

The handoffs forbid AI picture and sound generators, and the results report none. But the work was made by AI agents writing scripts.

## Packages
Versions are in `Packages/manifest.json` and `packages-lock.json`. The licence texts come with the packages and are **not in the repo**, so read them once in the package folders.

| Package | Needed by the running game? | Licence |
|---|---|---|
| Unity Engine 6000.3.29f1 | Yes | Unity's terms. **Owner:** check which Unity plan you have and that it fits your income |
| URP, Input System, AI Navigation, uGUI / TextMeshPro | Yes (`Trainoro.Runtime.asmdef`) | Unity Companion License expected. Not verified |
| Burst, Collections, Mathematics | Come with URP | Unity Companion License expected. Not verified |
| Timeline, Visual Scripting | Not used by our code. Parts may still be in the build | Not verified. Consider removing them |
| Newtonsoft Json 3.2.2 | Not used by our code. Comes with another package | MIT expected. **Unclear** if it ends up in the build |
| MCP for Unity 10.3.0 (CoplayDev) | No, editor tool | MIT, Copyright (c) 2025 CoplayDev [2]. **Unclear** if any part ends up in the build |
| Mono.Cecil, Test Framework, Performance testing, Searcher, IDE packages, Version Control, Multiplayer Center | No, editor tools | Not needed in the game's licence list if they stay out of the build |
| `com.unity.pipeline` 1.0.1 | Not used by our code | **Unclear:** purpose and licence not checked |

## Open doubts
1. **MakeHuman proof.** Copy the licence file of the asset pack into `ArtSource/Characters/`.
2. **Packages in the release build.** Look at the build report and see which ones are really inside.
3. **CC0 on your own sounds and icons.** CC0 means anybody may copy and use them. Codex wrote that into the files. **Owner:** do you want this for your own game?
4. **Work made by AI agents.** How far copyright protects such work differs by country. Ask a lawyer if protecting the art matters to you.
5. **Coaching texts.** See the table above.
6. **"ITTF-approved"** in the Competition table's description is a claim about a real federation, not a licence. Change it.

## Sources (read 2026-12-26)
- [1] https://github.com/makehumancommunity/makehuman/blob/master/LICENSE.md and https://static.makehumancommunity.org/makehuman/faq/are_makehuman_files_free.html (seen as search results)
- [2] https://raw.githubusercontent.com/CoplayDev/unity-mcp/main/LICENSE (current main version, not the tag we use)
