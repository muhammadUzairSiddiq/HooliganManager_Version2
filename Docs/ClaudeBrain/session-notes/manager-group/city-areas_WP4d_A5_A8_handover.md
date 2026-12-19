# Areas A5-A8 art (WP4d) hand-over, 12 Dec 2026

Full doc: `Docs/Recovery/New_City/WP4d_Areas_A5_A8.md`. 34 FBX in `Assets/NewCity/Art/Models/Areas_A5_A8/`,
all within budget, renders in `Artifacts/NewCity/Art/areas_a5_a8/`. Scripts in
`Tools/Blender/NewCity/areas_a5_a8/`. Nothing committed, Unity not opened, no downloads.

- Landmarks: NorthEnd_TowerBlock_12S (A6), Docks_Crane (A7), OldTown_MarketCross + existing
  Church_StMarys spire (A8), Seafront_BigWheel_Frame/Rotor/Gondola_A-D (A5).
- Big wheel: rotor child at frame pivot + (0, 19, 0), rotates about local Z; 16 gondolas at r 15 m,
  pivot = hang point, keep upright.
- Ground (water, beach sand at -3 m, quay asphalt, cobbles) is scene-owned; quay/promenade pieces
  only carry the wall face, coping, railings.
- Signs are blank M_Signage boards (0-1 UV) for TextMeshPro: rival pub names, warehouse bands, arcade fascia.
- Second detail pass needed on Old Town houses, arcade, wheel frame, shed (well under budget).

## Update 12 Dec (detail pass + Unity check)
- Detail pass on Old Town houses/archway, arcade (fin sign), wheel frame, beach bar, shed; still within budget.
- Unity batch check in an isolated URP copy (no scenes opened): 34/34 scale 1, one LODGroup, tris = Blender, all slots from the library, vertex colour + uv2 present. Report: Artifacts/NewCity/Art/areas_a5_a8/unity_import_check.tsv, preview unity_import_sheet.png.
- Gondolas now have 3 LODs (were culled below 12 %, i.e. invisible at the 60 m camera).

## Update 12 Dec (police dog + regional train)
- Police_Dog: own procedural GSD, Generic rig 25 bones, 6 looping in-place clips (Idle, Alert, Walk 1.4 m/s, Trot, Run gallop, Bark), 2604/928/298 tris, M_Character, Point_LeadClip on Spine. In Assets/NewCity/Art/Characters/ (not Models/PoliceExtra: the Models postprocessor cannot remap M_Character).
- Train_Regional_2Car: Models/PoliceExtra, 47.6 m, 3778/1398/368 tris, M_Livery_Police plain swatches + M_Emissive_Lights, pivot track centre/ground/coupling, runs along +X; track 1 at (15,0,17.45).
- Isolated Unity check: 0 problems (scale, LODGroup, tris = Blender, slots, Generic clips, facing +Z, clip bone motion). Report in WP4c_Station_Police.md addendum.
- Follow-up for whoever owns NewCityCharacterSetup.cs: add Police_Dog (LOD transitions, Animator controller).
- FINDING: in Unity the WP4c station pieces are rotated 180 deg about Y vs WP4c placement notes (rail X -10..0, platform Z -5..0 coping at Z -4.8). Fix: place A4 under a parent rotated Y 180 (or negate X/Z). Evidence: Artifacts/NewCity/Art/police_extra/unity_import_check.txt, unity_train.png.
- 18 Dec WP6c trees installed (Models/Prefabs Nature, Foliage atlas, M_Foliage, HC_Foliage shader); report Docs/Recovery/New_City/WP6c_Trees.md. Scenes need dressing+combine rerun to show them; NewCityCharacterSetup.SaveNature must keep M_Foliage before any rerun.
