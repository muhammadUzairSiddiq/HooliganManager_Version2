# A5-A8: models still missing (24 Dec 2026, areas-lane)

**Blender status:** not installed on the new PC. I checked PATH, Program Files, the Store/AppX packages and the old
portable path `D:/Tools/Blender/blender-5.3.1-windows-x64`, which does not exist here. Nothing was downloaded. The
manager session was told.

**What already exists:** the WP4d pieces, 34 FBX made in Blender on 12 Dec, are in `Assets/NewCity/Art/Models/Areas_A5_A8/`
(doc `WP4d_Areas_A5_A8.md`). They cover most of the brief:

- containers;
- the dock crane, quay edge, steel shed, brick warehouse and dock pub;
- the tower block, estate block, lock-up garages and North End pub;
- the timber houses, archway and market cross;
- the arcade, big wheel, beach huts, beach bar, lifeguard hut, promenade, promenade steps and groyne.

Cobbles and sand are library materials (`M_Cobble`, `M_Sand`). The church reuses `Church_StMarys`. The layouts in
`Assets/Scripts/Editor/NewCity/NewCityLayoutsLater.cs` use all of these. The rest of the dressing comes from the
WP4/WP5 kits: terraces, shops, the chippy, props, vehicles and rails.

## Missing pieces, by priority

| # | Area | Piece | Why it is needed | Budget (LOD0 tris) | Workaround now |
| --- | --- | --- | --- | --- | --- |
| 1 | A8 | **Own church for the Old Town** (`Church_StMarks`): a different tower and a tall spire | `Church_StMarys` is already the A1 landmark. Two copies make the two areas look the same, and the A8 landmark should be a spire | 8000 | `Church_StMarys` |
| 2 | A7 | **Moored ship** (small coaster, 40-50 m, hull + bridge + hatch covers) and 2 tugs | An empty dock basin reads as a pool. The docks need a big object in the water | 6000 / 1500 | none (water only) |
| 3 | A7 | **Dock gatehouse + security barrier** at the Dock Gate Road entrance | Readable "this is a rival compound" entry. Could be a Police search point later | 2000 | none |
| 4 | A7 | **Rail wagons**: 2 open wagons and 1 container flat for the sidings | The sidings are empty track behind buffer stops | 1500 each | none |
| 5 | A5 | **Sea-wall corner and return pieces** for the wheel plinth (90 degree corners) | The plinth corners use 8 m-scaled straight pieces that overlap at the corners | 1500 | scaled `Seafront_Promenade_W10` |
| 6 | A5 | **Beach dressing**: deckchair set, windbreak, beach umbrella, rowing boat on the sand | The beach is bare sand apart from huts and groynes | 600 each | none |
| 7 | A5 | **Fish & chips kiosk** (seafront style, not the high-street corner shop) | Seafront feel. The A1 chippy model is reused today | 3000 | `CornerShop_Chippy_L` |
| 8 | A6 | **Estate props** (24 Dec DONE: bin store, playground, estate wall, graffiti wall in Models/NorthEnd; plus boarded houses, satellite dishes, chain-link, burnt-out car, goals, car-park bays, corner bookies) | Poorer estate look without new buildings | 600-1500 | bins and bollards from the kit |
| 9 | A8 | **Old Town pub** (timber-framed inn with a hanging sign board) | The Old Town has no rival pub. The Away final chapter may want one | 8000 | none (no Pub point in A8) |
| 10 | A8 | **Cobbled street edge**: low stone kerb and gutter for the cobbled lanes | Square and alley edges are plain cuts | 300 / 10 m | none |

Rules for all new pieces (same as the WP4 kits, `Art_Kit_Spec.md`):

- 1 m grid and metric UV0;
- only the shared library materials (`M_*`);
- vertex colour tint plus AO in alpha;
- LOD0/1/2 named `_LOD0/1/2`;
- buildings pivot front-left bottom, facade -Z; props pivot bottom centre;
- no world text: signs are blank `M_Signage` boards.

## Not models: code or scene work that is still open

- **Big wheel rotation:** the rotor is placed static. It needs a small runtime spin component (rotor about its local Z,
  gondolas kept upright) that respects mobile budgets (`CityStreamView.InView` gating).
- **Seam dressing:** streets meet across each seam by design (see `CityWorldLayout.Planned`). After the first editor
  build, check the kerb and pavement lines where the areas meet.

## How to add a piece once Blender is available

Add a builder to `Tools/Blender/NewCity/areas_a5_a8/a58_modules.py`, register it in `build_a5_a8.py`, and run headless:

```
blender.exe -b --factory-startup --python Tools/Blender/NewCity/areas_a5_a8/build_a5_a8.py -- --only <Name>
```

The FBX goes to `Assets/NewCity/Art/Models/Areas_A5_A8/`. Then place it in `NewCityLayoutsLater.cs` with
`LaterSolid`/`LaterFacade` (collider footprint first, kit piece on top) and rebuild the area with `build:A<n>`.
