# WP4e building quality pass: hand-over (models lane, 19 Dec 2026)

Full write-up: `Docs/Recovery/New_City/WP4_Building_Kit.md`, section "WP4e". Nothing is committed or pushed.

## What landed (working tree, uncommitted)
- Rebuilt in place, with the same names, pivots, grid and `.meta` files:
  - 59 building FBX in `Assets/NewCity/Art/Models/Buildings/`;
  - `Assets/NewCity/Art/Models/PoliceStation/PoliceStation_Main.fbx`, which now has a flat roof with a helipad and plant, as in ref 1.
- Source changes, all opt-in through `MB.hq` / `MB.weather`, so the stadium, station and A5-A8 kits are unchanged until they opt in:
  - `Tools/Blender/NewCity/buildings/kitlib.py`: the weathering pass;
  - `parts.py`: windows, architraves, dormers, rooflights, aerials, dishes, rooftop kit, helipad;
  - `modules.py`: terrace and shop variety;
  - `build_buildings.py`: `--legacy`;
  - `render_review.py`: WP4e shots and the sheet composer;
  - `Tools/Blender/NewCity/station_police/wp4c_modules.py`: the station roof.
- Reports: `Artifacts/NewCity/Art/buildings/tri_report.json` and `Artifacts/NewCity/Art/policestation/tri_report.json`.
- Renders: `Artifacts/NewCity/Art/buildings/wp4e_*.png`. The review sheet is `wp4e_review_vs_ref1.png`.

## Evidence
- All 59 modules plus the station are within budget. The tightest are Pub LOD1 at 96%, the station LOD1 at 98%, and `Terrace_3S_W5_End` LOD1 at 94%.
- Material slots are equal to or fewer than before on every module and LOD (Blender read-back of the old and new FBX).
- Root transforms are identical on all 60 files, and the x footprint and back line are unchanged.
- Isolated Unity check (`HCVerifyWP4e`, batch, not the main editor) passed on all 60 files with 0 problems:
  - triangles per LOD equal Blender on every file;
  - one LODGroup with 3 LODs, scale 1, library slots only, vertex colour and uv2 present.
  - Evidence: `Artifacts/NewCity/Art/buildings/wp4e_unity_check/`.

## For the Unity lane (city-framework)
1. Re-import in the main editor. Placed instances should update in place. Look once for clashes between the new dormers, signs and plant and the dressing.
2. The biggest remaining gap to ref 1 is the warm daytime glass. Raise `M_Window_Glass._EmissionColor` from about 0.35 grey to a warm value, around (1.0, 0.8, 0.55) at 0.6-0.8. It is a material setting, not a mesh one.
3. `Shop_*` should keep an `Upper_*` at the same pivot, because the takeaway duct climbs the upper floors' back wall.

## Note for other sessions
- I used the isolated project `C:/Users/User/AppData/Local/Temp/claude/s/660262226530/scratchpad/HCVerify`; C: had only 2.9 GB free, so I did not make a copy. In it I:
  - added `Assets/Editor/HCVerifyWP4e.cs`;
  - synced the current Buildings FBX and `PoliceStation_Main` (with their `.meta` files);
  - synced `M_Asphalt`, `M_Pavement`, `M_Roof_Flat` and `M_Roof_Slate`, plus the 3 HC_Lit shader files, from the main project.
- Pre-WP4e FBX copies for before/after renders are in `C:/Users/User/AppData/Local/Temp/claude/s/845163485124/scratchpad/before_fbx`.
