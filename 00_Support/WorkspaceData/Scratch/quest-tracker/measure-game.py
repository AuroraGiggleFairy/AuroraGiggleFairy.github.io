from PIL import Image

game = Image.open(r"C:\Users\rft30\.cursor\projects\c-GitHub-7D2D-Mods\assets\image-86593b1b-9b29-49b0-b261-a0de800b3d61.png").convert("RGBA")
g = game.load()
gw, gh = game.size
print("game", gw, gh)

# Sky reference from the corner
sky = g[10, 10][:3]
print("sky", sky)

def darker(c, n=12):
    return c[2] + n < sky[2] and c[0] < 140 and abs(c[0] - c[1]) < 40

# Header band and body band: rows with a run of darker pixels
print("dark runs")
for y in range(gh):
    xs = [x for x in range(gw) if darker(g[x, y][:3])]
    if len(xs) > 30:
        print(y, xs[0], xs[-1], "w", xs[-1] - xs[0])

popup = Image.open(r"c:\GitHub\7D2D-Mods\00_Support\WorkspaceData\Scratch\quest-tracker\art\sprite-ui_game_popup.png")
pp = popup.load()
print("popup samples")
for x in (8, 40, 80, 120, 160):
    print(x, pp[x, 21])
