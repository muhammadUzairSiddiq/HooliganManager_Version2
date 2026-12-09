Hi O Kilic,

Thank you for the clear direction on Police Mode, visuals and monetization. Below is the full Milestone 3 breakdown. Please review it, and once you agree we will start.

━━━━━━━━━━━━━━━━━━
HOOLIGAN MANAGER – MILESTONE 3 PLAN
━━━━━━━━━━━━━━━━━━

1) VISUAL & ANIMATION UPGRADE (ongoing from the first build, not only at the end)
• Gameplay follows the main menu's art direction: same colours, warm evening/floodlit mood.
• Better lighting, shadows, colour grading, bloom on floodlights and police lights.
• More detailed city: brick terraces, shops, pubs with signs, street furniture, road markings, trees, parked cars.
• Stadium area: entrance gates, turnstiles, banners, flags, floodlights, barriers, fan zone.
• Matchday atmosphere: denser crowds, chanting groups, scarves, flags, flares and smoke, crowd sound.
• Police: UK-style uniforms (hi-vis and riot gear), patrol cars and vans with working blue lights and sirens, barriers.
• Character animation polish: natural walk/run speeds, natural start/stop and turning, more realistic fight animations (guard, punches, kicks, shoves, grabs, hit reactions, knockdown, get-up), fighters keep proper spacing.
• Automatic quality levels (Low/Medium/High) so it runs smoothly on mid-range phones (target 30 fps, tested on a real device).
• Every delivery includes before/after screenshots.

2) POLICE MODE – COMMANDER GAMEPLAY
You are the police commander. You assign teams to tasks; the teams carry them out on their own, and you follow them live in the 3D city and can change orders at any time.
• Teams of 4-6 officers with a clear label, e.g. "Team A · Public Safety". You start with 3 teams; the career unlocks up to 5 plus vehicles.
• Team roles:
  – Public Safety: patrols a fan area, calms arguments, reacts automatically when trouble starts.
  – Intervention: goes straight to fights, separates fighters and arrests aggressors.
  – Crowd Separation: forms a line, protects barriers, keeps rival groups apart, blocks marches.
  – Escort/Transport (unlock): takes arrested suspects to the van and station, or escorts fans.
  – Rapid Response (unlock): fast backup for any team in trouble.
• Mobile controls: tap a team → tap a task (PATROL, INTERVENE, SEPARATE, ARREST, ESCORT, RETREAT) → tap the place or person in the world. One arrow shows the order. Tap any troublemaker to arrest; the nearest team is sent.
• FOLLOW button: the camera follows a team so you watch it work. Tap an alert in the event feed to jump to the incident.
• Arrest → transport → station: officers restrain and cuff the suspect, walk him to a van, the van drives to the station, he is booked into a cell. While a team is escorting, it is not covering its area, so you have to choose.

3) NORMAL SHIFTS vs MATCHDAYS
• City shift (10-15 min): pub fights, vandalism, shoplifters, wanted ringleaders, small firm gatherings. Calls come in with a timer; missed calls get worse.
• Police Matchday: prepare (place teams, barriers and vans) → fans arrive → match with live clock → full time → dispersal. Two firms try to meet; you keep them apart and protect the stadium.
• Both end with a report and grade A-D.
• Proposed lose rule: a Public Order meter; if it reaches 0 the mission fails and you retry. Career progress is never lost. (Please confirm.)

4) STATION, CAREER AND MISSIONS
• Police station in the city with garage, vans, cells and briefing yard.
• Light management with 3 upgrade tracks (3 levels each): Cells (capacity, faster booking), Garage (second van, faster vehicles), Training & Kit (faster arrests, riot gear, extra officer per team). Hire and heal officers.
• Career ranks: Constable → Sergeant → Inspector → Chief Inspector → Superintendent. Each rank unlocks a team, vehicle or upgrade.
• 8 story missions (city shifts and matchdays) + endless shifts for replay.
• Short tutorial with real buttons only.
• Police save is fully separate; Hooligan progress is never affected.

5) CLOUD SAVE (PlayFab)
• Automatic sign-in in the background, no forced login.
• Optional Google Play Games / Apple sign-in so progress moves to a new phone.
• Hooligan and Police progress saved to the cloud at key moments (end of matchday, shift, chapter, app close).
• If the phone and cloud saves differ, you get one clear choice; nothing is overwritten silently.
• Works offline and syncs later.
• Purchases and ad rewards are verified through PlayFab.

