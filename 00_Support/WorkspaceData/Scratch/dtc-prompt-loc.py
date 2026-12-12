import csv
from pathlib import Path

src = Path(r"c:\GitHub\7D2D-Mods\02_ActiveBuild\AGF-V3-CLIENT-EnhancedAGF-v5.1.1\Config\Localization.csv")
compat = Path(r"c:\GitHub\7D2D-Mods\02_ActiveBuild\zzzzzAGF-V3-COMPAT-DishongTowerChallenge-v1.0.1\Config\Localization.csv")

def load(path):
    rows = {}
    order = []
    with path.open(encoding="utf-8-sig", newline="") as fh:
        reader = csv.reader(fh)
        next(reader)
        for row in reader:
            if row and row[0] and row[0] not in rows:
                rows[row[0]] = row
                order.append(row[0])
    return rows, order

have, _ = load(compat)
source, order = load(src)
add = [source[k] for k in order if k not in have]
raw = compat.read_bytes()
if not raw.endswith(b"\n"):
    raw += b"\n"
compat.write_bytes(raw)
with compat.open("a", encoding="utf-8", newline="") as fh:
    w = csv.writer(fh, lineterminator="\n")
    for row in add:
        w.writerow(row)
print("added", len(add))
for row in add:
    print(row[0])
