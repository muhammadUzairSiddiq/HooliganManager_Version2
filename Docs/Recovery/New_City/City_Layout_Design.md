# New city: layout and level design (Hooligan + Police)

Owner: Claude as level designer / producer, by the developer's instruction of 11 Dec 2026.
Status: v1 design, before blockout. Decisions here are ours; client-facing names may still change.

Sources: developer's 11 Dec brief (new city from scratch, named areas, one area loaded at a time,
no bridge, stadium/shops/restaurants/beach/railway placed by us, reference camera, top quality on
higher-end phones without lag); client's 09 Dec messages and references
(`Docs/Recovery/Sources/Client_Messages_December_09.md`, `December_09_References/`);
game loop in `Assets/HOOLIGAN.md` section 4; art reading in `Docs/Recovery/M3_Art_Direction.md`.

## 1. Why a new city

The current city came from a third-party asset and nobody on the team controls its layout,
navigation, landmarks or performance. Missions are bent to fit it (a roller coaster next to the
HQ, long empty plazas). The new city is designed for the two game modes first: every street,
corner, gate and sightline exists because a task needs it.

## 2. The town: HARBOURNE

A fictional English seaside football town. Red-brick terraces, a market high street, a
Victorian railway station, docks to the east, a beach and promenade to the south. Home club:
**Riverside FC** at **Riverside Stadium** (name kept from the client's references).

Hard rules
- **No bridges anywhere.** No river through the town, no viaduct, no flyover. The railway runs
  at street level with level crossings; the sea is the south edge.
- Every area is a separate additive scene. **Only one area is loaded at a time**, plus a tiny
  persistent scene (camera, lighting manager, UI, game systems).
- Areas join only through the travel map (fade + load). No seamless streaming, so the memory
  budget is one area.

## 3. Area map

```
                 N
     +----------------+----------------+
     |  NORTH END     |  RAILWAY       |
     |  (rival firm)  |  STATION YARD  |
     +-------+--------+--------+-------+------------+
     | OLD   | MARKET STREET   | STADIUM QUARTER    |
     | TOWN  | (home district) | Riverside Stadium  |
     +-------+--------+--------+--------+-----------+
             | CIVIC SQUARE    | EAST DOCKS         |
             | (police HQ)     | (rival firm)       |
     +-------+-----------------+--------------------+
     |              SEAFRONT  (beach, promenade)    |
     +----------------------------------------------+
                         sea
```

| # | Area | Size (m) | Look | Hooligan mode | Police mode |
| --- | --- | --- | --- | --- | --- |
| A1 | **Market Street** (Home) | 240 x 200 | Terraces, high street shops, chippy, bakery, cafe, bookmaker, **The Crown pub** (firm local), firm **HQ** (old social club), training yard behind it | HOME: HQ, recruit, train, 3 street corners, businesses, rival retakes | City shift: patrol, shoplifting, pub fights |
| A2 | **Stadium Quarter** | 260 x 240 | Riverside Stadium with **North Gate, East Gate (away end), Main Gate**, fan zone, **The Firm Pub**, **Matchday Grill**, floodlights, barriers | MATCHDAY: raids on HQ route/pub/fan route, guard the stadium approach | POLICE MATCHDAY: separate the fans, keep gates safe, mounted unit, water cannon later |
| A3 | **Civic Square** | 200 x 180 | Town hall, **Harbourne Police Station** (custody yard, van bays, **stables** for the mounted unit), bus station | Rival protest/clash event (later) | Police base: shift start, arrests are brought here, station upgrades |
| A4 | **Railway Station Yard** | 240 x 160 | Victorian station, platforms at grade, level crossing, taxi rank, cafe | AWAY ARRIVAL and extraction point; away fans come in by train | Escort away fans from train to East Gate |
| A5 | **Seafront** | 300 x 140 | Beach, promenade, arcades, beach bars, fish & chips, lifeguard huts | Summer away trip / derby day fight on the promenade (later chapter) | Weekend shift: drunk groups, beach disorder |
| A6 | **North End** (rival) | 220 x 200 | Poorer terraces, estate blocks, graffiti, corner shops | AWAY: take their corners, face their firm (heavy police) | Raids on known firm pubs (later) |
| A7 | **East Docks** (rival) | 260 x 200 | Warehouses, containers, cranes, dock pub, rail sidings | AWAY: split the crew between two corners | Search/arrest operation (later) |
| A8 | **Old Town** (rival) | 200 x 180 | Cobbled lanes, church square, old market cross, narrow alleys | AWAY final chapter | Night shift (later) |

M3 builds **A1, A2, A3 and A4 to full quality** (all Home, Matchday and Police content runs
there). A5-A8 are blocked out first and dressed after, in this order: A6, A7, A8, A5.

Away chapter mapping (rename recorded for client sign-off): ch2 *Riverside First Contact*
becomes **Railway Yard First Contact** (A4, because Riverside is now our own stadium);
ch3 North End (A6), ch4 East Docks (A7), ch5 Old Town (A8). The Away Matchday's "BRIDGE ROUTE"
location is replaced by the **level-crossing route** in A4.

## 4. Area design rules (every area)

- **Readable from the RTS camera:** streets 10-14 m wide between kerbs, junctions every
  50-70 m, sight lines kept clear of tall props near play spaces. Buildings at the camera-facing
  edges are lower (2 storeys) so they never hide units; tall landmarks (stadium, station
  clock tower, cranes) sit at the far side.
- **One landmark per area** visible from anywhere in it (stadium stand, station clock tower,
  town hall, cranes, church spire, pier-free beach wheel).
- **Gameplay points are authored, not found:** each area has named `CityPoint` markers
  (HQ, corners, gates, pubs, spawn lanes, police bays, extraction, crowd routes) in its scene.
  Systems look points up by id; nothing searches the scene by object name.
- **Crowd routes:** 2-4 authored spline routes per area (fans to gates, shoppers along the high
  street, away fans from the station).
- **Edges:** each area ends in closed scenery (terraces, walls, railway fence, sea). No
  invisible walls in the middle of a street.
- **Navigation:** baked NavMesh per area; pavements and roads walkable, vehicles on lanes.
- **Names on everything:** every street, pub and shop has a sign the player can read at the
  default zoom (see section 6).

## 5. Key spaces, measured

**A1 Market Street (Home)**
- High Street east-west, 14 m. Shops both sides: Patel's Corner Shop, Harbourne Bakery,
  Sal's Pizza, The Golden Fry (chippy), Corner Cafe, Ladbrook bookmaker, launderette.
- **The Crown** pub on the main junction with a beer garden (ref: main menu image).
- **Firm HQ**: the old Riverside Supporters Club, a 2-storey brick club with a yard
  (training ground, supply yard as visible yard upgrades).
- Corners: **Church Street corner**, **Albert Road corner**, **Market Cross corner**.
- Rival entry lanes from the north (North End) and east (Docks) so retakes come from a
  direction the player can watch.

**A2 Stadium Quarter**
- Riverside Stadium: 4 stands, floodlight towers, red banners and crests, North Gate
  (home end), Main Gate, **East Gate = away end** with a penned approach and turnstiles A/B.
- Fan zone square in front of Main Gate with the Matchday Grill and stalls.
- **The Firm Pub** on the corner opposite the North Gate (home pub; raid target).
- Steel barrier lines, police van bays, mounted unit holding area.
- Away fan route: from the A4 station side, along Station Road to East Gate.

**A3 Civic Square**
- Police station front faces the square; behind it a yard with 6 van bays, custody door,
  stable block with 4 horses, briefing room window (station upgrades are visible here).

**A4 Railway Station Yard**
- Station building with clock tower, 2 platforms at grade, level crossing on Station Road,
  taxi rank, cafe. The arrival / extraction zone is the station forecourt.

## 6. Camera (match the references)

Starting values from measuring `police_ref_1/3/4` (officer about 45 px tall on a 941 px
screen, about 50 degree pitch, moderate perspective):

| Setting | Default | Range (pinch) |
| --- | --- | --- |
| Pitch | 50 degrees | fixed 48-55 (slight tilt with zoom) |
| Vertical FOV | 35 degrees | fixed |
| Distance to focus point | 60 m | 38-85 m |
| Height (derived) | about 46 m | 29-65 m |
| Yaw | 45 degrees (diagonal streets, as in refs) | fixed in M3; rotate later if needed |

Tuning method: same-angle overlay captures against each reference at 1672x941 and 2400x1080
until a person, a van and a shop front cover the same screen size. Results go in
`Camera_Match.md`.

## 7. Quality and performance budget

Target devices: **2022+ upper-mid / flagship** (Snapdragon 8 Gen 1 / 7+ Gen 2 class, Apple
A15+, 6 GB+ RAM). Goals: High tier 60 fps where possible, locked 30 fps worst case on Matchday;
Medium tier for older phones. No device numbers are claimed until measured on a device.

| Budget per loaded area | High | Medium |
| --- | --- | --- |
| Visible triangles | 400k | 200k |
| Draw calls (SRP Batcher on) | 250 | 150 |
| Texture memory | 350 MB (ASTC 6x6, atlases, 2k max) | 200 MB |
| Animated characters on screen | 120 (GPU skinning + 3 LODs, crowds beyond as instanced impostors) | 60 |
| Lighting | baked GI lightmaps + light probes, one realtime sun shadow (2 cascades) | baked only + blob shadows |
| Post | colour grading LUT, bloom (lamps, police lights), vignette, light fog; no SSAO, no SSR | grading + bloom |

Lighting presets: **Day** (warm late afternoon, Home and shifts) and **Matchday Dusk**
(golden sky, street lamps, floodlights, blue lights, wet-road look via material, not SSR).
Each area bakes both presets as separate lightmap sets.

## 8. Asset plan

- Sources: CC0 only (Poly Haven, ambientCG, Kenney, Quaternius) plus Blender work and
  Mixamo animations. No asset that cannot ship in a commercial mobile game. Every downloaded
  file is listed with source and licence in `Asset_Sources.md`.
- Built in Blender (headless scripts in `Tools/Blender/NewCity/`): modular UK terrace kit
  (2/3 storey, corner, end, shopfront variants), pub kit, stadium kit (stand bay, gate,
  turnstile, floodlight), station kit, police van and car with Battenburg livery, steel
  barriers, street furniture set, police station and stables, horse tack.
- Characters: one rig standard (Mixamo/Humanoid). Supporters in red, rivals in blue/other
  colours, police in hi-vis/riot variants, mounted officer + horse.

## 9. Build order

1. Persistent scene + area loader + camera rig + quality tiers + lighting presets (empty grey).
2. Greybox A1-A4 with all gameplay points, NavMesh, crowd routes; play Home and Matchday in grey.
3. Art kits in Blender + CC0 materials; dress A2 Stadium Quarter first (the client's
   reference shot), then A1, A3, A4. Before/after captures from the reference camera each time.
4. Move Hooligan mode onto the new areas (systems read `CityPoint`s).
5. New team-based Police mode in A2/A3 (old Police mode is not ported).
6. World UI: team labels, selection rings, order arrow, trouble markers like the references.
7. Greybox and dress A6, A7, A8, A5.
8. Then the rest of M3: PlayFab, economy, IAP, AppLovin MAX rewarded ads.
