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
def rep(t, nl, old, new, label):
    old = old.replace("\n", nl); new = new.replace("\n", nl)
    n = t.count(old)
    if n != 1:
        raise SystemExit("ANCHOR FAIL (%d): %s" % (n, label))
    return t.replace(old, new)

t = load(ENGINE)
nl = "\r\n" if "\r\n" in t else "\n"

t = rep(t, nl, r'''# Each row: (variant key, pack zip base name, download label, short main README description).
''', r'''# Each row: (variant key, pack zip base name, table download label, table "Who Installs" lines, table "EAC" lines).
# The label, who, and EAC text can be edited in TEMPLATE-CategoryDescriptions.md (Label:/Who:/EAC:); these are the fallbacks.
''', "row comment")

t = rep(t, nl, r'''        "Giggle Pack: Server Side, EAC Friendly",
        "Install on the server only. XML mods only, so EAC can stay on. Joining players download nothing.",
''', r'''        "Giggle Pack: Server Side (Basic)",
        ("Joining players install nothing",),
        ("Allows EAC On (Singleplayer, P2P, & Dedicated)",),
''', "variant 1")
t = rep(t, nl, r'''        "Giggle Pack: Server Side, EAC Off",
        "Install on the server only. Also has the server-side DLL mods, so EAC is off. Joining players download nothing.",
''', r'''        "Giggle Pack: Server Side (Expanded)",
        ("Joining players install nothing",),
        ("Dedicated: Allows EAC On", "P2P & Singleplayer: EAC must be Off"),
''', "variant 2")
t = rep(t, nl, r'''        "Giggle Pack: Server & Client, EAC Off",
        "Every AGF mod. The host and every player install it, with EAC off.",
''', r'''        "Giggle Pack: All Mods",
        ("Everyone installs the mods",),
        ("EAC must be Off",),
''', "variant 3")

t = rep(t, nl, r'''def gigglepack_download_descriptions(cat_desc: Optional[Dict[str, str]] = None) -> Dict[str, str]:
    """Variant key -> one-line description. Reads TEMPLATE-CategoryDescriptions.md values, falls back to GIGGLEPACK_VARIANTS."""
    source = cat_desc or {}
    result: Dict[str, str] = {}
    for variant_key, _pack_name, _label, default_description in GIGGLEPACK_VARIANTS:
        text = " ".join(str(source.get(GIGGLEPACK_DESCRIPTION_KEYS.get(variant_key, ""), "")).split())
        result[variant_key] = text or default_description
    return result
''', r'''def parse_gigglepack_table_fields(text: str) -> Dict[str, List[str]]:
    """Read Label:/Who:/EAC: lines of one Giggle Pack key. Extra lines under a field continue that field (one table line each)."""
    fields: Dict[str, List[str]] = {"label": [], "who": [], "eac": []}
    current = ""
    for raw in str(text or "").splitlines():
        line = raw.strip()
        if not line:
            continue
        match = re.match(r"^(Label|Who|EAC)\s*:\s*(.*)$", line, flags=re.IGNORECASE)
        if match:
            current = match.group(1).lower()
            value = match.group(2).strip()
            if value:
                fields[current].append(value)
        elif current:
            fields[current].append(line)
    return fields


def gigglepack_table_rows(cat_desc: Optional[Dict[str, str]] = None) -> List[Dict[str, object]]:
    """One row per Giggle Pack variant: pack name, label, who lines, eac lines. Missing fields fall back to GIGGLEPACK_VARIANTS."""
    source = cat_desc or {}
    rows: List[Dict[str, object]] = []
    for variant_key, pack_name, default_label, default_who, default_eac in GIGGLEPACK_VARIANTS:
        fields = parse_gigglepack_table_fields(source.get(GIGGLEPACK_DESCRIPTION_KEYS.get(variant_key, ""), ""))
        rows.append(
            {
                "variant": variant_key,
                "pack_name": pack_name,
                "label": " ".join(fields["label"]) or default_label,
                "who": fields["who"] or list(default_who),
                "eac": fields["eac"] or list(default_eac),
            }
        )
    return rows


def gigglepack_cell_html(lines: object) -> str:
    """Escape each line and join with <br> (GitHub Pages renders <br> inside table cells in every browser)."""
    return "<br>".join(escape(str(line)) for line in lines)  # type: ignore[union-attr]
''', "parsers")

