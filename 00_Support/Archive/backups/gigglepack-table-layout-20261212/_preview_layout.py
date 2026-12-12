import importlib.util, os, sys, tempfile
wf = r"C:\GitHub\7D2D-Mods\00_Support\Automation\workflow"
sys.path.insert(0, wf)
spec = importlib.util.spec_from_file_location("engine", os.path.join(wf, "05_pipeline_engine.py"))
e = importlib.util.module_from_spec(spec); spec.loader.exec_module(e)
tmp = tempfile.mkdtemp()
e.MAIN_README_PATH = os.path.join(tmp, "README.md")
e.generate_main_readme(False, e.Logger(verbose=False))
text = open(e.MAIN_README_PATH, encoding="utf-8").read()
lines = text.splitlines()
i = next(k for k, l in enumerate(lines) if l.startswith("## **Giggle Pack"))
j = next(k for k in range(i+1, len(lines)) if lines[k].startswith("## "))
print("\n".join(lines[i-3:j+1]))
