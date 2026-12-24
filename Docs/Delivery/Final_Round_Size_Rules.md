# Final round: one size for everyone (24 Dec developer rule)

**Rule.** Every character is an adult of **1.80 m** (crew, rivals, fans, pedestrians, police, protesters, crowd people); a mounted officer (horse + rider) is **2.50 m**.
Vehicles follow real classes (longest horizontal extent): car **4.3-4.6 m** (target 4.5), van **5.2-5.5** (5.35, also police and riot vans, crew van), police car **4.8**, bus **11-12** (11.5), truck **8-10** (9, water cannon).
The zoom display scale multiplies **every** body alike (people x1.3 at far zoom, crowd included); vehicles do **not** scale with zoom (x1.0), so parked and moving cars always agree.

**Where it is applied (at the source, once, never per frame).**
- `NewCity/CharacterSizing.cs`: measures the skinned mesh of each prefab once (cached by prefab name) and sets the root scale = 1.8 / height at scale 1. Used by AgentController, EnemyController, PedestrianController and PoliceBody.Spawn (`FitPerson`, `FitMounted`).
- `NewCity/CityCrowd.cs`: the baked crowd matrices are scaled so the first pose mesh is 1.8 m and follow the same display factor as the bodies.
- `NewCity/VehicleSizing.cs`: class by model name, factor = class target / native length (only when outside the class range). Called from the dressing builder (parked cars), CityTraffic, PoliceVanUnit, CrewVanSystem, the cab; the police car is sized to 4.8 m in PolicePatrolVehicle.

**Rebuild (parked cars are baked into the area scenes).** In this order, then run the audit:
1. `BuildAll` A1-A4, then combine, stream-split, NavMesh per area, stream-layout apply (same chain as final-round section 1).
2. Nothing to rebuild for characters, traffic, police vehicles or the crowd: they are fitted when they spawn.

**Size audit (edit mode, no Play).** Write `scale-audit` into `.utmp/scaleaudit-command.txt` (or menu Hooligan > New City > Scale audit). Report: `Artifacts/NewCity/scale-audit.txt`, first line `RESULT PASS|FAIL`.
It lists every character prefab (unit height, rule scale, WORLD height, deviation, and the old x1.1 height), every vehicle model (class, native length, factor, world length), every crowd pose library, and every vehicle placed in A1-A4. A `<-- FLAG` marks anything more than 3% off its target.
PASS = 0 flagged. Animals (riderless horse, dog) are listed, not judged.

**Play-mode checks (unity-lane, after the audit).**
| Check | PASS |
|---|---|
| wp9-home | display-scale check green (people cap 1.3, vehicles x1.0 at every zoom) |
| wp10-a1 (police) | P23 passes: mounted unit about 2.5 m |
| Screenshot A1 close zoom: crew, rival, fan, police officer side by side | same head height, within a hand |
| Screenshot: taxi, parked car, van, police car, bus in one view | car < van < bus; police car near the car |
| Zoom out and in | no person or vehicle changes size relative to another |
