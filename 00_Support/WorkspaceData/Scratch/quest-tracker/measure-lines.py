from PIL import Image

p = Image.open(r"C:\Users\rft30\.cursor\projects\c-GitHub-7D2D-Mods\assets\image-50b20b64-8a30-4ee7-9175-ef66bf6cd7cf.png").convert("RGBA")
px = p.load()
w, h = p.size

def is_green(c):
    return c[1] > 160 and c[1] > c[0] + 40 and c[1] > c[2] + 20

def is_orange(c):
    return c[0] > 180 and 80 < c[1] < 200 and c[2] < 80

print("green rows")
for y in range(h):
    xs = [x for x in range(w) if is_green(px[x, y])]
    if xs:
        print(y, xs[0], xs[-1])

print("orange count-like right edge by row")
for y in range(90, 180):
    xs = [x for x in range(250, w) if is_orange(px[x, y]) or is_green(px[x, y])]
    if xs:
        print(y, "right", xs[-1], "left", xs[0])
