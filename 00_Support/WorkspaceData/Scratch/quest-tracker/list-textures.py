import UnityPy

p = r"C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die - Progress\7DaysToDie_Data\data.unity3d"
env = UnityPy.load(p)
rows = []
for obj in env.objects:
    if obj.type.name != "Texture2D":
        continue
    data = obj.read()
    name = data.m_Name or ""
    if name.lower().startswith("ui_") or "symbol" in name.lower() or "popup" in name.lower() or "mouse" in name.lower() or "atlas" in name.lower():
        rows.append((data.m_Width, data.m_Height, name, obj.path_id))
rows.sort()
print("count", len(rows))
for w, h, name, pid in rows:
    print(f"{w:5} {h:5} {pid:6} {name}")
