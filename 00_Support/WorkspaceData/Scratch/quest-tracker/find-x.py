import numpy as np
import UnityPy
from PIL import Image

GAME = r"C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die - Progress\7DaysToDie_Data\data.unity3d"
env = UnityPy.load(GAME)
atlas = None
icon = None
for obj in env.objects:
    if obj.type.name != "Texture2D":
        continue
    data = obj.read()
    if data.m_Name == "UIAtlas":
        atlas = np.asarray(data.image.convert("L"), dtype=np.int16)
    elif data.m_Name == "ui_game_symbol_x":
        icon = np.asarray(data.image.convert("L"), dtype=np.int16)
print("atlas", atlas.shape, "icon", None if icon is None else icon.shape)
if icon is None:
    raise SystemExit("no icon")
ih, iw = icon.shape
step = 4
best = None
for y in range(0, atlas.shape[0] - ih, step):
    row = atlas[y : y + ih]
    for x in range(0, atlas.shape[1] - iw, step):
        diff = np.abs(row[:, x : x + iw] - icon).mean()
        if best is None or diff < best[0]:
            best = (diff, x, y)
print("best", best)
