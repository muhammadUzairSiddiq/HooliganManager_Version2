# Unused old character assets: deletion list (22 Dec, unity-lane)

**Status: proposal only. Nothing has been deleted.** The developer must say yes to this list first
(GLOBAL_HANDOFF 5.2).

## How it was checked

- GUIDs of every file in each candidate (429 GUIDs, from the `.meta` files).
- A fixed-string grep of all GUIDs over every `*.unity`, `*.prefab`, `*.asset`, `*.controller`,
  `*.overrideController`, `*.mat`, `*.anim`, `*.playable`, `*.mask`, `*.spriteatlas` and `*.lighting` file in `Assets/` and
  `ProjectSettings/`. That gave 628 hits.
- References from inside the same candidate group are ignored. "External refs" below means files outside the group.
- A grep of the C# scripts for path strings (`Resources.Load`, `AssetDatabase` paths).
- Build scenes (`EditorBuildSettings`): Gdpr, Splash, Login, MainMenu, DashboardScene, **Gameplay**, Shop, NewCity_Persistent,
  and NewCity_A1 to A4.
  - Gameplay is still in the build, because Hooligan mode keeps it as the active scene.
- `old-char-scan` (22 Dec, 6000.7): 71 character assets reached from the new city, all of them WP6b, 0 not WP6b.

## Group A: safe to delete now (0 external refs, no runtime path string)

| Asset | Size | External refs | Notes |
|---|---|---|---|
| `Assets/NewCity/Art/Characters/{Fan_Home_A,B,C,F, Fan_Rival_A,B, Police_Patrol, Police_Patrol_F, Police_Riot, Police_Mounted, Steward}.fbx` | 7 MB | 0 | Keep `Police_Horse.fbx` and `Police_Dog.fbx`. |
| `Assets/NewCity/Art/Characters/Materials/` | 5 KB | 0 | Materials of the FBXs above. |
| `Assets/NEW ANIMATIONS & Characters/` (whole folder) | 314 MB | 0 | Gang Guy Olivia 60 MB, local Guy Megan 57, Local Guy James 52, Gang Guy Ninja 51, Gang Guy SHANON 50, Local Guy Remy 27, Swat 5, plus the `Ch38_*` and misc clips. WP6b uses its own copies (`old-char-scan`: 0 non-WP6b). |
| `Assets/Resources/FloreswaCrowd/` | 18 MB | 0 | `StadiumCrowdRenderer` and `StadiumMatchdayActivity` (old city) load `FloreswaCrowd/Poses` at runtime, but both already null-check it. `CityCrowd` never uses it in the new city (19 Dec). Resources folder, so it is in the APK today. |
| `Assets/Resources/M2Presentation/CrewFaces.png` | 2.5 MB | 0 | Old face atlas. The new city uses `NewCityPortraits/CrewFaces` since 22 Dec. `ModernCityHud` still loads it as the old-city fallback, and the HUD hides the image when it is missing. Keep the other `M2Presentation` textures (HUD surfaces). |

Total for Group A is about **340 MB**, about 20 MB of it in Resources and therefore in the APK.

**Editor-only tools that read these paths** have to be deleted together with the assets, or guarded so they skip a missing
folder:

- `MixamoRolePipeline`, `NewCharacterPipeline`, `NewCharacterCrowdBuilder`, `NewCharacterKitBuilder` and
  `NewCharacterChecks`.
- `FloreswaCrowdBuilder`, `CharacterProduction*`, `ClothingTopologyAudit`, `CharacterLegAudit`, `StrideSpeedBaker` and
  `RoleCharacterChecks`.
- `PoliceActionAuthoring` (`Assets/Scripts/Editor/...`).
- `MixamoManager` (PastoralPackage editor).

None of them is in the build. They only need to compile.

## Group B: still reached from the build (needs a code or scene change first, or keep)

| Asset | Size | Reached by | What deleting needs |
|---|---|---|---|
| `Assets/Generated/NewRoleCharacters/` | 59 MB | `Resources/RoleCharacterModels.asset` (Resources, always in the APK). `Data/CharacterPortraitRegistry(.Police).asset` (used by `Gameplay.unity`). `Generated/RoleCharacters/*.asset`. | Old-city runtime code loads `RoleCharacterModels.Current`: `AgentController:167`, `BattleManager:895/1183`, `EnemyController:304`, `PedestrianController:38`. In the new city `AgentController` replaces the body with WP6b. Also remove `Resources/RoleCharacterModels.asset` and clear the old registry entries, then run wp9/wp13/Police A1. **This also drops the old city's characters** (wp9-oldcity would break). |
| `Assets/Floreswa/` | 9.4 MB | `Generated/RoleCharacters/{Civilian,Gang,Police}Characters.prefab` and `Shared.controller` | Delete together with `Assets/Generated/RoleCharacters/` (2.2 MB, no references from scenes or assets). Same old-city caveat. |
| `Assets/Models/Character/` | 11 MB | `Gameplay.unity` and `GameScene.unity` (`CharacterAnimatorController.controller`), `Floreswa/Prefabs/New Animator Controller.controller` | Gameplay is a build scene. Find the object in `Gameplay.unity` that uses `CharacterAnimatorController` and remove it or swap it. GameScene is not in the build. |

## Keep (used by the new city)

- `Assets/NewCity/Art/Characters/Animations/` (15 MB) and `.../Controllers/`: `AC_Fan`, `AC_Police` and `AC_Rider` are used by
  all 19 `WP6b_*` prefabs and by `Police_Horse.prefab`.
- `Assets/NewCity/Art/Characters/WP6b/`, `Police_Horse.fbx` and `Police_Dog.fbx`.

## Producer recommendation

1. **Yes to Group A now.** It saves about 340 MB of project and about 20 MB of APK, with no effect on the new city.
2. **Group B after a decision on the old city.** If the old city is no longer shipped:
   - Remove `RoleCharacterModels`, the old registries and `Models/Character` from `Gameplay.unity`.
   - Then delete Group B (about 82 MB, about 59 MB of it reached through Resources).

After any deletion, run `old-char-scan`, wp9 Home/Matchday/Away and Police A1.
- 22 Dec: developer approved Group A deletion; deleted in commit 85654b45 (411 files, ~340 MB). Group B waits for the old-city decision.
