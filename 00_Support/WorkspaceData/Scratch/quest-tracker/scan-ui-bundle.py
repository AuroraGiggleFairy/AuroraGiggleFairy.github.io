import UnityPy

p = r"C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die - Progress\Data\Addressables\Standalone\textures_assets_textures\ui.bundle"
env = UnityPy.load(p)
for obj in env.objects:
    if obj.type.name != "Texture2D":
        continue
    data = obj.read()
    name = (data.m_Name or "").lower()
    if any(k in name for k in ("popup", "mouse", "gather", "symbol", "atlas", "quest", "check")):
        print(data.m_Width, data.m_Height, data.m_Name)
print("done")
