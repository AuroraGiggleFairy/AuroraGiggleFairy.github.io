from pathlib import Path

files = [
    Path(r"c:\GitHub\7D2D-Mods\02_ActiveBuild\AGF-V3-SERVER-1HUDPlus-v6.6.2\Config\XUi_InGame\windows.xml"),
    Path(r"c:\GitHub\7D2D-Mods\02_ActiveBuild\zzzzzAGF-V3-COMPAT-DishongTowerChallenge-v1.0.1\Config\XUi_InGame\windows.xml"),
]
needle = "autorunMountedVisible"
for path in files:
    text = path.read_text(encoding="utf-8")
    print("FILE", path.parent.parent.parent.name)
    start = 0
    n = 0
    while True:
        i = text.find(needle, start)
        if i < 0:
            break
        n += 1
        before = text[:i]
        if_at = before.rfind("<if ")
        else_at = before.rfind("<else>")
        closer = max(if_at, else_at)
        cond = text[closer:closer+80].replace("\n", " ")
        print(n, cond)
        start = i + len(needle)
