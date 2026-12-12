# WP12: 3D world UI kit

Status, 12 Dec 2026, about 21:00. The kit is built and checked in the open Unity 6000.0.80f1 editor by an editor
script, which reports `RESULT PASS`. Review renders were made in a preview scene. Nothing is placed in game scenes
and no gameplay code is touched: the framework session wires the kit to units, crowds and tasks. Nothing has been
checked on a device. Nothing is committed.

## What the references ask for

From `police_ref_1..6` and `M3_Art_Direction.md`:

- A thin glowing **green ring** under every officer of the selected squad.
- A **red ring and zone** on a trouble spot.
- A **dark rounded label** with a coloured rim and icon over each group, e.g. "Riot Squad A (12)", "Team A (Patrol)",
  "Rival Supporters (72)".
- A **green shield badge** over a squad.
- One **dashed green chevron arrow** to a **green target pin**.
- A red **"!" alert**.
- A **coloured command bar**: MOVE green, CONTAIN red, SECURE yellow, ARREST blue, DISPERSE purple, RETREAT grey.
- **Dark panels** with a header and check rows.
- No large words lying on the ground.

## Folders

| Path | Content |
| --- | --- |
| `Tools/Blender/NewCity/ui/ui_atlas.py` | Draws the atlas in headless Blender with numpy: anti-aliased distance-field shapes, white on alpha |
| `Assets/NewCity/UI/Textures/` | `T_WorldUI_Atlas.png` (1024²), `WorldUI_Atlas.json` (rects + 9-slice borders), `WorldUI_Atlas.asset` (runtime rects) |
| `Assets/NewCity/UI/Shaders/WorldUI.shader` | `HM/WorldUI`: URP unlit, atlas × vertex colour, optional pulse, ZTest / ZWrite per material, SRP-batcher compatible |
| `Assets/NewCity/UI/Materials/` | `M_WorldUI_Ground`, `M_WorldUI_Overlay`, `M_WorldUI_Solid`, `M_WorldUI_Text_Overlay`, `M_WorldUI_Text` |
| `Assets/NewCity/UI/Scripts/` | Runtime components (namespace `HooliganManager.NewCity.UI`) |
| `Assets/NewCity/UI/Editor/WorldUIBuilder.cs` | Builds the kit and the review renders; never opens a scene |
| `Assets/NewCity/UI/Prefabs/World/` | 25 world prefabs |
| `Assets/NewCity/UI/Prefabs/Screen/` | 3 uGUI prefabs that use sprites from the same atlas |
| `Artifacts/NewCity/Art/ui/` | Review sheet and check report |

**Atlas (37 elements).**
- **Ring profiles:** `band_glow`, `band_solid`.
- **Shapes:** `fill_radial`, `pin_drop`, `badge_shield`, `chevron`, `disc_soft`, `seg_bar`.
- **9-slice:** `plate_fill`, `plate_border`, `tile`, `panel`.
- **25 icons:** shield, runner, horse, dog, people, cross, alert, home, matchday (ball), away (coach), move, retreat,
  arrest (cuffs), disperse, block (barrier), van, flag, heat (flame), check, secure (target), patrol (eye), star,
  megaphone, skull, car.

To rebuild the atlas:

```
blender -b --factory-startup --python Tools/Blender/NewCity/ui/ui_atlas.py
```

Then run `wp12-build`.

## Prefabs and how the game uses them

| Prefab | Component | Use |
| --- | --- | --- |
| `UI_SquadRings` | `WorldUISquadRings` | `SetMembers(transforms)`: one ring under every member, all in one mesh (one draw call per squad), follows them in Play mode |
| `UI_SelectionRing` | `WorldUIRing` | single unit / vehicle ring; `Set(team, radius)` |
| `UI_TroubleZone` | `WorldUIRing` | red solid ring + zone fill, pulsing |
| `UI_AreaEdge` | `WorldUIRing` | dashed white edge of a CityPoint area |
| `UI_TensionRing` | `WorldUITension` | crowd heat: 16 segments light up green → amber → red with `SetTension(0..1)`; zone fill grows; pulses from 0.75 |
| `UI_OrderArrow` | `WorldUIOrderArrow` | `SetPath(a, b)` or `from`/`to` transforms; chevrons scroll to the target; child `End` = dashed ring + target pin |
| `UI_Pin_UnitBadge` / `_Target` / `_Objective` / `_Alert` | `WorldUIPin` | camera-facing pins; pivot = tip; alert pulses |
| `UI_TaskPin_Home` / `_Matchday` / `_Away` | `WorldUIPin` | task pins for the three story modes (house red, ball gold pulsing, coach blue) |
| `UI_Label_Group` | `WorldUILabel` | "Riot Squad A (12)": `Set(title, count, team, icon)`, optional `subtitle` "(Patrol)" |
| `UI_Label_Crowd` | `WorldUILabel` | "Rival Supporters (72)" with a 10-segment heat meter (`SetMeter(0..1)`) |
| `UI_Label_Area` | `WorldUILabel` | small CityPoint / area name, e.g. "East Gate", "Crew HQ" |
| `UI_Button3D_Move` … `_Support` (8) | `WorldUIButton3D` | bevelled 3D command tiles with icon + label; `Press()` animates and fires `onPressed`; box collider for taps |
| `UI_Panel3D` | `WorldUIButton3D` (panel mode) | dark 3D info board with a title and body text |
| `Screen/UI_ActionButton`, `UI_ActionBar`, `UI_ObjectivePanel` | uGUI | screen HUD pieces from the same atlas sprites (9-sliced `tile` / `panel`) |

