from pathlib import Path
data = Path(r"C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die - Progress\7DaysToDie_Data\Managed\Assembly-CSharp.dll").read_bytes()
low = data.lower()
idx = 0
seen = set()
while True:
    j = low.find(b"mouse", idx)
    if j < 0:
        break
    start = j
    while start > 0 and 32 <= data[start - 1] < 127:
        start -= 1
    end = j
    while end < len(data) and 32 <= data[end] < 127:
        end += 1
    s = data[start:end].decode("ascii", "replace")
    if s not in seen and len(s) < 80:
        seen.add(s)
        print(s)
    idx = j + 5
print("---", len(seen))
