"""Writes the M_Livery_Police atlas. Run:
  blender.exe -b --factory-startup --python Tools/Blender/NewCity/props/build_livery.py
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import livery  # noqa: E402
import plib  # noqa: E402

plib.clear_scene()
livery.build(plib.TEXDIR)