- **Labels and pins.** They carry `WorldUIFacing`: they face the camera and keep a constant fraction of the screen
  height. Labels use 0.034 (about 37 px at 1080, 32 px at 941), area labels 0.028 and pins 0.05. So they read the
  same at 2400x1080 and 1672x941 and at every zoom, clamped between 0.25 and 6 m of world scale.
- **Colours.** Team colours (`WorldUIStyle`): police green, home red, rival blue, steward orange, alert red; heat runs
  green → amber → red. Command colours match the references.

## Mobile

- **Draw calls.** One atlas and one shader for every marker; colour is in vertex colours. All rings, pins and plates
  share 3 materials (ground, overlay, solid), plus 2 text materials (TextMeshPro). Same-material draws are cheap with
  the SRP batcher. A whole squad's rings are one mesh.
- **Texture.** 1024² with mipmaps (coverage preserved, so thin rings keep their weight when small). ASTC 4x4 on
  Android and iOS: about 1 MB, clean glyph edges.
- **Overdraw.** Kept small: rings are thin geometry bands, not full quads. Only the trouble/tension zone uses a filled
  quad, and its centre is faint.
- **No per-frame cost when static.** Meshes rebuild only when a value changes. The squad rings and order arrow
  update per frame only in Play mode.
- **Text.** TextMeshPro SDF (LiberationSans, the font already in the project), bold. A condensed sports font like the
  references (for example Oswald, which is OFL-licensed) would match better. It needs the developer's OK on the licence
  before import.

## Check (`Artifacts/NewCity/Art/ui/wp12-unity-check.txt`)

`wp12-build` reports `RESULT PASS`:
- 37 atlas entries and 37 sliced sprites.
- 25 world prefabs, each with atlas and material set.
- 5 distinct materials in the whole world kit.
- 3 screen prefabs.

To rebuild, write `wp12-build`, then `wp12-capture`, into `.utmp/wp12-command.txt`. Menu item: Hooligan > New City >
WP12 World UI.

## Review sheet (`Artifacts/NewCity/Art/ui/`)

| Image | Shows |
| --- | --- |
| `atlas_preview.png` | the atlas on dark and light backdrops |
| `wp12_game_2400x1080.png`, `wp12_game_1672x941.png` | game camera (52° pitch, 35° FOV, 62 m) on a matchday set-up: riot squad with rings, badge, label and order arrow to a target; patrol team "(Patrol)"; mounted unit; rival crowd at high tension with heat meter and alert pin; home crowd at low tension; East Gate area edge and label; Home / Matchday / Away task pins with labels |
| `wp12_close_2400x1080.png` | closer view of the same set-up |
| `wp12_kit_sheet.png` | every world prefab: pins, rings, tension at 0.4 and 0.9, area edge, order arrow, labels, the 8 3D command tiles and the 3D panel |

## Honest comparison with the references

**Matches**
- Green per-officer rings, labels with icon and count, the shield badge, the chevron arrow with a target pin, the
  red alert and trouble zone, and the command colours all follow the references closely.
- The labels read at both resolutions.

**Weaker**
- The font is LiberationSans Bold, not a condensed sports face.
- Rings have no bloom: the references glow more. With URP bloom on, `_Intensity` above 1 adds the glow.
- The captures have no ground. The asphalt quad in the preview scene does not render, which looks like a preview-scene
  or material issue still to investigate. The markers sit on a plain sky colour, not on the dressed city; check them
  in the A2 scene once placed.
- **Fixed in the second render, 21:24:**
  - Some labels looked washed out because a plate could draw over its own text. Label text now renders in a later queue.
  - The pulse is softened (0.38), so pulsing pins never look faded.
- The unit badge can overlap the squad label when both are placed close together. Place the badge about 1.4 m under
  the label, as in the capture.

**Not done**
- Minimap markers and the full screen HUD (top bar, event feed, selected-unit card): the screen prefabs here are
  starting pieces only.
- Hooking the kit to gameplay: the framework session owns that.

## Known issues and next steps

- Labels can overlap when groups are close. The game should offset or stack them; nothing does this automatically yet.
- The text of one label draws over the plate of an overlapping label, because all label text renders after all plates.
- Not checked on a device: frame time with many squads and markers.
