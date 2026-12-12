import json
import re

p = r"C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die - Progress\7DaysToDie_Data\StreamingAssets\aa\catalog.json"
text = open(p, encoding="utf-8").read()
cat = json.loads(text)
ids = cat["m_InternalIds"]
print("ids", len(ids))
for s in ids:
    low = s.lower()
    if any(k in low for k in ("atlas", "font", "ui", "sprite", "symbol")):
        print(s)
print("--- prefixes", cat.get("m_InternalIdPrefixes"))
