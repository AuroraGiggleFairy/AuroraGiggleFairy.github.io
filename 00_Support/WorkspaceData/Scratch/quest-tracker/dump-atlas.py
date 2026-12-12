import UnityPy

p = r"C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die - Progress\7DaysToDie_Data\data.unity3d"
env = UnityPy.load(p)

print("FONTS")
for obj in env.objects:
    if obj.type.name == "Font":
        data = obj.read()
        print(" Font", data.m_Name)

print("MONO NAMES")
for obj in env.objects:
    if obj.type.name != "MonoBehaviour":
        continue
    try:
        data = obj.read()
    except Exception:
        continue
    n = str(getattr(data, "m_Name", "") or "")
    script = ""
    try:
        tree = obj.read_typetree()
        script = str(tree.get("m_Name", n))
        n = script or n
    except Exception:
        tree = None
    low = n.lower()
    if any(k in low for k in ("font", "atlas", "reference")):
        print(" MB", n, "tree" if tree else "no-tree", "keys", list(tree)[:12] if tree else "")
