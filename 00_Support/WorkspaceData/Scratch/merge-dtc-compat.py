# Merge the AGF mods from the DTC install into the Dishong compat mod.
import csv
import io
import shutil
import zipfile
from pathlib import Path

DTC_MODS = Path(r"C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die - DTC\Mods")
DEST = Path(r"c:\GitHub\7D2D-Mods\02_ActiveBuild\zzzzzAGF-V3-COMPAT-DishongTowerChallenge-v1.0.1")
ESC_ZIP = Path(r"C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die\Mods\temp\DTC AGF Mods\AGF-ESCWindow-Dishong-v1.0.1.zip")
PB_GEN = Path(r"c:\GitHub\7D2D-Mods\00_DLL-Projects\Generators\AGF-PurpleBookGenerator-v0.0.1\temp\dishong-rewrite-generated.xml")

SOURCES = [
    ("10_HUDPlus", "AGF-V3-SERVER-1HUDPlus-v6.6.2"),
    ("20_BMCounter", "AGF-V3-SERVER-2BMCounter-v4.0.5"),
    ("30_PurpleBook", "AGF-V3-SERVER-2PurpleBook-v3.3.0"),
    ("40_Enhanced", "AGF-V3-CLIENT-EnhancedAGF-v5.1.1"),
    ("50_Screamer", "AGF-V3-SERVER-ScreamerAlert-v2.3.5"),
    ("60_SmeltTimer", "AGF-V3-CLIENT-SmeltTimerOption-v1.1.1"),
]

NAME_MAP = {
    "AGF-EnhancedAGF": "AGF-COMPAT-DishongTowerChallenge",
    "AGF-1HUDPlus": "AGF-COMPAT-DishongTowerChallenge",
    "AGF-2BMCounter": "AGF-COMPAT-DishongTowerChallenge",
    "AGF-2PurpleBook": "AGF-COMPAT-DishongTowerChallenge",
    "AGF-ScreamerAlert": "AGF-COMPAT-DishongTowerChallenge",
    "AGF-SmeltTimerOption": "AGF-COMPAT-DishongTowerChallenge",
    "AGF-HUDPlus-PurpleBook": "DishongTowerChallenge",
}

SKIP_DIR = {"_AUTOBACKUP", "Links"}


def rewrite_names(text: str) -> str:
    for old, new in NAME_MAP.items():
        text = text.replace("mod_loaded('%s')" % old, "mod_loaded('%s')" % new)
    return text


def copy_tree(src_config: Path, dest_config: Path) -> int:
    n = 0
    if not src_config.is_dir():
        return 0
    for p in src_config.rglob("*"):
        if not p.is_file():
            continue
        if any(part in SKIP_DIR or part.startswith("_AUTOBACKUP") for part in p.parts):
            continue
        if p.suffix.lower() == ".csv":
            continue
        rel = p.relative_to(src_config)
        out = dest_config / rel
        out.parent.mkdir(parents=True, exist_ok=True)
        data = p.read_bytes()
        if p.suffix.lower() == ".xml":
            text = data.decode("utf-8-sig")
            if "Screamer" in str(src_config) or out.parent.name == "50_Screamer" or "50_Screamer" in str(out):
                text = fix_screamer(text)
            text = rewrite_names(text)
            if "BMCounter" in str(out) or "20_BMCounter" in str(out):
                text = fix_bm(text)
            out.write_text(text, encoding="utf-8")
        else:
            out.write_bytes(data)
        n += 1
    return n


def fix_screamer(text: str) -> str:
    old = '<if cond="mod_loaded(\'AGF-EnhancedAGF\')">\n\t\t\t\t<rect name="AGFEnhancedScreamerAlertRect" pos="-250,80"'
    new = '<else>\n\t\t\t\t<rect name="AGFEnhancedScreamerAlertRect" pos="-250,80"'
    if old not in text:
        print("WARN screamer else anchor missing")
        return text
    text = text.replace(old, new, 1)
    text = text.replace("\t\t\t</if>\n\t\t</conditional>", "\t\t\t</else>\n\t\t</conditional>", 1)
    return text


def fix_bm(text: str) -> str:
    return text.replace(
        'visible="{showtime}"',
        'visible="{# showtime and gamepref(\'BloodMoonRange\') == 0 #}"',
    )


def copy_dlls(src: Path) -> list:
    names = []
    for p in src.glob("*.dll"):
        shutil.copy2(p, DEST / p.name)
        names.append(p.name)
    return names


def copy_links(src: Path) -> list:
    link = src / "Links"
    names = []
    if not link.is_dir():
        return names
    dest = DEST / "Links"
    dest.mkdir(exist_ok=True)
    for p in link.iterdir():
        if p.is_file():
            shutil.copy2(p, dest / p.name)
            names.append(p.name)
    return names


def load_loc(path: Path, rows: dict, order: list, conflicts: list):
    raw = path.read_text(encoding="utf-8-sig")
    header = None
    body = []
    for line in raw.splitlines():
        if line.startswith("Key,") or line.startswith("key,"):
            header = line
            continue
        if line.startswith("<!--") or not line.strip():
            continue
        body.append(line)
    if header is None or not body:
        return header
    reader = csv.reader(io.StringIO("\n".join(body)))
    for row in reader:
        if not row or not row[0].strip():
            continue
        key = row[0]
        if key in rows and rows[key] != row:
            conflicts.append(key)
        if key not in rows:
            order.append(key)
        rows[key] = row
    return header


def write_loc(header: str, order: list, rows: dict, path: Path):
    buf = io.StringIO()
    writer = csv.writer(buf, lineterminator="\n")
    path.write_text(header + "\n", encoding="utf-8")
    lines = [header]
    for key in order:
        writer.writerow(rows[key])
    # csv.writer already used; grab value
    text = header + "\n" + buf.getvalue()
    path.write_text(text, encoding="utf-8")


