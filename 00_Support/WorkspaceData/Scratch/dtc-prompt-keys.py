import csv
import re
from pathlib import Path

root = Path(r"c:\GitHub\7D2D-Mods\00_DLL-Projects\Projects\DLL_NoEAC-EnhancedAGF\src")
keys = set()
for p in root.rglob("*.cs"):
    t = p.read_text(encoding="utf-8", errors="replace")
    keys |= set(re.findall(r'Localization\.Get\(\s*"([^"]+)"', t))
    keys |= set(re.findall(r'"(xui[A-Za-z0-9]+AGF)"', t))
    keys |= set(re.findall(r'"(agf[A-Za-z0-9]+)"', t))

compat = Path(r"c:\GitHub\7D2D-Mods\02_ActiveBuild\zzzzzAGF-V3-COMPAT-DishongTowerChallenge-v1.0.1\Config\Localization.csv")
have = set()
with compat.open(encoding="utf-8-sig", newline="") as fh:
    reader = csv.reader(fh)
    next(reader)
    for row in reader:
        if row and row[0]:
            have.add(row[0])

missing = sorted(k for k in keys if k not in have)
print("missing", len(missing))
for k in missing:
    print(k)