t = rep(t, nl, r'''    """Main README Giggle Pack download block: one shared version, three download buttons with editable descriptions."""
    descriptions = gigglepack_download_descriptions(cat_desc)
    lines: List[str] = []
    if release_version:
        lines.append(f"**GigglePack v{release_version}** - pick the one download that matches your setup:")
    else:
        lines.append("Pick the one download that matches your setup:")
    lines.append("")
    for variant_key, pack_name, label, _default_description in GIGGLEPACK_VARIANTS:
        description = descriptions[variant_key]
        lines.append(f"- [**\u2b07\ufe0f {label}**]({zip_download_link(pack_name + '.zip')}) - {description}")
    lines.append("")
''', r'''    """Main README Giggle Pack download block: one HTML table (Download | Who Installs | EAC) with 3 rows."""
    download_header = f"Download (GigglePack v{escape(release_version)})" if release_version else "Download"
    table: List[str] = [
        "<table>",
        "<thead><tr>",
        f'<th align="left">{download_header}</th>',
        '<th align="left">Who Installs</th>',
        '<th align="left">EAC</th>',
        "</tr></thead>",
        "<tbody>",
    ]
    for row in gigglepack_table_rows(cat_desc):
        url = escape(zip_download_link(str(row["pack_name"]) + ".zip"), {'"': "&quot;"})
        table.extend(
            [
                "<tr>",
                f'<td valign="top"><a href="{url}"><b>\u2b07\ufe0f {escape(str(row["label"]))}</b></a></td>',
                f'<td valign="top">{gigglepack_cell_html(row["who"])}</td>',
                f'<td valign="top">{gigglepack_cell_html(row["eac"])}</td>',
                "</tr>",
            ]
        )
    table.extend(["</tbody>", "</table>"])
    lines: List[str] = ["\n".join(table), ""]
''', "download line body")

t = rep(t, nl, r'''        f"Download ({label}): {zip_download_link(pack_name + '.zip')}"
        for _variant, pack_name, label, _description in GIGGLEPACK_VARIANTS
''', r'''        f"Download ({label}): {zip_download_link(pack_name + '.zip')}"
        for _variant, pack_name, label, _who, _eac in GIGGLEPACK_VARIANTS
''', "discord fallback")

