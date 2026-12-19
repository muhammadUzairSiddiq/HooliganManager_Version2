# WP7 A2 dressing: hand-over (city-framework, 12 Dec 2026)

Local commit 9e3d82d6 on m3-new-city (not pushed). Full doc: `Docs/Recovery/New_City/WP7_A2_Dressing.md`.

- **Rebuild:** bridge `build:A2`, then `captures-a2`, then `checks`. The checks are PASS 71/0.
- **Kit orientation:** all WP4 buildings and WP5 vehicles import turned 180 degrees from their
  doc conventions. Measured with the bridge command `dump-kit:<names>`; see
  `Artifacts/NewCity/kit-dump.txt`.
  - `Dresser.Place` adds +180. If the Blender exporter is fixed and the models re-exported,
    remove that line.
- **To make other areas dressed:** add them to `NewCityBuilder.DressedAreas`, list their shop
  rows in `Dresser.ShopRows`, and add any area-specific props in a `Dress<Area>` method like
  `NewCityLayouts.DressStadiumQuarter`.
- **Main gaps:**
  - no characters;
  - no lightmap bake;
  - no stadium kit;
  - placeholder trees.
- **Still open from WP1:** the character display-scale decision.

## Pass 2 (12 Dec, commit 870709f0, local)
- Golden-hour dusk grading, emissive boost at dusk, SSAO on `NewCity_Renderer_High` (High tier only). No lightmaps: Unity bakes LOD0 only, and two presets share one scene.
- Captures are reframed on junctions (ref3 pub junction, ref4 facade over the fan zone). Zebra crossings are auto-generated in `Dresser.Zebras`.
- Stadium kit folder absent at the time; swap in via `Dresser.Stand` when it lands.

## Pass 3 (12 Dec, commit 0e3449d1, local)
- The stadium kit is in via `Dresser.KitStands` (depth scaled to 16 m) and `StadiumPiece`. `CityCrowd` draws instanced idle crowds (465 people).
- This commit also adds the Props/Vehicles/Stadium `.fbx.meta` files: they were uncommitted, and the A2 scene needs their GUIDs.
- Open: the crowd is over budget (impostors needed); the Buildings `.fbx.meta` changes from the WP3 postprocessor are still uncommitted (not mine).
