import os
ROOT = r"C:\GitHub\7D2D-Mods"
ENGINE = os.path.join(ROOT, "00_Support", "Automation", "workflow", "05_pipeline_engine.py")
STEPS = os.path.join(ROOT, "00_Support", "Automation", "workflow", "Publish-Run-Steps.md")
def load(p):
    with open(p, "r", encoding="utf-8", newline="") as f:
        return f.read()
def rep(t, old, new, label):
    n = t.count(old)
    if n != 1:
        raise SystemExit(f"ANCHOR FAIL ({n}): {label}")
    return t.replace(old, new)
t = load(ENGINE)
nl = "\r\n" if "\r\n" in t else "\n"
R = lambda s: s.replace("\n", nl)

t = rep(t, R('''    "AGF-LootStaysOnEmpty",
})
'''), R('''    "AGF-LootStaysOnEmpty",
})
# Aurora (Dec 12, 2026): Backpack 120 and Backpack 192 ship in .Optionals-Requested of every Giggle Pack variant.
# Backpack Min 60 and No Scroll Backpack stay in the root. Pack-only: this list does NOT change gigglepack_place,
# gigglepack_keeps_game_root, or the Steam Mods folder copy rules.
GIGGLEPACK_VARIANT_OPTIONAL_REQUESTED_MODINFO_NAMES = frozenset({
    "AGF-2Backpack120",
    "AGF-2Backpack192",
})
'''), "const")

t = rep(t, R('''    if place == "client":
        return "" if server_only else "root"
'''), R('''    if gigglepack_modinfo_name(folder_name) in GIGGLEPACK_VARIANT_OPTIONAL_REQUESTED_MODINFO_NAMES:
        return GAME_OPTIONALS_REQUESTED_DIR
    if place == "client":
        return "" if server_only else "root"
'''), "variant place")

t = rep(t, R('''    requested = {f for f in folders if gigglepack_place(f) == "requested"}
'''), R('''    requested = {
        f
        for f in folders
        if gigglepack_place(f) == "requested"
        or gigglepack_modinfo_name(f) in GIGGLEPACK_VARIANT_OPTIONAL_REQUESTED_MODINFO_NAMES
    }
    bp120 = {f for f in folders if gigglepack_modinfo_name(f) == "AGF-2Backpack120"}
    bp192 = {f for f in folders if gigglepack_modinfo_name(f) == "AGF-2Backpack192"}
    bpmin60 = {f for f in folders if gigglepack_modinfo_name(f) == "AGF-2BackpackMin60"}
    variant_packs_live = [packs.get(name, ([], {})) for name in GIGGLEPACK_PACK_NAMES]
'''), "live requested")

t = rep(t, R('''        ("live active build: no DLL mod in the EAC friendly gigglepack", not any(gigglepack_folder_has_dll(f) for f in friendly_all)),
'''), R('''        ("live active build: no DLL mod in the EAC friendly gigglepack", not any(gigglepack_folder_has_dll(f) for f in friendly_all)),
        (
            "live active build: backpack 120 and backpack 192 sit in .Optionals-Requested of all 3 gigglepack variants",
            bool(bp120) and bool(bp192) and all(
                (bp120 | bp192) <= set(opt.get(GAME_OPTIONALS_REQUESTED_DIR, [])) and not ((bp120 | bp192) & set(roots))
                for roots, opt in variant_packs_live
            ),
        ),
        (
            "live active build: backpack min 60 stays in the root of all 3 gigglepack variants",
            bool(bpmin60) and all(bpmin60 <= set(roots) for roots, _opt in variant_packs_live),
        ),
'''), "live asserts")

t = rep(t, R('''    xml_compat = "zzzzzAGF-V3-COMPAT-XmlCompat-v1.0.0"
'''), R('''    xml_compat = "zzzzzAGF-V3-COMPAT-XmlCompat-v1.0.0"
    bp120 = "AGF-V3-SERVER-2Backpack120-v1.0.1"
    bp192 = "AGF-V3-SERVER-2Backpack192-v1.0.1"
    bpmin60 = "AGF-V3-SERVER-2BackpackMin60-v1.0.1"
'''), "fixture names")
t = rep(t, R('''        lawn_simple: ("AGF-LawnTractorV3Simplified", False),
'''), R('''        lawn_simple: ("AGF-LawnTractorV3Simplified", False),
        bp120: ("AGF-2Backpack120", False),
        bp192: ("AGF-2Backpack192", False),
        bpmin60: ("AGF-2BackpackMin60", False),
'''), "fixture dict")
t = rep(t, R('''            "root": {xml_only},
            GAME_OPTIONALS_REQUESTED_DIR: {requested},
'''), R('''            "root": {xml_only, bpmin60},
            GAME_OPTIONALS_REQUESTED_DIR: {requested, bp120, bp192},
'''), "expected friendly")
t = rep(t, R('''            "root": {xml_only, dll_server},
            GAME_OPTIONALS_REQUESTED_DIR: {requested},
'''), R('''            "root": {xml_only, dll_server, bpmin60},
            GAME_OPTIONALS_REQUESTED_DIR: {requested, bp120, bp192},
'''), "expected server off")
t = rep(t, R('''            "root": {xml_only, dll_server, client_only, both_sides},
            GAME_OPTIONALS_REQUESTED_DIR: {requested},
'''), R('''            "root": {xml_only, dll_server, client_only, both_sides, bpmin60},
            GAME_OPTIONALS_REQUESTED_DIR: {requested, bp120, bp192},
'''), "expected all")
with open(ENGINE, "w", encoding="utf-8", newline="") as f:
    f.write(t)
print("engine patched")

s = load(STEPS)
if "Requested" in s and "2Backpack" not in s:
    pass
print("steps mentions backpack:", "Backpack" in s)
