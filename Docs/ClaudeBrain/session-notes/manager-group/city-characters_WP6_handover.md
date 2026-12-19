# WP6 hand-over (characters, horse, vegetation), 12 Dec 2026

The full write-up is in `Docs/Recovery/New_City/WP6_Characters.md`. Nothing is committed and no scenes were edited.

## Delivered

- **Characters.** `Assets/NewCity/Art/Characters/` has 11 looks: 4 home fans, 2 rivals, patrol, female patrol, riot, mounted, steward.
  - LOD0 is 6.1k to 7.5k tris; each look has 3 LODs.
  - Each uses one material, `Materials/M_Character.mat`, with vertex colours.
  - The rig has 53 bones and imports as Humanoid through its `.meta`.
- **Clips.** `Animations/HM_Anims.fbx` holds 33 clips at 30 fps, with loop flags and Optimal compression set in its `.meta`.
- **Horse.** `Police_Horse.fbx` is a Generic rig: LOD0 5.5k, LOD1 1.9k, LOD2 0.7k tris.
  - Clips: Idle, WalkSlow, Walk, Gallop, Jump.
  - Mount the rider by parenting the `Police_Mounted` root to `Point_RiderSeat` at zero local transform and playing `Ride_Idle`.
- **Vegetation.** `Assets/NewCity/Art/Models/Nature/` has 4 street trees, a bush, a hedge and 2 planters.
  - They use library material names (M_Grass, M_Concrete, M_Wood_Paint, M_Sand), so the WP5 postprocessor remaps them.
  - These FBX have no hand-written `.meta`.
- **Renders.** `Artifacts/NewCity/Art/characters/`: looks_close, looks_lods, clips_sheet, horse_mounted, nature_close, game_day, game_dusk.

## For the framework session

- On its next refresh Unity imports about 21 FBX, including the 15 MB clip FBX.
- Check the following:
  - the Humanoid avatar is valid on one character and on HM_Anims;
  - `M_Character` is remapped and not duplicated;
  - the horse clips loop;
  - the rider seat lines up.
- Keep Optimize Game Objects off, or expose `Point_RiderSeat` and `hand_r`, because riders and props attach to bones.

## Open gaps

- No Unity or device checks have been done.
- There is no real arrest/cuff clip pair; the stand-in is Arrest_Kneel with Fall.
- `Ride_Idle` is static.
- The bodies are skin-tight, and the feet read as socks.
- Patrol officers wear full hi-vis, while the references show a dark uniform with a hi-vis vest.
- Mixamo is optional and needs the developer's own approval.

## Unity setup (12 Dec, 13:57): RESULT PASS in the open editor

- Prefabs to place (no scene was edited):
  - `Assets/NewCity/Art/Prefabs/Characters/`: 11 looks, `Police_Horse`, `Police_Horse_Mounted` (rider already seated).
  - `Assets/NewCity/Art/Prefabs/Nature/`: 8 vegetation models.
- Controllers in `Assets/NewCity/Art/Characters/Controllers/`: `AC_Fan`, `AC_Police` (patrol, riot, steward), `AC_Rider`, `AC_Horse`.
  - Drive them with `Speed` (m/s), `IdleStyle`, bools (`Chanting`, `Pushing`, `Shield`, `Arresting`) and triggers named after the clips.
  - For crowds, set `CycleOffset` and `AnimSpeed` per instance.
- Every prefab faces +Z (`transform.forward`) and has Apply Root Motion off; move agents from code.
- Animators use Cull Completely.
- Re-run the setup after any re-export: put `wp6-build` (then `wp6-capture`) in `.utmp/wp6-command.txt`; the report is `Artifacts/NewCity/wp6-unity-check.txt`.
- Full details are in `Docs/Recovery/New_City/WP6_Characters.md`, section "Unity setup".
