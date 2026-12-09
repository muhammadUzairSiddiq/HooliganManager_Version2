# HOOLIGAN MANAGER — Project Bible (read first)

Last updated: 08 December 2026. Lives in `Assets/` so it travels with every git clone.
Detailed history: `Docs/AI_SCOPE_GUARDRAILS.txt`, `Docs/Recovery/Implementation_Status.md`,
`Docs/Recovery/Milestone_2_Reset_Proposal.md`. When they conflict, this file plus the
current owner request win; older docs are evidence, not instructions.

---

## 1. What the game is (one paragraph)

A **mobile, landscape, real-time-strategy firm manager**. You build your own hooligan
firm, recruit and improve members, defend your **home stadium and headquarters**, travel
to **away matches** and lead your crew against **rival firms** while **police** try to keep
order. **MATCHDAY is the backbone.** Everything else (recruiting, training, recovery,
away trips) exists to make the next Matchday go better. A separate **Police Mode**
(maintain law and order) is planned for Milestone 3.

> Client, Nov 2026: *"I would rather have fewer features working extremely well than too
> many unfinished or complicated features."*

## 2. Reference game (muscle memory)

**Hooligans: Storm Over Europe** — PC RTS, 2002, developed by DarXabre (Netherlands).
Isometric city maps, directly controlled firm members, pub recruitment and morale,
specialised members that develop over time, rival firms, police and objective-based
matchday scenarios. It is a **PC mouse/keyboard game**; we adapt its *feel* to
**touch on mobile**. We do NOT copy its name, art, maps or content.

- GameSpot preview (hands-on): https://www.gamespot.com/articles/hooligans-storm-over-europe-preview/1100-2871935/
- MyAbandonware entry (identity/screens): https://www.myabandonware.com/game/hooligans-f6e
- Wikipedia: https://en.wikipedia.org/wiki/Hooligans:_Storm_over_Europe

Visual reference = the client's original **Phase 2 Development Proposal PDF** screens
(copies in `Docs/Recovery/Sources`) and the latest approved screenshots: detailed
isometric city, visible characters, police vans, supporter crowds, stadium surroundings,
clean HUD, clear tactical minimap. Police HQ reference: organised station with garages,
parked marked cars, officers in formation, gated entrance (M3).

## 3. Milestones and current scope

| Milestone | Status | Content |
| --- | --- | --- |
| M1 | **Approved by client** | Landscape flow, landscape HUD, touch camera + RTS selection, Android/iOS config, test build, New Game. |
| M2 | **Approved by client, paid (08 Dec 2026)** | Core RTS that works, camera/visibility, simple clean UI, **living Matchday**, Home/Away connected progression with saved consequences. |
| **M3 (NOW)** | Planning | Playable Police Mode, PlayFab/cloud save, ads/rewarded ads, IAP. Checklist: `Docs/Milestone-03-checklist.md`. |
| M4 | Later | Polish, store delivery. |

**Postponed (keep save data, hide from flow):** shop/restaurant/café ownership,
business income, district takeovers, deep economy, crane hiring chores.

### M2 acceptance list (what the client must be able to see and test)

1. **RTS**: SELECT ALL, DESELECT, tap-select individual, add/remove members, selection
   persists after orders. MOVE, ATTACK, GUARD, PATROL, RETREAT, STOP all work repeatedly.
   Members run to orders, fight back when attacked, help nearby teammates.
   Guard holds a post and returns after fighting. Patrol loops A↔B forever until changed.
2. **Camera**: buildings never hide the crew; crew always findable (minimap locate, focus).
   Police vehicles never vanish without a reason.
3. **UI**: objectives + event feed top-left, selected squad bottom-left, command bar
   bottom-centre, fixed minimap bottom-right. Nothing else permanent.
4. **Matchday**: preparation → arrival → match → full-time → aftermath, with supporters,
   rival firms, police vans, barriers, crowds, all happening at once.
5. **Progression**: crew, money, reputation, morale, injuries and police heat saved and
   carried into the next Home/Away session.
6. **Tutorial**: short (≈ 7 steps), only real buttons, every step does something useful.

## 4. Game design: what the player DOES (producer view, Dec 2026)

