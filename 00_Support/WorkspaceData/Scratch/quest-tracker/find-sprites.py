import struct
import UnityPy

p = r"C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die - Progress\7DaysToDie_Data\data.unity3d"
env = UnityPy.load(p)

needles = (b"mouse", b"gather_resources", b"craft_tools", b"ui_game_popup", b"symbol_check", b"symbol_quest", b"symbol_map", b"symbol_treasure", b"symbol_x")

print("named textures")
for obj in env.objects:
    if obj.type.name != "Texture2D":
        continue
    data = obj.read()
    name = data.m_Name or ""
    low = name.lower()
    if any(k in low for k in ("mouse", "gather", "popup", "atlas", "symbol", "ui")):
        print(obj.path_id, data.m_Width, data.m_Height, name)

print("--- sprite names ---")
for obj in env.objects:
    if obj.type.name != "MonoBehaviour":
        continue
    blob = obj.get_raw_data()
    if b"ui_game_popup" not in blob and b"gather_resources" not in blob and b"mouse" not in blob:
        continue
    print("blob", obj.path_id, len(blob))
    for needle in (b"mouse", b"gather_resources", b"craft_tools", b"ui_game_popup"):
        idx = 0
        hits = 0
        while hits < 8:
            j = blob.find(needle, idx)
            if j < 0:
                break
            start = j
            while start > 0 and 32 < blob[start - 1] < 127:
                start -= 1
            end = j
            while end < len(blob) and 32 < blob[end] < 127:
                end += 1
            name = blob[start:end].decode("ascii", "replace")
            print(" ", name)
            hits += 1
            idx = end
