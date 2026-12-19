# WP6: characters, police horse, street vegetation

Status, 12 Dec 2026: the assets are exported from headless Blender 5.3.1, imported and checked in the open
Unity 6000.0.80f1 editor by an editor script (see **Unity setup** below), with prefabs and Animator Controllers built.
Nothing has been checked on an Android or iOS device. Nothing is placed in scenes; the framework session places the
prefabs. Nothing is committed.

## Sources (all CC0, logged in `Asset_Sources.md`)

| Pack | Used for |
| --- | --- |
| Quaternius Universal Base Characters | male and female bodies, hair, beard |
| Quaternius Universal Animation Library 1 and 2 | all humanoid clips |
| Quaternius Farm Animals Animated | horse mesh and clips |
| Quaternius Stylized Nature MegaKit | tree shapes (leaf-card positions) |

- Raw downloads are in `D:/HooliganAssets/raw/quaternius/<pack>/`.
- Mixamo was not used: a download through the developer's account needs the developer's own approval in chat. It stays an option for the gaps below.

## Build scripts (`Tools/Blender/NewCity/characters/`)

Run each with `blender -b --factory-startup --python <script>`.

| Script | What it builds |
| --- | --- |
| `characters.py [Look ...]` | the 11 looks |
| `anims.py` | the clip library |
| `horse.py` | the police horse |
| `nature.py [Name ...]` | trees, bushes and planters |
| `review.py -- --shots looks,lods,clips,horse,nature,game_day,game_dusk` | the review renders |

Shared helpers are in `clib.py`.

## Rig and import

- **Skeleton.** The Quaternius skeleton uses Unreal-mannequin bone names: `root`, `pelvis`, `spine_01..03`, `neck_01`, `Head`, `clavicle/upperarm/lowerarm/hand_l|r`, fingers, `thigh/calf/foot/ball_l|r`.
- **Bone count.** The 12 `*_leaf` end bones are removed, which leaves **53 bones**, under the 60-bone mobile rule. They had no deform weights.
- **Rest pose.** T-pose. The characters and the clip rig share the rest pose to within 2°.
- **Skin weights.** At most 4 per vertex, normalised.
- **Import settings.** Each FBX gets its own ModelImporter `.meta`. A rewritten `.meta` keeps its GUID.

  | FBX | Import type |
  | --- | --- |
  | Characters | Humanoid (`animationType 3`), avatar auto-generated |
  | Horse | Generic (`animationType 2`) |
  | Clips | Optimal animation compression (`animationCompression 3`), rotation/position/scale error 0.5 |

  Unity now owns these settings: `NewCityCharacterSetup` re-applies them on every build (see **Unity setup**).
- **Avatar.** The Humanoid avatar is generated from the T-pose. Fingers are mapped by name, if Unity finds them.
- **Optimize Game Objects.** On for the 11 looks and the horse. No bone transforms are created in the scene; the shield and baton are skinned into the mesh, and the horse exposes only `Point_RiderSeat`.

## Character looks (`Assets/NewCity/Art/Characters/<Name>.fbx`)

Each file has an armature `<Name>` and skinned meshes `<Name>_LOD0/1/2`. Every LOD uses one material, `M_Character`, which is `Materials/M_Character.mat`: the shared city shader with vertex tint and AO, and no textures.

Colours are per-face vertex colours. The body is cut along colour borders before decimation, so the edges stay clean.

| Look | Description | LOD0 / LOD1 / LOD2 tris |
| --- | --- | --- |
| Fan_Home_A | red shirt, striped scarf | 6257 / 2276 / 746 |
| Fan_Home_B | white shirt with red trim | 6788 / 2483 / 812 |
| Fan_Home_C | dark jacket, beard | 6820 / 2513 / 820 |
| Fan_Home_F | female, red shirt | 6996 / 2614 / 852 |
| Fan_Rival_A | blue | 6257 / 2276 / 746 |
| Fan_Rival_B | dark, blue scarf | 6820 / 2513 / 820 |
| Police_Patrol | hi-vis, peaked cap with chequered band | 6592 / 2425 / 829 |
| Police_Patrol_F | female patrol | 7506 / 2839 / 959 |
| Police_Riot | navy, hi-vis vest, visor helmet, pads, shield, baton | 6204 / 2301 / 801 |
| Police_Mounted | hi-vis, riding helmet, boots, gloves | 6096 / 2200 / 741 |
| Steward | orange top | 6338 / 2310 / 763 |

