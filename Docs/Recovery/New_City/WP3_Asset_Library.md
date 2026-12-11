# WP3: CC0 material and asset library (Harbourne)

WP3 side session, 11-12 Dec 2026. Contract: `Art_Kit_Spec.md`. Sources and licences:
`Asset_Sources.md`. This session committed nothing (the manager commits).

## What exists

| Item | Path |
| --- | --- |
| Shader `HooliganCity/Lit` (URP, opaque, SRP Batcher compatible) | `Assets/NewCity/Art/Shaders/HC_Lit.shader` + `HC_LitInput/ForwardPass/MetaPass.hlsl` |
| 20 materials, names exactly as in the spec | `Assets/NewCity/Art/Materials/M_*.mat` |
| 15 texture sets (14 CC0 + 1 own), PNG sources, 1024 or 2048 | `Assets/NewCity/Art/Textures/<Set>/T_<Set>_BaseColor/Normal/Mask.png` |
| Import rules for models and textures | `Assets/Scripts/Editor/NewCity/NewCityAssetPostprocessor.cs` |
| Material builder (menu Hooligan > New City > Rebuild Material Library) | `Assets/Scripts/Editor/NewCity/NewCityMaterialLibrary.cs` |
| Texture pipeline (Blender headless, re-runnable) | `Tools/Blender/NewCity/materials/process_textures.py` |
| Verification scripts (reference copies, not compiled) | `Tools/Blender/NewCity/materials/HCVerifyBatch.cs.txt`, `HCVerifyModels.cs.txt` |
| Placeholder props (Kenney CC0) | `Assets/NewCity/Downloads/Kenney_CityKitRoads/` (9 FBX + colormap) |
| Preview renders | `Artifacts/NewCity/Art/materials/material_library_day.png`, `material_library_dusk.png`, `kit_buildings_import_check.png` |

Re-run order: `blender -b --factory-startup --python process_textures.py -- D:/HooliganAssets/raw
Assets/NewCity/Art/Textures`, then Hooligan > New City > Rebuild Material Library (keeps the GUIDs).

### Shader: why not plain URP/Lit

URP/Lit ignores vertex colour, but the spec asks for colour variety through vertex tint on shared
materials, and the buildings kit relies on it (doors, frames, render, awnings, brick and slate
variation). `HooliganCity/Lit` uses URP's own lighting (`UniversalFragmentPBR`: shadows,
lightmaps, probes/APV, Forward and Forward+, fog, decals, LOD cross-fade) and adds:

- `_VertexTint`: vertex colour RGB x albedo. The sRGB bytes from Blender are converted to linear in the shader.
- `_VertexAO`: vertex colour A x occlusion. The kit bakes 0.32-1 into it.
- `_MaskMap` packed R metallic, G AO, B cavity, A smoothness. `_Metallic` and `_Smoothness` scale it.
- `_EmissionVertexTint`: emission x vertex colour, so one lamp material covers warm lamps, blue lights and floodlights.
- `_EmissionAtlasCells` (glass = 4): panes keep 0-1 UVs, and the shader picks one of 16 interiors
  (warm, cool, TV, dark) per 2.5 m bay x 3 m storey from a world-position hash.
- `_WetResponse` x global `_HC_Wetness` (0..1, `Shader.SetGlobalFloat`): up-facing surfaces go
  darker and glossier, and puddles fill the cavity mask. This is the wet-road look for Matchday Dusk, without SSR.

Passes: UniversalForward, ShadowCaster, DepthOnly, DepthNormals, Meta. There is no GBuffer pass,
because both project renderers are Forward or Forward+. Lightmap bounce ignores vertex tint,
because URP's meta pass gets no vertex colour.

### Conventions (shared with the kit sessions in the side-session notes)

- Tiled materials expect **UV0 in metres**, so tiling = 1 / real size. Glass, signs and livery use 0-1 UVs.
- Vertex tint is on for every building and prop material, where white means no change. It is off for asphalt, cobble, sand, glass and livery.
  A mesh without a colour attribute reads white (seen on D3D11). The importer warns when a
  tinted material sits on a mesh without colours.

### Materials

