# WP15 — UI theme "Floodlight Steel" (mockups for approval)

Status: **design only, awaiting developer approval (22 Dec 2026).** Nothing is built in Unity until it is approved.
Mockup canvas (private, open it signed in to Claude): https://claude.ai/artifact/FMFKmAbSEPiFGvdYScwbnj
Source SVG icons, crests, city backdrop and the CSS tokens: `Docs/Recovery/New_City/WP15_UI_Assets/`.

Direction comes from the client references in `Docs/Recovery/Sources/November_18_References/`
(primary_ui, matchday_ui, gameplay-hud-overlay, police_hq): dark top resource bar, objectives + news top-left,
selected squad bottom-left, coloured command tiles bottom-centre, minimap bottom-right, building/crew pins
over a bright low-poly city. The theme keeps that layout and makes it one consistent kit. It is not a copy of any game's art.

## 1. Theme in one line
Dark tactical steel/navy panels with a fine diagonal hatch, bold condensed caps, chamfered chunky buttons with a
bottom "lip", **one accent per mode**, and icon-led currency chips. The city stays bright, and the UI stays dark and framed around it.

## 2. Colour tokens
| Token | Hex | Use |
|---|---|---|
| ink-0 | #070C12 | deepest bg, chip fill (88% alpha) |
| ink-1 | #0D1520 | screen bg |
| panel-top / panel-bottom | #182536 / #0C141E (97% alpha) | panel vertical gradient |
| steel | #2C3E54 | 2 px borders, empty bars, toggle off |
| steel-line | #22344A | header divider, list separators |
| steel-hi | #34506E | icon-button border |
| text | #EEF2F6 | primary text |
| text-muted | #A9B7C6 | secondary text, labels (≥4.5:1 on panels) |
| firm (Home) | #2FD27A → dark #17924F | Hooligan accent, primary CTA, success |
| rival (Away / danger) | #FF4D57 → #B3222C | rival markers, attack, Away mode, defeat |
| police | #3D8BFF → #1F57C2 | Police mode accent, police markers |
| reward / warn | #FFC23D → #C98A12 | rewards, purchases, timers, warnings |
| cash / gems / supplies / intel | #FFC23D / #B47CFF / #F08C3A / #3DD6E0 | currency icons only |
| dim overlay | #04080C @ 74% | behind popups (no blur, cheap on mobile) |

Text on accent: dark #04160C on firm green and #2A1A00 on gold. White on rival red and police blue.
Command tile colours: Move #1DB462, Attack #D93A43, Guard #C98A12, Patrol #2F6FD8, Regroup #8A4FE0,
Retreat #4A5D74, Special/Rally #FF8A1F. Police: Arrest #C98A12, Contain #1F57C2, Disperse #D93A43, Escort #1DB462, Backup #8A4FE0.

## 3. Type
- Display/labels/numbers: **Barlow Condensed** 700/800, uppercase, tracking +0.05em (OFL; make a TMP SDF asset).
- Body: **Barlow** 500/600/700 (OFL).
- Scale at the 2400×1080 reference: D1 96 · H1 64 · H2 46 · H3 36 · Body 30 · Label 26 (**minimum on-screen size**) · Numbers 36 tabular.
- Canvas Scaler: reference 2400×1080, match height (1.0).

## 4. Layout rules
- Landscape only. Safe area 120 px left/right (notch) and 36 px top/bottom, shown as a dashed box on every mockup.
- Gameplay: about 70% of the screen is city. One overlay at a time (popups dim the rest).
- HUD anchors: top bar (top), objectives + news (top-left, 520 w), selected squad (bottom-left, 500 w),
  command bar (bottom-centre, 144 px tiles, 14 gap), minimap (bottom-right, 420 w).
- World pins are **screen-space UI** following world points (no 3D world text rule).

## 5. Components (all 9-slice or simple sprites in Unity)
| Component | Spec |
|---|---|
| Panel | 2 px steel border, radius 12, vertical gradient + 10 px diagonal hatch, inner top highlight 2 px white 7%, drop shadow |
| Panel header | 30 px condensed caps, chamfered accent tick 10×28 on the left, 2 px divider |
| Header band | full-accent ribbon with arrow ends (gradient dark→accent→dark), 72–130 px tall, on modals |
| Button | chamfer 16 px (top-left + bottom-right), 96 px tall (sm 72, lg 124), accent gradient, 8 px dark bottom lip, 3 px light top edge |
| Button states | normal · pressed (sink 5 px, lip 2 px, 90% brightness) · disabled (greyscale, 55% brightness) · steel (secondary) |
| Icon button | 88×88, radius 16, steel gradient, 46 px icon; red variant = close |
| Currency chip | pill 72 px, dark fill, oversized 76 px icon breaking out left, tabular number, green "+" (54 px) for top-up |
| Meter | 16 px track #0A1018, accent gradient fill, radius 8 |
| Command tile | 144×144, icon on coloured 68 px rounded square, label 26 px; selected = lifts 10 px, white border + 5 px ring in its colour |
| Tabs | 80 px, active = lighter fill + 5 px accent underline |
| Toggle / slider / segmented | 100×54 toggle; 16 px slider with 48 px knob; 64 px segmented with accent "on" |
| World pin | dark plate, 2 px accent border, 46 px icon square, 26 px label, pointer triangle |
| Badge | red pill 40 px on tile corners |

