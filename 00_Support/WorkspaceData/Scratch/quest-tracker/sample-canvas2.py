from PIL import Image

p = Image.open(r"C:\Users\rft30\.cursor\projects\c-GitHub-7D2D-Mods\assets\image-50b20b64-8a30-4ee7-9175-ef66bf6cd7cf.png").convert("RGBA")
px = p.load()
w, h = p.size
whites = []
for y in range(46, 95):
    for x in range(w):
        r, g, b, a = px[x, y]
        if r > 220 and g > 220 and b > 220:
            whites.append((x, y))
if whites:
    xs = [t[0] for t in whites]
    ys = [t[1] for t in whites]
    print("white header", min(xs), min(ys), max(xs), max(ys), "n", len(whites))
else:
    print("no white in header")

# right edge of the dark plate: where color drops back to sky
print("y60 left-to-right")
for x in range(0, w, 6):
    print(x, px[x, 60][:3])
