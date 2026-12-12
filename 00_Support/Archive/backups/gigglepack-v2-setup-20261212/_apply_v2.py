import os
ROOT = r"C:\GitHub\7D2D-Mods"
WF = os.path.join(ROOT, "00_Support", "Automation", "workflow")
ENGINE = os.path.join(WF, "05_pipeline_engine.py")
CATDESC = os.path.join(ROOT, "05_ReleaseData", "ReadmeSystem", "Templates", "TEMPLATE-CategoryDescriptions.md")
GTEMPLATE = os.path.join(ROOT, "05_ReleaseData", "ReadmeSystem", "Templates", "TEMPLATE-MainReadMe-0GigglePack")
STEPS = os.path.join(WF, "Publish-Run-Steps.md")
GP = os.path.join(ROOT, "05_ReleaseData", "GigglePack")

def load(p):
    with open(p, "r", encoding="utf-8", newline="") as f:
        return f.read()
def save(p, t):
    with open(p, "w", encoding="utf-8", newline="") as f:
        f.write(t)
def rep(t, nl, old, new, label):
    old = old.replace("\n", nl); new = new.replace("\n", nl)
    n = t.count(old)
    if n != 1:
        raise SystemExit("ANCHOR FAIL (%d): %s" % (n, label))
    return t.replace(old, new)

# ---------------- ENGINE ----------------
t = load(ENGINE)
nl = "\r\n" if "\r\n" in t else "\n"

t = rep(t, nl, r'''GIGGLEPACK_MAJOR_BUMP_MARKER = "gigglepack-major-bump.txt"
''', r'''GIGGLEPACK_MAJOR_BUMP_MARKER = "gigglepack-major-bump.txt"
# Optional file in 05_ReleaseData\GigglePack. Each non-empty line becomes a free-form changelog bullet for the next
# finalized release (instead of the automatic New/Updated/Renamed/Removed lists). Deleted after a real finalize.
GIGGLEPACK_CUSTOM_NOTES_FILE = "gigglepack-custom-notes.txt"
# The main README shows only this many Giggle Pack releases. The history file keeps every release.
GIGGLEPACK_README_CHANGELOG_LIMIT = 1
''', "consts")

t = rep(t, nl, r'''def build_gigglepack_download_line(release_version: str) -> str:
    """Main README Giggle Pack download block: one shared version, three download buttons."""
    lines: List[str] = []
''', r'''# TEMPLATE-CategoryDescriptions.md keys for the text beside each Giggle Pack download. A missing or empty key uses the default.
GIGGLEPACK_DESCRIPTION_KEYS = {
    GIGGLEPACK_VARIANT_SERVER_EAC_FRIENDLY: "GIGGLE PACK - SERVER EAC FRIENDLY",
    GIGGLEPACK_VARIANT_SERVER_EAC_OFF: "GIGGLE PACK - SERVER EAC OFF",
    GIGGLEPACK_VARIANT_SERVER_CLIENT_EAC_OFF: "GIGGLE PACK - ALL",
}
GIGGLEPACK_OPTIONALS_NOTE_KEY = "GIGGLE PACK - OPTIONALS NOTE"
GIGGLEPACK_OPTIONALS_NOTE_DEFAULT = (
    "Folders that start with a dot (like .Optionals-Admin) stay off until you move a mod out of them into your Mods folder."
)


def gigglepack_download_descriptions(cat_desc: Optional[Dict[str, str]] = None) -> Dict[str, str]:
    """Variant key -> one-line description. Reads TEMPLATE-CategoryDescriptions.md values, falls back to GIGGLEPACK_VARIANTS."""
    source = cat_desc or {}
    result: Dict[str, str] = {}
    for variant_key, _pack_name, _label, default_description in GIGGLEPACK_VARIANTS:
        text = " ".join(str(source.get(GIGGLEPACK_DESCRIPTION_KEYS.get(variant_key, ""), "")).split())
        result[variant_key] = text or default_description
    return result


def load_gigglepack_custom_notes(path: str) -> List[str]:
    """Non-empty lines of gigglepack-custom-notes.txt (a leading '- ' is dropped). Empty list when the file is missing or blank."""
    if not os.path.isfile(path):
        return []
    try:
        with open(path, "r", encoding="utf-8-sig") as f:
            raw_lines = f.read().splitlines()
    except Exception:
        return []
    notes: List[str] = []
    for raw in raw_lines:
        text = raw.strip()
        if text.startswith("- "):
            text = text[2:].strip()
        if text:
            notes.append(text)
    return notes


def build_gigglepack_download_line(release_version: str, cat_desc: Optional[Dict[str, str]] = None) -> str:
    """Main README Giggle Pack download block: one shared version, three download buttons with editable descriptions."""
    descriptions = gigglepack_download_descriptions(cat_desc)
    lines: List[str] = []
''', "download line head")

