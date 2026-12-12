from PIL import Image

shot = Image.open(r"C:\Users\rft30\.cursor\projects\c-GitHub-7D2D-Mods\assets\image-86593b1b-9b29-49b0-b261-a0de800b3d61.png").convert("RGBA")
px = shot.load()
w, h = shot.size

def is_sky(r, g, b):
    return b > 90 and b > r + 8 and g + 10 > r and abs(g - b) < 50 and r < 160

print("y65 runs")
run = None
for x in range(w):
    r, g, b, a = px[x, 65]
    sky = is_sky(r, g, b)
    if run is None:
        run = [x, x, sky, (r, g, b)]
    elif sky == run[2]:
        run[1] = x
    else:
        if run[1] - run[0] > 4:
            print(run)
        run = [x, x, sky, (r, g, b)]
print("last", run)

print("plate samples")
for y in (40, 48, 60, 70, 88, 100):
    cols = []
    for x in (20, 40, 80, 120, 200, 300, 400, 450):
        cols.append((x, px[x, y][:3]))
    print(y, cols)
