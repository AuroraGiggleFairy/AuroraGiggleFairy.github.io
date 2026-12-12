from PIL import Image

shot = Image.open(r"C:\Users\rft30\.cursor\projects\c-GitHub-7D2D-Mods\assets\image-86593b1b-9b29-49b0-b261-a0de800b3d61.png").convert("RGBA")
px = shot.load()
w, h = shot.size
sky = (76, 113, 149)

def dist(c):
    return abs(c[0] - sky[0]) + abs(c[1] - sky[1]) + abs(c[2] - sky[2])

print("body vs sky")
for y in (90, 100, 110, 130, 145, 170, 190, 210, 220):
    row = []
    for x in (30, 180, 250, 320, 380):
        c = px[x, y][:3]
        row.append((x, c, dist(c)))
    print(y, row)

# Icon crop: near-white on the right of the title.
icon = Image.new("RGBA", (90, 56), (0, 0, 0, 0))
ip = icon.load()
for y in range(40, 96):
    for x in range(368, 458):
        r, g, b, a = px[x, y]
        if r > 180 and g > 180 and b > 180 and abs(r - g) < 30:
            ip[x - 368, y - 40] = (255, 255, 255, 255)
icon.save(r"c:\GitHub\7D2D-Mods\00_Support\WorkspaceData\Scratch\quest-tracker\art\shot-icon.png")

# Mouse: hint band, pixels that are not orange and not green and not sky.
mouse = Image.new("RGBA", (80, 40), (0, 0, 0, 0))
mp = mouse.load()
for y in range(220, 260):
    for x in range(80, 200):
        r, g, b, a = px[x, y]
        if r > 200 and g > 200 and b > 200:
            mp[x - 80, y - 220] = (255, 255, 255, 255)
        elif r > 160 and g < 80 and b < 80:
            mp[x - 80, y - 220] = (230, 40, 40, 255)
mouse.save(r"c:\GitHub\7D2D-Mods\00_Support\WorkspaceData\Scratch\quest-tracker\art\shot-mouse.png")
print("saved crops")