**One sentence:** build a firm from nothing, *grow* it on your own streets, *defend* your
ground every Matchday, then *attack* rival ends Away. Each mode has one clear verb, its own
tasks, and outcomes that feed the other two.

### The loop (one "week")
```
HOME (GROW, ~3-4 min)  ──►  MATCHDAY (DEFEND, ~4.5 min, starts by itself)  ──►  back to HOME
   corners → cash → recruits/training          raids → cash, reputation, morale
                         └──── chapter complete ────►  AWAY (ATTACK) trip  ──► next chapter
```
Money comes from corners (Home) and repelled raids (Matchday). It is spent on recruits,
the training ground and the supply yard, so the firm is stronger for the next fight.
Losing costs something real: a lost corner stops paying, a lost raid loses cash or morale,
an unguarded stadium approach makes a rival firm stronger.

### HOME = GROW (strategy: where do I send my limited crew?)
| Task | RTS verb | What the player decides | Reward / risk |
| --- | --- | --- | --- |
| Build HQ (and later yard/training) | assign workers | who works vs who guards | unlocks recruiting; training = +HP/+strength |
| **Take a street corner** (3 per district, red label, rival crew of 3-4) | ATTACK + hold | how many to send so you win | +£150 now, **+£60/min** while held |
| **Hold your corners** (rivals send a crew to retake, every ~2.5-4 min, **announced 30 s ahead**: "WORD ON THE STREET") | GUARD / PATROL | split crew between HQ and corners; react to the warning in time | a guarded corner pays **+£90/min** instead of £60; guarded = retake beaten (+£50); empty = corner lost, -2 rep. Holding all 3 makes retake crews 4 strong |
| **Secure the district** (hold all 3 corners at once) | all of the above | stretch the firm or consolidate | one-off +£300, +5 rep |
| Grow the firm to 6 | spend | recruit now or save for training | more members = more places held at once |
| Defend HQ (rival push) | GUARD | final Home test | unlocks Away (Riverside) |

### MATCHDAY = DEFEND (strategy: react to threats with deadlines)
| Task | RTS verb | Reward / risk |
| --- | --- | --- |
| **Repel the raids**: 3 waves (25 s, 95 s, 165 s), HQ / pub / fan route; final wave hits two targets | GUARD at target / ATTACK | repelled +£150 +2 rep +3 morale; lost HQ -£200, fan route -8 morale, pub -£100 |
| Guard your HQ | GUARD | duty tick; HQ raids fail |
| Patrol a police closure | PATROL near barriers | rivals stop toppling barriers; cordons held add Away fare credit |
| Guard the stadium approach | GUARD | fans safe +3 morale; ignored = named rival firm reinforced |
| **Read the briefing / scout report** (Dec 2026): card at kick-off lists every raid (time, target, lads, crew needed); scout report 20 s before each raid; strip shows the next threat + **SEND n** | GUARD (one tap) | knowing where to be is the strategy; SEND picks idle, nearest crew |
| **CHASE or HOLD** after a beaten raid (10 s card, HOLD if ignored) | ATTACK the runners / stay on GUARD | CHASE: +£60 +1 rep per runner knocked down, post empty until they walk back, crew can be hurt. HOLD: +3 morale, post stays covered |
| **Matchday grade** when the last wave settles | - | A-D in the feed from raids held; strip shows HELD n/m all day |
Full time posts one scorecard: raids repelled/lost, cordons held, credit, reinforced firm.

### AWAY = ATTACK (strategy: limited travellers, no reinforcements)
| Task | RTS verb | Notes |
| --- | --- | --- |
| **Take their corners** (1 in Riverside/North End, 2 in East Docks/Old Town) | ATTACK + hold | +£250 each, their crews are stronger than Home |
| Face the rival firms (2/3/3/4) | ATTACK | pick fights you can win |
| **Win the away end** (Away Matchday, starts by itself ~20 s after arrival) | MOVE, fight, GUARD | see below |
| Extract at ARRIVAL | MOVE + hold 8 s | everyone home; left behind = hurt/arrested; only after the Away Matchday |