## 6. Icon set
24-unit grid, 2.2 stroke, round caps, white (#EEF2F6). Tinted by tile/plate colour, not by the icon.
move, attack, guard, patrol, regroup, retreat, special, arrest, contain, disperse, escort, backup, heat, rep, crew, clock,
flag, trophy, cart, gear, menu, close, back, plus, check, play, ad, sound, bell, vibrate, globe, user, link, lock.
Currencies are filled colour icons (cash, gems, supplies, intel). Crests: firm (green shield), rival (red shield),
police (blue star badge), game mark (HM shield).

## 7. Screens (canvas boards)
| # | Board | Key content |
|---|---|---|
| 00 | Style sheet | colours, type scale, button states, components, command tiles, icon set, crests, motion tokens |
| 01 | Login | crest + wordmark, Play as guest (PlayFab guest), Link account, cloud-save state, language, privacy/terms, version |
| 02 | Main menu | **background = the current game art `Assets/Resources/M2Presentation/MainMenuBackground.png`** (loaded by `SimpleShellLayout`, 1672×941, cover-cropped at 50% / 35%) under a top/bottom + left/right dark vignette so the panels read; firm card + level, 4 currency chips, nav tiles (Crew, Objectives, Shop, Ranks), news, daily payout, next matchday + PLAY |
| 03 | Mode selection | Home (green), Away (red), Police (blue, NEW) cards with crest, 3 goals each, play buttons; selected card lifted + glow |
| 04a | Shop · Daily free | Watch & earn: 5 rewarded ads per day (counter 3/5, reset timer), each row shows what it gives; states ready / cooldown timer / claimed. 7-day login track (claimed, today, locked, day-7 rare). Daily deal with strike price |
| 04b | Shop · Offers | Starter bundle (first purchase, once only, x5 value), limited-time Derby weekend (countdown, stock 1 left, strike price), No ads, Weekly gem pass in OWNED state with daily claim |
| 04c | Shop · Currencies | packs for all 4 currencies: Gems for real money; Cash, Supplies and Intel for gems. Tags +%, Most popular, Best value |
| 04d | Shop · Strategic items | recruit token, rare recruit, recovery kit, field hospital, speed-up 1 h / 8 h, police-heat reducer (daily limit reached state), bail out (Intel price); Owned count on every card |
| 05 | Settings popup | Game/Graphics/Controls/Account tabs, music/SFX sliders, vibration + alerts toggles, quality segmented, language, restore purchases, privacy, support, player ID |
| 06 | Reward popup | light rays, crest, "Objective complete" band, 3 reward tiles, Double it (rewarded ad) + Claim |
| 06b | Ad reward popup | after a rewarded ad: +5 Gems, 4/5 left today, reset timer, Watch another + Collect |
| 07 | Confirm popup | gold band question, item/crew preview, gem cost chip, Cancel + Confirm |
| 08A | Loading · variant A (Hooligan) | full-bleed dusk key art (firm with flares vs police shield line under stadium floodlights), area card "A1 Harbourne Docks", mode tag, tip with dots, crests VS, full-width sheen bar + % |
| 08B | Loading · variant B (Police) | cinematic letterbox, night key art (precinct, light bars, shield line, searchlights), left brief panel: area "B3 Old Town", shift brief, tip, 12-segment bar + % |
| 09 | Hooligan RTS HUD | top bar (firm, 4 currencies, heat, matchday), objectives, news, selected squad, 7 commands, minimap, world pins, move path |
| 10 | Police RTS HUD | precinct bar (budget, intel, gems, public order, kick-off timer), incidents, radio, selected unit with visible kit, 6 police commands, one objective arrow, tap-to-send-officers feedback, minimap |
| 11 | Matchday/Away result | VICTORY band, match report, MVP, rewards, Double rewards + Continue (defeat variant = red band) |

## 7b. Shop and economy rules (placeholder numbers; real values from WP16_Economy_Design.md)
- Currency bar on every screen after login (Cash, Supplies, Intel, Gems). Each green + opens the Shop on that currency. Over popups the bar stays above the dim. Hidden only on Login and Loading.
- Gems are bought with real money; Cash, Supplies and Intel are bought with gems (steel price buttons with a gem icon). Real-money buttons are gold with the store price.
- Card states: normal, tagged (+%, Most popular, Best value, Rare, x5 value), timer, stock left, strike price, owned (green border + Owned tag), limit reached (greyed), cooldown (greyed timer), claimed (check).
- Rewarded ads are always optional; the No-ads purchase removes forced ads only.

## 8. Motion notes (for the transitions phase; also sticky notes under each board)
Global tokens: **Pop-in** scale 0.6→1.08→1, 320 ms back-out · **Press** sink 5 px 90 ms, release 1.04→1 spring ·
**Stagger** rise 40 px + fade, 60–80 ms apart · **Impact** shake 6–10 px, 3 cycles, 180 ms + accent flash ·
**Count-up** 0.6 s, chip punch 1.15 on land. Exits are fast: 120–200 ms.
- Login: backdrop push-in 1.04→1 (1.2 s); logo drop with overshoot + 6 px shake; buttons stagger; exit shrink 0.96 + fade, wipe to Loading.
- Main menu: top bar slides down; nav tiles stagger from left; PLAY card pops with a 2 s glow pulse; currency chips punch on change.
- Mode selection: cards deal in from the bottom (90 ms apart, 3°→0); select = 1.06 + border flash, others dim 60%; confirm = crest stamp + 8 px shake.
- Shop: tabs slide, featured pops, packs stagger; buy = coin/gem burst flies to the currency bar + count-up.
- Settings: dim 150 ms, panel pop 0.8→1.04→1; tab content cross-slides 40 px; toggle knob squash; exit 1→0.9 fade.
- Reward: rays spin, crest drop + 10 px shake, items pop 120 ms apart with count-up; Claim flies items to bar; Double button breathes.
- Confirm: small pop 0.85→1.03→1 (220 ms); shake if the player cannot afford it; exit 120 ms.
- Loading A: key-art push-in 1.06→1, two smoke layers drift (parallax), flares flicker, floodlight light sweep; area card stamps in; tips cross-fade every 4 s; bar sheen moves; 100% flash + wipe into the city.
- Loading B: letterbox bars slide in, searchlights sweep, light bars alternate blue/red, brief lines type in, each bar segment pops with a spark; bars slide away at 100%.
- Shop: tab content slides 60 px; ad rows wiggle when ready, cooldown counts live; login tile flips to a check; buys burst icons to the matching chip (punch + count-up); limit reached shakes 6 px.
- Ad reward: gem drop + bounce, +5 count-up, counter punch, Collect arcs gems to the chip.
- Hooligan HUD: panels slide in from their own edges (80 ms stagger); command lift + ring; target ring pulse; new row slide + flash; heat meter pulses red when rising.
- Police HUD: same timings, blue accent; incident card slides in with 2 blue flashes; objective arrow bobs 8 px; dispatch stamp + dashed path draws.
- Result: dim; VICTORY band slams 2→1 + 10 px shake; stats count up row by row; MVP flips in; rewards fly to the bar. Defeat: red, slower, no shake.

## 9. Unity rebuild notes (after approval)
- Replace or extend `UiKitTheme` with these tokens (accent per mode via one `ModeAccent` asset swap); keep amber continuity (#E8BA5A → #FFC23D).
- Sprites: panel 9-slice, chamfer button 9-slice (normal/pressed/disabled via colour tint and offset), pill chip, hatch tile 10×10.
- Icons: import the SVGs from `WP15_UI_Assets/` as 96–128 px sprites (or Vector Graphics package), white, tinted by plate.
- Do not use blur behind popups; use the dim overlay.
- Device check on a real Android/iOS phone is still needed after the build; editor captures alone are not device validation.

## 9b. Approval (22 Dec)
The developer approved the direction ("good work, now put it in the game"). The Main Menu keeps its current background image (path above).

## 10. Choices for the developer
1. Approve the Floodlight Steel theme as a whole (or list the screens to change).
2. Loading screen: variant **A** (full-bleed key art + bottom bar) or **B** (cinematic letterbox + left brief panel). Either layout works for both modes by swapping the key art and accent.
3. Shop layout: four tabs (Daily free first, then Offers, Currencies, Items). Keep Daily free as the opening tab?
