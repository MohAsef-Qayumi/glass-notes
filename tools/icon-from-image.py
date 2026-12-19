"""Turns a square-ish app-icon picture into the app's icon files.

    python tools/icon-from-image.py path/to/picture.png

Finds the rounded tile on its plain background, cuts it out with transparent
rounded corners and writes assets/logo.png (256), assets/logo-128.png and
assets/glassnotes.ico (16-256 px). Needs Pillow.
"""
import sys
from pathlib import Path
from PIL import Image, ImageDraw, ImageFilter

src = Image.open(sys.argv[1]).convert("RGB")
W, H = src.size
px = src.load()
bg = px[3, 3]


def scan(coords, limit=75):
    """first coordinate along the line whose pixel clearly differs from where the line started
    (the background has a slight gradient, so compare with the line's own start)"""
    start = px[coords[2][0], coords[2][1]]
    for i, (x, y) in enumerate(coords):
        if i > 2 and sum(abs(a - b) for a, b in zip(px[x, y], start)) > limit:
            return i
    return 0


# probe several lines through the middle; the tile's rim is the first clear change
rows = [int(H * f) for f in (0.35, 0.5, 0.65)]
cols = [int(W * f) for f in (0.35, 0.5, 0.65)]
left = min(scan([(x, y) for x in range(W)]) for y in rows)
right = W - 1 - min(scan([(x, y) for x in range(W - 1, -1, -1)]) for y in rows)
top = min(scan([(x, y) for y in range(H)]) for x in cols)
bottom = H - 1 - min(scan([(x, y) for y in range(H - 1, -1, -1)]) for x in cols)
print(f"tile found at x {left}-{right}, y {top}-{bottom}")

# make it exactly square around the tile's centre
side = max(right - left, bottom - top) + 1
cx, cy = (left + right) / 2, (top + bottom) / 2
box = (round(cx - side / 2), round(cy - side / 2), round(cx + side / 2), round(cy + side / 2))
tile = src.crop(box).resize((1024, 1024), Image.LANCZOS)

# rounded-corner mask, drawn large for smooth edges (radius matches the tile's corners)
k = 2
mask = Image.new("L", (1024 * k, 1024 * k), 0)
ImageDraw.Draw(mask).rounded_rectangle((0, 0, 1024 * k - 1, 1024 * k - 1), radius=int(1024 * k * 0.215), fill=255)
mask = mask.resize((1024, 1024), Image.LANCZOS).filter(ImageFilter.GaussianBlur(0.6))
icon = tile.convert("RGBA")
icon.putalpha(mask)

out = Path(__file__).resolve().parent.parent / "assets"
out.mkdir(exist_ok=True)
icon.resize((256, 256), Image.LANCZOS).save(out / "logo.png")
icon.resize((128, 128), Image.LANCZOS).save(out / "logo-128.png")
sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256]
icon.resize((256, 256), Image.LANCZOS).save(out / "glassnotes.ico", sizes=[(s, s) for s in sizes])
icon.save(out / "logo-source-1024.png")
print("wrote", ", ".join(p.name for p in sorted(out.iterdir())))
