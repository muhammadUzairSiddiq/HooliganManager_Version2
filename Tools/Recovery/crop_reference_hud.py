from pathlib import Path
from PIL import Image, ImageDraw
import sys

source = Path(sys.argv[1])
root = Path(__file__).resolve().parents[2]
resources = root / "Assets/Resources/M2Presentation"
reference = Image.open(source).convert("RGBA")
reference.save(root / "Docs/Recovery/Sources/November_18_References/gameplay-hud-overlay.png")

# Status glyphs in the user-supplied Home view. Pack each crop in a fixed cell.
bounds = [(19, 19, 36, 34), (154, 19, 172, 34), (244, 19, 263, 34),
          (309, 19, 327, 34), (392, 19, 410, 34), (460, 19, 476, 34),
          (566, 19, 582, 34), (659, 19, 676, 34),
          (19, 103, 32, 116), (19, 117, 32, 130), (19, 132, 32, 144)]
atlas = Image.new("RGBA", (24 * len(bounds), 24))
for index, box in enumerate(bounds):
    crop = reference.crop(box)
    # The crop sits on the live top bar, so keep the icon and its antialiasing.
    for y in range(crop.height):
        for x in range(crop.width):
            r, g, b, _ = crop.getpixel((x, y))
            difference = max(abs(r - 3), abs(g - 16), abs(b - 25))
            alpha = min(255, max(0, int((difference - 11) * 12)))
            crop.putpixel((x, y), (r, g, b, alpha))
    atlas.paste(crop, (index * 24 + (24 - crop.width) // 2, (24 - crop.height) // 2))
atlas.save(resources / "ReferenceStatusIcons.png")

# Match the supplied panel's actual ink, heading, divider and border colors.
# Shapes are reconstructed cleanly so reference text and gameplay stay editable.
ink = reference.getpixel((65, 60))
rim = reference.getpixel((100, 92))
frame = Image.new("RGBA", (64, 64))
draw = ImageDraw.Draw(frame)
draw.rounded_rectangle((0, 0, 63, 63), radius=5, fill=rim)
draw.rounded_rectangle((1, 1, 62, 62), radius=4, fill=ink)
frame.save(resources / "ReferenceRailFrame.png")

if len(sys.argv) == 3:
    # Compare the original Home view and the live Unity capture on the same
    # normalized frame. The overlay includes only the supplied HUD regions.
    live = Image.open(sys.argv[2]).convert("RGBA")
    frame_bounds = (15, 17, 684, 208)
    hud_regions = [
        (15, 17, 684, 34), (15, 35, 116, 92), (15, 92, 116, 148),
        (15, 148, 143, 207), (228, 184, 483, 206), (552, 120, 684, 207)
    ]
    alpha = Image.new("L", reference.size, 0)
    mask = ImageDraw.Draw(alpha)
    for area in hud_regions:
        mask.rectangle(area, fill=117)
    guide = reference.copy()
    guide.putalpha(alpha)
    normalized = reference.crop(frame_bounds).resize(live.size, Image.Resampling.LANCZOS)
    aligned = Image.alpha_composite(live, guide.crop(frame_bounds).resize(live.size, Image.Resampling.BILINEAR))
    width, height = live.size
    gap, heading = 14, 32
    comparison = Image.new("RGB", (3 * width + 4 * gap, height + heading + gap), (8, 16, 24))
    captions = ImageDraw.Draw(comparison)
    for index, (label, panel) in enumerate((("SUPPLIED DESIGN", normalized), ("UNITY PLAY MODE", live),
                                            ("REFERENCE HUD OVERLAY", aligned))):
        x = gap + index * (width + gap)
        captions.text((x, 10), label, fill=(231, 240, 246))
        comparison.paste(panel.convert("RGB"), (x, heading))
    comparison.save(root / "Artifacts/Recovery/reference-hud-alignment.png")
