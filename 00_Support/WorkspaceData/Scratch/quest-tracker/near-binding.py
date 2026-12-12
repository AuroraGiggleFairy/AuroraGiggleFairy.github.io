from pathlib import Path
data = Path(r"C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die - Progress\7DaysToDie_Data\Managed\Assembly-CSharp.dll").read_bytes()
needle = b"GetBindingString"
idx = 0
while True:
    j = data.find(needle, idx)
    if j < 0:
        break
    window = data[max(0, j - 200): j + 400]
    chars = []
    cur = bytearray()
    for b in window:
        if 32 <= b < 127:
            cur.append(b)
        else:
            if len(cur) >= 4:
                chars.append(cur.decode())
            cur = bytearray()
    if len(cur) >= 4:
        chars.append(cur.decode())
    print("---", j)
    print(" | ".join(chars))
    idx = j + len(needle)
