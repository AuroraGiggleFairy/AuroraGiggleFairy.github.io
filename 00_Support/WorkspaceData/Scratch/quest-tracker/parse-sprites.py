import struct
from pathlib import Path
import UnityPy
from PIL import Image

p = r"C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die - Progress\7DaysToDie_Data\data.unity3d"
env = UnityPy.load(p)
out = Path(r"c:\GitHub\7D2D-Mods\00_Support\WorkspaceData\Scratch\quest-tracker\art")

atlas = None
for obj in env.objects:
    if obj.type.name == "Texture2D" and obj.path_id == 216:
        atlas = obj.read().image
        break
print("atlas", atlas.size)

def sprites(raw):
    found = []
    i = 0
    nraw = len(raw)
    while i < nraw - 8:
        n = int.from_bytes(raw[i:i + 4], "little")
        if 4 <= n <= 80 and i + 4 + n <= nraw:
            s = raw[i + 4:i + 4 + n]
            if s.startswith(b"ui_") and all(32 < b < 127 for b in s):
                end = i + 4 + n
                end += (4 - (end % 4)) % 4
                if end + 48 <= nraw:
                    vals = struct.unpack_from("<12i", raw, end)
                    x, y, w, h = vals[:4]
                    if 1 <= w <= 512 and 1 <= h <= 512 and 0 <= x < 5000 and 0 <= y < 5000:
                        found.append((s.decode(), x, y, w, h, vals[4:8]))
                        i = end + 48
                        continue
        i += 1
    return found

want = (
    "ui_game_popup",
    "ui_game_symbol_check",
    "ui_game_symbol_x",
    "ui_game_symbol_quest",
    "ui_game_symbol_map",
    "ui_game_symbol_treasure",
    "ui_game_symbol_hammer",
    "ui_game_symbol_challenge_basics_gather_resources",
    "ui_game_symbol_challenge_basics_craft_tools",
)

for obj in env.objects:
    if obj.type.name != "MonoBehaviour":
        continue
    raw = obj.get_raw_data()
    if b"ui_game_popup" not in raw and b"mouse" not in raw.lower() and b"Mouse" not in raw:
        continue
    rows = sprites(raw)
    names = [r[0] for r in rows]
    mice = [n for n in names if "mouse" in n.lower() or "key" in n.lower() or "lmb" in n.lower()]
    print("blob", obj.path_id, "sprites", len(rows), "mice", mice[:12])
    for name, x, y, w, h, border in rows:
        if name in want or "mouse" in name.lower() or "gather" in name or "craft_tools" in name:
            print(f"  {name} {x},{y} {w}x{h} border {border}")
            if atlas and x + w <= atlas.width and y + h <= atlas.height:
                for flip, tag in ((False, "top"), (True, "bot")):
                    top = (atlas.height - (y + h)) if flip else y
                    if top < 0 or top + h > atlas.height:
                        continue
                    crop = atlas.crop((x, top, x + w, top + h))
                    bg = Image.new("RGBA", crop.size, (90, 20, 20, 255))
                    bg.alpha_composite(crop)
                    scale = 2 if max(w, h) < 80 else 1
                    big = bg.resize((w * scale, h * scale), Image.Resampling.NEAREST)
                    big.save(out / f"try-{obj.path_id}-{tag}-{name}.png")
