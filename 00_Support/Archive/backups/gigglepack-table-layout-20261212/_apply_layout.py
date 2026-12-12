import os
ROOT = r"C:\GitHub\7D2D-Mods"
ENGINE = os.path.join(ROOT, "00_Support", "Automation", "workflow", "05_pipeline_engine.py")
CATDESC = os.path.join(ROOT, "05_ReleaseData", "ReadmeSystem", "Templates", "TEMPLATE-CategoryDescriptions.md")
GTEMPLATE = os.path.join(ROOT, "05_ReleaseData", "ReadmeSystem", "Templates", "TEMPLATE-MainReadMe-0GigglePack")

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

t = load(ENGINE); nl = "\r\n" if "\r\n" in t else "\n"

t = rep(t, nl, r'''def build_gigglepack_download_line(release_version: str, cat_desc: Optional[Dict[str, str]] = None) -> str:
    """Main README Giggle Pack download block: one HTML table (Download | Who Installs | EAC) with 3 rows."""
''', r'''def build_gigglepack_download_line(
    release_version: str,
    cat_desc: Optional[Dict[str, str]] = None,
    changelog_html: str = "",
) -> str:
    """Main README Giggle Pack download block: one HTML table (Download | Who Installs | EAC), plus the changelog as its last row.

    The optionals note is not part of this block; it is rendered with the description above the table.
    """
''', "signature")

t = rep(t, nl, r'''    table.extend(["</tbody>", "</table>"])
    lines: List[str] = ["\n".join(table), ""]
    optionals_note = " ".join(str((cat_desc or {}).get(GIGGLEPACK_OPTIONALS_NOTE_KEY, "")).split())
    lines.append(optionals_note or GIGGLEPACK_OPTIONALS_NOTE_DEFAULT)
    return "\n".join(lines)
''', r'''    changelog_lines = [line.strip() for line in str(changelog_html or "").splitlines() if line.strip()]
    if changelog_lines:
        # Pure HTML inside the cell (no markdown="1"), so GitHub Pages and every browser render it the same way.
        changelog_lines = [line.replace('<details markdown="1">', "<details>") for line in changelog_lines]
        table.extend(["<tr>", '<td colspan="3">'] + changelog_lines + ["</td>", "</tr>"])
    table.extend(["</tbody>", "</table>"])
    return "\n".join(table)


def gigglepack_optionals_note(cat_desc: Optional[Dict[str, str]] = None) -> str:
    """The dot-folder note from [GIGGLE PACK - OPTIONALS NOTE], shown with the description above the table."""
    note = " ".join(str((cat_desc or {}).get(GIGGLEPACK_OPTIONALS_NOTE_KEY, "")).split())
    return note or GIGGLEPACK_OPTIONALS_NOTE_DEFAULT
''', "table end")

t = rep(t, nl, r'''    giggle_download_label = build_gigglepack_download_line(giggle_release_version, cat_desc)
''', r'''    giggle_download_label = build_gigglepack_download_line(
        giggle_release_version,
        cat_desc,
        "\n".join(giggle_release_lines) if giggle_release_lines else "",
    )
''', "readme call")

t = rep(t, nl, r'''    giggle_changelog = "\n".join(giggle_release_lines) if giggle_release_lines else ""
''', r'''    # The changelog now sits in the last row of the download table, so the old placeholder renders empty.
    giggle_changelog = ""
''', "changelog placeholder")

t = rep(t, nl, r'''    giggle_description = cat_desc.get("GIGGLE PACK", "All AGF mods in one convenient download.")
''', r'''    giggle_description = cat_desc.get("GIGGLE PACK", "All AGF mods in one convenient download.").rstrip()
    giggle_description = f"{giggle_description}\n\n{gigglepack_optionals_note(cat_desc)}" if giggle_description else gigglepack_optionals_note(cat_desc)
''', "description + note")

