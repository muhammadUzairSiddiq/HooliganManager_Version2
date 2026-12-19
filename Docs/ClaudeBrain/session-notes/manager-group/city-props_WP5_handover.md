# WP5 hand-over: vehicles and street props (12 Dec 2026)

The full doc is `Docs/Recovery/New_City/WP5_Vehicles_Props.md`. Nothing is committed or pushed.

## Files

- **New and untracked, for the manager to commit:**
  - `Tools/Blender/NewCity/props/`: build scripts, plus the staged `unity/NewCityVehiclePropLods.cs`.
  - `Assets/NewCity/Art/Models/Vehicles/`: 14 FBX.
  - `Assets/NewCity/Art/Models/Props/`: 26 FBX.
  - `Assets/NewCity/Art/Textures/Livery/`: the atlas, already referenced by `M_Livery_Police.mat`.
  - `Artifacts/NewCity/Art/props/`: 7 renders and 2 tri logs.
  - The doc above.
- **The .meta files** exist only for the atlas textures. The open editor had not yet imported the FBX at 02:35 (there are no .meta files in Models/Vehicles or Models/Props). The editor creates them on its next refresh; commit them together with the assets.
- **Not touched:** scenes, runtime code, WP3 materials and the postprocessor, and `Asset_Sources.md` (no downloads were made).

## Next actions

1. **Install the LOD postprocessor** when a full re-import is acceptable: copy `Tools/Blender/NewCity/props/unity/NewCityVehiclePropLods.cs` to `Assets/Scripts/Editor/NewCity/`.
   - It compiles cleanly with csc against the editor references. It has not been run in Unity.
   - **Without it,** the door and light children are drawn at every LOD and never culled. WP3's index-based sizes would also cull 2-LOD props below 0.12 screen height, so benches, cones and barriers would vanish at the 60 m camera.
2. **Then check in Unity:**
   - Open one PoliceVan and one Barrier_Crowd prefab: the LODGroup should have 3 and 2 levels, with Door_* in LOD0 and LOD1.
   - Rotate `Door_FrontLeft` to +70° Y, and toggle a `Light_BlueBar_L` renderer.
3. **Police code hooks:** child names and open motions are in the doc's "Named children" table.
   - Most doors rotate about Y.
   - `Door_SlideLeft` translates: -X 0.07, then -Z 0.95.
   - `Door_Tailgate` rotates +95° about X.
4. **Readability follow-up:** from the 60 m top-down camera the vans read as white roofs. Roof ID numbers and a bigger light bar would help.
