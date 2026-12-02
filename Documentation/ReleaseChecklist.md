# Release Checklist — Table Tennis Club Tycoon
_Store requirements must be verified online at Phase 8 (not yet checked)._

## Legal & licensing
- [ ] AssetInventory license register complete; credits/attributions screen if required
- [ ] No real brand logos (table/ball/clothing makers), no real club crests
- [ ] Privacy policy (offline, no data collected — update if analytics/ads added)

## Android (primary)
- [ ] Android Build Support installed (ENV-001)
- [ ] Package name, version code/name
- [ ] IL2CPP, ARM64, landscape only
- [ ] Managed stripping Medium/High + release build; measure download size (dev APK was 75 MB on 2026-12-02, mostly unstripped IL2CPP code — MobilePerformance.md)
- [ ] Credits: Liberation Sans (SIL OFL) licence text shipped/linked; CC0 audio/music credits optional (AssetInventory)
- [ ] Target API level meets current Google Play requirement (verify date: ____)
- [ ] AAB signed with user-held keystore (never in project folder/repo)
- [ ] Data safety form, content rating
- [ ] Tested release build on low + mid device; 30 FPS measured; thermal 20 min OK

## iOS (deferred)
- [ ] Mac or cloud build service chosen
- [ ] Bundle ID, signing, privacy manifest, current Xcode/SDK requirement (verify date: ____)
- [ ] TestFlight tested

## Game quality
- [ ] Save/load across restarts and app updates (migration tested)
- [ ] Tutorial complete; no blocking bugs; long-run sim (365 days) clean
- [ ] Safe areas, aspect ratios, interruptions

## Store listing
- [ ] Icon, feature graphic, landscape screenshots, descriptions, keywords

## Launch
- [ ] Closed test / soft launch plan
- [ ] Release notes
- [ ] **Explicit user approval to publish**
