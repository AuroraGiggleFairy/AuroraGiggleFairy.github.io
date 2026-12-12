import os
import struct

import UnityPy

GAME = r"C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die - Progress\7DaysToDie_Data\data.unity3d"
OUT = r"c:\GitHub\7D2D-Mods\00_Support\WorkspaceData\Scratch\quest-tracker\art"
WANTED = {
    "ui_game_popup",
    "ui_game_symbol_quest",
    "ui_game_symbol_treasure",
    "ui_game_symbol_map",
    "ui_game_symbol_check",
    "ui_game_symbol_x",
    "ui_game_symbol_hammer",
}
env = UnityPy.load(GAME)
atlas = None
raw = None
for obj in env.objects:
    if obj.type.name == "Texture2D" and obj.read().m_Name == "UIAtlas":
        atlas = obj.read().image
    if obj.type.name == "MonoBehaviour" and obj.path_id == 1627:
        blob = obj.get_raw_data()
        if len(blob) == 35668:
            raw = blob

i = 0
while i < len(raw) - 20:
    n = int.from_bytes(raw[i : i + 4], "little")
    if 3 <= n <= 90 and i + 4 + n < len(raw):
        s = raw[i + 4 : i + 4 + n]
        if all(32 <= b < 127 for b in s):
            end = i + 4 + n
            end += (4 - (end % 4)) % 4
            if end + 16 <= len(raw):
                x, y, w, h = struct.unpack_from("<4i", raw, end)
                name = s.decode()
                if name in WANTED and 0 <= x < 4096 and 0 < w <= 1024:
                    top = atlas.height - (y + h)
                    crop = atlas.crop((x, top, x + w, top + h))
                    crop.save(os.path.join(OUT, name + ".png"))
                    print("saved", name, w, h)
                    if name == "ui_game_popup":
                        px = crop.getpixel((w // 2, h // 2))
                        edge = crop.getpixel((2, h // 2))
                        print(" center", px, "edge", edge)
                i = end + 48
                continue
    i += 1