start = t.index("    default_descriptions = {row[0]: row[3] for row in GIGGLEPACK_VARIANTS}")
end_marker = "            CATEGORY_DESCRIPTIONS_PATH = saved_paths[6]"
end = t.index(end_marker, start)
new_block = r'''    default_rows = {
        row[0]: {"label": row[2], "who": list(row[3]), "eac": list(row[4])} for row in GIGGLEPACK_VARIANTS
    }

    def rows_by_variant(cat_desc):
        return {str(r["variant"]): {"label": r["label"], "who": r["who"], "eac": r["eac"]} for r in gigglepack_table_rows(cat_desc)}

    # a) table fields from the live TEMPLATE-CategoryDescriptions.md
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
            "category descriptions file has Label/Who/EAC for all 3 giggle pack downloads",
            all(
                all(parse_gigglepack_table_fields(live_desc.get(key, ""))[f] for f in ("label", "who", "eac"))
                for key in GIGGLEPACK_DESCRIPTION_KEYS.values()
            ),
        )
    )
    results.append(("category descriptions file matches the built-in table defaults", rows_by_variant(live_desc) == default_rows))
    results.append(("missing table keys fall back to the defaults", rows_by_variant({}) == default_rows))
    live_table = build_gigglepack_download_line("2.0.0", live_desc)
    results.append(
        (
            "giggle pack downloads render as a 3-column table (Download / Who Installs / EAC) with valign top",
            live_table.startswith("<table>")
            and '<th align="left">Download (GigglePack v2.0.0)</th>' in live_table
            and '<th align="left">Who Installs</th>' in live_table
            and '<th align="left">EAC</th>' in live_table
            and live_table.count("<tr>") == 4
            and live_table.count('<td valign="top">') == 9,
        )
    )
    results.append(
        (
            "giggle pack table has the 3 download links with the new labels",
            '<a href="' + zip_download_link("00_GigglePack_ServerEACFriendly.zip") + '"><b>\u2b07\ufe0f Giggle Pack: Server Side (Basic)</b></a>' in live_table
            and '<a href="' + zip_download_link("00_GigglePack_ServerEACOff.zip") + '"><b>\u2b07\ufe0f Giggle Pack: Server Side (Expanded)</b></a>' in live_table
            and '<a href="' + zip_download_link("00_GigglePack_All.zip") + '"><b>\u2b07\ufe0f Giggle Pack: All Mods</b></a>' in live_table,
        )
    )
    results.append(
        (
            "expanded row EAC cell breaks into 2 lines with <br> and the ampersand is escaped",
            "Dedicated: Allows EAC On<br>P2P &amp; Singleplayer: EAC must be Off" in live_table
            and "Allows EAC On (Singleplayer, P2P, &amp; Dedicated)" in live_table,
        )
    )
    results.append(("giggle pack table is followed by the optionals note", live_table.split("</table>", 1)[1].strip() != ""))
    results.append(("giggle pack table has no blank lines inside it", "\n\n" not in live_table.split("</table>", 1)[0]))

    with tempfile.TemporaryDirectory() as temp_root:
        try:
            cat_path = os.path.join(temp_root, "TEMPLATE-CategoryDescriptions.md")
            atomic_write_text(
                cat_path,
                "[category_descriptions]\n\n[GIGGLE PACK]\nIntro text.\n\n"
                "[GIGGLE PACK - SERVER EAC FRIENDLY]\nLabel: Custom Basic\nWho: Custom who\nEAC: Custom eac\n\n"
                "[GIGGLE PACK - SERVER EAC OFF]\nLabel: Custom Expanded\nWho: Custom who two\nEAC: Line one\nLine <two>\n\n"
                "[GIGGLE PACK - ALL]\nWho: Only who edited\n\n"
                "[GIGGLE PACK - OPTIONALS NOTE]\nCustom dot folder note.\n",
                encoding="utf-8",
            )
            CATEGORY_DESCRIPTIONS_PATH = cat_path
            custom_desc = load_category_descriptions(None)
            custom_rows = rows_by_variant(custom_desc)
            results.append(
                (
                    "edited Label, Who, and EAC override the defaults",
                    custom_rows[friendly_key] == {"label": "Custom Basic", "who": ["Custom who"], "eac": ["Custom eac"]},
                )
            )
            results.append(
                (
                    "multi-line EAC keeps each line and a missing Label falls back",
                    custom_rows[off_key]["eac"] == ["Line one", "Line <two>"]
                    and custom_rows[all_key] == {"label": default_rows[all_key]["label"], "who": ["Only who edited"], "eac": default_rows[all_key]["eac"]},
                )
            )
            download_line = build_gigglepack_download_line("2.0.0", custom_desc)
            results.append(
                (
                    "table shows the edited label, who, multi-line EAC (escaped, <br>) and the edited optionals note",
                    "\u2b07\ufe0f Custom Basic</b></a>" in download_line
                    and "\u2b07\ufe0f Custom Expanded</b></a>" in download_line
                    and "Line one<br>Line &lt;two&gt;" in download_line
                    and "Only who edited" in download_line
                    and download_line.rstrip().endswith("Custom dot folder note."),
                )
            )
            results.append(
                (
                    "table without a file uses the default rows and note",
                    all(str(r["label"]) in build_gigglepack_download_line("2.0.0") for r in gigglepack_table_rows({}))
                    and GIGGLEPACK_OPTIONALS_NOTE_DEFAULT in build_gigglepack_download_line("2.0.0"),
                )
            )
'''.replace("\n", nl)
t = t[:start] + new_block + t[end:]
save(ENGINE, t)
print("engine patched")

import re
for m in re.finditer(r"for ([^\n]*?) in GIGGLEPACK_VARIANTS", t):
    print("unpack:", m.group(1), "fields:", m.group(1).count(",") + 1)

c = load(CATDESC); nl2 = "\r\n" if "\r\n" in c else "\n"
c = rep(c, nl2, r'''[GIGGLE PACK - SERVER EAC FRIENDLY]
Install on the server only. XML mods only, so EAC can stay on. Joining players download nothing.

[GIGGLE PACK - SERVER EAC OFF]
Install on the server only. Also has the server-side DLL mods, so EAC is off. Joining players download nothing.

[GIGGLE PACK - ALL]
Every AGF mod. The host and every player install it, with EAC off.
''', r'''[GIGGLE PACK - SERVER EAC FRIENDLY]
Label: Giggle Pack: Server Side (Basic)
Who: Joining players install nothing
EAC: Allows EAC On (Singleplayer, P2P, & Dedicated)

[GIGGLE PACK - SERVER EAC OFF]
Label: Giggle Pack: Server Side (Expanded)
Who: Joining players install nothing
EAC: Dedicated: Allows EAC On
P2P & Singleplayer: EAC must be Off

[GIGGLE PACK - ALL]
Label: Giggle Pack: All Mods
Who: Everyone installs the mods
EAC: EAC must be Off
''', "catdesc fields")
c = c.replace("# The four GIGGLE PACK - ... keys under [GIGGLE PACK] are the one-line text beside each Giggle Pack download button".replace("\n", nl2),
              "# The three GIGGLE PACK - ... keys under [GIGGLE PACK] are the table rows for the Giggle Pack downloads (Label / Who / EAC).".replace("\n", nl2))
save(CATDESC, c)
print("catdesc patched")
