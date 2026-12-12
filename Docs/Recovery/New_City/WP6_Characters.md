# WP6: characters, police horse, street vegetation

Status, 12 Dec 2026: the assets are exported from headless Blender 5.3.1 and reviewed in Blender renders only.
Nothing has been checked in Unity or on a device. Nothing is placed in scenes; the framework session places them.
Nothing is committed.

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

  None of these import settings have been checked in Unity.
- **Avatar.** The Humanoid avatar is generated from the T-pose. Fingers are mapped by name, if Unity finds them.
- **Optimize Game Objects.** Left off, because riders and props attach to bones (`Point_RiderSeat`, hand bones). Turn it on per prefab once attachments use exposed transforms.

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
  1. Instantiate `Police_Mounted`.
  2. Parent its root to the `Point_RiderSeat` child of the horse, which is bone-parented to `Torso`.
  3. Set its local position and rotation to zero.
  4. Play `Ride_Idle`.

  The rider then follows the horse's gait. `horse_mounted.png` shows this.

## Vegetation (`Assets/NewCity/Art/Models/Nature/<Name>.fbx`)

These are static meshes, with `_LOD0/1/2` children under a root empty, following the WP5 conventions. Materials come from the city library (`M_Grass` leaves, `M_Concrete` bark and planters, `M_Wood_Paint`, `M_Sand` soil), so the WP3/WP5 postprocessor remaps them by name.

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

## Gaps and next steps

- No Unity import check yet: Humanoid avatar mapping, clip import, `M_Character` remap, horse and rider attachment, compression.
- No Android or iOS device check yet.
- No true arrest or cuffing pair. `Arrest_Kneel` (officer) plus `Fall` (suspect) is the stand-in. Mixamo "Arrest"/"Handcuff" clips would fill this, with the developer's approval.
- `Ride_Idle` is a static seated pose. The rider does not bob with the gallop; a small additive bob in Unity, or a Mixamo riding clip, would fix this.
- Horse clips are 24 fps, not 30.
- Removing the leaf bones does not change how the hands look, since those bones had no weights. The fingers are still animated by the clips.