6) ADS – REWARDED ONLY (as you asked)
• SDK: Google AdMob with AdMob Mediation. It is already integrated with Google's consent form (GDPR), works on Android and iOS, and lets us add other networks (Unity Ads, AppLovin, ironSource) later from the dashboard for better fill and revenue without code changes.
• No interstitials, no banners, no automatic ads after matches/missions/shifts, no ads during gameplay. We add a build check so they can't be turned on by mistake.
• Rewarded placements (always a button the player chooses to tap):
  R1 – "Free supply" on the firm/station screen: + cash (3 per day)
  R2 – Injured crew member or officer: instant recovery (3 per day)
  R3 – Optional "Double reward" button on the result screen: ×2 cash (once per result)
  R4 – "Free resource crate" in the shop: small supply/medical pack (1 per day)
• Nothing in the core game needs an ad. If an ad is closed early or doesn't load, no reward is given and the game continues normally.

7) IN-APP PURCHASES (suggested; store shows local prices)
• Starter Pack (one-time): cash + supplies + exclusive "Founders" firm outfit – €2.99
• Cash Packs S / M / L – €0.99 / €4.99 / €9.99
• Resource Pack (supplies + medical kits) – €1.99
• Firm Outfit Sets ×3 (cosmetic crew clothing) – €1.99 each
• Police Livery Pack (uniform + vehicle look) – €2.99
• Supporter Bundle (all outfits + livery) – €6.99
• Fair play: cosmetics give no advantage, packs only save time; commands, units and missions are never sold.
• Outfit screen so cosmetics are visible in gameplay, a simple shop, and "Restore purchases".

8) UI/UX
• Police HUD in the same layout as Hooligan Mode (like your references): objectives and event feed top-left, team list and selected team left, commands bottom, tactical map bottom-right, resources on top.
• Mode select (Hooligan / Police), shop, outfits, station upgrades, results and settings (graphics, sound, privacy, restore purchases, cloud account) in one consistent style.
• Phone and tablet layouts, notch safe areas, large touch buttons.

━━━━━━━━━━━━━━━━━━
DELIVERIES
━━━━━━━━━━━━━━━━━━
• Build M3-A: first visual & animation upgrade + Police core (3 teams, tasks, follow camera, arrest → transport → booking, one city shift).
• Build M3-B: full Police Mode: shifts + Police Matchday, station upgrades, career, 8 missions, tutorial, police visuals.
• Build M3-C (release candidate): cloud save, rewarded ads, IAP and cosmetics, final UI, full QA report.
Each build comes as an Android APK with a short test guide and screenshots/video.

━━━━━━━━━━━━━━━━━━
TESTING PROCESS
━━━━━━━━━━━━━━━━━━
• Every feature checked in the editor and then on real Android phone + tablet (frame rate, touch, layout).
• Ads tested with Google test ads: completed, closed early, no ad available, app in background, consent accept/decline.
• IAP tested in store sandbox: buy, cancel, pending, refund, reinstall → restore.
• Cloud tested: new install, reinstall, second device, offline → online, save conflict.
• Hooligan mode regression test on every build.

━━━━━━━━━━━━━━━━━━
WHAT YOU CAN TEST FOR M3 ACCEPTANCE
━━━━━━━━━━━━━━━━━━
1. Visibly upgraded graphics and animations that match the main menu style.
2. Police Mode: assign teams, they act on their own, follow them live, change orders mid-operation.
3. Arrest → transport → station works; upgrades and career are saved.
4. City shift and Police Matchday feel different and end with a grade.
5. Hooligan Mode still works and is untouched.
6. Progress restores after reinstall / on a second phone.
7. Rewarded ads only, opt-in, with consent; no forced ads.
8. Purchases and restore work in sandbox; cosmetics show in game; nothing pay-to-win.

━━━━━━━━━━━━━━━━━━
WHAT WE NEED FROM YOU
━━━━━━━━━━━━━━━━━━
1. Confirm the Public Order lose rule.
2. Confirm or adjust the IAP list and prices.
3. AdMob account access (or permission to create the app).
4. Google Play Console access (purchase testing needs the app on an internal test track).
5. Apple developer account / App Store Connect, and whether iOS TestFlight should be in M3 or M4 (iOS builds need a Mac or a cloud build service).
6. PlayFab title under your account (or permission to create it).
7. Privacy policy URL (required for ads, purchases and the stores).
8. Any more references for police uniforms, vans and the station.

Once you confirm, we start with build M3-A.

Thank you!
