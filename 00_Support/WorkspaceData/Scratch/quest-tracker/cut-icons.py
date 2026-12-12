import numpy as np
import UnityPy
from PIL import Image
from scipy import ndimage

GAME = r"C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die - Progress\7DaysToDie_Data\data.unity3d"
OUT = r"c:\GitHub\7D2D-Mods\00_Support\WorkspaceData\Scratch\quest-tracker\art"
env = UnityPy.load(GAME)
atlas = None
for obj in env.objects:
    if obj.type.name == "Texture2D" and obj.read().m_Name == "UIAtlas":
        atlas = obj.read().image.convert("RGBA")

regions = {
    "q": (1024, 0, 1500, 420),
    "chest": (3072, 1024, 3700, 1500),
}
for name, (x, y, x2, y2) in regions.items():
    crop = atlas.crop((x, y, x2, y2))
    arr = np.asarray(crop)
    ink = (arr[:, :, 3] > 80) & (arr[:, :, :3].max(axis=2) > 160)
    labels, n = ndimage.label(ink)
    print(name, "n", n)
    objs = ndimage.find_objects(labels)
    shown = 0
    for i, sl in enumerate(objs, start=1):
        if sl is None:
            continue
        yy1, yy2 = sl[0].start, sl[0].stop
        xx1, xx2 = sl[1].start, sl[1].stop
        w, h = xx2 - xx1, yy2 - yy1
        if w < 20 or h < 20 or w > 220 or h > 220:
            continue
        piece = crop.crop((xx1, yy1, xx2, yy2))
        bg = Image.new("RGBA", piece.size, (50, 12, 12, 255))
        Image.alpha_composite(bg, piece).resize((w * 3, h * 3), resample=0).save(f"{OUT}\\cut-{name}-{shown}.png")
        print(f"  {shown} local {xx1},{yy1} {w}x{h} atlas {x+xx1},{y+yy1}")
        shown += 1
        if shown > 25:
            break
