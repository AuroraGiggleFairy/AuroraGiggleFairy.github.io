import UnityPy

p = r"C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die - Progress\7DaysToDie_Data\data.unity3d"
env = UnityPy.load(p)

for obj in env.objects:
    if obj.type.name != "Font":
        continue
    data = obj.read()
    raw = getattr(data, "m_FontData", None) or b""
    print(data.m_Name, "fontdata", len(raw), "ascent", getattr(data, "m_Ascent", None), "size", getattr(data, "m_FontSize", None), "line", getattr(data, "m_LineSpacing", None))

classes = {}
for obj in env.objects:
    if obj.type.name != "MonoBehaviour":
        continue
    try:
        mb = obj.read()
        script = mb.m_Script.read()
        name = script.m_ClassName
    except Exception:
        continue
    classes[name] = classes.get(name, 0) + 1
for name, n in sorted(classes.items()):
    if any(k in name.lower() for k in ("atlas", "font", "sprite", "ngui", "xui")):
        print("class", n, name)