t = rep(t, nl, r'''    for _variant, pack_name, label, description in GIGGLEPACK_VARIANTS:
''', r'''    for variant_key, pack_name, label, _default_description in GIGGLEPACK_VARIANTS:
        description = descriptions[variant_key]
''', "download line loop")

t = rep(t, nl, r'''    lines.append("Folders that start with a dot (like .Optionals-Admin) stay off until you move a mod out of them into your Mods folder.")
''', r'''    optionals_note = " ".join(str((cat_desc or {}).get(GIGGLEPACK_OPTIONALS_NOTE_KEY, "")).split())
    lines.append(optionals_note or GIGGLEPACK_OPTIONALS_NOTE_DEFAULT)
''', "download line note")

t = rep(t, nl, r'''    major_bump_requested = os.path.isfile(marker_path)
''', r'''    major_bump_requested = os.path.isfile(marker_path)
    custom_notes_path = os.path.join(release_meta_dir, GIGGLEPACK_CUSTOM_NOTES_FILE)
    custom_notes = load_gigglepack_custom_notes(custom_notes_path)
''', "custom notes read")

t = rep(t, nl, r'''    append_latest_mode = bool(append_to_latest_release and not is_baseline_release)
''', r'''    append_latest_mode = bool(append_to_latest_release and not is_baseline_release)
    use_custom_notes = bool(custom_notes) and not append_latest_mode
''', "use custom notes")

t = rep(t, nl, r'''    new_markdown_entry = "\n".join(markdown_lines).strip()
''', r'''    new_markdown_entry = "\n".join(markdown_lines).strip()
    if use_custom_notes:
        # Free-form bullets, same style as the v1.0.0 entry: no Summary line and no New/Updated/Renamed/Removed lists.
        new_markdown_entry = "\n".join(
            [f"## GigglePack v{release_version} ({now_display})"] + [f"- {note}" for note in custom_notes]
        ).strip()
        log.info(f"GigglePack v{release_version}: using {len(custom_notes)} custom changelog bullets from {GIGGLEPACK_CUSTOM_NOTES_FILE}")
''', "custom entry")

t = rep(t, nl, r'''        log.info(f"[DRYRUN] Would write state file: {state_path}")
''', r'''        log.info(f"[DRYRUN] Would write state file: {state_path}")
        if major_bump_requested and not append_latest_mode:
            log.info(f"[DRYRUN] Would consume major bump marker (left in place): {marker_path}")
        if use_custom_notes:
            log.info(f"[DRYRUN] Would consume custom notes file (left in place): {custom_notes_path}")
''', "dryrun notes")

t = rep(t, nl, r'''                log.warn(f"Could not remove major bump marker {marker_path}: {ex}")
''', r'''                log.warn(f"Could not remove major bump marker {marker_path}: {ex}")
        if use_custom_notes:
            try:
                os.remove(custom_notes_path)
                log.info(f"Consumed custom changelog notes: {custom_notes_path}")
            except Exception as ex:
                log.warn(f"Could not remove custom changelog notes {custom_notes_path}: {ex}")
''', "consume notes")

