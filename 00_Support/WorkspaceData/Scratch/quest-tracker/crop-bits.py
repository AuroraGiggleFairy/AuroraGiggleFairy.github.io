from PIL import Image

shot = Image.open(r"C:\Users\rft30\.cursor\projects\c-GitHub-7D2D-Mods\assets\image-86593b1b-9b29-49b0-b261-a0de800b3d61.png").convert("RGBA")
out = r"c:\GitHub\7D2D-Mods\00_Support\WorkspaceData\Scratch\quest-tracker\art"

def show(box, name, scale=4):
    crop = shot.crop(box)
    bg = Image.new("RGBA", crop.size, (90, 20, 20, 255))
    bg.alpha_composite(crop)
    big = bg.resize((crop.width * scale, crop.height * scale), Image.Resampling.NEAREST)
    big.save(f"{out}\\{name}.png")
    print(name, crop.size)

show((360, 38, 470, 96), "view-icon", 4)
show((40, 215, 220, 260), "view-mouse", 4)
show((180, 30, 470, 95), "view-header", 2)