# tests
t = rep(t, nl, r'''    results.append(("giggle pack table is followed by the optionals note", live_table.split("</table>", 1)[1].strip() != ""))
''', r'''    results.append(("giggle pack table block does not carry the optionals note below it", GIGGLEPACK_OPTIONALS_NOTE_DEFAULT not in live_table and live_desc.get(GIGGLEPACK_OPTIONALS_NOTE_KEY, "").strip() not in live_table))
    results.append(("optionals note text is available for the description above the table", bool(gigglepack_optionals_note(live_desc))))
    sample_changelog = '<details markdown="1"><summary><i>Changelog (latest release)</i></summary>\n<ul><li>GigglePack v2.0.0<ul><li>Note</li></ul></li></ul>\n</details>'
    table_with_log = build_gigglepack_download_line("2.0.0", live_desc, sample_changelog)
    last_row = table_with_log.split("<tbody>", 1)[1]
    results.append(
        (
            "changelog dropdown is the last row of the giggle pack table (colspan 3, pure HTML details)",
            last_row.rfind('<td colspan="3">') > last_row.rfind("Giggle Pack: All Mods")
            and '<td colspan="3">\n<details><summary><i>Changelog (latest release)</i></summary>' in last_row
            and 'markdown="1"' not in last_row
            and last_row.index("</details>") < last_row.index("</tbody>"),
        )
    )
    results.append(("giggle pack table with the changelog has no blank lines inside it", "\n\n" not in table_with_log))
    results.append(("giggle pack table without a changelog has no changelog row", 'colspan="3"' not in live_table))
''', "table tests")

t = rep(t, nl, r'''                    and "Only who edited" in download_line
                    and download_line.rstrip().endswith("Custom dot folder note."),
''', r'''                    and "Only who edited" in download_line,
''', "custom note test")
t = rep(t, nl, r'''                    and GIGGLEPACK_OPTIONALS_NOTE_DEFAULT in build_gigglepack_download_line("2.0.0"),
                )
            )
''', r'''                    and gigglepack_optionals_note({}) == GIGGLEPACK_OPTIONALS_NOTE_DEFAULT
                    and gigglepack_optionals_note(custom_desc) == "Custom dot folder note.",
                )
            )
''', "default note test")

t = rep(t, nl, r'''            results.append(("readme changelog limit is 1", GIGGLEPACK_README_CHANGELOG_LIMIT == 1))
''', r'''            results.append(("readme changelog limit is 1", GIGGLEPACK_README_CHANGELOG_LIMIT == 1))

            # d) full Giggle Pack section layout, rendered into a temp README
            global MAIN_README_PATH
            saved_readme = MAIN_README_PATH
            try:
                MAIN_README_PATH = os.path.join(temp_root, "README.md")
                CATEGORY_DESCRIPTIONS_PATH = saved_paths[6]
                generate_main_readme(False, log)
                with open(MAIN_README_PATH, "r", encoding="utf-8") as f:
                    rendered = f.read()
            finally:
                MAIN_README_PATH = saved_readme
                CATEGORY_DESCRIPTIONS_PATH = saved_paths[6]
            head = rendered.find("## **Giggle Pack**")
            section = rendered[head:] if head >= 0 else ""
            next_heading = section.find("\n## ", 1)
            section = section[:next_heading] if next_heading > 0 else section
            pos_intro = section.find("All AGF mods packaged")
            pos_note = section.find(gigglepack_optionals_note(load_category_descriptions(None)))
            pos_table = section.find("<table>")
            pos_top = section.find("(Back to Top)")
            results.append(
                (
                    "giggle pack section: description and optionals note come before the table",
                    head >= 0 and 0 <= pos_intro < pos_table and 0 <= pos_note < pos_table,
                )
            )
            results.append(
                (
                    "giggle pack section: changelog dropdown is inside the table and back to top follows the table",
                    pos_table < section.find('<td colspan="3">') < section.find("</table>") < pos_top
                    and section.count("<details") == 1,
                )
            )
            results.append(("giggle pack section: no leftover changelog placeholder", "{{GIGGLE_CHANGELOG}}" not in section))
''', "layout test")
save(ENGINE, t)
print("engine patched")

c = load(CATDESC); nl2 = "\r\n" if "\r\n" in c else "\n"
c = rep(c, nl2, "Pick the download above that matches your server and EAC setup.", "Pick the download below that matches your server and EAC setup.", "above->below")
save(CATDESC, c)
print("catdesc patched")

g = load(GTEMPLATE); nl3 = "\r\n" if "\r\n" in g else "\n"
g = rep(g, nl3, r'''{{CATEGORY_DOWNLOAD_LINE}}

{{CATEGORY_DESCRIPTION}}

*[(Back to Top)](#agf-7-days-to-die-mods)*

---

{{GIGGLE_CHANGELOG}}

---
''', r'''{{CATEGORY_DESCRIPTION}}

{{CATEGORY_DOWNLOAD_LINE}}

*[(Back to Top)](#agf-7-days-to-die-mods)*

---
''', "template order")
save(GTEMPLATE, g)
print("gtemplate patched")
