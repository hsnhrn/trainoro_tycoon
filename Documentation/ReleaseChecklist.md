# Release Checklist: Table Tennis Club Tycoon
_Last updated: 2026-12-26. Checked against the files in the repo. Google's rules were read online on 2026-12-26 (links at the end)._

**DONE** = proof is in the repo. **OPEN** = work for the developer. **OWNER** = you decide or do it.
No release build was made or inspected for this list. Settings come from `ProjectSettings/ProjectSettings.asset` (called "PS" below).

## Blockers, most serious first
Google Play will not accept the game, or the papers would be wrong, until these are solved.

1. **No signing key.** PS: `androidUseCustomKeystore: 0`, no key name. Unity then signs with a debug key, and stores refuse that [U1]. OWNER makes and keeps the key.
2. **No AAB build.** Google Play needs an Android App Bundle for new games [G5]. `Assets/Trainoro/Scripts/Editor/PhoneBuild.cs` only builds APK files.
3. **No app icon.** Every Android icon slot in PS is empty (`m_Textures: []`).
4. **No privacy policy online or in the game.** Google needs a public web link and also a link or text inside the game, even when no data is collected [G7, G8]. Draft: `PrivacyPolicy_Draft.md`.
5. **Unity data settings must be switched off and tested.** Two of them are on. See "Privacy" below.
6. **No licence screen in the game.** The fonts need their licence text shipped with the game. See `Licenses.md`.
7. **Closed test.** A personal developer account made after 13 November 2023 needs 12 testers for 14 days in a row before release [G4]. OWNER: which type of account, and how old?
8. **Store pictures are missing:** 512 × 512 icon, 1024 × 500 feature graphic, screenshots.

## Android build
| Item | Status | Evidence / what to do |
|---|---|---|
| Android Build Support | DONE | Installed 2026-11-27 (`ProjectStatus.md`, "Environment readiness"); phone builds made since |
| Package name | OWNER | `com.trainoro.ttctycoon`. The project notes call it a placeholder. It can never be changed after the app is created in Play Console [G6] |
| Company name | OWNER | PS: `DefaultCompany`. Changing it also moves the save folder on the PC, so back up the PC save first |
| Name under the icon | OWNER | PS: `Trainoro TTC`. Should match the store title |
| Version | OPEN | `0.1.0`, version code `1`. Choose the release version. The code must go up with every upload |
| Lowest Android version | DONE | API 25 (Android 7.1) |
| Target API level | OPEN | PS: `0` = highest installed on the PC, so the real number is not in the repo. Google needs **36 or higher** since 31 Aug 2026 [G1], and **37** from Aug 2027 [G2]. Set a fixed number and check it in the build |
| Back button after the target is fixed | OPEN | Android 16 changed how the back button works for apps with target 36 or higher [G11]. Test KI-159 again in the release build |
| IL2CPP, 64-bit ARM | DONE | PS: `scriptingBackend Android: 1`, `AndroidTargetArchitectures: 2` |
| Landscape only | DONE | PS: both portrait directions are off |
| 16 KB memory pages | OPEN | Needed for 64-bit apps with target 35 or higher. Updates without it are blocked from 1 Feb 2027 [G3]. Google says Unity 6 supports it. Not checked on our build: run Google's alignment check |
| Code stripping | OPEN | Not chosen in PS (`managedStrippingLevel: {}`). Try Medium, then test saving and the coaching texts |
| Download size | OPEN | Last normal APK 91 MB, dev APK 126 MB, both measured 2026-12-25 (`MobilePerformance.md`). Below Google's 200 MB warning [G12]. Measure the AAB |
| Release build without development tools | OPEN | `PhoneBuild.PlainApk` exists. `DevStats` and `DevCensus` start only in dev builds (`DevStats.cs`). MCP for Unity is in `Packages/manifest.json`: check that none of it ends up in the release |
| Splash screen | OWNER | The Unity splash is on. Keep it, or replace it if your Unity licence allows |
| Permissions | OPEN | Our code asks for none, there is no own manifest in `Assets/`, and forced internet access is off. **Not proven:** read the merged manifest of the release build |
| Memory limits from 15 Feb 2027 | OPEN | Limit for games on a 6 GB phone: 2.75 GB in the foreground [G10]. We measured about 0.7 GB in total (PSS), so this looks safe. Google measures it differently |

## Privacy and store forms
| Item | Status | Evidence / what to do |
|---|---|---|
| Engine diagnostics | OPEN | `UnityConnectSettings.asset`: `m_EngineDiagnosticsEnabled: 1`. Unity says it is off when a project is not linked to its cloud. Ours has a cloud project id but `cloudEnabled: 0`, so the files do not settle it. Set Project Settings → Services → Diagnostics to **Disabled** |
| Hardware statistics | OPEN | PS: `submitAnalytics: 1`. Switch off if your Unity licence allows |
| Analytics, ads, purchases, crash reports | DONE | All off in `UnityConnectSettings.asset`; no such SDK in `Packages/manifest.json` |
| Proof that nothing is sent | OPEN | Start the release build with internet on and watch its network traffic |
| Android backup | OWNER | Android normally copies app data to the player's own Google account [G13]. That can include the save. Keep it (recommended, it protects saves) or switch it off |
| Data safety form | OWNER | Needed even when nothing is collected, and also for the closed test [G7]. Fill in after the traffic test |
| Content rating | OWNER | Fill in Google's questionnaire [G9] |
| Target age, ads | OWNER | Choosing children under 13 brings Google's Families rules [G14]. The game has no ads |
| Developer identity and package name | OWNER | Identity must be verified and the package registered in Play Console [G15] |

