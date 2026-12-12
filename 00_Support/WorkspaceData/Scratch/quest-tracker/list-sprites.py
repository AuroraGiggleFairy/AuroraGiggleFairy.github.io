import struct
import UnityPy

p = r"C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die - Progress\7DaysToDie_Data\data.unity3d"
env = UnityPy.load(p)
print("TEXTURES")
for obj in env.objects:
    if obj.type.name != "Texture2D":
        continue
    data = obj.read()
    if data.m_Width >= 512:
        print(data.m_Width, data.m_Height, data.m_Name)

raw = None
for obj in env.objects:
    if obj.type.name == "MonoBehaviour" and obj.path_id == 1598:
        blob = obj.get_raw_data()
        if b"gather_resources" in blob:
            raw = blob
print("raw", len(raw))
idx = 0
while True:
    j = raw.find(b"ui_game_symbol_challenge", idx)
    if j < 0:
        break
    endn = j
    while endn < len(raw) and 32 < raw[endn] < 127:
        endn += 1
    name = raw[j:endn].decode()
    end = endn
    end += (4 - ((end - 0) % 4)) % 4
    # alignment is from object start, endn may already be unaligned
    vals = struct.unpack_from("<8i", raw, end)
    if name.endswith("gather_resources") or name.endswith("craft_tools") or "basics" in name:
        print(name, vals)
    idx = endn