t = rep(t, nl, r'''    history_entries = load_recent_gigglepack_release_entries(limit=3)
''', r'''    history_entries = load_recent_gigglepack_release_entries(limit=GIGGLEPACK_README_CHANGELOG_LIMIT)
''', "limit")
t = rep(t, nl, r'''<summary><i>Changelog (latest 3 releases)</i></summary>''', r'''<summary><i>Changelog (latest release)</i></summary>''', "summary")
t = rep(t, nl, r'''    giggle_download_label = build_gigglepack_download_line(giggle_release_version)
''', r'''    giggle_download_label = build_gigglepack_download_line(giggle_release_version, cat_desc)
''', "readme call")

t = rep(t, nl, r'''def run_self_tests(log: Logger) -> bool:
''', r'''def self_test_gigglepack_v2_setup(log: Logger) -> List[Tuple[str, bool]]:
    """Editable download descriptions, major bump + custom notes finalize, and the 1-entry README changelog. Temp files only."""
    global PUBLISH_READY, ZIP_OUTPUT, STAGING, IN_PROGRESS, BACKPACK_FINAL_DIR, GIGGLEPACK_RELEASE_ROOT_DIR, CATEGORY_DESCRIPTIONS_PATH
    results: List[Tuple[str, bool]] = []
    saved_paths = (
        PUBLISH_READY, ZIP_OUTPUT, STAGING, IN_PROGRESS, BACKPACK_FINAL_DIR, GIGGLEPACK_RELEASE_ROOT_DIR, CATEGORY_DESCRIPTIONS_PATH,
    )
    friendly_key = GIGGLEPACK_VARIANT_SERVER_EAC_FRIENDLY
    off_key = GIGGLEPACK_VARIANT_SERVER_EAC_OFF
    all_key = GIGGLEPACK_VARIANT_SERVER_CLIENT_EAC_OFF
    default_descriptions = {row[0]: row[3] for row in GIGGLEPACK_VARIANTS}

    # a) descriptions from the live TEMPLATE-CategoryDescriptions.md
    live_desc = load_category_descriptions(None)
    results.append(
        (
            "category descriptions file has the 3 giggle pack download keys and the optionals note",
            all(live_desc.get(key, "").strip() for key in list(GIGGLEPACK_DESCRIPTION_KEYS.values()) + [GIGGLEPACK_OPTIONALS_NOTE_KEY]),
        )
    )
    results.append(
        (
            "giggle pack intro no longer mentions 7d2d version 3.0 or the old server-side pre-arranged text",
            "Version 3.0" not in live_desc.get("GIGGLE PACK", "") and "Pre-arranged" not in live_desc.get("GIGGLE PACK", ""),
        )
    )
    results.append(
        (
            "category descriptions file matches the built-in default descriptions",
            gigglepack_download_descriptions(live_desc) == default_descriptions,
        )
    )
    results.append(("missing description keys fall back to the defaults", gigglepack_download_descriptions({}) == default_descriptions))

    with tempfile.TemporaryDirectory() as temp_root:
        try:
            cat_path = os.path.join(temp_root, "TEMPLATE-CategoryDescriptions.md")
            atomic_write_text(
                cat_path,
                "[category_descriptions]\n\n[GIGGLE PACK]\nIntro text.\n\n"
                "[GIGGLE PACK - SERVER EAC FRIENDLY]\nCustom friendly text.\n\n"
                "[GIGGLE PACK - SERVER EAC OFF]\nCustom off text.\n\n"
                "[GIGGLE PACK - ALL]\nCustom all\ntext.\n\n"
                "[GIGGLE PACK - OPTIONALS NOTE]\nCustom dot folder note.\n",
                encoding="utf-8",
            )
            CATEGORY_DESCRIPTIONS_PATH = cat_path
            custom_desc = load_category_descriptions(None)
            descriptions = gigglepack_download_descriptions(custom_desc)
            results.append(("edited friendly description overrides the default", descriptions[friendly_key] == "Custom friendly text."))
            results.append(("edited eac off description overrides the default", descriptions[off_key] == "Custom off text."))
            results.append(("edited all-mods description overrides the default and joins lines", descriptions[all_key] == "Custom all text."))
            download_line = build_gigglepack_download_line("2.0.0", custom_desc)
            results.append(
                (
                    "download line shows the edited descriptions and the edited optionals note",
                    "00_GigglePack_ServerEACFriendly.zip) - Custom friendly text." in download_line
                    and "00_GigglePack_ServerEACOff.zip) - Custom off text." in download_line
                    and "00_GigglePack_All.zip) - Custom all text." in download_line
                    and download_line.rstrip().endswith("Custom dot folder note.")
                    and "**GigglePack v2.0.0**" in download_line,
                )
            )
            results.append(
                (
                    "download line without a file uses the default descriptions and note",
                    all(text in build_gigglepack_download_line("2.0.0") for text in default_descriptions.values())
                    and GIGGLEPACK_OPTIONALS_NOTE_DEFAULT in build_gigglepack_download_line("2.0.0"),
                )
            )
            CATEGORY_DESCRIPTIONS_PATH = saved_paths[6]

            # b) major bump + custom notes
            PUBLISH_READY = os.path.join(temp_root, "release")
            STAGING = PUBLISH_READY
            IN_PROGRESS = os.path.join(temp_root, "draft")
            BACKPACK_FINAL_DIR = os.path.join(temp_root, "backpacks")
            ZIP_OUTPUT = os.path.join(temp_root, "zips")
            GIGGLEPACK_RELEASE_ROOT_DIR = os.path.join(temp_root, "gigglepack")
            os.makedirs(ZIP_OUTPUT, exist_ok=True)
            os.makedirs(GIGGLEPACK_RELEASE_ROOT_DIR, exist_ok=True)
            for folder, mod_name in (("AGF-V3-SERVER-XmlOnly-v1.0.0", "AGF-XmlOnly"), ("AGF-V3-SERVER-AnotherMod-v1.0.0", "AGF-AnotherMod")):
                atomic_write_text(
                    os.path.join(PUBLISH_READY, folder, "ModInfo.xml"),
                    f"<xml>\n  <Name value=\"{mod_name}\"/>\n  <Version value=\"1.0.0\"/>\n</xml>\n",
                    encoding="utf-8",
                )
            for pack_name, roots, optionals in build_pack_definitions(collect_publishready_folders()):
                if pack_name in GIGGLEPACK_PACK_NAMES:
                    zip_category(pack_name, roots, optionals, False, log)
            state_path = os.path.join(GIGGLEPACK_RELEASE_ROOT_DIR, "gigglepack-release-state.json")
            history_path = os.path.join(GIGGLEPACK_RELEASE_ROOT_DIR, "gigglepack-release-history.md")
            marker_path = os.path.join(GIGGLEPACK_RELEASE_ROOT_DIR, GIGGLEPACK_MAJOR_BUMP_MARKER)
            notes_path = os.path.join(GIGGLEPACK_RELEASE_ROOT_DIR, GIGGLEPACK_CUSTOM_NOTES_FILE)
            atomic_write_json(
                state_path,
                {
                    "gigglepack_version": "1.1.0",
                    "previous_gigglepack_version": "1.0.0",
                    "released_at": "2026-10-12 17:52:33",
                    "mods": {"AGF-V3-SERVER-XmlOnly": "1.0.0"},
                },
            )
            old_history = (
                "# GigglePack Release Changelog\n\n"
                "## GigglePack v1.1.0 (October 12, 2026 5:52pm)\n- Old release note one\n\n---\n\n"
                "## GigglePack v1.0.0 (October 8, 2026 3:08pm)\n- Older release note\n"
            )
            atomic_write_text(history_path, old_history, encoding="utf-8")
            atomic_write_text(marker_path, "major bump\n", encoding="utf-8")
            atomic_write_text(notes_path, "Updated for 7 Days to Die version 3.5.\n\nSignificant mod updates, including 23 new mods.\n\n", encoding="utf-8")
            results.append(
                (
                    "custom notes file keeps only the non-empty lines",
                    load_gigglepack_custom_notes(notes_path)
                    == ["Updated for 7 Days to Die version 3.5.", "Significant mod updates, including 23 new mods."],
                )
            )
            blank_path = os.path.join(temp_root, "blank-notes.txt")
            atomic_write_text(blank_path, "\n   \n", encoding="utf-8")
            results.append(("blank or missing custom notes file means no custom notes", load_gigglepack_custom_notes(blank_path) == [] and load_gigglepack_custom_notes(os.path.join(temp_root, "nope.txt")) == []))

            dry_result = generate_gigglepack_release_artifacts(True, log)
            results.append(("dry run reports the major bump version 2.0.0", str(dry_result.get("release_version", "")) == "2.0.0"))
            with open(history_path, "r", encoding="utf-8") as f:
                history_after_dry = f.read()
            results.append(
                (
                    "dry run leaves the marker, the custom notes, the history and the state untouched",
                    os.path.isfile(marker_path)
                    and os.path.isfile(notes_path)
                    and history_after_dry == old_history
                    and str(load_json_file(state_path).get("gigglepack_version", "")) == "1.1.0",
                )
            )

            real_result = generate_gigglepack_release_artifacts(False, log)
            with open(history_path, "r", encoding="utf-8") as f:
                history_after = f.read()
            newest_entry = history_after.split("\n\n---\n\n")[0]
            results.append(("finalize bumps to v2.0.0", str(real_result.get("release_version", "")) == "2.0.0" and str(load_json_file(state_path).get("gigglepack_version", "")) == "2.0.0"))
            results.append(
                (
                    "newest history entry is v2.0.0 with the 2 custom bullets and no auto-generated mod list",
                    "## GigglePack v2.0.0 (" in newest_entry
                    and "- Updated for 7 Days to Die version 3.5." in newest_entry
                    and "- Significant mod updates, including 23 new mods." in newest_entry
                    and "### Summary" not in newest_entry
                    and "**New Mods**" not in newest_entry,
                )
            )
            results.append(
                (
                    "older releases stay archived in the history file",
                    "## GigglePack v1.1.0 (October 12, 2026 5:52pm)" in history_after and "## GigglePack v1.0.0 (October 8, 2026 3:08pm)" in history_after,
                )
            )
            results.append(("real finalize consumes the marker and the custom notes", not os.path.exists(marker_path) and not os.path.exists(notes_path)))

            # c) README renders only the newest entry
            readme_block = "\n".join(build_gigglepack_readme_release_lines(load_gigglepack_release_state()))
            results.append(
                (
                    "readme changelog shows only the latest release",
                    "GigglePack v2.0.0" in readme_block
                    and "GigglePack v1.1.0" not in readme_block
                    and "GigglePack v1.0.0" not in readme_block
                    and "latest release" in readme_block
                    and "latest 3 releases" not in readme_block,
                )
            )
            results.append(
                (
                    "readme changelog carries the 2 custom bullets",
                    "<li>Updated for 7 Days to Die version 3.5.</li>" in readme_block
                    and "<li>Significant mod updates, including 23 new mods.</li>" in readme_block,
                )
            )
            results.append(("readme changelog limit is 1", GIGGLEPACK_README_CHANGELOG_LIMIT == 1))
        finally:
            (
                PUBLISH_READY, ZIP_OUTPUT, STAGING, IN_PROGRESS, BACKPACK_FINAL_DIR, GIGGLEPACK_RELEASE_ROOT_DIR, CATEGORY_DESCRIPTIONS_PATH,
            ) = saved_paths
    return results


def run_self_tests(log: Logger) -> bool:
''', "selftest fn")

