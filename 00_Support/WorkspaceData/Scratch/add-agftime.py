from pathlib import Path

src = Path(r"c:\GitHub\7D2D-Mods\02_ActiveBuild\AGF-V3-SERVER-1HUDPlus-v6.6.2\Config\Localization.csv")
dest = Path(r"c:\GitHub\7D2D-Mods\02_ActiveBuild\zzzzzAGF-V3-COMPAT-DishongTowerChallenge-v1.0.1\Config\Localization.csv")
row = None
for line in src.read_text(encoding="utf-8-sig").splitlines():
    if line.startswith('"agfTime"') or line.startswith("agfTime,"):
        row = line
        break
if row is None:
    raise SystemExit("agfTime missing")
text = dest.read_text(encoding="utf-8-sig")
if "agfTime" not in text:
    if not text.endswith("\n"):
        text += "\n"
    text += row + "\n"
    dest.write_text(text, encoding="utf-8")
print("has agfTime", "agfTime" in dest.read_text(encoding="utf-8"))
