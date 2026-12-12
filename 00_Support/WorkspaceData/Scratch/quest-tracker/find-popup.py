import numpy as np
import UnityPy
from PIL import Image

GAME = r"C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die - Progress\7DaysToDie_Data\data.unity3d"
OUT = r"c:\GitHub\7D2D-Mods\00_Support\WorkspaceData\Scratch\quest-tracker\art"
env = UnityPy.load(GAME)
img = None
for obj in env.objects:
    if obj.type.name == "Texture2D" and obj.read().m_Name == "UIAtlas":
        img = obj.read().image.convert("RGBA")
a = np.asarray(img)[:, :, 3]
h, w = a.shape
ww, hh = 167, 43
hits = []
for y in range(0, h - hh, 2):
    row_c = a[y + 2]
    row_b = a[y + hh - 3]
    for x in range(0, w - ww, 2):
        if row_c[x + 2] > 25 or row_c[x + ww - 3] > 25:
            continue
        if row_b[x + 2] > 25 or row_b[x + ww - 3] > 25:
            continue
        if a[y + hh // 2, x + 10] < 140:
            continue
        if a[y + hh // 2, x + ww - 10] < 140:
            continue
        if a[y + 6, x + ww // 2] < 140:
            continue
        if a[y + hh - 7, x + ww // 2] < 140:
            continue
        hits.append((x, y))
print("hits", len(hits))
print(hits[:8])
bg = Image.new("RGBA", (ww, hh), (150, 150, 150, 255))
for i, (x, y) in enumerate(hits[:6]):
    crop = img.crop((x, y, x + ww, y + hh))
    Image.alpha_composite(bg.copy(), crop).resize((ww * 3, hh * 3), resample=0).save(f"{OUT}\\pill-{i}.png")
