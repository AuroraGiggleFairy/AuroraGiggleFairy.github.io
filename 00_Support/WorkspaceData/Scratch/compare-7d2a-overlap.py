import re
from pathlib import Path

root = Path(r"C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die - Copy\Mods")
auto = root / "7DaysToAutomate"
mods = sorted(p for p in root.iterdir() if p.is_dir() and "-SERVER-" in p.name)

xpath_re = re.compile(r"""\b(?:xpath|setattribute)\s*=\s*(["'])(.*?)\1""", re.I | re.S)
ent_re = re.compile(
    r"""(item|block|recipe|buff|window|perk|vehicle|lootcontainer|lootgroup|challenge|quest|entity_class|item_modifier|display_type)\[@([A-Za-z0-9_]+)=['"]([^'"]+)['"]"""
)
display_re = re.compile(r"""item_display_info\[@display_type=['"]([^'"]+)['"]""")

def xml_targets(folder):
    found = {}
    files = 0
    xcount = 0
    for f in folder.rglob("*.xml"):
        if "XmlBackup" in f.parts:
            continue
        files += 1
        text = f.read_text(encoding="utf-8", errors="ignore")
        filekey = f.name.lower()
        for _q, xp in xpath_re.findall(text):
            xcount += 1
            keys = set()
            for kind, attr, name in ent_re.findall(xp):
                if attr == "name" and name in {"Tags", "Class", "Action0", "Action1", "value", "Stacknumber"}:
                    continue
                keys.add((filekey, kind, name))
            for name in display_re.findall(xp):
                keys.add((filekey, "display_type", name))
            for key in keys:
                found.setdefault(key, set()).add(xp[:180])
    return found, files, xcount

def strings_heap(data: bytes):
    idx = data.find(b"BSJB")
    if idx < 0:
        return set()
    ver_len = int.from_bytes(data[idx + 12 : idx + 16], "little")
    stream_off = idx + 16 + ver_len
    if (16 + ver_len) % 4:
        stream_off += 4 - ((16 + ver_len) % 4)
    stream_count = int.from_bytes(data[stream_off + 2 : stream_off + 4], "little")
    p = stream_off + 4
    strings = b""
    for _ in range(stream_count):
        off = int.from_bytes(data[p : p + 4], "little")
        size = int.from_bytes(data[p + 4 : p + 8], "little")
        p += 8
        name = bytearray()
        while data[p] != 0:
            name.append(data[p])
            p += 1
        p += 1
        while p % 4:
            p += 1
        if bytes(name) == b"#Strings":
            strings = data[idx + off : idx + off + size]
            break
    names = set()
    for raw in strings.split(b"\x00"):
        if 3 <= len(raw) <= 120:
            try:
                names.add(raw.decode("utf-8"))
            except Exception:
                pass
    return names

auto_t, auto_files, auto_x = xml_targets(auto)
print(f"AUTO files={auto_files} xpaths={auto_x} entity_keys={len(auto_t)}")

auto_types = strings_heap((auto / "7DaysToAutomate.dll").read_bytes())
repair_needles = [
    "ItemActionRepair",
    "XUiC_Radial",
    "SetupRadial",
    "HasRadial",
    "SetActivatableItemData",
    "OnHoldingUpdate",
    "ExecuteAction",
    "CanRemoveRequiredResource",
    "isShowOverlay",
    "getOverlayData",
    "GetCrosshairType",
    "PipeBulk",
    "ShapeBulk",
    "MassUpgrade",
    "meleeToolRepairT3Nailgun",
    "XUiC_HUDStatBar",
    "GetBindingValueInternal",
]
print("AUTO repair needles present:")
for n in repair_needles:
    print(f"  {n}: {n in auto_types}")

print("\n===== PER MOD =====")
for mod in mods:
    mt, files, xcount = xml_targets(mod)
    shared = sorted(set(mt) & set(auto_t))
    print(f"\n## {mod.name} xml_files={files} xpaths={xcount} shared={len(shared)}")
    for key in shared:
        print(f"  {key[0]} {key[1]} {key[2]}")
        for xp in sorted(auto_t[key])[:2]:
            print(f"    7D2A: {xp}")
        for xp in sorted(mt[key])[:2]:
            print(f"    MOD:  {xp}")
    for dll in mod.rglob("*.dll"):
        types = strings_heap(dll.read_bytes())
        hits = [n for n in repair_needles if n in types and n in auto_types]
        print(f"  DLL {dll.name} repair-needles also in 7D2A: {', '.join(hits) if hits else 'none'}")