**Away Matchday** (`AwayMatchdayDirector`, saved in `PlayerData.AwayMatchday`): the home firm's
named leader (`RivalVoice`) taunts in the feed. Walk to the away end (location 5: AWAY STAND /
BRIDGE ROUTE / OLD STAND) before kick-off (110 s). Their crew ambushes the travellers on the walk
(45 s): beaten = +£100 +2 rep. Crew at the end at kick-off = +£150 +3 morale (nobody = -5 morale).
Two pushes on the penned away end (140 s, 195 s; police crowd barriers, cones, tape, floodlight):
held = +£125 +2 rep +3 morale, taken = -3 rep -6 morale. Full time (250 s) posts a scorecard with
EXTRACT / CONTINUE and completes the chapter step "WIN THE AWAY END".

### Chapters (campaign)
1. **Take Back Our End** (Home): learn controls, HQ, take a corner, grow to 6, train,
   survive first Matchday, hold 2 corners, repel 3 raids, defend HQ.
2. **Riverside First Contact** · 3. **North End Pressure** (heavy police) ·
4. **East Docks Lockdown** (split the crew) · 5. **Old Town Final**.
Between chapters, Matchdays keep coming at Home, so Home and Away stay connected.

**Story is told in the world and the feed, not in screens.** Every rival firm has a named
top boy (`RivalVoice`: "Big Tel's DOCKERS want CHURCH STREET back"), who taunts you when
you take his corner and comes back for it. Warnings ("WORD ON THE STREET"), results and
losses are one-line feed entries plus a world marker.

### UI rule: fewer screens
- Results never open a popup: they go to the news feed, a floating world marker and, if
  urgent, the top line of the objectives panel (with SHOW ME to jump there).
- Popups are only for a **real choice** (police: fight or bribe; operation approach) or a
  **chapter end** (mission complete / campaign complete).
- Removed in Dec 2026: recruitment confirmed, recovery complete, sabotage complete,
  HQ secured (mid-mission), territory won; squad-support result is a 1-2 s timed note.

### Balance defaults (tunable, recorded centrally)
Fresh firm: **5 members**, £5,000, heat 1. Crew damage x1.0 (was 0.85). Level-1 rival
health x0.75 / damage x0.65 (`Assets/Resources/GameplayTuning.asset`). Corner holders 70 hp
/ 5.5 dmg (Home), 80 / 6.5 (Away). Raiders 85 hp / 7 dmg.

### Open producer decisions (need client sign-off)
- The client log (Nov 2026) says *postpone shop/territory takeover*. Street corners are a
  light hold-the-ground objective, not shop ownership, but the client should confirm.
- Police Mode stays M3.
## 5. What each RTS command is FOR (no dummy buttons)

| Command | Player intent | What the member does | Why it matters |
| --- | --- | --- | --- |
| MOVE | Go there | Runs on long orders, walks near the end | Positioning |
| ATTACK | Hit that rival group | Engages that firm | Win fights, reputation |
| GUARD | Hold this spot | Walks to post, fights any threat inside radius, **returns to post** after | Protects HQ / stadium approach; Matchday guard objective; deters barrier breakers |
| PATROL | Watch this street | Loops A↔B **forever**, engages threats near route, resumes loop | **Stops rival supporters toppling police barriers** near the route; spots rivals |
| RETREAT | Get out | Runs back to HQ, ignores fights | Save injured members |
| STOP | Cancel | Drops all orders, stands | Reset |

Self-defence is automatic: any member hit fights back; idle members within ~8 m help.

## 6. Systems ("managers") and how they connect

