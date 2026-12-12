import struct
from pathlib import Path
import UnityPy
from PIL import Image

p = r"C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die - Progress\7DaysToDie_Data\data.unity3d"
env = UnityPy.load(p)
out = Path(r"c:\GitHub\7D2D-Mods\00_Support\WorkspaceData\Scratch\quest-tracker\art")
symbol = None
for obj in env.objects:
    if obj.type.name == "Texture2D" and obj.path_id == 162:
        symbol = obj.read().image
print("symbol", symbol.size)

raw = None
for obj in env.objects:
    if obj.type.name == "MonoBehaviour" and obj.path_id == 1603:
        raw = obj.get_raw_data()

i = 0
rows = []
while i < len(raw) - 8:
    n = int.from_bytes(raw[i:i + 4], "little")
    if 4 <= n <= 80 and i + 4 + n <= len(raw):
        s = raw[i + 4:i + 4 + n]
        if all(32 < b < 127 for b in s):
            end = i + 4 + n
            end += (4 - (end % 4)) % 4
            if end + 16 <= len(raw):
                x, y, w, h = struct.unpack_from("<4i", raw, end)
                if 1 <= w <= 256 and 1 <= h <= 256 and x >= 0 and y >= 0:
                    rows.append((s.decode(), x, y, w, h))
                    i = end + 48
                    continue
    i += 1
print("sprites", len(rows))
for name, x, y, w, h in rows:
    if "Mouse" in name or "mouse" in name:
        print(name, x, y, w, h)
        for flip, tag in ((False, "top"), (True, "bot")):
            top = (symbol.height - (y + h)) if flip else y
            crop = symbol.crop((x, top, x + w, top + h))
            bg = Image.new("RGBA", (w * 4, h * 4), (76, 113, 149, 255))
            big = crop.resize((w * 4, h * 4), Image.Resampling.NEAREST)
            bg.alpha_composite(big)
            bg.save(out / f"mouse-{tag}-{name}.png")
