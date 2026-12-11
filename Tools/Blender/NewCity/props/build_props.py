"""Builds the WP5 street + crowd-control props. Run:
  blender.exe -b --factory-startup --python Tools/Blender/NewCity/props/build_props.py -- [names]
Output: Assets/NewCity/Art/Models/Props/<Name>.fbx, tri counts in Artifacts/NewCity/Art/props/tri_counts_props.txt
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import plib as P  # noqa: E402
import props  # noqa: E402

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = os.path.join(P.MODELS, "Props")
LOG = os.path.join(P.ART, "tri_counts_props.txt")
want = [a for a in ARGS if not a.startswith("--")]
if not want and os.path.exists(LOG):
    os.remove(LOG)
for name, fn, kind in props.PROPS:
    if want and name not in want:
        continue
    props.build(name, fn, kind, OUT, LOG)
print("DONE", flush=True)
