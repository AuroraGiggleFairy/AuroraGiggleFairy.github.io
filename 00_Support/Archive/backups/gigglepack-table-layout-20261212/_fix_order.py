p = r"C:\GitHub\7D2D-Mods\00_Support\Automation\workflow\05_pipeline_engine.py"
lines = open(p, encoding="utf-8", newline="").read().split("\n")
start = next(i for i, l in enumerate(lines) if l.strip() == "giggle_download_label = build_gigglepack_download_line(")
end = start
while lines[end].strip() != ")":
    end += 1
block = lines[start:end+1]
print("block:", block)
del lines[start:end+1]
anchor = next(i for i, l in enumerate(lines) if l.strip() == "giggle_release_lines = build_gigglepack_readme_release_lines(giggle_release_state)")
lines[anchor+1:anchor+1] = block
open(p, "w", encoding="utf-8", newline="").write("\n".join(lines))
print("moved")
