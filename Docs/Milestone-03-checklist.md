# Milestone 03 plan and checklist: M2 quality, visuals, Police Mode, Cloud, Ads, IAP, UI/UX

Created 08 December 2026. **Rewritten 09 December 2026** after the client's direction on
Police Mode, visuals and monetization (`Docs/Recovery/Sources/Client_Messages_December_09.md`).
Status: **planning. The client wants this breakdown before funding M3.** Some early Police
work was done 08-09 Dec (officer-level control, station rooms, Chapter 1 story, street arrests;
see `Implementation_Status.md`, editor only). It was built before the client asked for
team-based commander play, so it is reused as building blocks, not accepted as done.

M2 was approved and paid (08 Dec). M4 stays final polish, broad device QA and store delivery.

Rules (same as M2, plus the client's 09 Dec words):
- "Fewer systems done properly, with professional presentation and smooth gameplay."
- Visuals are a running workstream from the first M3 build, not an end-of-project task.
- Mobile-first controls: thumb-sized buttons, one-tap selection, no tiny map-only UI.
- Every change is logged in `Docs/Recovery/Implementation_Status.md` and confirmed in Play mode.
- No device claim from editor checks.

Legend: ⬜ to do · 🟡 code exists from the Nov 2026 expanded pass, **not accepted** (rework to
the M2 standard) · ✅ done and verified · ❓ needs a client answer.

---

## 0. M2 quality carry-over (first work package, honest status)

On 09 Dec we told the client these were fixed. First code passes exist (commit `9bcf00c2`:
rival speed, `CombatSpacing`; 08 Dec follow-up: `crewWalkSpeed` floor, `BodySeparation`,
zone-matched hit reactions; editor Play mode only), but **they are not at the client's standard
yet**. They are the first items in M3 and are checked with numbers, not by eye.

- ⬜ **No slow-motion walking.** Rivals, own crew, police and fans use the same speed table
  (walk ≈ 1.4 m/s, jog ≈ 3 m/s, run ≈ 5 m/s scaled to character size). Animation playback
  speed is matched to ground speed (no foot sliding). Check: measured speed per group in
  Play mode, side-by-side video of short and long orders.
- ⬜ **No overlapping or clumping in fights.** Fighters keep personal space and fight in pairs
  or small rings. Check: overlap rate (bodies closer than 1 body width) under 5% in a scripted
  11-vs-8 brawl and in a real raid; no pile of more than 2 attackers on one defender.
- ⬜ **More realistic fight animations.** New set: guard stance, jab, hook, kick, shove, grab,
  hit reaction (front/back), stagger, knockdown, get-up, flee. Blend from run into fight
  without snapping. Source: licensed animation library retargeted to our rigs (no copied game
  assets).
- ⬜ **Natural locomotion.** Start/stop transitions, turn-in-place, run cycle with body lean,
  small speed variation per person so crowds don't move in lockstep.
- ⬜ Physical Android test of all of the above (phone + tablet) before the first M3 delivery.

## 1. Visual quality pass (runs through the whole milestone)

Target, in the client's words: gameplay should "feel like you are entering the world shown in
the main menu". Not AAA, but clearly polished, and smooth on mid-range phones.

- ⬜ **Art direction sheet** from the main menu image and the 09 Dec references: colour
  palette, time of day (late afternoon / floodlit evening for Matchday), material style.
- ⬜ **Lighting and post-processing (URP):** baked/mixed lighting for the city, soft shadows,
  colour grading, bloom on floodlights and police lights, light fog for depth.
- ⬜ **City environment:** upgraded building facades near the play areas (brick terraces,
  shops, pubs with signs and awnings), street furniture (lamps, bins, benches, bollards, bus
  stops), road markings, crossings, trees, graffiti, parked cars.
- ⬜ **Stadium surroundings:** stadium shell with entrance gates, turnstiles, club banners and
  flags, floodlights, crowd barriers, fan zone stalls, stewards.
- ⬜ **Matchday atmosphere:** higher crowd density with LOD and GPU instancing, chanting
  groups, scarves and flags, flares/smoke VFX, ambient crowd audio.
- ⬜ **Police assets:** UK-style officer uniforms (hi-vis jacket, riot gear variant), patrol
  car and police van with working blue lights and sirens, metal barriers, cordon tape.
- ⬜ **Characters:** improved supporter and police models (better proportions and faces),
  more outfit variety.
- ⬜ **Feedback VFX:** selection rings, order arrows, arrest cuffs icon, hit sparks, dust.
- ⬜ **Performance:** quality tiers Low/Medium/High chosen automatically by device; target a
  stable 30 fps on a mid-range Android device with Matchday crowds, measured on device.
- ⬜ Before/after screenshots of the same camera spots in every delivery.

## 2. Police Mode: core gameplay (commander + hybrid)

Client direction: the player is the **police commander**. They assign **teams** to **tasks**;
teams carry them out **automatically and intelligently**; the player follows them **live in
the 3D world** and can **change orders at any time**. Not a tap-the-map icon game.

Existing code to rework into team-based play (🟡, editor only, not accepted):
`PoliceCityMode` (calls, SEND n coach, ARREST → escort → book, shift grade, Matchday phases),
`PoliceCampaignStore`, `PolicePatrolVehicle` (multiple cars, doors), `PoliceStreetArrest`,
`PoliceStreetGangs`, `PoliceRoles`/`PoliceOfficerKit` (patrol/traffic/armed kits), authored
police action clips, Chapter 1 story (`Docs/Recovery/Police_Mode_Story.md`). Today these drive
individual officers; M3 groups them into teams with automatic task behaviour.

### 2.1 Teams (the unit you command)
- ⬜ A team = 4-6 officers with a leader, shown with a coloured ring and a floating label
  ("Team A · Public Safety"), as in the 09 Dec references.
- ⬜ Start with 3 teams; career unlocks up to 5 teams plus vehicles.
- ⬜ Team roles (each with its own automatic behaviour):

| Role | Assigned to | What the team does by itself |
| --- | --- | --- |
| Public Safety | an area (fan zone, pub street) | patrols the area, calms arguments, reacts to trouble starting, calls for support |
| Intervention | an incident or a target | moves fast to fights, separates fighters, arrests the aggressors |
| Crowd Separation | a line or gate between two groups | forms a line, protects barriers, pushes groups apart, blocks marches |
| Escort / Transport (unlock) | a detainee or a supporter group | walks detainees to the van/station, or escorts fans along a route |
| Rapid Response (unlock) | anywhere | fastest team, backs up other teams in trouble |

- ⬜ Officers defend themselves and help teammates; injured officers fall back to the van.

### 2.2 Mobile controls
- ⬜ Tap a team (in the world or in the team list on the left) → it is selected.
- ⬜ Bottom command bar shows that team's tasks: **PATROL · INTERVENE · SEPARATE · ARREST ·
  ESCORT · RETREAT**.
- ⬜ Tap a task, then tap the place or person in the world → one objective arrow appears and
  the team goes. Re-assign at any moment the same way.
- ⬜ Tap any person who is fighting/wanted → quick "ARREST" button; the nearest suitable team
  is sent automatically.
- ⬜ **FOLLOW** button: camera follows the selected team so you can watch it work. Double-tap
  a team card jumps the camera to it.
- ⬜ Event feed (top-left) with tappable alerts: tap "Fight at North Gate" → camera jumps there
  with a suggested team.
- ⬜ Minimap bottom-right showing teams, incidents and firms; tap to move the camera.

### 2.3 Arrest → transport → station
- ⬜ Arrest: officers approach, restrain (animation), cuff, detainee walks with them.
- ⬜ Transport: detainee is walked to the nearest van; the van drives on roads to the station.
- ⬜ Station: detainee goes into a cell and is booked → score and career XP. Cells have a
  capacity; full cells slow you down (a real trade-off).
- ⬜ While escorting, that team is busy → less coverage elsewhere (the core decision).

### 2.4 Normal city shift (different from Matchday)
- ⬜ 10-15 minutes. Calm start, then rising incidents: pub fight, vandalism, shoplifter, a
  wanted ringleader, a small firm gathering.
- ⬜ Calls arrive in the feed with a countdown; missed calls escalate (argument → fight →
  bigger fight).
- ⬜ Shift goals shown top-left (e.g. "Respond to 5 calls", "Arrest 2 offenders", "Keep public
  order above 80%").
- ⬜ End: shift report with grade A-D.

### 2.5 Police Matchday
- ⬜ Phases: preparation (place teams and barriers) → fans arrive → match (live score clock) →
  full time → dispersal.
- ⬜ Two firms with marches announced in the feed; they try to reach each other.
- ⬜ Goals: keep firms apart, protect the stadium entrances, prevent major violence, arrest key
  troublemakers, keep public order above a target.
- ⬜ Placeable metal barriers and police vans as blocks before kick-off.
- ⬜ Matchday scorecard: incidents prevented, arrests, injuries, barriers held, grade A-D.

### 2.6 Win/lose
- ⬜ A **Public Order** meter. Falling to 0 fails the mission (retry from start). Career
  progress is never wiped. ❓ Client to confirm (he didn't answer question 4).

## 3. Police Mode: station, career and missions

- ⬜ **Station base** in the city: building with garage, parked vans/cars, cells, briefing
  yard. Teams start and return here.
- ⬜ **Station management (light, 3 upgrade tracks × 3 levels):**
  - Cells: more capacity, faster booking.
  - Garage: second van, then faster vehicles.
  - Training/kit: better arrest speed, riot gear (less injury), extra officer per team.
  - Plus: hire officers, heal injured officers.
- ⬜ **Career:** rank ladder Constable → Sergeant → Inspector → Chief Inspector →
  Superintendent. XP from grades. Each rank unlocks a team, vehicle or upgrade.
- ⬜ **Missions:** a short Police campaign of 8 missions (mix of city shifts and matchdays,
  each with a briefing and a twist) + **endless shifts** for replay and career XP.
- ⬜ Separate Police save; the Hooligan save is never touched. Checked with isolated saves.
- ⬜ Police tutorial (about 7 steps, real buttons only): select team, patrol task, take a
  call, arrest, transport, book, end shift.

## 4. PlayFab cloud save

Starting point: nothing exists. All saves are local JSON (`GameData`, `PoliceCampaignStore`).

- ⬜ PlayFab Unity SDK; title ID in a ScriptableObject config.
- ⬜ Silent anonymous login on first launch (no forced sign-in).
- ⬜ Optional account link: Google Play Games (Android) / Sign in with Apple (iOS), so progress
  survives a phone change.
- ⬜ Hooligan and Police saves upload as separate keys at save points (chapter end, matchday
  end, shift end, app pause), throttled.
- ⬜ On startup: download and compare. If cloud and device differ, one clear choice (date,
  chapter, cash for each). Never a silent overwrite.
- ⬜ Offline play always works; sync later; never blocks gameplay.
- ⬜ Purchases and rewarded-ad grants are recorded through PlayFab (receipt validation).
- ⬜ Existing local saves migrate on first upload.
- **Tests:** fresh install, reinstall → restore, second device, offline → online, conflict
  case, corrupted file, isolated test saves.

## 5. Ads: rewarded only (client decision 09 Dec)

Client rules: rewarded only, always opt-in; **no interstitials, no banners, no automatic ads
after matches/missions/shifts, none during active gameplay**.

**SDK recommendation: Google AdMob with AdMob Mediation.**
- AdMob 11.6.0 is already integrated with Google's UMP consent (GDPR/EEA), Android + iOS.
- Mediation lets us add networks such as Unity Ads, AppLovin or ironSource later from the
  AdMob dashboard (adapters only, no gameplay code change), for better fill and revenue.
- Unity LevelPlay is a valid alternative, but switching now means re-integrating consent and
  rewards for no player-visible gain.

Work:
- ⬜ Remove/disable the existing interstitial code path; a build check fails if interstitials
  or banners are ever enabled.
- ⬜ Rewarded placements (each is a button the player taps; nothing auto-plays):

| # | Where | Reward | Cap |
| --- | --- | --- | --- |
| R1 | Firm/Station screen "Free supply" | + cash (e.g. £200) | 3 per day |
| R2 | Injured crew member / officer | instant recovery of that member | 1 per injury, 3 per day |
| R3 | Matchday / shift result screen, optional "Double reward" button | ×2 cash from that result | once per result |
| R4 | Shop "Free resource crate" | small supply/medical pack | 1 per day |

- ⬜ No ad button is visible during live RTS, fights, dispatch calls or the live Matchday phase.
- ⬜ Core play is never ad-gated: commands, saves, retry and normal recovery work without ads.
- ⬜ UMP consent form before the first ad request; "Privacy settings" re-openable in Settings.
- ⬜ Reward only on a confirmed completion; early close, no-fill or errors give nothing and
  show a friendly message; game time scale and audio restored after the ad.
- **Tests:** on device with Google test units: completion, early close, no-fill, background/
  resume, daily caps saved, consent accept/decline, airplane mode.

## 6. In-app purchases (Unity IAP 5)

Starting point: `com.unity.purchasing` 5.4.4, `GamePurchasesService`, `PurchasesConfiguration`;
no real store checkout tested yet.

Proposed product list (prices shown are suggestions; the store shows local prices):

| Product | Type | Contents | Suggested price |
| --- | --- | --- | --- |
| Starter Pack | one-time | cash + supplies + exclusive "Founders" firm outfit | €2.99 |
| Cash Pack S / M / L | consumable | in-game cash | €0.99 / €4.99 / €9.99 |
| Resource Pack | consumable | supplies + medical kits | €1.99 |
| Firm Outfit Set (×3) | non-consumable | cosmetic crew clothing (e.g. Casuals, Terrace, Away Kit) | €1.99 each |
| Police Livery Pack | non-consumable | cosmetic uniform + vehicle livery set | €2.99 |
| Supporter Bundle | non-consumable | all outfit sets + livery at a discount | €6.99 |

- ⬜ Fair play: cosmetics give no stat bonus; cash/resource packs only speed things up;
  commands, units and missions are never sold.
- ⬜ Outfit selection screen (firm and police) so cosmetics are visible in gameplay.
- ⬜ Shop screen: one clear sheet, localized store prices, "Restore purchases" button (iOS).
- ⬜ Products created in Google Play Console and App Store Connect; receipts validated through
  PlayFab.
- **Tests:** sandbox purchase, cancel, pending payment, refund, reinstall → restore, second
  device, offline purchase attempt.

## 7. UI/UX integration

- ⬜ Police HUD in the M2 layout, blue identity: objectives + event feed top-left, team list +
  selected team (health/stamina) left, command bar bottom-centre, tactical minimap
  bottom-right, resources top bar.
- ⬜ Main menu → mode select (Hooligan / Police) → New / Continue, with cloud status.
- ⬜ Shop, outfit, station-upgrade and result screens in the same style.
- ⬜ Settings: graphics quality, audio, privacy/consent, restore purchases, cloud account link.
- ⬜ Safe areas (notch), phone and tablet layouts, minimum touch target size.

## 8. QA and client acceptance

- ⬜ Android review APK for every delivery (size and hash recorded).
- ⬜ iOS: needs a Mac or cloud build service ❓ (TestFlight in M3 only if access is provided;
  otherwise M4).
- ⬜ Device test log per build: phone + tablet, frame rate, touch, ads, IAP sandbox, cloud.
- ⬜ M2 regression: the Hooligan campaign still works end to end and is untouched by Police.

## 9. Deliveries

| Build | Contents |
| --- | --- |
| **M3-A** | §0 M2 quality fixes + first visual pass (lighting, city, stadium area) + Police core slice: 3 teams, tasks, follow camera, arrest → transport → book, one city shift |
| **M3-B** | Full Police Mode: shifts + Police Matchday, station upgrades, career ranks, 8 missions, tutorial, Police visuals (uniforms, vans, barriers, crowds) |
| **M3-C (release candidate)** | PlayFab cloud save, rewarded ads (test units), IAP sandbox + cosmetics, final UI/UX, full QA report |

## 10. M3 acceptance list (what the client tests)

1. Rivals and crews walk/run at natural speed; fights have no overlapping clumps; new fight
   animations play.
2. Gameplay visuals clearly follow the main menu's art direction (before/after screenshots).
3. Police Mode from the menu: assign 3+ teams to tasks, they act on their own, follow them
   live, re-assign during the operation.
4. Arrest → transport → station booking works end to end; station upgrades and career save.
5. A city shift and a Police Matchday play differently and each ends with a graded report.
6. Hooligan mode is unaffected by Police mode.
7. Cloud save restores progress after reinstall / on a second device.
8. Rewarded ads only, opt-in, on a device with test units; consent shown; no forced ads.
9. IAP sandbox purchase and restore work; cosmetics appear in game; nothing pay-to-win.

## 11. What we need from the client

- ❓ Confirm the Police lose condition (Public Order meter → retry).
- ❓ Confirm the IAP list and prices.
- ❓ AdMob account access (or permission to create the app there) and the app IDs.
- ❓ Google Play Console access (IAP testing needs the app on an internal test track).
- ❓ Apple developer account + App Store Connect, and whether iOS/TestFlight is in M3 or M4.
- ❓ PlayFab title under their account (or permission to create one).
- ❓ Privacy policy URL (required for ads, IAP and the stores).
- ❓ More references for uniforms, vans and the station look, if available.