t = rep(t, nl, r'''    for check_name, check_ok in self_test_gigglepack_variants(log):
        record(check_name, check_ok)
''', r'''    for check_name, check_ok in self_test_gigglepack_variants(log):
        record(check_name, check_ok)

    for check_name, check_ok in self_test_gigglepack_v2_setup(log):
        record(check_name, check_ok)
''', "selftest hook")
save(ENGINE, t)
print("engine patched")

# ---------------- category descriptions ----------------
t = load(CATDESC); nl = "\r\n" if "\r\n" in t else "\n"
t = rep(t, nl, r'''# The shelf keys at the bottom are no longer used for the mod list.
''', r'''# The shelf keys at the bottom are no longer used for the mod list.
# The four GIGGLE PACK - ... keys under [GIGGLE PACK] are the one-line text beside each Giggle Pack download button
# (and the dot-folder note under them). Edit them here. A missing or empty key falls back to the script's default.
''', "catdesc preamble")
t = rep(t, nl, r'''[GIGGLE PACK]
All AGF mods in one convenient download.

New Pack has started for 7d2d Version 3.0!

Pre-arranged for immediate use as Server-Side (EAC-Friendly).

Non-EAC mods are inside optional folders within the pack.
''', r'''[GIGGLE PACK]
All AGF mods packaged for 7 Days to Die Version 3.5.

Pick the download above that matches your server and EAC setup.

[GIGGLE PACK - SERVER EAC FRIENDLY]
Install on the server only. XML mods only, so EAC can stay on. Joining players download nothing.

[GIGGLE PACK - SERVER EAC OFF]
Install on the server only. Also has the server-side DLL mods, so EAC is off. Joining players download nothing.

[GIGGLE PACK - ALL]
Every AGF mod. The host and every player install it, with EAC off.

[GIGGLE PACK - OPTIONALS NOTE]
Folders that start with a dot (like .Optionals-Admin) stay off until you move a mod out of them into your Mods folder.
''', "catdesc giggle")
save(CATDESC, t)
print("catdesc patched")

