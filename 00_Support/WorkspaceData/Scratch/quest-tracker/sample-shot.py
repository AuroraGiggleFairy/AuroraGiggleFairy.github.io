import struct
from pathlib import Path
from PIL import Image

shot = Image.open(r"C:\Users\rft30\.cursor\projects\c-GitHub-7D2D-Mods\assets\image-86593b1b-9b29-49b0-b261-a0de800b3d61.png").convert("RGBA")
w, h = shot.size
px = shot.load()
print("size", w, h)

# Row average, skip near-blue sky.
for y in range(h):
    colors = []
    for x in range(w):
        r, g, b, a = px[x, y]
        if b > r + 15 and b > 80 and g < b:
            continue
        colors.append((r, g, b))
    if len(colors) < 8:
        continue
    # cluster by rough bucket
    buckets = {}
    for r, g, b in colors:
        key = (r // 24 * 24, g // 24 * 24, b // 24 * 24)
        buckets[key] = buckets.get(key, 0) + 1
    top = sorted(buckets.items(), key=lambda kv: -kv[1])[:4]
    print(y, "ink", len(colors), top)
