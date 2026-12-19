# WP12 world UI kit: hand-over for city-framework (12 Dec, about 21:05)

Everything is in `Assets/NewCity/UI/`. No scene and no gameplay code was touched. Nothing is committed.
The full doc is `Docs/Recovery/New_City/WP12_World_UI.md`.

## Wiring (all in namespace `HooliganManager.NewCity.UI`)

- **Selected squad.** Instantiate `Prefabs/World/UI_SquadRings` at the origin and call `SetMembers(memberTransforms)`.
  It is one mesh and follows the members in Play mode. Add `UI_Pin_UnitBadge` and `UI_Label_Group` about 3-4.5 m above
  the group centre; set the label with `Set("Riot Squad A", 12, WorldUITeam.Police, "icon_shield")` (subtitle optional).
- **Order.** `UI_OrderArrow.SetPath(squadPos, targetPos)`. Its child `End` (dashed ring and target pin) moves to the
  target by itself.
- **Crowd.** Put `UI_TensionRing` at the crowd centre (set `radius`) and call `SetTension(0..1)`. Put `UI_Label_Crowd`
  above it and call `SetMeter(0..1)`. From 0.75 both pulse; add `UI_Pin_Alert` for a trouble spot, or use
  `UI_TroubleZone`.
- **CityPoints.** `UI_AreaEdge` (set `radius`) and `UI_Label_Area` with `Set(name, -1, WorldUITeam.Neutral, "icon_flag")`.
- **Task pins.** `UI_TaskPin_Home`, `UI_TaskPin_Matchday` and `UI_TaskPin_Away`; their pivot is the pin tip.
- **3D commands.** The `UI_Button3D_*` tiles have a BoxCollider; call `Press()` from your tap raycast and listen on
  `onPressed`.
- **Screen HUD.** `Prefabs/Screen/UI_ActionBar` and `UI_ObjectivePanel` are uGUI pieces for an existing canvas.
- **Camera.** Labels and pins face `Camera.main` by default; set `WorldUIFacing.targetCamera` if the game camera is not
  `Camera.main`.

## Rebuild

- Atlas: `blender -b --factory-startup --python Tools/Blender/NewCity/ui/ui_atlas.py`.
- Kit: write `wp12-build` (then `wp12-capture`) into `.utmp/wp12-command.txt`. The report is
  `Artifacts/NewCity/Art/ui/wp12-unity-check.txt`.
