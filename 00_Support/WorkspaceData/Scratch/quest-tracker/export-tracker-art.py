import os
import struct

import UnityPy

GAME = r"C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die - Progress\7DaysToDie_Data\data.unity3d"
OUT = r"c:\GitHub\7D2D-Mods\00_Support\WorkspaceData\Scratch\quest-tracker\art"
NAMES = [
    "ui_game_popup",
    "ui_game_symbol_quest",
    "ui_game_symbol_treasure",
    "ui_game_symbol_map",
    "ui_game_symbol_check",
    "ui_game_symbol_x",
    "ui_game_symbol_challenge_basics_gather_resources",
    "ui_game_symbol_challenge_basics_craft_tools",
    "ui_game_symbol_hammer",
]

os.makedirs(OUT, exist_ok=True)
env = UnityPy.load(GAME)
atlas = None
font = None
raws = []
for obj in env.objects:
    if obj.type.name == "Texture2D":
        data = obj.read()
        if data.m_Name == "UIAtlas":
            atlas = data.image
    elif obj.type.name == "Font":
        data = obj.read()
        if data.m_Name == "opinionproextracondensed-bold":
            font = bytes(data.m_FontData)
    elif obj.type.name == "MonoBehaviour":
        blob = obj.get_raw_data()
        if b"ui_game_popup" in blob or b"gather_resources" in blob:
            raws.append(blob)


def candidates(name: str):
    blob_name = name.encode("ascii")
    found = []
    for raw in raws:
        start = 0
        while True:
            idx = raw.find(blob_name, start)
            if idx < 0:
                break
            start = idx + 1
            if idx > 0 and 32 < raw[idx - 1] < 127:
                continue
            after = idx + len(blob_name)
            if after < len(raw) and 32 < raw[after] < 127:
                continue
            end = after + (4 - (after % 4)) % 4
            x, y, w, h = struct.unpack_from("<4i", raw, end)
            if w <= 0 or h <= 0 or x < 0 or y < 0:
                continue
            if x + w > atlas.width or y + h > atlas.height:
                continue
            found.append((x, y, w, h))
    return found


for name in NAMES:
    best = None
    for x, y, w, h in candidates(name):
        top = atlas.height - (y + h)
        crop = atlas.crop((x, top, x + w, top + h))
        alpha = crop.getchannel("A")
        hi = max(alpha.getdata())
        opaque = sum(1 for a in alpha.getdata() if a > 20)
        score = opaque if hi > 0 else -1
        if best is None or score > best[0]:
            best = (score, crop, (x, y, w, h))
    if best is None or best[0] < 0:
        print("FAIL", name, candidates(name))
        continue
    best[1].save(os.path.join(OUT, name + ".png"))
    print(name, best[2], "opaque", best[0])

open(os.path.join(OUT, "ReferenceFont.ttf"), "wb").write(font)
