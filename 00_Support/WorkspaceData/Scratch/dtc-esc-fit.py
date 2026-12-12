import csv

locp = r"c:\GitHub\7D2D-Mods\02_ActiveBuild\zzzzzAGF-V3-COMPAT-DishongTowerChallenge-v1.0.1\Config\Localization.csv"

# english is column index 6 in the header
want = {
    "windowESC_color_page_0_body",
    "windowESC_color_page_1_rules",
    "windowESC_color_page_2_body",
    "windowESC_color_page_3_body",
}

rows = {}
with open(locp, encoding="utf-8", errors="replace", newline="") as fh:
    r = csv.reader(fh)
    header = next(r)
    # find english
    try:
        ei = header.index("english")
    except ValueError:
        ei = 6
    for row in r:
        if not row:
            continue
        if row[0] in want and row[0] not in rows:
            text = row[ei] if len(row) > ei else ""
            rows[row[0]] = text

# ReferenceFont average advance is about 0.45 of font size for mixed case.
# Welcome line that is one line at font 24 in width 815 gives a check.
WIDTH = 815

def lines_at(text, font):
    # strip color tags for width
    import re
    raw = text.replace("\\n", "\n")
    raw = re.sub(r"\[[^\]]*\]", "", raw)
    adv = font * 0.45
    total = 0
    for para in raw.split("\n"):
        if para.strip() == "":
            total += 1
            continue
        width = len(para) * adv
        total += max(1, int(width // WIDTH) + (1 if width % WIDTH else 0))
    return total, len(raw)

for k, t in rows.items():
    print("KEY", k, "chars", len(t))
    for font in (24, 26, 28, 32, 36):
        n, _ = lines_at(t, font)
        h = n * font
        print(f"  font {font}: ~{n} lines, height {h}, box 558, fit {h <= 558}")
