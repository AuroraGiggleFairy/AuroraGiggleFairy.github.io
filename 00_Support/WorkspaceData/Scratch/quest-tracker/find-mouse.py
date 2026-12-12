import struct
from pathlib import Path
import UnityPy
from PIL import Image

p = r"C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die - Progress\7DaysToDie_Data\data.unity3d"
env = UnityPy.load(p)
out = Path(r"c:\GitHub\7D2D-Mods\00_Support\WorkspaceData\Scratch\quest-tracker\art")

textures = {}
for obj in env.objects:
    if obj.type.name == "Texture2D":
        data = obj.read()
        if data.m_Width >= 256:
            textures[obj.path_id] = data.image
            print("tex", obj.path_id, data.m_Name, data.image.size)

needle = b"Mouse_LeftButton_Large"
for obj in env.objects:
    if obj.type.name != "MonoBehaviour":
        continue
    raw = obj.get_raw_data()
    j = raw.find(needle)
    if j < 0:
        continue
    print("found in", obj.path_id, "at", j, "len", len(raw))
    # length prefix should sit 4 bytes before
    n = int.from_bytes(raw[j - 4:j], "little")
    print(" length prefix", n)
    end = j + n
    end += (4 - (end % 4)) % 4
    vals = struct.unpack_from("<12i", raw, end)
    print(" vals", vals)
