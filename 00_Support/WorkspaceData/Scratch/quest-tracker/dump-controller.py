import UnityPy
from PIL import Image

p = r"C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die - Progress\7DaysToDie_Data\data.unity3d"
env = UnityPy.load(p)
out = r"c:\GitHub\7D2D-Mods\00_Support\WorkspaceData\Scratch\quest-tracker\art"
for obj in env.objects:
    if obj.type.name != "Texture2D":
        continue
    data = obj.read()
    if data.m_Name not in ("UI_Atlas_Controller_Art", "SymbolAtlas"):
        continue
    img = data.image
    print(data.m_Name, img.size, img.mode)
    img.save(f"{out}\\{data.m_Name}.png")
    small = img.resize((img.width // 4, img.height // 4), Image.Resampling.BOX)
    small.save(f"{out}\\{data.m_Name}-quarter.png")
