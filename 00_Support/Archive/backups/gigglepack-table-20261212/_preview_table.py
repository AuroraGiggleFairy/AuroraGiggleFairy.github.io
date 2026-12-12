import importlib.util, os, sys
wf = r"C:\GitHub\7D2D-Mods\00_Support\Automation\workflow"
sys.path.insert(0, wf)
spec = importlib.util.spec_from_file_location("engine", os.path.join(wf, "05_pipeline_engine.py"))
e = importlib.util.module_from_spec(spec); spec.loader.exec_module(e)
print(e.build_gigglepack_download_line("2.0.0", e.load_category_descriptions(None)))
