# WP14: production front-end, monetization, economy and UI (the developer, 19 Dec night)

The developer gave this order on 19 Dec. Work starts the moment the 5-hour limit resets. The producer decides the details; the developer supplies only the IDs (PlayFab, IAP, AppLovin).

## Scene flow (in build order)
GDPR / consent → Splash → Login (PlayFab) → Main Menu → Mode select → New / Continue → Gameplay. The Shop is a full-screen scene reached from the Main Menu.

## Requirements (the developer's words, summarised)
1. **Monetization SO:** one `MonetizationConfig` ScriptableObject that holds ALL the IAP product IDs and the AppLovin MAX ad unit IDs (banner, interstitial, rewarded) per platform, with placeholders until the developer gives the real ones.
2. **AppLovin MAX package.** Import the official AppLovin MAX Unity plugin, from AppLovin's own GitHub releases or dash.applovin.com. Provide:
   - an `AdsService` with rewarded and interstitial ads;
   - "Remove Ads" as an IAP;
   - frequency caps;
   - GDPR consent passed through.
3. **Shop:** a full-screen shop with daily free rewards, IAP packs, Remove Ads and upgrades. The **complete game economy** is connected: cash, gems, supplies, intel, the crew upgrades and the power packages. The WP14 code already in the scratchpad (EconomyService, DailyRewards, IapService, ShopController) is the base.
4. **Professional UI, a full redesign:** the Main Menu, mode-select screens, Play buttons, popups, the shop and the loading screens.
   - Full-HD graphics: buttons, panels and icons, generated with Blender renders or procedural/code art. Use no third-party UI art unless it is CC0.
   - Shine sweeps on the key buttons (Play, Shop, Remove Ads), plus wobble/bounce on press.
   - Popup scale-in with overshoot, and screen transitions (slide or fade).
   - Better loading screens with tips and a progress bar.
   - The existing menu UI is enhanced and CONNECTED to the new systems, not left as a basic disconnected UI.
5. **Settings popup:**
   - vibration, music volume and SFX volume;
   - quality Low/Medium/High, auto-picked from the device: 6 GB+ RAM or a strong GPU gives High, 4 GB on decent hardware gives High or Medium, and anything lower gives Low;
   - language placeholder, plus account, privacy and GDPR links.
6. **Music:** replace the menu and gameplay tracks with relaxing, slow background themes, low in the mix so they don't distract. Use only CC0 sources (for example Kenney or OpenGameArt CC0), and log the source of each track.
7. **Responsive landscape:** landscape only, with UI anchored edge to edge on every aspect ratio from 16:9 to 21:9 and on iPad 4:3. Respect safe areas (notches). Use one CanvasScaler reference of 1920×1080 with match by height, and verify at 1672×941, 2400×1080, 2778×1284 and 2048×1536.

## Order of work (each step ends in a local commit)
1. Front-end scaffolding:
   - the GDPR, Splash, Login, MainMenu, Mode select and Shop scenes, using the builders;
   - the PlayFab auth with offline fallback;
   - Hooligan/Police New and Continue into the NEW city only.
2. MonetizationConfig SO, the AppLovin MAX import, and AdsService plus Remove Ads.
3. Economy connected end to end: shop, daily rewards, upgrades.
4. The UI art kit (Blender or procedural, Full-HD), the UI motion library (shine, wobble, popup and transition tweens), and the redesigned screens.
5. The settings popup with auto quality, the music swap and the responsive pass.
6. One Play check of the whole flow at the 4 resolutions, plus profiler numbers for the new city.

## Still open from M3 (city-framework, before step 4)
- Performance pass for the new city in both modes: top CPU costs.
- The wp13 away (6/4) and manage (8/5) failures.
- The extended old-character scan.

## Blocked on the developer
- The PlayFab title ID, the IAP product IDs and the AppLovin SDK key and ad unit IDs. Placeholders until then.
- **The GitHub push is blocked:** four generated combined-mesh files are over GitHub's 100 MB limit, so the history needs cleaning or Git LFS. See the 19 Dec log line.

## Downloads and sources (20 Dec, the developer approved "Haan, download karo")
- **AppLovin MAX Unity plugin 9.7.1** (Android 13.7.1, iOS 13.7.1). The official release `release_9_7_1` (published 15 Dec 2026) from github.com/AppLovin/AppLovin-MAX-Unity-Plugin/releases.
  - Saved to `D:/Tools/Downloads/AppLovinMAX_9.7.1/AppLovin-MAX-Unity-Plugin-9.7.1-Android-13.7.1-iOS-13.7.1.unitypackage`: 645,590 bytes, which matches the release asset.
  - SHA-256: A8D549D4E918F19BCFE9EC41DB37B2EC3A88D37F5BADD2BF74FE3E989DABA52E.
- **Music:** Kenney (CC0) has no background music tracks.
  - Its only music pack is "Music Jingles": 85 short stingers, CC0, and the direct zip link sits behind the site's download dialog.
  - "Music Loops" does not exist (404).
  - Producer decision: generate the relaxing menu and gameplay themes procedurally, in an editor tool that synthesises slow ambient pad loops. They are original, so no licence is needed. A CC0 source can replace them later if the developer names one.
