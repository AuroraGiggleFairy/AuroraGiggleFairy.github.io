import re
import shutil
from pathlib import Path

root = Path(r"c:\GitHub\7D2D-Mods\02_ActiveBuild\zzzzzAGF-V3-COMPAT-DishongTowerChallenge-v1.0.1")
bundle = root / "Config" / "Bundle"
popup = Path(r"c:\GitHub\7D2D-Mods\02_ActiveBuild\AGF-V3-SERVER-2RemoveEnteringPopUp-v2.1.2\Config\XUi_InGame\windows.xml")


def inner(path: Path) -> str:
    text = path.read_text(encoding="utf-8-sig").strip()
    if text.startswith("<?xml"):
        text = text.split("?>", 1)[1].strip()
    match = re.match(r"<([A-Za-z0-9_\-:.]+)(?:\s[^>]*)?>", text)
    if not match:
        raise SystemExit("no root in %s" % path)
    name = match.group(1)
    body = text[match.end():]
    close = "</%s>" % name
    idx = body.rfind(close)
    if idx < 0:
        raise SystemExit("no close in %s" % path)
    return body[:idx].strip("\r\n")


def append_into(dest: Path, parts: list):
    text = dest.read_text(encoding="utf-8-sig")
    match = re.search(r"</([A-Za-z0-9_\-:.]+)>\s*$", text)
    if not match:
        raise SystemExit("dest has no close %s" % dest)
    close = match.group(0)
    start = match.start()
    body = "\n\n".join(parts)
    dest.write_text(text[:start] + "\n" + body + "\n" + close + "\n", encoding="utf-8")


def write_new(dest: Path, parts: list):
    dest.parent.mkdir(parents=True, exist_ok=True)
    dest.write_text(
        "<AGF-DishongTowerChallenge>\n" + "\n\n".join(parts) + "\n</AGF-DishongTowerChallenge>\n",
        encoding="utf-8",
    )


windows_extra = [
    bundle / "40_Enhanced" / "XUi_InGame" / "windows.xml",
    bundle / "20_BMCounter" / "XUi_InGame" / "windows.xml",
    bundle / "30_PurpleBook" / "XUi_InGame" / "windows.xml",
    bundle / "50_Screamer" / "XUi_InGame" / "windows.xml",
    bundle / "60_SmeltTimer" / "XUi_InGame" / "windows.xml",
    bundle / "70_ESCWindow" / "XUi_InGame" / "windows.xml",
    popup,
    bundle / "90_DTCAdjust" / "purplebook-windows.xml",
]
append_into(root / "Config" / "XUi_InGame" / "windows.xml", [inner(p) for p in windows_extra])

xui_extra = [
    bundle / "30_PurpleBook" / "XUi_InGame" / "xui.xml",
    bundle / "70_ESCWindow" / "XUi_InGame" / "xui.xml",
]
append_into(root / "Config" / "XUi_InGame" / "xui.xml", [inner(p) for p in xui_extra])

write_new(
    root / "Config" / "XUi_InGame" / "styles.xml",
    [inner(bundle / "70_ESCWindow" / "XUi_InGame" / "styles.xml")],
)
append_into(
    root / "Config" / "buffs.xml",
    [
        inner(bundle / "30_PurpleBook" / "buffs.xml"),
        inner(bundle / "90_DTCAdjust" / "purplebook-buffs.xml"),
    ],
)
write_new(root / "Config" / "gameevents.xml", [inner(bundle / "30_PurpleBook" / "gameevents.xml")])

shutil.copy2(bundle / "10_HUDPlus" / "items.xml", root / "Config" / "items.xml")
shutil.copy2(bundle / "10_HUDPlus" / "ui_display.xml", root / "Config" / "ui_display.xml")

shutil.rmtree(bundle)
print("bundle removed")
print("windows bytes", (root / "Config" / "XUi_InGame" / "windows.xml").stat().st_size)
print("has popup", "windowEntering" in (root / "Config" / "XUi_InGame" / "windows.xml").read_text(encoding="utf-8"))
print("has schematics", "Schematics" in (root / "Config" / "XUi_InGame" / "windows.xml").read_text(encoding="utf-8"))
print("has windowESC", "windowESC" in (root / "Config" / "XUi_InGame" / "windows.xml").read_text(encoding="utf-8"))
