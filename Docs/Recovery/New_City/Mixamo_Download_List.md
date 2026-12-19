# Mixamo download list (developer downloads in their own Chrome, 19 Dec)

The developer downloads these from mixamo.com with their own Adobe login. Claude does the rest: Blender reskin, team
kits, mobile LODs and Unity import. Sources: WP6b brief (characters) and WP10_Police_Mode_Design.md section 8 (clips).

## Characters, into `D:\Tools\Mixamo_Downloads\WP6b\`

The download settings are FBX for Unity (.fbx), T-pose, With Skin.

| Mixamo name | Becomes |
|---|---|
| Remy | home fan (T-shirt) |
| Brian | home fan (jeans) |
| Josh | older fan / rival |
| Megan | female fan |
| Swat Guy | police and riot base |

## Animations, into `D:\Tools\Mixamo_Downloads\WP6b\Anims\`

The download settings are FBX for Unity (.fbx), **Without Skin**, 30 fps, and **In Place** ticked where the option
exists. Any character can be selected while downloading: Unity retargets every clip through the Humanoid avatar.

| Search term | Used for |
|---|---|
| Looking Around | patrol end (O3) |
| Talking | TALK (O5) |
| Waving | escort (O7) |
| Shoving | separate fighters (O9) |
| Entering Car | officers into vans (O16) |
| Exiting Car | officers out of vans (O16) |
| Picking Up | lift a barrier (O17) |
| Carrying | carry a barrier (O18) |
| Putting Down | set a barrier (O19) |
| Sword And Shield Walk | riot shield walk (O22) |
| Injured Walk | retreat (O26) |
| Injured Idle | debrief (O26) |
| Kneeling | treat a colleague (O27) |
| Tackle | foot chase (O28) |
| Writing | custody desk (O31) |
| Salute | debrief (O32) |
| Drinking | pub fans (S1) |
| Taunt | taunt the line (S4) |
| Pulling | drag a barrier (S6) |
| Dismissing Gesture | calm down and leave (S13) |
| Running Look Back | flee (S14) |
| Surrender | hands up to a dog (S15) |
| Walking Backwards | step back from a horse (S16) |
| Horse Riding | rider on the horse (H2), only if it exists |

Missing names are fine: skip them, and the design's Blender fallbacks are used instead. The paired arrest chain
(O10-O15 / S7-S12) is built in Blender and does not come from Mixamo.
