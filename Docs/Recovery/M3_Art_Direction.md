# M3 art direction - our reading of the client's references (11 Dec 2026)

Status: DRAFT, waiting for the developer's confirmation. Nothing built from it yet.

Sources: main menu image `Assets/Resources/M2Presentation/MainMenuBackground.png`, client
references `Docs/Recovery/Sources/December_09_References/police_ref_1..6.jpg`, client messages
3 and 5 in `Sources/Client_Messages_December_09.md` ("not AAA", "same game world as the main
menu", "not a basic low-poly prototype", smooth on mobile).

## What the references have in common

| Area | Target |
| --- | --- |
| Camera | High oblique RTS view (about 45-55 degrees), far enough to see a whole junction plus a stadium edge. ref_5 (a real game) is the readability benchmark. |
| Setting | British/European town: red-brick terraces, slate roofs, pubs with awnings and lit signs ("The Firm Pub"), corner grill, graffiti ("RIVALS"), trees on every street, railway viaduct in the distance. |
| Stadium | "Riverside Stadium": large red/white banners and club crests, lit gates (A/B, East Gate), turnstiles, floodlight towers, fans visible in the stands. |
| Lighting | Main menu and ref_1/ref_2: warm late afternoon. Matchday refs 3/4/6: golden dusk with warm street lamps, floodlights and blue police lights, wet-looking road. Soft shadows everywhere. |
| Crowds | Dense on matchdays: home in red, rivals in blue, police in black/hi-vis. Colour alone tells the sides apart. Flares and smoke near the rival group. |
| Police kit | Hi-vis yellow jackets, riot gear variant, yellow/blue checked vans and patrol cars, mounted unit, K9, water cannon (late), metal barriers, cones. |
| Readability | Green rings under the selected team, one label over each group ("Team A (Patrol)", "Rival Supporters (72)"), a dashed order arrow, red ring on a trouble spot. No large floating words on the ground. |
| Style | Main menu = stylized low-poly done well (faceted trees, clean shapes) with good light. Concept images are more detailed. Target: main menu style + concept lighting, density and props. Not realism. |

## Gap in the current gameplay (capture `Artifacts/Recovery/CrowdCoach/matchday-chase-or-hold.png`)

- Flat midday light, no shadows or grading, flat bright green grass areas.
- Large empty plazas; almost no street props, shops or trees near the play area.
- Leftover off-theme objects (red roller-coaster track, oversize trees).
- Big world text on the ground ("TRAINING · BUILD", "SUPPLY YARD · BUILD", "TERRITORY").
- Few characters; crowds do not read as red vs blue sides.
- Camera closer and lower than the references.

## Proposed order (after confirmation)

1. M2 quality first (checklist section 0): natural walk/run speed, fight spacing, fight animations.
2. Lighting/post pass (cheapest, biggest win): late-afternoon city, dusk Matchday, shadows, grading.
3. Clean the play area: remove off-theme props, replace ground text with small labels.
4. Dress one Matchday junction to the reference standard (terraces, pub, grill, barriers,
   stadium gate, banners), with before/after captures from the same camera.
5. Crowd density and side colours with instancing/LOD; check frame time.
