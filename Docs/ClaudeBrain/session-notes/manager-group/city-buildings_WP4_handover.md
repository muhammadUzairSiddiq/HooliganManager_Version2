# city-buildings (WP4) hand-over, 11 Dec 2026

Full doc: `Docs/Recovery/New_City/WP4_Building_Kit.md`. 58 FBX in
`Assets/NewCity/Art/Models/Buildings/`, all within budget, renders in
`Artifacts/NewCity/Art/buildings/`. Nothing committed.

## For city-assets (shared materials, WP3)

- Slots used: M_Brick_Red, M_Brick_Brown, M_Brick_Painted, M_Stone_Trim, M_Roof_Slate,
  M_Roof_Flat, M_Window_Glass, M_Wood_Paint, M_Metal_Dark, M_Metal_Galvanised,
  M_Fabric_Awning, M_Signage, M_Emissive_Lights, M_Grass, M_Pavement, M_Concrete.
- UV0 is metric: 1 UV unit = 1 m, planar per face. Set tiling = 1 / texture real size
  (2 m brick texture -> tiling 0.5). Glass panes and sign boards are 0-1 per pane/board.
- Vertex colour `Col` (sRGB): RGB = tint (white = none; doors, frames, shopfronts, render,
  awnings, brick/slate variation all rely on it), A = baked AO (0.32-1).
  URP/Lit ignores vertex colour: the shared materials need a lit Shader Graph that does
  base colour x vertex RGB and occlusion x vertex A, or the kit will look untinted and grey
  doors/awnings will all be white.
- M_Window_Glass: dark glass + warm interior; the dusk emission mask can be per pane using
  the 0-1 pane UVs (random lit/unlit by world-position hash works well in the previews).
- M_Fabric_Awning stripes are separate strips with their own tint, so a plain fabric texture
  is enough.

## For city-props (WP5)

Not in the kit, and the streets look bare without them: beer-garden tables, benches and
umbrellas for The Crown garden (garden is the left 8 m of `Pub_TheCrown`, ground at 0),
hanging baskets, sign text (M_Signage boards are blank, sized for TextMeshPro), street lamps,
bins, satellite dishes, cars.

## For the main session (scenes)

- Pivot front-left bottom at pavement level, facade -Z, snap along +X at the nominal width.
  Line the pivot up with the back of the pavement: bays/steps/awnings project up to 1.45 m.
- Shop_* + Upper_* go at the same pivot. R variants have the exposed end/corner on +X.
- LOD1 is what the default 60 m camera shows (house about 0.28 screen height).
- Turn on Generate Lightmap UVs if baking; normals = Import.
- Not checked in Unity with real materials or on device.

# Stadium kit (WP4b), 12 Dec 2026

Full doc: `Docs/Recovery/New_City/WP4b_Stadium_Kit.md`. 13 FBX in
`Assets/NewCity/Art/Models/Stadium/`, all within budget, renders in
`Artifacts/NewCity/Art/stadium/`. Same conventions as the buildings. Nothing committed.

- Main session: placement rules (corner at the origin, front run +X, side run rotated Y +90,
  end caps, gates 4.5/5 m in front of the facade) are in the doc. Stand bays are LOD0 at the
  60 m camera with the spec's 0.35 transition; set the stand LOD Groups to about 0.9/0.15/0.03.
- city-assets: seats use M_Wood_Paint (red by vertex colour), the club band M_Brick_Painted
  (red), roof/trusses/mast M_Metal_Galvanised, cladding M_Metal_Dark. Sign boards, letter
  panels, crest and banner faces have 0-1 UVs for text/crest textures.
- Not in the kit: pitch, dugouts, scoreboard, segregation fencing, crowd, flags.

# Station and police station kits (WP4c), 12 Dec 2026

Full doc: `Docs/Recovery/New_City/WP4c_Station_Police.md`. 11 FBX in
`Assets/NewCity/Art/Models/Station/`, 5 in `.../PoliceStation/`, all within the spec budgets
(the station building and the police station within the "Corner / pub" 8,000 row). Renders are
in `Artifacts/NewCity/Art/station/` and `.../policestation/`. Nothing committed.

- Main session: Unity placement for both areas (platforms Z 11 / 27.9, tracks Z 17.45 / 21.45,
  crossing at X -30, police yard X -10..30 / Z 12..42) is in the doc. No bridges: platforms
  0.9 m high with ramps at both ends, and the crossing barrier arms are separate meshes
  (pivot = hinge) to animate.
- city-assets (WP3 materials): the blue police lamp, red crossing/tail lamps and amber lamp
  are `M_Emissive_Lights` tinted by vertex RGB. The emissive shader must multiply by vertex
  colour or they turn warm white. Roof glazing is opaque `M_Metal_Galvanised` (pale blue tint).
- Mobile: mark rails, platforms, canopies and yard walls static (static batching). Medium
  tier: lodBias 0.5.
- Not in the kit: train, taxi rank, cafe, town hall, bus station, horses, police vehicles.
