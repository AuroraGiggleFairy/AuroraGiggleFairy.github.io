import csv
import shutil
from pathlib import Path

win = Path(r"c:\GitHub\7D2D-Mods\02_ActiveBuild\zzzzzAGF-V3-COMPAT-DishongTowerChallenge-v1.0.1\Config\XUi_InGame\windows.xml")
text = win.read_text(encoding="utf-8")

def swap(old, new, expect):
    global text
    n = text.count(old)
    if n != expect:
        raise SystemExit(f"count {n} expected {expect} for {old[:80]!r}")
    text = text.replace(old, new)

swap('pos="-525,438"', 'pos="-525,403"', 1)
swap(
    '<rect name="Color" controller="TabSelectorTab" tab_key="windowESC_mode_color_tab">\n\n                  <rect name="core" depth="10" pos="-550,460"',
    '<rect name="Color" controller="TabSelectorTab" tab_key="windowESC_mode_color_tab">\n\n                  <rect name="core" depth="10" pos="-550,425"',
    1,
)
swap(
    '<rect name="HighVisibility" controller="TabSelectorTab" tab_key="windowESC_mode_highvisibility_tab">\n\n                  <rect name="core" depth="10" pos="-550,460"',
    '<rect name="HighVisibility" controller="TabSelectorTab" tab_key="windowESC_mode_highvisibility_tab">\n\n                  <rect name="core" depth="10" pos="-550,425"',
    1,
)
swap('pos="32,-90"', 'pos="32,-108"', 2)

welcome_keys = (
    "windowESC_color_page_0_body",
    "windowESC_highvisibility_page_0_body",
)
body_keys = (
    "windowESC_color_page_1_rules",
    "windowESC_color_page_2_body",
    "windowESC_color_page_3_body",
    "windowESC_highvisibility_page_1_rules",
    "windowESC_highvisibility_page_2_body",
    "windowESC_highvisibility_page_3_body",
)

lines = text.split("\n")
seen_w = 0
seen_b = 0
for i, line in enumerate(lines):
    if any(k in line for k in welcome_keys) and 'font_size="24"' in line:
        lines[i] = line.replace('justify="left"', 'justify="center"').replace('font_size="24"', 'font_size="40"')
        seen_w += 1
    elif any(k in line for k in body_keys) and 'font_size="24"' in line:
        lines[i] = line.replace('font_size="24"', 'font_size="26"')
        seen_b += 1
if seen_w != 2 or seen_b != 6:
    raise SystemExit(f"label edits welcome {seen_w} body {seen_b}")
text = "\n".join(lines)
if 'pos="-550,460"' not in text:
    raise SystemExit("AGF core was removed")
win.write_text(text, encoding="utf-8")
print("windows updated")

# localization: append missing keys that live in the source mods
compat = Path(r"c:\GitHub\7D2D-Mods\02_ActiveBuild\zzzzzAGF-V3-COMPAT-DishongTowerChallenge-v1.0.1\Config\Localization.csv")
sources = [
    Path(r"c:\GitHub\7D2D-Mods\02_ActiveBuild\AGF-V3-SERVER-1HUDPlus-v6.6.2\Config\Localization.csv"),
    Path(r"c:\GitHub\7D2D-Mods\02_ActiveBuild\AGF-V3-CLIENT-EnhancedAGF-v5.1.1\Config\Localization.csv"),
    Path(r"c:\GitHub\7D2D-Mods\02_ActiveBuild\AGF-V3-SERVER-2PurpleBook-v3.3.0\Config\Localization.csv"),
    Path(r"c:\GitHub\7D2D-Mods\02_ActiveBuild\AGF-V3-SERVER-2BMCounter-v4.0.5\Config\Localization.csv"),
    Path(r"c:\GitHub\7D2D-Mods\02_ActiveBuild\AGF-V3-SERVER-ScreamerAlert-v2.3.5\Config\Localization.csv"),
    Path(r"c:\GitHub\7D2D-Mods\02_ActiveBuild\AGF-V3-CLIENT-SmeltTimerOption-v1.1.1\Config\Localization.csv"),
    Path(r"c:\GitHub\7D2D-Mods\02_ActiveBuild\AGF-V3-SERVER-GlobalStormTracker-v2.1.3\Config\Localization.csv"),
]

def load(path):
    rows = {}
    with path.open(encoding="utf-8-sig", newline="") as fh:
        reader = csv.reader(fh)
        header = next(reader)
        for row in reader:
            if row and row[0] and row[0] not in rows:
                rows[row[0]] = row
    return header, rows

_, have = load(compat)
found = {}
for src in sources:
    _, rows = load(src)
    for k, row in rows.items():
        if k not in have and k not in found:
            found[k] = row

# only keys the compat XML actually references
import os, re
base = compat.parent
used = set()
for root, dirs, files in os.walk(base):
    for f in files:
        if f.endswith(".xml"):
            t = Path(root, f).read_text(encoding="utf-8", errors="replace")
            used |= set(re.findall(r'(?:text_key|caption_key)="([A-Za-z0-9_]+)"', t))

add = [found[k] for k in sorted(found) if k in used]
raw = compat.read_bytes()
if not raw.endswith(b"\n"):
    raw += b"\n"
compat.write_bytes(raw)
with compat.open("a", encoding="utf-8", newline="") as fh:
    w = csv.writer(fh, lineterminator="\n")
    for row in add:
        w.writerow(row)
print("loc added", len(add))
for row in add:
    if row[0].startswith("xuiAGFFeat"):
        print(" ", row[0])

dtc = Path(r"C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die - DTC\Mods\zzzzzAGF-V3-COMPAT-DishongTowerChallenge-v1.0.1")
shutil.copy2(win, dtc / "Config" / "XUi_InGame" / "windows.xml")
shutil.copy2(compat, dtc / "Config" / "Localization.csv")
print("copied")