# ---------------- main giggle template comment ----------------
t = load(GTEMPLATE); nl = "\r\n" if "\r\n" in t else "\n"
t = rep(t, nl, r'''        The auto-generated changelog details block (latest 3 releases).
        Injected by the pipeline — do not edit manually.
''', r'''        The auto-generated changelog details block (latest release only; older releases stay in
        05_ReleaseData\GigglePack\gigglepack-release-history.md).
        Injected by the pipeline — do not edit manually.
        To write the next release's bullets by hand, put one bullet per line in
        05_ReleaseData\GigglePack\gigglepack-custom-notes.txt (used and deleted by the next finalize).
''', "gt changelog doc")
t = rep(t, nl, r'''        Example:
          **GigglePack v1.5.0**''', r'''        The text beside each button is editable in TEMPLATE-CategoryDescriptions.md:
        [GIGGLE PACK - SERVER EAC FRIENDLY], [GIGGLE PACK - SERVER EAC OFF], [GIGGLE PACK - ALL],
        and the dot-folder line under them: [GIGGLE PACK - OPTIONALS NOTE].
        Example:
          **GigglePack v1.5.0**''', "gt desc keys")
t = rep(t, nl, r'''<summary>Changelog (latest 3 releases)</summary>''', r'''<summary>Changelog (latest release)</summary>''', "gt summary")
save(GTEMPLATE, t)
print("template patched")