- All looks are under the 8k LOD0 budget. Police_Patrol_F was 8107 and is now 7506.
- Accessories are rigid-bound to one bone each: the shield to `lowerarm_l` and the baton to `hand_r`.

## Clips (`Characters/Animations/HM_Anims.fbx`)

- The clips are stored without a skin, at 30 fps. Take names are `HM_Anims|<Clip>`.
- The `.meta` lists them with their loop flags.
- Frame ranges are listed below; ✓ marks a looping clip.

| Group | Clips |
| --- | --- |
| Idles | Idle 0-75 ✓, Idle_Talk 0-88 ✓, Idle_FoldArms 0-75 ✓, Idle_Phone 0-88 ✓, Idle_No 0-75 ✓, Crouch_Idle 0-88 ✓, Sit_Idle 0-50 ✓ |
| Locomotion | Walk 0-40 ✓, Walk_Patrol 0-40 ✓, Run 0-28 ✓, Sprint 0-20 ✓ |
| Crowd | Cheer 0-75, Chant 0-75 ✓, Celebrate 0-30 ✓, Throw 0-40, Push 0-80 ✓ |
| Fighting | Punch_Jab 0-26, Punch_Cross 0-30, Punch_Hook 0-14, Hit_Chest 0-10, Hit_Head 0-13, Hit_Knockback 0-25, Fall 0-72, GetUp 0-46 |
| Police | Baton_Strike 0-13, Baton_Swing 0-46, Shield_Idle 0-75 ✓, Shield_Bash 0-25, Shield_Charge 0-33, Point 0-15, Arrest_Kneel 0-156 ✓, Interact 0-60 |
| Mounted | Ride_Idle 0-30 ✓ (custom pose built from Sit_Idle) |

## Police horse (`Characters/Police_Horse.fbx`)

- **Mesh.** Generic rig at real scale: withers about 1.6 m, length 3.9 m. The coat is bay.
- **Tack.** Hi-vis saddle cloth with a reflective band, a leather saddle, and hi-vis leg bands.
- **Polygon count.** The source is 690 tris. It is subdivided twice and then decimated to keep the silhouette smooth:

  | LOD0 | LOD1 | LOD2 |
  | --- | --- | --- |
  | 5526 | 1880 | 710 |

- **Clips.** Horse_Idle ✓, Horse_WalkSlow ✓, Horse_Walk ✓, Horse_Gallop ✓, Horse_Jump. The source clips are 24 fps.
- **Rider attachment.**
  Use the prefab `Prefabs/Characters/Police_Horse_Mounted.prefab`: the horse with `Police_Mounted` already parented to the
  exposed `Point_RiderSeat` transform (bone-parented to `Torso`), at world scale 1, facing the horse's forward, on
  `AC_Rider` (`Ride_Idle`). The rider follows the horse's gait; `unity_looks_close.png` shows it in Unity.
- **Facing.** The rig sits under a `Police_Horse_Pivot` empty turned 180°, so the horse faces +Z like every other
  character. The importer keeps the hierarchy (Preserve Hierarchy) so the turn is not collapsed into the prefab root.
  The Blender review renders (`horse_mounted.png`) were made before this turn.

## Vegetation (`Assets/NewCity/Art/Models/Nature/<Name>.fbx`)

These are static meshes, with `_LOD0/1/2` children under a root empty, following the WP5 conventions. The FBX slots use city library names (`M_Grass` leaves, `M_Concrete` bark and planters, `M_Wood_Paint`, `M_Sand` soil), so the WP3/WP5 postprocessor remaps them by name.

In Unity the library `M_Grass` and `M_Concrete` render the leaf clumps as glossy grey stone. So the **prefabs** override
leaves and bark with `M_Character`: the matte vertex-colour shader the characters use, which shows the painted greens
and browns. Planter boxes and soil keep the textured library materials. The planters were exporting with a single
material (Blender `materials.clear()` reset every face to slot 0); `nature.py` is fixed and they now carry 3 materials.

| Asset | LOD0 / LOD1 / LOD2 tris |
| --- | --- |
| Tree_Street_Plane (10.5 m) | 1468 / 628 / 90 |
| Tree_Street_Lime (9 m) | 1288 / 628 / 90 |
| Tree_Street_Tall (12 m) | 1468 / 628 / 90 |
| Tree_Young (5.5 m) | 838 / 452 / 70 |
| Bush_Round | 320 / 160 / 20 |
| Hedge_Block | 108 / 48 / 12 |
| Planter_Tree | 488 / 140 / 92 |
| Planter_Bush | 540 / 140 / 100 |

