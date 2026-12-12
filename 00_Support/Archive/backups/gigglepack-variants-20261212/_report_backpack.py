import importlib.util, os, sys
wf = r"C:\GitHub\7D2D-Mods\00_Support\Automation\workflow"
sys.path.insert(0, wf)
spec = importlib.util.spec_from_file_location("engine", os.path.join(wf, "05_pipeline_engine.py"))
e = importlib.util.module_from_spec(spec); spec.loader.exec_module(e)
for label, folders in (("ACTIVE BUILD 02", sorted(n for n in os.listdir(e.STAGING) if os.path.isdir(os.path.join(e.STAGING, n)) and n.startswith(e.AGF_PREFIXES) and not e.is_hudplus_color_mod(n))), ("RELEASE SOURCE 03 (read only)", e.collect_publishready_folders())):
    packs = {n: (r, o or {}) for n, r, o in e.build_pack_definitions(folders)}
    print("=====", label, len(folders))
    for _k, name, lab, _d in e.GIGGLEPACK_VARIANTS:
        r, o = packs[name]
        total = len(r) + sum(len(v) for v in o.values())
        print(f"{name}.zip: root={len(r)} total={total} | " + ", ".join(f"{d}={len(m)}" for d, m in o.items()))
        req = [e.get_base_mod_name(m) for m in o.get(".Optionals-Requested", [])]
        print("   Requested:", req)
        print("   backpack root:", [e.get_base_mod_name(m) for m in r if "Backpack" in m], " dll root:", len([m for m in r if e.gigglepack_folder_has_dll(m)]))
for n in ("AGF-V3-SERVER-2Backpack120-v1.0.1", "AGF-V3-SERVER-2Backpack192-v1.0.1", "AGF-V3-SERVER-2BackpackMin60-v1.0.1"):
    print(n, "place:", e.gigglepack_place(n), "keeps game root:", e.gigglepack_keeps_game_root(n), "refresh when present:", e.game_mod_updates_when_present(n))
