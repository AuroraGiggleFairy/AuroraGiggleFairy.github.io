from PIL import Image
import UnityPy

GAME = r"C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die - Progress\7DaysToDie_Data\data.unity3d"
OUT = r"c:\GitHub\7D2D-Mods\00_Support\WorkspaceData\Scratch\quest-tracker\art"
env = UnityPy.load(GAME)
atlas = None
for obj in env.objects:
    if obj.type.name == "Texture2D" and obj.read().m_Name == "UIAtlas":
        atlas = obj.read().image.convert("RGBA")
bg = Image.new("RGBA", atlas.size, (50, 12, 12, 255))
flat = Image.alpha_composite(bg, atlas)
strip = flat.crop((0, 1960, 4096, 2048))
strip.resize((1600, 34), resample=0).save(OUT + r"\bottom-strip.png")
print("ok")
