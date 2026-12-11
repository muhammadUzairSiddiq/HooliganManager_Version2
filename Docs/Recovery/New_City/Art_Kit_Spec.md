# New city: art kit specification (shared contract for every art session)

Read with `City_Layout_Design.md` (areas, camera, budgets) and `../M3_Art_Direction.md` (look).
Target look: the client's references, polished stylized-realistic, warm English town. Not flat
low-poly, not photoreal. Bevelled edges, real depth on windows and doors, rich trim, believable
wear, consistent scale.

## Folders

| What | Where |
| --- | --- |
| Blender scripts (headless, re-runnable) | `Tools/Blender/NewCity/<kit>/build_<kit>.py` |
| Blender source files (optional) | `D:/HooliganAssets/blend/<kit>/` (outside git) |
| Raw downloads (zips, 4k/8k originals) | `D:/HooliganAssets/raw/<source>/` (outside git) |
| Exported models | `Assets/NewCity/Art/Models/<Kit>/` (FBX) |
| Processed textures (max 2048, power of two) | `Assets/NewCity/Art/Textures/<Set>/` |
| Unity materials | `Assets/NewCity/Art/Materials/` |
| Prefabs | `Assets/NewCity/Art/Prefabs/<Kit>/` |
| Preview renders for review | `Artifacts/NewCity/Art/<kit>/*.png` |

Raw downloads never go into `Assets/` or git. Only processed files used by the game do.

## Units, grid, pivots

- 1 Blender unit = 1 m. Export FBX with "Apply Transform", -Z forward, Y up; Unity scale 1.
- Building modules sit on a **1 m grid**; storey height **3.0 m**; ground floor shop storey
  **3.6 m**; pavement kerb height 0.15 m.
- Terrace house module widths: 5 m (standard), 6 m (wide), 4 m (narrow). Depth 9 m.
- Pivot at the **front-left bottom corner at pavement level**, facade facing **-Z in Unity**
  (+Y in Blender before export). Modules snap side by side along +X.
- Props: pivot at the bottom centre.

## Materials (names are the contract)

FBX material slots use exactly these names. The Unity import remaps by name to
`Assets/NewCity/Art/Materials/<name>.mat`, so a model never carries its own textures.
URP/Lit, one shared material per surface type, trim-sheet UVs where possible.

| Name | Surface | Texture source |
| --- | --- | --- |
| `M_Brick_Red` | Victorian red brick | Poly Haven / ambientCG brick |
| `M_Brick_Brown` | darker brown brick | same, tinted |
| `M_Brick_Painted` | painted brick / render (cream, blue, green via vertex colour) | ambientCG plaster |
| `M_Stone_Trim` | sills, lintels, cornices, quoins | ambientCG stone |
| `M_Roof_Slate` | slate roof | ambientCG roofing tiles |
| `M_Roof_Flat` | flat felt/gravel roof | ambientCG |
| `M_Window_Glass` | glass, slight reflection, warm interior tint at dusk (emission mask) | own |
| `M_Wood_Paint` | window frames, doors, shopfronts (colour by vertex colour) | ambientCG painted wood |
| `M_Metal_Dark` | railings, drainpipes, lamp posts, barriers base | ambientCG metal |
| `M_Metal_Galvanised` | crowd barriers, fences | ambientCG |
| `M_Concrete` | stadium, station platforms, kerbs | ambientCG |
| `M_Asphalt` | roads (markings as decals/mesh strips) | Poly Haven asphalt |
| `M_Pavement` | paving slabs | ambientCG paving |
| `M_Cobble` | Old Town, market cross | ambientCG cobblestone |
| `M_Grass` | verges, pitch surround | ambientCG grass |
| `M_Sand` | beach | ambientCG sand |
| `M_Fabric_Awning` | shop awnings, umbrellas (colour by vertex colour) | ambientCG fabric |
| `M_Signage` | sign boards (text added in Unity with TextMeshPro) | own |
| `M_Livery_Police` | Battenburg yellow/blue livery atlas | own (Blender-painted) |
| `M_Emissive_Lights` | street lamps, floodlights, blue lights | own |

Colour variety comes from **vertex colour tint** on shared materials, not extra materials.

## Geometry quality bar

- Windows: recessed 0.12-0.2 m, frame + sash bars + sill + lintel as geometry on LOD0.
- Doors: recessed with step, fanlight, frame.
- Roofs: ridge, chimneys with pots, gutters, fascia; bay windows on some terrace variants.
- Edges: 1-2 cm bevel on corners visible from the camera (weighted normals).
- Shopfronts: fascia board for the sign, stall riser, large glazing with mullions, awning.
- Wear: dirt and edge wear through the texture sets and vertex AO, not extra materials.

## Budgets (triangles)

| Asset | LOD0 | LOD1 | LOD2 |
| --- | --- | --- | --- |
| Terrace module (one house) | 3,000 | 1,000 | 250 |
| Corner / pub building | 8,000 | 2,500 | 600 |
| Stadium stand bay | 8,000 | 2,500 | 800 |
| Vehicle | 6,000 | 2,000 | 500 |
| Street prop (lamp, bin, bench) | 600 | 200 | cull |
| Crowd barrier section | 300 | 100 | cull |

LOD screen sizes in Unity: 0.35 / 0.12 / 0.03. Generate LODs in Blender (decimate + manual
cleanup) and export as `<Name>_LOD0/1/2` children so Unity builds the LOD Group.

## Texture rules

- Max 2048; most sets 1024. ASTC 6x6 on Android/iOS. Mipmaps on.
- Packed mask map (metallic R, AO G, detail mask B, smoothness A) for URP/Lit.
- Normal maps from the CC0 sets; no displacement in game.
- Every source file listed in `Asset_Sources.md` with URL and licence.

## Review

Each kit ships preview renders from the game camera (50 degree pitch, 35 degree FOV, 60 m)
and a close 3/4 view, in `Artifacts/NewCity/Art/<kit>/`. A kit is "done" only when the renders
are compared against `December_09_References/police_ref_1,3,4` and the main menu image.
