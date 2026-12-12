from PIL import Image

p = Image.open(r"C:\Users\rft30\.cursor\projects\c-GitHub-7D2D-Mods\assets\image-50b20b64-8a30-4ee7-9175-ef66bf6cd7cf.png").convert("RGBA")
print("shot", p.size)
px = p.load()
w, h = p.size

# Find the blue card bounds: pixels that are blue-ish, not near-black.
def blue(c):
    r, g, b, a = c
    return b > 60 and b > r + 10 and g > 40

ys = []
for y in range(h):
    xs = [x for x in range(w) if blue(px[x, y])]
    if xs:
        ys.append((y, xs[0], xs[-1], len(xs)))
print("blue rows", ys[0], "...", ys[len(ys)//2], "...", ys[-1], "count", len(ys))

# Sample a vertical slice through the right side and the middle
print("--- samples ---")
for y in range(0, h, 8):
    row = []
    for x in (20, 80, 160, 240, 320, 400, w - 10):
        if 0 <= x < w:
            row.append((x, px[x, y][:3]))
    print(y, row)