def extract_generated():
    raw = PB_GEN.read_bytes()
    text = raw.decode("utf-16") if raw.startswith(b"\xff\xfe") or raw.startswith(b"\xfe\xff") else raw.decode("utf-8-sig")
    win = text.split("========== WINDOWS CONDITIONAL (GENERATED) ==========")[1]
    win = win.split("========== BUFFS CONDITIONAL")[0].strip()
    buff = text.split("========== BUFFS CONDITIONAL (GENERATED, NEW LEVEL CVARS ONLY) ==========")[1].strip()
    win = win.replace("mod_loaded('AGF-HUDPlus-PurpleBook')", "mod_loaded('DishongTowerChallenge')")
    buff = buff.replace("mod_loaded('AGF-HUDPlus-PurpleBook')", "mod_loaded('DishongTowerChallenge')")
    folder = DEST / "Config" / "Bundle" / "90_DTCAdjust"
    folder.mkdir(parents=True, exist_ok=True)
    (folder / "purplebook-windows.xml").write_text("<AGF-DishongTowerChallenge>\n" + win + "\n</AGF-DishongTowerChallenge>\n", encoding="utf-8")
    (folder / "purplebook-buffs.xml").write_text("<AGF-DishongTowerChallenge>\n" + buff + "\n</AGF-DishongTowerChallenge>\n", encoding="utf-8")


def write_compass():
    path = DEST / "Config" / "XUi_InGame" / "windows.xml"
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text("""<AGF-DishongTowerChallenge>
	<conditional>
		<if cond="mod_loaded('DishongTowerChallenge')">
			<append xpath="/windows/window[@name='windowCompass']">
				<rect name="floorLevel" controller="PlayerStats, EnhancedAGF" pos="70,-87" width="380">
					<label depth="6" name="TextContent" pos="0,0" font_size="60" color="[white]" justify="center" text="{PlayerFloorLevelDTC}" height="35" width="380" style="outline" effect="outline" effect_distance="1,1" effect_color="[black]"/>
				</rect>
			</append>
			<set xpath="/windows/window[@name='windowTargetBar']/rect[1]/@pos">-199,-142</set>
			<set xpath="/windows/window[@name='windowTargetBar']/rect[2]/@pos">-267,-142</set>
		</if>
	</conditional>
</AGF-DishongTowerChallenge>
""", encoding="utf-8")


def fix_floor():
    path = DEST / "Config" / "buffs.xml"
    text = path.read_text(encoding="utf-8")
    old = """action="ModifyCVar" cvar="floorLevel" operation="set" value="9">
								<requirement name="EntityElevation" operation="LTE" value="115"/>
								<requirement name="EntityElevation" operation="GT" value="103"/>"""
    new = """action="ModifyCVar" cvar="floorLevel" operation="set" value="9">
								<requirement name="EntityElevation" operation="LTE" value="115"/>
								<requirement name="EntityElevation" operation="GT" value="109"/>"""
    if old not in text:
        print("WARN floor 9 anchor missing")
        return
    path.write_text(text.replace(old, new, 1), encoding="utf-8")


def main():
    bundle = DEST / "Config" / "Bundle"
    if bundle.exists():
        shutil.rmtree(bundle)
    dlls = []
    links = []
    xml_count = 0
    loc_rows = {}
    loc_order = []
    conflicts = []
    header = None
    for folder_name, src_name in SOURCES:
        src = DTC_MODS / src_name
        n = copy_tree(src / "Config", bundle / folder_name)
        xml_count += n
        dlls += copy_dlls(src)
        links += copy_links(src)
        loc = src / "Config" / "Localization.csv"
        if loc.is_file():
            h = load_loc(loc, loc_rows, loc_order, conflicts)
            if h:
                header = h
        print(src_name, "files", n)

    # ESC window from the zip. It was not a folder in the DTC Mods directory.
    esc_root = bundle / "70_ESCWindow"
    with zipfile.ZipFile(ESC_ZIP) as zf:
        for info in zf.infolist():
            name = info.filename
            if name.endswith("/") or "ModInfo" in name or name.endswith(".txt"):
                continue
            data = zf.read(info)
            rel = Path(name)
            parts = rel.parts[1:]  # drop zip root folder
            if not parts:
                continue
            if parts[0] == "Config":
                if rel.suffix.lower() == ".csv":
                    tmp = DEST / "_esc_loc.csv"
                    tmp.write_bytes(data)
                    h = load_loc(tmp, loc_rows, loc_order, conflicts)
                    if h:
                        header = h
                    tmp.unlink()
                    continue
                out = esc_root.joinpath(*parts[1:])
                out.parent.mkdir(parents=True, exist_ok=True)
                if rel.suffix.lower() == ".xml":
                    out.write_text(rewrite_names(data.decode("utf-8-sig")), encoding="utf-8")
                else:
                    out.write_bytes(data)
                xml_count += 1
            elif parts[0] == "Links":
                dest_links = DEST / "Links"
                dest_links.mkdir(exist_ok=True)
                (dest_links / parts[-1]).write_bytes(data)
                links.append(parts[-1])
    print("esc extracted")

    own_loc = DEST / "Config" / "Localization.csv"
    if own_loc.is_file():
        h = load_loc(own_loc, loc_rows, loc_order, conflicts)
        if h:
            header = h
    write_loc(header, loc_order, loc_rows, own_loc)
    extract_generated()
    write_compass()
    fix_floor()
    print("xml", xml_count, "dlls", dlls, "links", links, "loc", len(loc_order), "conflicts", len(set(conflicts)))


if __name__ == "__main__":
    main()
