import UnityPy
from collections import Counter

p = r"C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die - Progress\7DaysToDie_Data\data.unity3d"
env = UnityPy.load(p)
print("types", Counter(o.type.name for o in env.objects))
want = ("font", "atlas", "ui", "popup", "symbol", "reference", "xui")
shown = 0
for obj in env.objects:
    if obj.type.name not in ("Texture2D", "Sprite", "Font", "MonoBehaviour", "TextAsset", "GameObject"):
        continue
    try:
        data = obj.read()
    except Exception:
        continue
    n = str(getattr(data, "m_Name", "") or "")
    if any(k in n.lower() for k in want):
        extra = ""
        if obj.type.name == "Texture2D":
            extra = f" {getattr(data, 'm_Width', 0)}x{getattr(data, 'm_Height', 0)}"
        print(obj.type.name, n, extra)
        shown += 1
print("shown", shown)
