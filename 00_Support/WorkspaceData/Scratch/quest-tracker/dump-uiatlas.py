import UnityPy

p = r"C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die - Progress\7DaysToDie_Data\data.unity3d"
env = UnityPy.load(p)
by_id = {obj.path_id: obj for obj in env.objects}
raw = by_id[1627].get_raw_data()
print("len", len(raw))
idx = raw.find(b"ui_game_popup")
print("popup", idx)
idx2 = raw.find(b"ui_game_symbol_quest")
print("quest", idx2)
print(raw[idx - 16 : idx + 80] if idx >= 0 else raw[:200])
