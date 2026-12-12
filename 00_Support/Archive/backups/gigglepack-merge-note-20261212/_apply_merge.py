import os
ROOT = r"C:\GitHub\7D2D-Mods"
ENGINE = os.path.join(ROOT, "00_Support", "Automation", "workflow", "05_pipeline_engine.py")
CATDESC = os.path.join(ROOT, "05_ReleaseData", "ReadmeSystem", "Templates", "TEMPLATE-CategoryDescriptions.md")
def load(p):
    with open(p, "r", encoding="utf-8", newline="") as f:
        return f.read()
def save(p, t):
    with open(p, "w", encoding="utf-8", newline="") as f:
        f.write(t)
def rep(t, old, new, label):
    n = t.count(old)
    if n != 1:
        raise SystemExit("ANCHOR FAIL (%d): %s" % (n, label))
    return t.replace(old, new)

t = load(ENGINE)
t = rep(t, '''GIGGLEPACK_OPTIONALS_NOTE_KEY = "GIGGLE PACK - OPTIONALS NOTE"
GIGGLEPACK_OPTIONALS_NOTE_DEFAULT = (
    "Folders that start with a dot (like .Optionals-Admin) stay off until you move a mod out of them into your Mods folder."
)
''', '', "consts")
t = rep(t, '''
    The optionals note is not part of this block; it is rendered with the description above the table.
''', '', "docstring")
t = rep(t, '''def gigglepack_optionals_note(cat_desc: Optional[Dict[str, str]] = None) -> str:
    """The dot-folder note from [GIGGLE PACK - OPTIONALS NOTE], shown with the description above the table."""
    note = " ".join(str((cat_desc or {}).get(GIGGLEPACK_OPTIONALS_NOTE_KEY, "")).split())
    return note or GIGGLEPACK_OPTIONALS_NOTE_DEFAULT


''', '', "fn")
t = rep(t, '''    giggle_description = cat_desc.get("GIGGLE PACK", "All AGF mods in one convenient download.").rstrip()
    giggle_description = f"{giggle_description}\\n\\n{gigglepack_optionals_note(cat_desc)}" if giggle_description else gigglepack_optionals_note(cat_desc)
''', '''    # One editable section: [GIGGLE PACK] holds the whole description above the table, including the dot-folder line.
    giggle_description = cat_desc.get("GIGGLE PACK", "All AGF mods in one convenient download.")
''', "desc")
t = rep(t, '''            "category descriptions file has the 3 giggle pack download keys and the optionals note",
            all(live_desc.get(key, "").strip() for key in list(GIGGLEPACK_DESCRIPTION_KEYS.values()) + [GIGGLEPACK_OPTIONALS_NOTE_KEY]),
''', '''            "category descriptions file has the 3 giggle pack download keys",
            all(live_desc.get(key, "").strip() for key in GIGGLEPACK_DESCRIPTION_KEYS.values()),
''', "t1")
t = rep(t, '''    results.append(("giggle pack table block does not carry the optionals note below it", GIGGLEPACK_OPTIONALS_NOTE_DEFAULT not in live_table and live_desc.get(GIGGLEPACK_OPTIONALS_NOTE_KEY, "").strip() not in live_table))
    results.append(("optionals note text is available for the description above the table", bool(gigglepack_optionals_note(live_desc))))
''', '''    results.append(("giggle pack table block does not carry the dot-folder line", "Folders that start with a dot" not in live_table))
    results.append(
        (
            "dot-folder line lives inside [GIGGLE PACK] and the separate optionals note key is gone",
            "Folders that start with a dot" in live_desc.get("GIGGLE PACK", "") and "GIGGLE PACK - OPTIONALS NOTE" not in live_desc,
        )
    )
''', "t2")
t = rep(t, '''                "[category_descriptions]\\n\\n[GIGGLE PACK]\\nIntro text.\\n\\n"''', '''                "[category_descriptions]\\n\\n[GIGGLE PACK]\\nIntro text.\\n\\nCustom dot folder note.\\n\\n"''', "fixture")
t = rep(t, '''                "[GIGGLE PACK - ALL]\\nWho: Only who edited\\n\\n"
                "[GIGGLE PACK - OPTIONALS NOTE]\\nCustom dot folder note.\\n",''', '''                "[GIGGLE PACK - ALL]\\nWho: Only who edited\\n",''', "fixture2")
t = rep(t, '''"table shows the edited label, who, multi-line EAC (escaped, <br>) and the edited optionals note",''', '''"table shows the edited label, who, and multi-line EAC (escaped, <br>)",''', "t3")
t = rep(t, '''                    "table without a file uses the default rows and note",
                    all(str(r["label"]) in build_gigglepack_download_line("2.0.0") for r in gigglepack_table_rows({}))
                    and gigglepack_optionals_note({}) == GIGGLEPACK_OPTIONALS_NOTE_DEFAULT
                    and gigglepack_optionals_note(custom_desc) == "Custom dot folder note.",
''', '''                    "table without a file uses the default rows",
                    all(str(r["label"]) in build_gigglepack_download_line("2.0.0") for r in gigglepack_table_rows({})),
''', "t4")
t = rep(t, '''            pos_note = section.find(gigglepack_optionals_note(load_category_descriptions(None)))
''', '''            pos_note = section.find("Folders that start with a dot")
''', "t5")
t = rep(t, '''                    "giggle pack section: description and optionals note come before the table",''', '''                    "giggle pack section: the [GIGGLE PACK] description, including the dot-folder line, comes before the table",''', "t6")
if "OPTIONALS_NOTE" in t or "optionals_note" in t:
    raise SystemExit("leftover optionals note references")
save(ENGINE, t)
print("engine patched")

c = load(CATDESC)
c = rep(c, '''# The three GIGGLE PACK - ... keys under [GIGGLE PACK] are the table rows for the Giggle Pack downloads (Label / Who / EAC).
# (and the dot-folder note under them). Edit them here. A missing or empty key falls back to the script's default.
''', '''# [GIGGLE PACK] is the whole description shown above the Giggle Pack download table.
# The three GIGGLE PACK - ... keys under it are the table rows for the Giggle Pack downloads (Label / Who / EAC).
# Edit them here. A missing or empty key or field falls back to the script's default.
''', "comment")
c = rep(c, '''Pick the download below that matches your server and EAC setup.
''', '''Pick the download below that matches your server and EAC setup.

Folders that start with a dot (like .Optionals-Admin) stay off until you move a mod out of them into your Mods folder.
''', "merge")
c = rep(c, '''
[GIGGLE PACK - OPTIONALS NOTE]
Folders that start with a dot (like .Optionals-Admin) stay off until you move a mod out of them into your Mods folder.
''', '', "remove key")
if "OPTIONALS NOTE" in c:
    raise SystemExit("leftover key in catdesc")
save(CATDESC, c)
print("catdesc patched")
