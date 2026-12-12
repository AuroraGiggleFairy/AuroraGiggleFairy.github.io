from pathlib import Path
data = Path(r"C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die - Progress\7DaysToDie_Data\Managed\Assembly-CSharp.dll").read_bytes()
needle = b"ui_game_symbol_"
idx = 0
seen = set()
while True:
    j = data.find(needle, idx)
    if j < 0:
        break
    end = j
    while end < len(data) and 32 <= data[end] < 127:
        end += 1
    s = data[j:end].decode()
    if s not in seen:
        seen.add(s)
    idx = end
for s in sorted(seen):
    low = s.lower()
    if any(k in low for k in ("mouse", "key", "button", "click", "pc", "input", "kbd")):
        print(s)
print("total symbols", len(seen))
