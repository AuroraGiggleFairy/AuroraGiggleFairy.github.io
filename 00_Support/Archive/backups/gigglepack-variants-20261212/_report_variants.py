
import importlib.util, os, sys
wf = r"C:\GitHub\7D2D-Mods\00_Support\Automation\workflow"
sys.path.insert(0, wf)
spec = importlib.util.spec_from_file_location("engine", os.path.join(wf, "05_pipeline_engine.py"))
e = importlib.util.module_from_spec(spec); spec.loader.exec_module(e)
def show(label, folders):
    packs = {n: (r, o or {}) for n, r, o in e.build_pack_definitions(folders)}
    print("=====", label, "input folders:", len(folders))
    for _k, name, lab, _d in e.GIGGLEPACK_VARIANTS:
        r, o = packs[name]
        total = len(r) + sum(len(v) for v in o.values())
        print(f"-- {name}.zip ({lab}): root={len(r)} total={total}")
        for d, mods in o.items():
            print(f"   {d} ({len(mods)}): " + ", ".join(e.get_base_mod_name(m) for m in mods))
        if name == "00_GigglePack_ServerEACFriendly":
            print("   root DLL check:", [m for m in r if e.gigglepack_folder_has_dll(m)])
        if name == "00_GigglePack_ServerEACOff":
            print("   root DLL mods:", ", ".join(e.get_base_mod_name(m) for m in r if e.gigglepack_folder_has_dll(m)))
    others = [n for n in packs if n not in e.GIGGLEPACK_PACK_NAMES]
    print("   other packs still defined:", ", ".join(others))
staging = sorted(n for n in os.listdir(e.STAGING) if os.path.isdir(os.path.join(e.STAGING, n)) and n.startswith(e.AGF_PREFIXES) and not e.is_hudplus_color_mod(n))
show("ACTIVE BUILD (02)", staging)
rel = e.collect_publishready_folders()
show("RELEASE SOURCE (03, read only; what the next zip run packs)", rel)
print("in 02 not 03:", sorted(set(e.get_base_mod_name(x) for x in staging) - set(e.get_base_mod_name(x) for x in rel)))
print("in 03 not 02:", sorted(set(e.get_base_mod_name(x) for x in rel) - set(e.get_base_mod_name(x) for x in staging)))
print("===== README block preview")
print(e.build_gigglepack_download_line("1.1.0"))
