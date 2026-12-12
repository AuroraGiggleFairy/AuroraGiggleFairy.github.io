import struct
from PIL import Image
import UnityPy

p = r"C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die - Progress\7DaysToDie_Data\data.unity3d"
OUT = r"c:\GitHub\7D2D-Mods\00_Support\WorkspaceData\Scratch\quest-tracker\art"
env = UnityPy.load(p)
atlas = None
raw = None
for obj in env.objects:
    if obj.type.name == "Texture2D" and obj.read().m_Name == "UIAtlas":
        atlas = obj.read().image
    if obj.type.name == "MonoBehaviour" and obj.path_id == 1598:
        blob = obj.get_raw_data()
        if b"gather_resources" in blob:
            raw = blob

i = 0
rows = []
while i < len(raw) - 20:
    n = int.from_bytes(raw[i : i + 4], "little")
    if 3 <= n <= 90 and i + 4 + n < len(raw):
        s = raw[i + 4 : i + 4 + n]
        if all(32 <= b < 127 for b in s):
            end = i + 4 + n
            end += (4 - (end % 4)) % 4
            if end + 16 <= len(raw):
                x, y, w, h = struct.unpack_from("<4i", raw, end)
                if 0 <= x < 4096 and 0 <= y < 2048 and 0 < w <= 512 and 0 < h <= 512:
                    rows.append((s.decode(), x, y, w, h))
                    i = end + 48
                    continue
    i += 1
print("count", len(rows))
want = {
    "ui_game_popup",
    "ui_game_symbol_check",
    "ui_game_symbol_x",
    "ui_game_symbol_quest",
    "ui_game_symbol_challenge_basics_gather_resources",
    "ui_game_symbol_challenge_basics_craft_tools",
    "Button",
}
for row in rows:
    if row[0] in want:
        print(row)

def show(name, x, y, w, h):
    top = atlas.height - (y + h)
    crop = atlas.crop((x, top, x + w, top + h)).convert("RGBA")
    bg = Image.new("RGBA", crop.size, (90, 20, 20, 255))
    flat = Image.alpha_composite(bg, crop)
    scale = 4 if w < 80 else 2
    flat.resize((w * scale, h * scale), resample=0).save(OUT + "\\b2-" + name.replace(" ", "") + ".png")

for row in rows:
    if row[0] in ("ui_game_symbol_check", "ui_game_popup", "Button", "ui_game_symbol_x"):
        show(*row)
print("shown")