The leaves are solid clumps placed at clustered leaf-card centres. They have no alpha test, which avoids mobile overdraw. The trunks and limbs are rebuilt as clean tapered cylinders, because decimating the downloaded bark shredded it.

## Review renders (`Artifacts/NewCity/Art/characters/`)

| Render | Shows |
| --- | --- |
| `looks_close.png` | every look in its own slot, LOD0 |
| `looks_lods.png` | LOD0, LOD1 and LOD2 side by side |
| `clips_sheet.png` | every clip |
| `horse_mounted.png` | the mounted officer on Idle, Walk and Gallop, plus horse LOD1/2 |
| `nature_close.png` | the vegetation set |
| `game_day.png`, `game_dusk.png` | the game camera (50° pitch, 35° FOV, 60 m) on a matchday street: home crowd, rival crowd, riot shield line behind barriers, patrol officers, mounted officer, stewards, van and trees |

## Honest comparison with police_ref_1..6

**Matches the references**
- Red home crowds against blue/dark rivals read at game distance.
- Black riot lines with shields, and hi-vis officers on bay horses, are present.
- Orange stewards and trees along the pavements are present.

**Weaker than the references**
- The bodies come from a skin-tight "superhero" base. Clothes are painted on, with no silhouettes for jackets, trousers or shoes.
- The feet read as white socks or trainers rather than shoes.
- The references show patrol officers in dark uniform with a hi-vis vest. Ours wear full hi-vis sleeves. This is brighter and easier to read, but not the same; it is a one-line palette change in `characters.py` if the client wants it.
- Faces are plain.

**Missing**
- Flags, banners and flares carried by the crowd.
- K9 dogs, a water cannon and team rings. These are other work packages.

**Lighting**
- The dusk render is very dark because the test scene has no street lamps. The real scene has them (WP3/WP5).

## Unity setup (12 Dec 2026, editor check, no scene edits)

Editor script `Assets/Scripts/Editor/NewCity/NewCityCharacterSetup.cs`. It is driven like the other new-city bridges:
write one command into `.utmp/wp6-command.txt`; the report goes to `Artifacts/NewCity/wp6-unity-check.txt`.

| Command | Does |
| --- | --- |
| `wp6-check` | report only |
| `wp6-import` | applies the import settings, then reports |
| `wp6-build` | import settings, Animator Controllers, prefabs, then reports |
| `wp6-capture` | renders the prefabs, posed by their controllers, in a preview scene |

Menu item: Hooligan > New City > WP6 Characters. Prefabs are built in a preview scene; no open scene is touched.

**Result: `RESULT PASS`** (last run 12 Dec, 13:57). Checked per asset:

| Check | Result |
| --- | --- |
| 11 looks: Humanoid avatar | valid and human, all 11 |
| Materials | exactly 1 (`M_Character`) per renderer |
| Bones | 53 (horse 39), limit 60 |
| LOD0 tris | 6096-7506, budget 8000; LOD1/LOD2 present |
| Animation compression | Optimal (0.5 error) on looks, clips and horse |
| Clips | 33 humanoid clips at 30 fps, all human motion; 5 horse clips at 24 fps; loop flags as in the clip table |
| Controllers | `AC_Fan`, `AC_Police`, `AC_Rider`, `AC_Horse` with no missing motions |
| Horse | Generic avatar valid, `Point_RiderSeat` exposed and found in the prefab, rider on the seat |
| Nature | 8 models with LOD0/1/2, no null materials; colliders 0 on foliage, 1 box on each planter |

**Clip import rules.**
- Every humanoid clip bakes root rotation and height into the pose (based on the original root), so nothing drifts or
  sinks.
- Idles, crowd and in-place actions also bake XZ: no root motion at all. Only Walk, Walk_Patrol, Run, Sprint,
  Hit_Knockback and Shield_Charge keep XZ outside the pose. Every prefab has Apply Root Motion off; the game code moves
  agents.
- The clip rig faces -Z (Blender -Y), so every humanoid clip has a 180° root offset: characters face `transform.forward`.

**Prefabs** (`Assets/NewCity/Art/Prefabs/`): these are prefab variants of the FBX, so a re-export updates them.

| Folder | Prefabs |
| --- | --- |
| `Characters/` | the 11 looks, `Police_Horse`, `Police_Horse_Mounted` |
| `Nature/` | the 8 vegetation models |

