# Release Checklist: Table Tennis Club Tycoon
_Last updated: 2026-12-26. Checked against the files in the repo. Google's rules were read online on 2026-12-26 (links at the end)._

**DONE** = proof is in the repo. **OPEN** = work for the developer. **OWNER** = you decide or do it.
A release bundle (AAB, debug signature) was built and inspected on 2026-12-26; it was not run on a phone. Settings come from `ProjectSettings/ProjectSettings.asset` (called "PS" below).

## Blockers, most serious first
Google Play will not accept the game, or the papers would be wrong, until these are solved.

1. **No signing key.** PS: `androidUseCustomKeystore: 0`, no key name. Unity then signs with a debug key, and stores refuse that [U1]. OWNER makes and keeps the key.
2. ~~No AAB build.~~ Done: menu Trainoro → Build Store AAB (`PhoneBuild.StoreAab`), 86 MB. It still needs the signing key from point 1.
3. **App icon not chosen.** Two drafts (blue, orange) in `ArtSource/AppIcon/`, see `review/sheet.png`. OWNER picks one; the Android icon slots in PS are still empty.
4. **No privacy policy online or in the game.** Google needs a public web link and also a link or text inside the game, even when no data is collected [G7, G8]. Draft: `PrivacyPolicy_Draft.md`.
5. **Prove that nothing is sent.** Unity's data settings are off now; the network traffic of the release build was not watched yet.
6. ~~No licence screen.~~ Done: SETTINGS → Licences.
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
| Target API level | DONE | Fixed at 36, also in the built manifest. Google needs **36 or higher** since 31 Aug 2026 [G1], and **37** from Aug 2027 [G2] |
| Back button after the target is fixed | DONE on one phone | Dev build with target 36: works, also the first press after a start (KI-160, 6 of 6 starts) |
| IL2CPP, 64-bit ARM | DONE | PS: `scriptingBackend Android: 1`, `AndroidTargetArchitectures: 2` |
| Landscape only | DONE | PS: both portrait directions are off |
| 16 KB memory pages | DONE | All 6 native libraries in the AAB are aligned to 16 KB (`readelf`, 2026-12-26) [G3] |
| Code stripping | OPEN | Not chosen in PS (`managedStrippingLevel: {}`). Try Medium, then test saving and the coaching texts |
| Download size | DONE | AAB 86 MB (2026-12-26), below Google's 200 MB warning [G12] |
| Release build without development tools | OPEN | `PhoneBuild.PlainApk` exists. `DevStats` and `DevCensus` start only in dev builds (`DevStats.cs`). MCP for Unity is in `Packages/manifest.json`: check that none of it ends up in the release |
| Splash screen | OWNER | The Unity splash is on. Keep it, or replace it if your Unity licence allows |
| Permissions | OPEN | The release manifest asks for INTERNET only (from Unity's web modules, not our code). An offline game does not need it: try removing the `com.unity.modules.unitywebrequest*` and `unityanalytics` modules, then test again |
| Memory limits from 15 Feb 2027 | OPEN | Limit for games on a 6 GB phone: 2.75 GB in the foreground [G10]. We measured about 0.7 GB in total (PSS), so this looks safe. Google measures it differently |

## Privacy and store forms
| Item | Status | Evidence / what to do |
|---|---|---|
| Engine diagnostics | DONE | Off (`m_EngineDiagnosticsEnabled: 0`) |
| Hardware statistics | DONE | Off (`submitAnalytics: 0`). OWNER: check that your Unity plan allows this |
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
| Licence screen | DONE | SETTINGS → Licences, checked on the phone |
| No real brands | DONE | Sponsor names are made up, logos on clothes were removed (CHAR-002b), the ITTF claim is gone |
| Names of clubs and towns | OWNER | Invented for the game. Nobody has checked them, or the game's title, against real names and trademarks |

## Game quality
| Item | Status | Evidence / what to do |
|---|---|---|
| Automatic tests | DONE | 683 passed, 0 failed in EditMode on 2026-12-26; 10 long reports are run separately (`Testing.md`) |
| Save and load, old saves | DONE | Moved over and tested up to save v11 (`ProjectStatus.md`, REGION-001) |
| Update over an older **release** build | OPEN | Not possible before two signed builds exist |
| Tutorial | DONE | Nine steps and one-time hints (UI-015), played through on the phone |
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
| Icon | OWNER | Drafts `ArtSource/AppIcon/export/icon_store_blue_512.png` and `_orange_512.png`, both under 1024 KB [G16]. Pick one |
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