# ---------------- docs ----------------
t = load(STEPS); nl = "\r\n" if "\r\n" in t else "\n"
t = rep(t, nl, r'''Manual cleanup only.
''', r'''Manual cleanup only.

Optional files in `05_ReleaseData\GigglePack` that the next GigglePack finalize (F) uses and then deletes:
- `gigglepack-major-bump.txt`: if present, the version becomes the next major (1.1.0 -> 2.0.0).
- `gigglepack-custom-notes.txt`: one changelog bullet per line; used instead of the automatic mod lists. A dry run leaves both files in place.

The README shows only the newest GigglePack release; `gigglepack-release-history.md` keeps every release.
''', "steps doc")
save(STEPS, t)
print("steps patched")

# ---------------- new release-data files ----------------
marker = os.path.join(GP, "gigglepack-major-bump.txt")
notes = os.path.join(GP, "gigglepack-custom-notes.txt")
for p in (marker, notes):
    if os.path.exists(p):
        raise SystemExit("already exists: " + p)
with open(marker, "w", encoding="utf-8", newline="") as f:
    f.write("Major bump requested (v1.1.0 -> v2.0.0). Used and deleted by the next GigglePack finalize.\n")
with open(notes, "w", encoding="utf-8", newline="") as f:
    f.write("Updated for 7 Days to Die version 3.5.\nSignificant mod updates, including 23 new mods.\n")
print("marker + notes created")
