from pathlib import Path
root = Path(r"C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die - Progress\7DaysToDie_Data\Managed")
needles = [b"GetBindingString", b"ui_game_symbol_mouse", b"Left Mouse", b"controller_art"]
for dll in root.glob("*.dll"):
    data = dll.read_bytes()
    hits = [n.decode() for n in needles if n in data]
    if hits:
        print(dll.name, hits)
