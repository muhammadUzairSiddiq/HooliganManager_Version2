# WP6c: ref-quality street trees, hedges and planters (15-18 Dec 2026)

The manager session asked for a ref-quality tree set to replace the cartoony low-poly trees, with these requirements:
- lush rounded broadleaf street trees in 3 sizes, plus small park trees and hedges;
- CC0 sources or own work;
- LOD0 at most 2.5k triangles, LOD1 about 800, LOD2 a billboard;
- one atlas material of at most 1024 px, alpha cutout, with wind-ready vertex colours;
- the same prefab names, so the scenes pick the trees up.

All evidence comes from **editor batch checks in an isolated Unity project** (Unity 6000.0.80f1, URP 17.0.4, using the
project's High RP asset and `Volume_Day`). **There is no Android/iOS device claim.** No save data was read or written.

## What changed

| | Before (WP6, `characters/nature.py`) | Now (WP6c, `trees/`) |
| --- | --- | --- |
| Crown | 4-16 solid faceted icospheres placed from Quaternius leaf cards, flat green | 13-27 overlapping leaf puffs made of alpha cards with modelled leaves, over a dark leafy core |
| Material | `M_Character` (vertex colour, opaque) | **`M_Foliage`**: one 1024 px atlas, alpha cutout with alpha-to-coverage, new `HooliganCity/Foliage` shader |
| Shading | flat facets | volume normals (puff + crown), vertex AO that darkens the gaps between puffs and the crown underside, light wrap, translucency, soft canopy self-shadow |
| Wind | none | vertex colours carry it (see below); a gentle world-space sway is on by default and safe with static batching and NewCityCombine |
| Sizes | 10.5 / 9 / 12 / 5.5 m tall | **8.8 / 7.4 / 10.4 / 4.9 m**, to match the refs (crown about eaves height of a 2-storey terrace) and keep the streets readable from the RTS camera |

Prefab names, FBX names, GUIDs and node names (`<Name>`, `<Name>_LOD0/1/2`) are unchanged.

## Files

| Path | What |
| --- | --- |
| `Tools/Blender/NewCity/trees/atlas.py` | Builds the atlas. Every leaf is modelled and rendered in Blender: lobed "plane" leaves, oval "lime" leaves, a whole-clump sprite for LOD2, a dense leaf wall for hedges and crown cores, and bark. Colour is bled past the leaf edges, so the mips have no dark fringe. |
| `Tools/Blender/NewCity/trees/trees.py` | Builds the 8 FBX: `-- <out folder>` (normally `Assets/NewCity/Art/Models/Nature`). Writes `Artifacts/NewCity/Art/trees/tri_report.json`. |
| `Tools/Blender/NewCity/trees/sheet.py` | Builds the review sheet and prints the green tones of ref 1 against the renders. |
| `Tools/Blender/NewCity/trees/HCVerifyTrees.cs.txt` | A copy of the isolated Unity check, which also sets the atlas importer, creates `M_Foliage` and edits the prefabs in place. |
| `Assets/NewCity/Art/Foliage/T_Foliage_Atlas.png` | 1024 x 1024 RGBA, sRGB. Alpha comes from the input and coverage is preserved in the mips (reference 0.4). Clamp, trilinear, ASTC 6x6 on Android/iOS. It sits outside `Textures/` on purpose: the texture postprocessor there sets alpha to None. |
| `Assets/NewCity/Art/Shaders/HC_Foliage.shader`, `HC_FoliagePass.hlsl` | `HooliganCity/Foliage` shader. Passes: forward (main and additional lights including Forward+, shadows, fog), shadow caster, depth, depth-normals. Cull off, SRP Batcher compatible, instancing. |
| `Assets/NewCity/Art/Materials/M_Foliage.mat` | The only foliage material. Base colour (0.76, 0.88, 0.92) and wrap 0.15 were tuned against ref 1. |
| `Assets/NewCity/Art/Models/Nature/*.fbx` | 8 models, replaced in place (the existing `.meta` files are kept). |
| `Assets/NewCity/Art/Prefabs/Nature/*.prefab` | 8 prefabs, edited in place: `M_Foliage` (and the library box materials on planters), one LODGroup, LOD2 casts no shadow, and planter colliders resized. |

### Vertex colour (raw bytes, wind-ready)

| Channel | Meaning |
| --- | --- |
| R | sway weight: 0 at the ground, 1 at the crown top (bark included, so trunks bend with the crown) |
| G | leaf flutter per card corner (0 on bark and planters) |
| B | tint: 0.5 is neutral; lower is deeper green and higher is yellower. It varies per puff and with height. `_TintSpread` sets the range. |
| A | ambient occlusion. It multiplies ambient light and most of the direct light. |

The shader reads wind from world position, so it needs no object pivot. Its settings are `_WindStrength` (0.12 m at the crown
top), `_WindFlutter` (0.02 m) and `_WindSpeed`. Set them to 0 to freeze the trees.

## Triangles (LOD0 / LOD1 / LOD2)

| Prefab | Height | Triangles | Budget |
| --- | --- | --- | --- |
| Tree_Street_Plane (large) | 8.8 m | 2086 / 770 / 148 | 2500 / ~800 / billboard |
| Tree_Street_Lime (medium) | 7.4 m | 1922 / 688 / 136 | same |
| Tree_Street_Tall (tall) | 10.4 m | 2126 / 764 / 148 | same |
| Tree_Young (small park tree) | 4.9 m | 1388 / 514 / 100 | same |
| Bush_Round | 1.2 m | 336 / 150 / 62 | 900 / 400 / 150 |
| Hedge_Block (2 x 0.8 x 1 m, tiles along X) | 1.0 m | 172 / 70 / 10 | same |
| Planter_Tree | 3.7 m | 362 / 196 / 72 | same |
| Planter_Bush | 1.2 m | 396 / 222 / 124 | same |

### Why LOD2 is clump billboards, not one card

`NewCityCombine` merges each dressed area into 64 m cells. Those cells start at the pieces' LOD1 and switch to LOD2 at the
pieces' median distance x 0.2, so **some cells already show LOD2 at the normal RTS zoom**, seen from 35-50 degrees above.
The combine step also reuses LOD2 as an **opaque** shadow proxy. A single upright billboard would look like a flat sheet
from above and would cast a square shadow.

LOD2 is therefore 13-20 clump sprites cut to octagons, leaning back towards the camera, over a low dark core. It is still
only 100-150 triangles, a cheap round silhouette, with a round shadow when it is drawn opaque.

## Isolated Unity import check

Script: `HCVerifyTrees.Run`, run in batch mode in a separate copy of the project. Output:
`Artifacts/NewCity/Art/trees/unity_import_check.txt`.

**Result: 0 problems.** Every check passed for each of the 8 prefabs:
- the shader compiles;
- one LODGroup with 3 LODs, whose transitions follow the `EnsureLods` size rule;
- triangles within budget;
- only `M_Foliage` on the trees (plus the library box materials on the planters);
- vertex colours present (R 0-255, A down to about 1);
- nothing below the ground;
- colliders only on the two planters.

The merge step was also run, because that is how the trees reach the game. The real `NewCityCombine.Run` merged a test
street of terraces, 22 street trees, park trees, hedges, bushes and planters:
- result: 171 renderers / 57 LODGroups became 12 cell meshes, with `M_Foliage` kept as its own submesh in every cell LOD;
- `unity_combined_game.png` shows the merged street at the game camera;
- `unity_combined_lod2.png` forces every cell to LOD2: the crowns stay round and lush from above, and the opaque shadow
  proxy casts round shadows.

Renders, at 1672 x 941 under the Day preset values:
- `unity_street_game.png`: the game camera;
- `unity_street_mid.png`;
- `unity_close.png`;
- `unity_lods.png`: LOD0 / LOD1 / LOD2 rows.

The atlas cut-out is shown in `atlas_preview.png`.

## Look against ref 1

`review_sheet.png`, left to right and top to bottom:
1. a crop of `police_ref_1`;
2. our street at the game camera (50 degrees, 35 FOV, 60 m);
3. the old trees (A3 capture, 12 Dec);
4. a mid-zoom view;
5. a close view;
6. LOD0 / LOD1 / LOD2 rows of all 8 pieces.

Green tones (percentiles 10/30/50/70/90 of green pixels, sRGB):

| | 10% | 30% | 50% | 70% | 90% |
| --- | --- | --- | --- | --- | --- |
| ref 1 trees | 12,23,5 | 35,53,15 | 60,82,32 | 92,114,38 | 125,147,52 |
| ours, game camera | 39,51,21 | 56,75,28 | 71,95,25 | 90,114,30 | 109,133,38 |

The mid-tones and highlights match. Our deepest shadows are lighter than the painted ref, because the game's own
ambient and shadow strength lift them. More contrast belongs to the scene grade, not the tree.

## Not done / follow-ups

1. **The scenes keep their old baked trees until the areas are rebuilt.** The dressed scenes hold trees merged into
   `Assets/NewCity/Dressing/Combined/<scene>.asset`, so the new prefabs show only after re-running the dressing and
   combine step for each area. That is city-framework's job; the main editor was not driven by this work (it was found running from 20:06 on 18 Dec, after the files were staged; the install was one copy of all files).
2. **`NewCityCharacterSetup.SaveNature` must not be re-run as it is.** It replaces every Nature material with
   `M_Character` (`allFlat`), which would turn the new crowns into opaque squares. The fix is one line: keep `M_Foliage`
   when assigning materials, for example `allFlat && m.name != "M_Foliage" ? flat : m`. That file belongs to another
   session, so I left it unchanged.
3. `NewCityCombine` picks its shadow material from the first renderer it meets (a building in practice). If a tree ever
   comes first, every shadow proxy in the cell would use `M_Foliage` and clip. Choosing the shadow material explicitly
   would make this robust.
4. `characters/nature.py` is superseded: running it would overwrite the new FBX with the old blobs.
5. Not checked: Android/iOS performance of alpha-to-coverage and overdraw, and the Matchday Dusk preset (the shader
   takes additional lights and fog, but no dusk capture was made).
