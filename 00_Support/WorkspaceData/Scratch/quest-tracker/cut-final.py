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

def on_dark(im, path, scale=4):
    bg = Image.new("RGBA", im.size, (50, 12, 12, 255))
    Image.alpha_composite(bg, im).resize((im.width * scale, im.height * scale), resample=0).save(path)

quest = atlas.crop((1248, 4, 1302, 88))
on_dark(quest, OUT + r"\icon-quest-view.png")
quest.save(OUT + r"\icon-quest.png")

region = atlas.crop((3060, 1160, 3480, 1560))
arr = np.asarray(region)
ink = (arr[:, :, 3] > 80) & (arr[:, :, :3].max(axis=2) > 160)
labels, n = ndimage.label(ink)
sizes = ndimage.sum(ink, labels, index=range(1, n + 1))
biggest = int(np.argmax(sizes)) + 1
sl = ndimage.find_objects(labels)[biggest - 1]
chest = region.crop((sl[1].start, sl[0].start, sl[1].stop, sl[0].stop))
print("chest", chest.size, "quest", quest.size)
on_dark(chest, OUT + r"\icon-chest-view.png", 2)
chest.save(OUT + r"\icon-chest.png")
