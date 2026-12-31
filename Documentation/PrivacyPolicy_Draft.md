# Privacy policy (DRAFT)

> **Draft for the owner. Not legal advice. Do not publish yet.** Fill in every [PLACEHOLDER], do the checks at the end, and have it reviewed. Then delete this box and everything from "Notes for the owner" on.

**Game:** Table Tennis Tycoon
**Published by:** [OWNER OR COMPANY NAME], [COUNTRY / ADDRESS IF REQUIRED]
**Contact for privacy questions:** [CONTACT EMAIL OR WEB FORM]
**Valid from:** [DATE]

## In short
Table Tennis Tycoon is an offline game for one player. You need no account. The game uses no advertising network and sells nothing. One sponsor in the game is our own app, Trainoro. We do not collect, share or sell your personal data.

## What stays on your device
The game saves these things on your device so that you can continue later:
- your club: its name, money, halls, rooms, staff, players and results;
- names you type, for example for your club or a room;
- the look you choose for your manager;
- your settings, such as language, sound, music, graphics, frame rate and vibration.

We do not receive this data. Please do not use private information as a club or room name.

## Backups by Android
Your device may include the game's data in its own backup, for example in your Google account. You control this in your device settings. We cannot see these backups. The rules of your backup provider apply.

## Permissions
The game itself does not use the internet. If you tap the "trainoro.com" button on the sponsor page and confirm, your device's browser opens our website; the privacy policy of that website applies there. It does not ask for your location, camera, microphone, contacts or photos. It can make the device vibrate; you can switch that off in SETTINGS.

## App stores
If you get the game from Google Play, Google handles your data under its own privacy policy. Google may show us general figures, such as the number of downloads or crash reports.

## Children
The game does not knowingly collect personal data from anyone, including children.

## How long data is kept, and how to delete it
The data stays until you delete it. To delete it, clear the game's storage in your device settings or uninstall the game. "New game" keeps one copy of your last club on the device. Backups made by your device are deleted in the settings of your backup provider.

## Security
The save is a normal file in the game's own folder on your device. It is not encrypted.

## Changes
If the game changes how it handles data, we will update this page and the date above.

---

## Notes for the owner (delete before publishing)

### What was checked in the repo on 2026-12-26
| Question | Found |
|---|---|
| Does our code use the internet? | No. No web, socket or link code in `Assets/Trainoro/Scripts` |
| Ads, purchases, analytics, crash SDK? | None in `Packages/manifest.json`; those Unity services are off in `ProjectSettings/UnityConnectSettings.asset` |
| Permissions or device identifiers? | None in our code. `DevStats.cs` writes the phone model to the local log, in development builds only |
| What is stored? | `save_main.json`, a backup copy, `save_main_previous.json`, a short-lived `carry_main.json` (`SaveService.cs`), and settings in PlayerPrefs |

### Must be solved before this text is true
1. Done 2026-12-26: engine diagnostics is off (`m_EngineDiagnosticsEnabled: 0`).
2. Done 2026-12-26: hardware statistics is off (`submitAnalytics: 0`). **Owner:** check that your Unity plan allows this.
3. Done 2026-12-26: release builds have no INTERNET permission (DR-095), checked on the phone.
4. Done 2026-12-26: Android's backup is on in the release build, as the text says.

### Google's rules
- The same text is in the game (`Resources/Licences/privacy.txt`, SETTINGS → Privacy). Change both together.
- The policy must be on a public web page, not a PDF. It must name the developer and give a contact. The game also needs a link or the text inside it.
- If ads, analytics, online play or cloud saves are added later, change this text first.

Sources, read 2026-12-26:
- https://support.google.com/googleplay/android-developer/answer/10144311
- https://support.google.com/googleplay/android-developer/answer/10787469
- https://docs.unity.com/en-us/cloud/developer-data-framework/project-diagnostics
- https://docs.unity.com/en-us/engine/6000.3/manual/unity-editor/editor-settings-reference/comp-manager-group/diagnostics-settings
- https://developer.android.com/identity/data/autobackup
