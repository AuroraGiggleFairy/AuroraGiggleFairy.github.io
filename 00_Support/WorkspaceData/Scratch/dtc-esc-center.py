import os, re

base = r"c:\GitHub\7D2D-Mods\02_ActiveBuild\zzzzzAGF-V3-COMPAT-DishongTowerChallenge-v1.0.1\Config"
used = set()
for root, dirs, files in os.walk(base):
    for f in files:
        if f.endswith(".xml"):
            t = open(os.path.join(root, f), encoding="utf-8", errors="replace").read()
            used |= set(re.findall(r'(?:text_key|caption_key)="([A-Za-z0-9_]+)"', t))

locp = os.path.join(base, "Localization.csv")
have = set()
with open(locp, encoding="utf-8", errors="replace", newline="") as fh:
    for i, line in enumerate(fh):
        if i == 0:
            continue
        k = line.split(",", 1)[0].strip().strip('"')
        if k:
            have.add(k)

missing = sorted(used - have)
print("used", len(used), "present", len(used & have), "missing", len(missing))
for k in missing:
    print(k)
