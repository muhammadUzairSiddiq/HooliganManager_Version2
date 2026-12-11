"""Builds the WP5 vehicles. Run from anywhere:
  blender.exe -b --factory-startup --python Tools/Blender/NewCity/props/build_vehicles.py -- [names] [--livery]
Output: Assets/NewCity/Art/Models/Vehicles/<Name>.fbx, tri counts in Artifacts/NewCity/Art/props/tri_counts_vehicles.txt
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import livery  # noqa: E402
import plib as P  # noqa: E402
import vehicles  # noqa: E402
import vspecs  # noqa: E402

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = os.path.join(P.MODELS, "Vehicles")
LOG = os.path.join(P.ART, "tri_counts_vehicles.txt")

if "--livery" in ARGS or not os.path.exists(os.path.join(P.TEXDIR, "T_Livery_Police_BaseColor.png")):
    P.clear_scene()
    livery.build(P.TEXDIR)
want = [a for a in ARGS if not a.startswith("--")]
if not want and os.path.exists(LOG):
    os.remove(LOG)
for spec in vspecs.all_specs():
    if want and spec.name not in want:
        continue
    vehicles.build(spec, OUT, LOG)
print("DONE", flush=True)
