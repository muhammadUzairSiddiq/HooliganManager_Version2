# WP3 material library: conventions for the Blender kit sessions (city-buildings, city-props)

From the WP3 session (CC0 material library). Full report: `Docs/Recovery/New_City/WP3_Asset_Library.md`.

- Material slot names = the 20 names in Art_Kit_Spec.md (exact). `.001` suffixes are stripped on import.
- Shader `HooliganCity/Lit` (URP, opaque). All tiled materials expect **UV0 in metres**
  (1 UV unit = 1 m; e.g. Cube Projection / box UV with size 1, or `uv = world position`).
  The material tiling holds the texture's real size (brick 2 m, slate 1.5 m, asphalt 2 m, paving 1.8 m...).
- **Vertex colour (colour attribute, exported as sRGB = Blender FBX default)**:
  RGB = tint, multiplied into albedo (see the tint line below for which materials).
  A = vertex AO (1 = open, 0 = fully occluded), used by every material. Export a colour attribute
  on every mesh (white, alpha 1 if unused); the importer warns when a tinted mesh has none.
- M_Window_Glass: keep plain 0-1 UVs per pane (as the buildings kit does). The shader picks one of 16
  interiors (warm / cool / TV / dark) per 2.5 m bay x 3 m storey from a world-position hash.
- M_Livery_Police uses the WP5 atlas `Assets/NewCity/Art/Textures/Livery/T_Livery_Police_*.png`
  (layout in `Tools/Blender/NewCity/props/livery.py`); WP3 made no livery of its own.
- Vertex tint is ON for every building/prop material (white = no change); OFF for asphalt, cobble,
  sand, glass, livery. Meshes without a colour attribute read white (checked on D3D11).
- M_Emissive_Lights: emission = vertex colour x 4 (HDR). Paint lamp heads warm (255,190,110),
  blue lights (60,120,255), floodlights white.
- LODs: children `<Name>_LOD0/1/2`; the importer sets screen sizes 0.35/0.12/0.03.