| Material | Texture set (source) | Size | Real tile | Notes |
| --- | --- | --- | --- | --- |
| M_Brick_Red | Brick_Red (PH brick_wall_09) | 2048 | 2.0 m | 75 mm courses |
| M_Brick_Brown | Brick_Red | 2048 | 2.0 m | BaseColor (0.66, 0.52, 0.46) |
| M_Brick_Painted | Brick_Painted (aCG PaintedPlaster017, greyscale) | 1024 | 2.0 m | Colour from vertex tint |
| M_Stone_Trim | Concrete (aCG Concrete034) | shared | 1.0 m | Warm off-white tint, soft normal |
| M_Roof_Slate | Roof_Slate (PH grey_roof_tiles_02) | 1024 | 1.5 m | Wet 0.5 |
| M_Roof_Flat | Roof_Flat (aCG Gravel022) | 1024 | 2.0 m | Wet 1 |
| M_Window_Glass | Window_Glass (own interior atlas, emission) | 1024 | 0-1 | Dark gloss; `_EmissionColor` 0.35 by day, raise at dusk |
| M_Wood_Paint | Wood_Paint (aCG PaintedWood009C, greyscale) | 1024 | 1.0 m | Colour from vertex tint |
| M_Metal_Dark | Metal_Dark (aCG PaintedMetal004, greyscale) | 1024 | 1.0 m | Near-black paint, metal scratches |
| M_Metal_Galvanised | Metal_Galvanised (aCG Metal032) | 1024 | 1.0 m | Metallic 0.5, dull zinc |
| M_Concrete | Concrete (aCG Concrete034) | 1024 | 2.0 m | Base 0.75, wet 1 |
| M_Asphalt | Asphalt (PH asphalt_pit_lane) | 2048 | 2.0 m | Dark, fine, no cracks; wet 1 |
| M_Pavement | Pavement (PH concrete_tiles_02) | 2048 | 1.8 m | UK flags; wet 1 |
| M_Cobble | Cobble (PH cobblestone_floor_08) | 1024 | 2.0 m | Wet 1 |
| M_Grass | Grass (aCG Grass004) | 1024 | 2.0 m | Wet 0.3 |
| M_Sand | Sand (aCG Ground054) | 1024 | 2.0 m | Wet 0.6 |
| M_Fabric_Awning | Fabric_Awning (aCG Fabric036, greyscale) | 1024 | 0.5 m | Stripes are tinted strips |
| M_Signage | Wood_Paint maps | shared | 0-1 | Soft normal; text by TextMeshPro |
| M_Livery_Police | WP5 atlas `Textures/Livery` (props session) | 2048x1024 | 0-1 | Layout in `Tools/Blender/NewCity/props/livery.py` |
| M_Emissive_Lights | none | - | - | Emission 4 x vertex colour (HDR) |

Texture memory if every set is loaded: about 43 MB at ASTC 6x6 with mips. The per-area budget
is 350 MB on High and 200 MB on Medium.

### Import rules (postprocessor)

- Models under `Assets/NewCity/Art/Models/` import at scale 1 with file scale and baked axis
  conversion. They get lightmap UVs, Mikk tangents and Low mesh compression, with no cameras or
  lights. Each renderer slot is replaced by `Assets/NewCity/Art/Materials/<slot>.mat` (`.001`
  suffixes are stripped), and an unknown name logs a warning. LOD groups from `_LOD0/1/2`
  children get screen sizes 0.35, 0.12 and 0.03.
- Textures under `Assets/NewCity/Art/Textures/` get max 2048, streaming mipmaps and trilinear
  filtering, with anisotropic 4 on ground sets. `_Normal` files import as normal maps, `_Mask`
  files as linear with alpha, and everything else as sRGB. Android and iOS override to ASTC 6x6.
- When the open editor first sees the new postprocessor, expect a one-time reimport of models and
  textures project-wide. Unity re-runs imports whenever a postprocessor type is added.

## Verification (12 Dec 2026)

All checks ran in an isolated Unity 6000.0.80f1 project in the session scratch folder, with
URP 17.0.4, linear colour space, batch mode and D3D11. The open project editor was not driven.

| Check | Result |
| --- | --- |
| Editor scripts compile (postprocessor, material builder) | Pass, no compiler errors |
| Textures import through the postprocessor | Pass: 45 PNGs (43 WP3 + 2 WP5 livery), 129 MB of sources |
| 20 materials built with `HooliganCity/Lit` | Pass, `[NewCity] Material library built: 20 materials` |
| Shader compiles and renders | Pass: 40 swatches (day dry, dusk wet), no shader errors or exceptions in the logs |
| Wet response (`_HC_Wetness` 0.85) | Pass: ground darker and glossy at dusk |
| Vertex tint, vertex AO, emission tint, glass atlas cells | Pass in the swatches; a mesh without colours reads white |
| Real kit FBX through the postprocessor (Pub_TheCrown, Shop_Classic_W5, Terrace_2S_W5_Bay, Terrace_2S_W5_Render) | Pass: scale 1, lightmap UVs, every slot (7-10 per model) mapped to a library material, no mesh without colours, LOD 0.35/0.12/0.03. Render: `kit_buildings_import_check.png` |

Files were copied into the project with the verified `.meta` GUIDs. The two WP5 livery PNGs were
already there: they were kept unchanged and only their missing `.meta` files were added.

Not verified:

- Inside the main project editor: it imports on its next refresh. After that, run Hooligan > New
  City > Rebuild Material Library once if any material shows missing textures.
- Under real scene lighting with post-processing.
- Android or iOS device rendering, ASTC output, shader variant count and performance. There is no
  device claim.

## Missing / next

- **Quaternius not downloaded.** Its packs (animated horse and animals) are only served through
  Google Drive and itch.io links, and neither host is on the approved download list. The developer must approve
  those hosts or supply the files. The mounted unit (WP6) needs a horse.
- Kenney City Kit (Roads) props are flat-colour placeholders for greybox and blockout only. They
  do not match the target look and should be replaced by WP5 props.
- Lighting presets (WP1/WP7) should set `_HC_Wetness` (Matchday Dusk about 0.7) and raise
  `M_Window_Glass._EmissionColor` and the lamp emission at dusk. Emissive materials use
  `EmissiveIsBlack` for GI, so the dusk bake needs its own light sources.
- Tune the look once a dressed A2 scene and post exist (asphalt tint, glass day emission).
  Use HDRIs `D:\HooliganAssets\raw\polyhaven\hdri\` (venice_sunset, spruit_sunrise) for look-dev.
- The importer only warns about unknown slot names. If kits add new surfaces, add them to the
  spec table and `NewCityMaterialLibrary.Specs` first.
- `Docs/Recovery/Implementation_Status.md` was not edited, because it is outside this session's
  file scope. The manager should log WP3 there using the evidence above.
