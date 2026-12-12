from PIL import Image

p = Image.open(r"c:\GitHub\7D2D-Mods\00_Support\WorkspaceData\Scratch\quest-tracker\art\sprite-ui_game_popup.png")
print("popup", p.size, p.mode)
a = p.getchannel("A")
w, h = p.size
print("col alpha mean")
for x in range(0, w, 4):
    col = [a.getpixel((x, y)) for y in range(h)]
    print(x, sum(col) // len(col), "max", max(col))
print("row alpha mean")
for y in range(h):
    row = [a.getpixel((x, y)) for x in range(w)]
    print(y, sum(row) // len(row), "max", max(row))

# composite on the canvas sky, 4x
sky = Image.new("RGBA", (w * 4, h * 4), (76, 113, 149, 255))
big = p.resize((w * 4, h * 4), Image.Resampling.NEAREST)
sky.alpha_composite(big)
sky.save(r"c:\GitHub\7D2D-Mods\00_Support\WorkspaceData\Scratch\quest-tracker\art\popup-on-sky.png")

# also the gather icon bounds
g = Image.open(r"c:\GitHub\7D2D-Mods\00_Support\WorkspaceData\Scratch\quest-tracker\art\sprite-ui_game_symbol_challenge_basics_gather_resources.png")
print("gather", g.size, g.getbbox())