```
GameManager / PlayerData (save)  ← single source of crew, cash, reputation, morale, heat
        │
CityGameplay (Home/Away mode)  ── HomeTerritorySystem (HQ, recruit, heal, train)
        │                         ── StreetTurfDirector (corners: take, income, retakes)
        │                         ── CampaignMissions (chapter tasks per mode)
        │
StadiumMatchdayActivity (phases)  ── MatchdayRaidDirector (3 raid waves: HQ / pub / fan route)
        │                         ── MatchdayDuties (HUD duty list + one instruction)
        │                         ── MatchdayStreetOperations (guard objective, detentions)
        │                         ── CityRoadIncidentSystem (cordons, barriers, queues)
        │                         ── MatchdayPoliceResponse (vans, cordon officers)
        │                         ── MatchdayBarrierLife (officers carry/set barriers,
        │                              rival supporters topple them, patrol/guard deter)
        │                         ── LivingRivalDirector (rival firms arrive/pressure)
BattleManager (agents/enemies) ── AgentController (orders, guard/patrol loop, self-defence)
        │
AgentSelectionManager + RtsGestureController (touch RTS input)
ModernCityHud + ReferenceM2Presentation (HUD)  ── LiveMiniMap (tactical map)
GuidedCityTutorial (7-step onboarding)
```

Rule: a system reports outcomes into PlayerData once; UI only reads.

## 7. Mobile RTS controls (agreed)

- Tap member = select (adds to selection); tap selected member = remove.
- SELECT ALL / DESELECT beside the squad card.
- Tap street = move selected. Command bar = MOVE ATTACK GUARD PATROL RETREAT STOP.
- Guard: tap post. Patrol: tap A, tap B, confirm.
- One finger drag = pan; pinch = zoom; double-tap member = select + focus.
- Selection persists after orders until changed.

## 8. Art/assets

- Keep the existing low-poly city, new role characters (green crew, coloured rivals,
  blue police) and animations.
- New props are modelled in **Blender** (headless Python scripts in
  `Tools/Blender/`) and exported to `Assets/Resources/HooliganProps/`.
- Performance first: low poly, shared materials, no per-frame allocation.

## 9. Working rules for anyone (human or AI) touching this project

- Read this file, then `Docs/AI_SCOPE_GUARDRAILS.txt`, then `Implementation_Status.md`.
- M2 only. Do not build postponed systems.
- Never claim Android/iOS device validation from editor checks.
- Use isolated saves for automated checks; preserve old save fields.
- Record real test evidence and remaining work in `Implementation_Status.md`.

## 10. Client direction log (condensed, newest first)

- **08 Dec 2026 (developer)** — Client approved M2 and released payment. Next work is M3
  (Police Mode, cloud, ads, IAP) from `Docs/Milestone-03-checklist.md`. Sections 3 and 9
  "M2 only" rules now read as "current milestone only".

- **07-08 Dec 2026 (client via developer)** — Rivals walked in slow motion: raise walk/run speed with natural
  stride-matched animation. Fighters must not cluster or overlap. Matchday needs clear guidance
  ("what to do and how"), more RTS decisions, more alive; keep it simple. Bugs: bodies popping
  away, dead members standing idle then vanishing, supporters walking in one line then jumping.
  → rival speeds in GameplayTuning, spread targeting, MatchdayCoach briefing/SEND, CHASE/HOLD,
  day grade, off-screen death fix, street-following crowd records.
- **05 Dec 2026 (developer)** — "Story" means strategic RTS tasks, not text: things to do
  in Home, Matchday and Away, each separate. Start stronger (more members/power), keep
  attack/defend. Act like a senior producer. → Section 4 design.
- **Dec 2026** — Matchday is the backbone; simplify tutorial; Guard/Patrol must have real
  use and loop correctly; more animations/models (police placing barriers, supporters
  removing them); clean, clear, easy UI.
- **Nov 2026 (Matchday vision)** — Home: crew + HQ, supporters arrive, rival firms, police
  patrol, barriers/closures, buses/trains/traffic, incidents. Away: prepared crew travels,
  stronger police, objectives, consequences. Phases: Preparation, Arrival, Matchday,
  Full-time, Aftermath. Keep it simple.
- **Nov 2026** — Add SELECT ALL beside DESELECT. Simplify concept: build the firm,
  recruit, improve, defend home, away trips, rival firms. Postpone shop/territory takeover.
  Police Mode = law and order (M3). Use original PDF layout as the UI reference.
- **Oct/Nov 2026** — Complaints to fix: buildings blocking view, slow movement, vanishing
  police vehicles, members not fighting back, cluttered UI, Matchday felt like a street
  fight only. Quality over speed; test builds internally before sending.
- **Oct 2026** — M1 approved.