## Legal and licences
| Item | Status | Evidence / what to do |
|---|---|---|
| List of third-party work | DONE | `Licenses.md`, with open doubts marked "unclear" |
| Licence screen | OPEN | No licence or credits text in `Assets/Trainoro/Scripts` |
| No real brands | OPEN | Sponsor names are made up (`Sponsors.cs`), logos on clothes were removed (CHAR-002b). **But** the Competition table says "ITTF-approved 25 mm top" (`Equipment_table_competition.asset`). ITTF is a real federation and has approved nothing here. Change the text |
| Names of clubs and towns | OWNER | Invented for the game. Nobody has checked them, or the game's title, against real names and trademarks |

## Game quality
| Item | Status | Evidence / what to do |
|---|---|---|
| Automatic tests | DONE | 640/640 in EditMode on 2026-12-26, 10 long reports run separately (`Testing.md`) |
| Save and load, old saves | DONE | Moved over and tested up to save v11 (`ProjectStatus.md`, REGION-001) |
| Update over an older **release** build | OPEN | Not possible before two signed builds exist |
| Tutorial | OPEN | 10 goals with rewards exist (`Goals.cs`). The guided tutorial was not in the version checked here |
| Long simulation | DONE | Balance reports simulate many game years (`Testing.md`) |
| Speed and heat | DONE on one phone | 59.9 fps median and no heat warning in 19 min at Crown Bay, SM-A376B, dev build (`MobilePerformance.md`) |
| A second, weaker phone | OPEN | Only one phone tested. OWNER: can you borrow another? |
| Release build on the phone | OPEN | Long tests used dev builds |
| Safe area, other screen shapes | OPEN | Safe area is in the code (`SafeAreaFitter.cs`). Tablets and foldables not tested. Games must handle foldables from Aug 2027 [G2] |
| Phone call, other app, low battery | OPEN | No test found in `Testing.md` |

## Store page
| Item | Status | What Google asks for |
|---|---|---|
| Texts | OWNER | Title 30, short text 80, full text 4,000 characters [G6]. Draft: `StoreListing_Draft.md` |
| Icon | OPEN | 512 × 512 PNG, up to 1024 KB [G16] |
| Feature graphic | OPEN | 1024 × 500, JPEG or PNG without transparency [G16] |
| Phone screenshots | OPEN | 2 to 8. Best: at least three at 1920 × 1080, 16:9 [G16]. The test phone's screen is wider than 16:9, so crop them |
| Foldable screenshots | OPEN | At least 3, required from April 2027 [G2] |
| Price | OWNER | Free or paid. No purchases or ads are built in |
| Contact email | OWNER | Shown to players in the store [G6] |

## Launch
- [ ] OWNER: developer account (type, age, identity check)
- [ ] OWNER: 12 testers, if the closed test rule applies
- [ ] OPEN: release notes
- [ ] **OWNER: clear approval to publish**

## iOS (later)
- [ ] OWNER: Mac or cloud build service. iOS cannot be built on Linux
- [ ] Apple's rules have not been checked

## Sources (all read 2026-12-26)
- G1 Target API: https://developer.android.com/google/play/requirements/target-sdk
- G2 Foldables, screenshots: https://developer.android.com/blog/posts/elevating-game-quality-foldables-large-screens-google-play ; API 37 in Aug 2027: https://developer.android.com/blog/posts/google-play-adaptive-quality-standards
- G3 16 KB pages: https://developer.android.com/guide/practices/page-sizes ; Unity 6: https://developer.android.com/games/engines/unity/unity-on-android
- G4 Closed test: https://support.google.com/googleplay/android-developer/answer/14151465
- G5 App Bundle: https://developer.android.com/guide/app-bundle
- G6 App setup, text limits: https://support.google.com/googleplay/android-developer/answer/9859152
- G7 Data safety: https://support.google.com/googleplay/android-developer/answer/10787469
- G8 Privacy policy: https://support.google.com/googleplay/android-developer/answer/10144311
- G9 Content rating: https://support.google.com/googleplay/android-developer/answer/9859655
- G10 Memory: https://support.google.com/googleplay/android-developer/answer/18852573
- G11 Android 16 changes: https://developer.android.com/about/versions/16/behavior-changes-16
- G12 Size limits: https://support.google.com/googleplay/android-developer/answer/9859372
- G13 Android backup: https://developer.android.com/identity/data/autobackup
- G14 Target age: https://support.google.com/googleplay/android-developer/answer/9867159
- G15 Package registration: https://support.google.com/googleplay/android-developer/answer/16984799
- G16 Store pictures: https://support.google.com/googleplay/android-developer/answer/9866151
- U1 Unity Android settings: https://docs.unity.com/en-us/engine/6000.3/manual/platform-specific/android/getting-started/class-player-settings
- U2 Unity diagnostics: https://docs.unity.com/en-us/engine/6000.3/manual/unity-editor/editor-settings-reference/comp-manager-group/diagnostics-settings
