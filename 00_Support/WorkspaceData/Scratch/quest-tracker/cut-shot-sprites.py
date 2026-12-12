from PIL import Image

shot = Image.open(r"C:\Users\rft30\.cursor\projects\c-GitHub-7D2D-Mods\assets\image-86593b1b-9b29-49b0-b261-a0de800b3d61.png").convert("RGBA")
out = r"c:\GitHub\7D2D-Mods\00_Support\WorkspaceData\Scratch\quest-tracker\art"

def keep(r, g, b):
    # The sky is blue and brighter in the blue channel.
    if b > r + 12 and b > 70 and r < 150:
        return False
    return True

def cut(box, name):
    x0, y0, x1, y1 = box
    img = Image.new("RGBA", (x1 - x0, y1 - y0), (0, 0, 0, 0))
    src = shot.load()
    dst = img.load()
    for y in range(y0, y1):
        for x in range(x0, x1):
            r, g, b, a = src[x, y]
            if keep(r, g, b):
                dst[x - x0, y - y0] = (r, g, b, 255)
    img = img.crop(img.getbbox())
    img.save(f"{out}\\{name}.png")
    preview = Image.new("RGBA", (img.width * 6, img.height * 6), (90, 20, 20, 255))
    big = img.resize((img.width * 6, img.height * 6), Image.Resampling.NEAREST)
    preview.alpha_composite(big)
    preview.save(f"{out}\\{name}-view.png")
    print(name, img.size)

cut((412, 34, 470, 92), "hand")
cut((162, 222, 192, 256), "mouse")