Mobile settings on the prefabs, with no visible change at game distance:
- **Animator.** Culling Mode `Cull Completely` (nothing evaluated off screen), Apply Root Motion off.
- **Skinned renderers.** Update When Offscreen off, motion vectors off, reflection probes off, light probes blended.
- **LOD2.** Casts no shadow and skins with 2 bones.
- **LODGroup on each prefab root, sized from the object.** At the game camera (60 m, 35° FOV) a character shows LOD1
  (about 2.3k tris, about 5% of screen height). LOD0 is used from about 38 m in, LOD2 from about 150 m, and the
  character is culled past about 360 m. Characters use 0.076/0.020/0.008. Trees and the horse scale with their size, so
  a hedge or bush is never culled at the game camera; the WP3 default cull of 0.03 would have hidden them.
- **Nature.** Batching Static and Occludee Static; no motion vectors.
- **Project settings.** GPU skinning is already on (`meshDeformation` GPU, batched). The Mobile quality level limits
  skinning to 2 weights per vertex.

**Controllers** (`Assets/NewCity/Art/Characters/Controllers/`):
- **Shared parameters.** `CycleOffset` (0..1) and `AnimSpeed` (default 1) let a crowd spawner desync instances.
- **`AC_Fan`.**
  - `Speed` drives a blend: idles below walking speed, then Walk at 1.4, Run at 3.5, Sprint at 6 m/s.
  - `IdleStyle` 0-6 picks Idle, Idle_Talk, Idle_FoldArms, Idle_Phone, Idle_No, Crouch_Idle or Sit_Idle.
  - Bools `Chanting` and `Pushing`.
  - Triggers Cheer, Celebrate, Throw, Punch_Jab/Cross/Hook, Hit_Chest/Head/Knockback, Point.
  - Trigger `Fall` (stays down) then `GetUp`.
- **`AC_Police`** (patrol, riot, steward).
  - `Speed` blend with Walk_Patrol; `IdleStyle` 0-3.
  - Bool `Shield` gives the Shield_Idle stance, with triggers Shield_Bash and Shield_Charge.
  - Bools `Arresting` (Arrest_Kneel) and `Pushing`.
  - Triggers Baton_Strike, Baton_Swing, Point, Interact, the hits and Punch_Jab.
  - `Fall` / `GetUp`.
- **`AC_Rider`.** Ride_Idle, plus a Point trigger.
- **`AC_Horse`.** `Speed` blend: Idle 0, WalkSlow 0.8, Walk 1.7, Gallop 6; trigger `Horse_Jump`.

Controllers are rebuilt in place, so their GUIDs stay stable across builds.

**Unity renders** (`Artifacts/NewCity/Art/characters/`), made in a preview scene with a sun and fill light on
`M_Pavement`:

| Render | Shows |
| --- | --- |
| `unity_looks_close.png` | every look in its own slot, posed by its controller |
| `unity_set_wide.png` | the lineup, both horses and the vegetation |
| `unity_game_camera.png` | the same set from the game camera |

`unity_capture_log.txt` gives each controller's state and the body facing.

**Found and fixed by this check**
- Everything faced -Z (backwards in Unity). Fixed by the 180° humanoid clip offset and the horse pivot.
- The mounted rider was invisible: the seat sits on a scaled bone, so the rider shrank. It is now placed at world scale 1.
- Planter material slots. Fixed in `nature.py` and re-exported.
- Leaves and bark looked like glossy grey stone with the library materials. The prefabs now use `M_Character`.
- Controller GUIDs changed on rebuild, which left prefabs without a controller once. They are now rebuilt in place.

Not checked: Play mode with game code driving `Speed` and the triggers; the prefabs inside the real A1-A4 scenes and
their lighting; frame time on a device.

## Gaps and next steps

- No Android or iOS device check yet. Frame time, skinning cost and the LOD switch distances need a device run with a
  full matchday crowd.
- The framework session places the prefabs and drives the controller parameters from game code.
- No true arrest or cuffing pair. `Arrest_Kneel` (officer) plus `Fall` (suspect) is the stand-in. Mixamo "Arrest"/"Handcuff" clips would fill this, with the developer's approval.
- `Ride_Idle` is a static seated pose. The rider does not bob with the gallop; a small additive bob in Unity, or a Mixamo riding clip, would fix this.
- Horse clips are 24 fps, not 30.
- Removing the leaf bones does not change how the hands look, since those bones had no weights. The fingers are still animated by the clips.

> **18 Dec 2026:** the street trees, bushes, hedges and planters were rebuilt as leaf-card crowns with one `M_Foliage` atlas material (WP6c). `nature.py` is superseded by `Tools/Blender/NewCity/trees/`. See `WP6c_Trees.md`.
