# Hooligan Manager: build notes for the client (23 December)

**Honest status.** Everything below was built and checked in the Unity editor (Play mode, automated and manual checks). **Nothing has been verified on an Android or iOS device yet**, so we make no claim about phone frame rate, touch feel, safe areas, memory or store behaviour. Shop, ads and purchases run in a clearly labelled **test mode** (no real money, no real ads).

---

## Developer summary (Roman Urdu)

- **Kya tayyar hai:** Hooligan (Home/Matchday/Away) aur Police mode, WP15 UI, shop/ads/IAP (test mode), tutorials, crowd, aur mobile ke liye performance/lifecycle ka kaam code mein hai. Yeh sab sirf **editor mein** check hua hai.
- **Phone par kuch verify nahi hua.** FPS, touch, notch/safe area, memory, battery, real ads/IAP, sab abhi phone par baqi hai. Is document mein kahin bhi phone validation ka daawa nahi hai.
- **Aap ke steps (tarteeb se):**
  1. `Assets/Resources/Monetization/MonetizationConfig.asset` mein apni real IDs daalein (PlayFab title id, store product ids, AppLovin MAX keys). Repo mein koi real ID nahi hai, aur commit mat karein jab tak client na kahe.
  2. Unity bridge se `build-audit` chalayein, report dekhein (`Artifacts/NewCity/build-audit.txt`), phir `build-audit:apply` (bundle id aur keystore ko yeh nahi chhoo'ta).
  3. `build-android-dev` (APK) aur/ya `build-ios-xcode` (Xcode project, Mac chahiye) chalayein.
  4. Phone par install karke `Docs/Delivery/Phone_Test_Guide.md` follow karein: 3-finger tap se overlay, FPS/tier dekhein, **Share log** se log bhejein.
- **Baqi checks jo Unity mein queue hain:** `mobile-import:audit/apply`, `size-audit`, `touch-audit`, `back-check`, `startup-time`, `shader-warmup:build/record/save`. Inki reports abhi nahi bani, isliye unke nateeje is document mein nahi hain.

---


## What is in this build

### The city
The new city "Harbourne" has four areas: **A1 Market Street** (Home), **A2 Stadium Quarter** (Matchday), **A3 Civic Square** and **A4 Railway Station Yard** (Away). The areas are now laid out side by side and stream in as the camera moves, so you walk from one to the next without a loading screen. Only the new WP6b characters appear.

### Hooligan mode
- **Home (A1):** your base. Recruit, train, recover, run the pub and the other Home tasks. Home stays your permanent base; you do not repeat Home tasks before each trip.
- **Matchday (A2):** the stadium area comes alive in phases: pubs and pavements fill up, rival fans arrive in groups from the station, police presence rises, chants and flags appear, the street empties towards the stadium at kick-off and everyone pours out at full time. If things go wrong with the rivals, an escalation decision appears.
- **Away (A4):** the away trip: arrival, the local firm's turf, an ambush and pushes, then extraction back to the train. Local street holders hit an away crew at half strength; the ambush and pushes are the real threat.
- **Fights** last about two to three times longer than before: lower damage per hit, a short stagger and recovery after a hit, and rival reinforcements arrive in waves. Routine events go to the news feed; a popup appears only for a real decision.

### Police mode (A1 to A4)
- You command **teams**, not single officers: Foot (Patrol), Riot, Mounted, Dogs (K9), plus Rapid Response and Traffic Control teams that unlock with rank.
- **One-tap controls:** tap a team, then a command: MOVE, PATROL, INTERVENE, SEPARATE, ARREST, RETREAT, GUARD, DISPERSE, BLOCK (a van blocks a road), SUPPORT, ESCORT. Tap a person to arrest or talk to them, tap a group to escort or separate it. Teams react on their own when trouble is near.
- **Teams tire:** stamina drains on heavy tasks and recovers on light ones; tired teams are slower and weaker. Injured officers fall, get up and walk to the van.
- **Arrests** play the full chain: close in, grab, takedown, cuff, stand, escort to the van. A van drives to the arrest if it is parked far away.
- **City shift, Police Matchday and missions:** a campaign of 8 missions (story missions, city shifts and harder matchdays), a graded report (A to D) with consequences, and a station with upgrades (cells, garage, training) and ranks. Police progress has its **own save**, separate from Hooligan mode.
- Checked in the editor: Police A1, A2 and A3 automated playtests pass (A1 34/0, A3 41/0, A2 40/1 with the last escort-speed fix still to be re-run).

### Tutorials
A first-session guide for Hooligan mode and a separate Police tutorial (7 steps) that waits for you to press the real buttons. Each can be skipped, and the Police tutorial can be replayed from Settings (the button wiring is being finished).

### Shop, ads and purchases (test mode)
- **Rewarded ads only, always voluntary.** No banners, no forced interstitials, no ads during live play or in Police mode. In the editor an ad is a labelled "TEST AD" with a 3 second countdown; a phone build without the ad SDK configured shows "ads not available" and never fakes a reward.
- **Shop:** daily rewarded offers, a 7-day login track, starter bundle, weekend offer, currency packs, cosmetics, restore purchases. Purchases show a "TEST PURCHASE" confirmation and are delivered once only.
- **Login and cloud save** are built over PlayFab with an offline fallback (the game always continues offline).

## How to play (short)
1. Start the game, accept the privacy screen, log in as a guest (or offline) and pick a mode.
2. **Hooligan:** follow the first-session guide: select your crew, move them by tapping the ground, recruit, then take on the Matchday.
3. **Police:** follow the Police tutorial; tap a team, tap a command, tap the ground, a group or a person. Use the one objective arrow to see what matters now.

## Still pending
- Device testing on Android and iOS (frame rate, touch, safe areas, memory, battery, long sessions). Not done.
- A full natural playthrough of Home plus all four Away chapters, with tuning of costs, travel times and rival growth. The new fight pacing and the away balance are untested in play and may need adjusting.
- Matchday atmosphere needs a visual and performance check on a phone.
- Real ads (mediation SDK set-up and test ads on a device), real store products and server-side receipt checks, cloud save against the real PlayFab title, linking an email so a reinstall can restore progress.
- Cosmetics are ownership only (not yet applied to characters); "faster crew recovery" from ads currently pays cash only; the water cannon unit is not built (needs a vehicle model).
- Old-city leftovers will be removed once you confirm; the old city is no longer shipped.

## What we need from you (no real IDs are in the project)
- **PlayFab title id.**
- **Store product ids** for all 16 products, for **Google Play and the App Store**, and the products created in both consoles (all consumable except "remove ads" and the three cosmetic items). Final prices.
- **Ad mediation (AppLovin MAX):** SDK key and the rewarded ad unit id for Android and for iOS.
- **Privacy and consent (GDPR / UMP) texts**, and the **privacy policy link** (the Settings > Privacy button is a placeholder until `Wp15Popups.PrivacyPolicyUrl` is set).
- Your sign-off on the Police and Hooligan flow once you have played the build.

## Mobile, performance and robustness work (code added today)

All of this is code and editor tooling. None of it has been run on a phone.

- **Quality tiers (Low / Mid / High):** chosen at start-up from RAM and GPU (`MobileQualityTier`): render scale 0.65 / 0.8 / 0.9 with adaptive dynamic resolution, shadow cascades and distance per tier, soft shadows off on Low, 30 fps cap on Low, lower crowd density and crowd mesh distance on Low and Mid. The project's `QualitySettings.asset` is deliberately not changed.
- **Shader warm-up:** a variant collection is built from the area and UI materials and warmed progressively during splash/menus; loading screens wait up to 3 s for it, so the first fight or effect should not stall compiling shaders. The collection still has to be generated and completed with a recorded play session (see steps below).
- **Loading and start-up:** scene changes go through the loading screen with a real progress bar; the ad SDK starts after the first menu frame instead of on the splash; a start-up timeline is logged.
- **Phone lifecycle:** Android back button (closes the top popup, else pause panel with Resume / Main menu during a match, quit confirmation only on the main menu), autosave and pause when the app goes to the background, frame-time clamp after returning, audio restored, crowd reduced and unused assets unloaded on low memory, screen stays awake only during a match, iOS held at 60 fps, offline start continues without a network.
- **Touch controls:** tap-versus-drag threshold in dp (not pixels), one-finger pan with inertia, two-finger pan, pinch zoom with clamps and dp scaling, double-tap on a unit to centre; a `touch-audit` check for tap targets under 48 dp. Safe-area fitting was added to the Hooligan HUD roots.
- **Haptics:** `Haptics.Light/Medium/Heavy` (Android vibration effects, iOS impact feedback), switchable.
- **Fight feel:** impact flash, sparks, damage ticks, crew-hit vignette, short hit-stop on heavy blows.
- **Import and size tooling (not yet applied):** `mobile-import:audit/apply` (ASTC textures, max size 1024, Vorbis audio, mesh and animation compression, Read/Write off) and `size-audit`. Run `audit` first and read the report; `apply` re-imports assets and takes a while.
- **Build tooling:** `build-audit` / `build-audit:apply` (IL2CPP, ARM64, SDK levels, iOS 15+, landscape only, ASTC, Vulkan with GLES3 fallback, stripping Low), `build-android-dev`, `build-ios-xcode`, and an offline player-compile check (Android and iOS, development and release, without editor code) that currently reports 0 errors.
- **Development builds only:** a 3-finger tap opens an overlay (FPS average and 1% low, frame ms, tier, crowd, memory, scene, tier and crowd buttons, Share log) and a rolling log file is kept. Both are compiled out of release builds.

## Test evidence (Unity editor only, isolated saves; no device)

From `Docs/Recovery/Implementation_Status.md` (23 December rounds). These are results of that day's runs; later commits have not all been re-tested.

| Check | Result |
|---|---|
| Splash, GDPR, Login, Main menu, Hooligan and Police New/Continue (`frontend-entry`) | PASS 63/0 |
| Hooligan Home, Matchday, Away (`wp9-home`, `wp9-matchday`, `wp9-away`) | PASS 66/0, 45/0, 45/0, no console errors |
| Away extraction (`wp13-away-strong`) | PASS 18/0 after a fix |
| Streaming between areas in Police (`wp10-stream`) | PASS 19/0, one 144 ms hitch loading A2 in the editor |
| Navigation vs buildings after moving A2 to A4 (`nav-walls`) | PASS, 0 inside |
| Economy (`economy-wp16`) | PASS 35/0 |
| Front-end layout (`responsive-check`) | PASS 28/0, legacy screens only, not the WP15 screens |
| Police A1 / A2 / A3 | 33/1, 33/4, 37/1 in the first round; A1 34/0 and A3 41/0 after fixes; A2 40/1 with the last fix not re-run; A4 36/1 before a fix, not re-run |
| Whole-project compile, Android/iOS, development/release, no editor code | 0 errors (offline compiler) |
| `perf-render` (draw calls, triangles) | **Unusable:** the Game view did not render in those runs, so there are no valid render numbers yet |
| GC allocation (`perf-gc`, A1) | about 11 KB per frame; goal is under 5 KB |

## What is NOT verified

- **Anything on a real Android or iOS device:** frame rate, thermal behaviour, memory, touch feel, safe areas and notches, back button, background/resume, haptics, share sheet, audio interruptions, install size.
- **Real stores and ads:** no real PlayFab title id, store product ids or AppLovin MAX keys are in the project. Ad and purchase flows were only exercised as test/simulated flows, never against a store or ad network. Receipts are not checked on a server.
- **The new tooling itself:** `build-audit`, `mobile-import`, `size-audit`, `touch-audit`, `back-check`, `startup-time` and the shader-warm-up commands were compiled but their reports have not been produced yet.
- **Tutorials:** no automated check exists for the new Hooligan tutorial, the first-session flow or the Police tutorial (only the Police FTUE check passed 19/0 earlier in the day).
- **Rendering performance** in general: see `perf-render` above. Estimated APK/IPA size comes from `size-audit` once it is run, not from a build report.

## Steps for the developer

1. Put your IDs into `Assets/Resources/Monetization/MonetizationConfig.asset` (PlayFab title id, product ids for Google Play and the App Store, AppLovin MAX SDK key and rewarded ad unit ids). Do not commit real IDs to a shared repository without the client's agreement.
2. In Unity (via the editor bridge) run `build-audit`, read `Artifacts/NewCity/build-audit.txt`, then `build-audit:apply`. The bundle id and the keystore are never changed by it; set them yourself and use the client's keystore for a release build.
3. Optionally run `mobile-import:audit`, read the report, then `mobile-import:apply`; run `shader-warmup:build`, then `shader-warmup:record`, play the Hooligan fight, A2 matchday and Police A1, then `shader-warmup:save`.
4. Run `build-android-dev` (APK in `Artifacts/Builds/Android/`) and/or `build-ios-xcode` (Xcode project in `Artifacts/Builds/iOSXcode`; opening, signing and installing needs a Mac).
5. Install on a phone and follow `Docs/Delivery/Phone_Test_Guide.md`: open the overlay with a 3-finger tap, watch FPS and tier, switch tiers, and send the log with **Share log**.
6. Send back the device model, tier, what felt wrong and the log. Only then can this build be called validated on devices.
