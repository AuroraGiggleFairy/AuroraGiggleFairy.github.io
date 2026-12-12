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

def sprites(raw):
    found = []
    i = 0
    nraw = len(raw)
    while i < nraw - 8:
        n = int.from_bytes(raw[i:i + 4], "little")
        if 4 <= n <= 90 and i + 4 + n <= nraw:
            s = raw[i + 4:i + 4 + n]
            if all(32 < b < 127 for b in s) and s[:3] in (b"ui_", b"but", b"key", b"pc_"):
                end = i + 4 + n
                end += (4 - (end % 4)) % 4
                if end + 48 <= nraw:
                    vals = struct.unpack_from("<12i", raw, end)
                    x, y, w, h = vals[:4]
                    if 1 <= w <= 600 and 1 <= h <= 600 and x >= 0 and y >= 0:
                        found.append((s.decode(), x, y, w, h))
                        i = end + 48
                        continue
        i += 1
    return found

raw = None
for obj in env.objects:
    if obj.type.name == "MonoBehaviour" and obj.path_id == 1598:
        raw = obj.get_raw_data()
rows = sprites(raw)
print("count", len(rows))
for name, x, y, w, h in rows:
    low = name.lower()
    if any(k in low for k in ("mouse", "button", "click", "keyboard", "pc", "input", "primary", "lmb")):
        print(name, x, y, w, h)

need = [
    "ui_game_popup",
    "ui_game_symbol_map",
    "ui_game_symbol_treasure",
    "ui_game_symbol_challenge_basics_craft_tools",
    "ui_game_symbol_hammer",
    "ui_game_symbol_quest",
    "ui_game_symbol_check",
    "ui_game_symbol_x",
    "ui_game_symbol_challenge_basics_gather_resources",
]
by = {n: (x, y, w, h) for n, x, y, w, h in rows}
sky = (76, 113, 149, 255)
for name in need:
    x, y, w, h = by[name]
    crop = atlas.crop((x, y, x + w, y + h))
    bg = Image.new("RGBA", crop.size, sky)
    bg.alpha_composite(crop)
    bg.save(out / f"real-{name}.png")
    # also the raw sprite with its alpha
    crop.save(out / f"sprite-{name}.png")
    # alpha stats
    a = list(crop.getchannel("A").getdata())
    print(name, "alpha", min(a), max(a), "mean", sum(a) // len(a))
