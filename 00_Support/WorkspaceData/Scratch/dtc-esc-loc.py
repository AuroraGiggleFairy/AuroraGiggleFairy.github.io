from pathlib import Path

dest = Path(r"c:\GitHub\7D2D-Mods\02_ActiveBuild\zzzzzAGF-V3-COMPAT-DishongTowerChallenge-v1.0.1\Config\Localization.csv")
src = Path(r"c:\GitHub\7D2D-Mods\02_ActiveBuild\AGF-V3-SERVER-1HUDPlus-v6.6.2\Config\Localization.csv")
need = {
    "xuiAGFFeatTabHUD",
    "xuiAGFFeatBtnFull",
    "xuiAGFFeatMenuBgOpacityWord",
    "xuiAGFFeatMenuBgOpacityDefault",
    "xuiAGFFeatMenuBgOpacityMedium",
    "xuiAGFFeatMenuBgOpacityHigh",
}
rows = []
for line in src.read_text(encoding="utf-8-sig").splitlines():
    key = line.split(",", 1)[0].strip('"')
    if key in need:
        rows.append(line)
text = dest.read_text(encoding="utf-8-sig")
if not text.endswith("\n"):
    text += "\n"
for row in rows:
    key = row.split(",", 1)[0].strip('"')
    if key not in text:
        text += row + "\n"
swaps = {
    "windowESC_color_page_1_button,,UI,,,[FFFFFF]Welcome!!![-]": "windowESC_color_page_1_button,,UI,,,[FFFFFF]Rules[-]",
    "windowESC_color_page_2_button,,UI,,,[FFFFFF]Rules[-]": "windowESC_color_page_2_button,,UI,,,[FFFFFF]Tips 1[-]",
    "windowESC_color_page_3_button,,UI,,,[FFFFFF]Etiquette[-]": "windowESC_color_page_3_button,,UI,,,[FFFFFF]Tips 2[-]",
    "windowESC_highvisibility_page_1_button,,UI,,,[FFFFFF]Welcome!!![-]": "windowESC_highvisibility_page_1_button,,UI,,,[FFFFFF]Rules[-]",
    "windowESC_highvisibility_page_2_button,,UI,,,[FFFFFF]Rules[-]": "windowESC_highvisibility_page_2_button,,UI,,,[FFFFFF]Tips 1[-]",
    "windowESC_highvisibility_page_3_button,,UI,,,[FFFFFF]Etiquette[-]": "windowESC_highvisibility_page_3_button,,UI,,,[FFFFFF]Tips 2[-]",
}
for old, new in swaps.items():
    if old not in text:
        raise SystemExit("loc missing " + old)
    text = text.replace(old, new, 1)
dest.write_text(text, encoding="utf-8")
print("keys", sum(1 for k in need if k in text))
