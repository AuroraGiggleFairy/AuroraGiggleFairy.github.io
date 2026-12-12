# Wrap 7D2D xpath patch files in a file-top mod_loaded conditional.
# Preserve encoding (UTF-8 no BOM) and each file's original newlines.

import re
from pathlib import Path

def detect_nl(data: bytes) -> str:
    return "\r\n" if b"\r\n" in data else "\n"

def read_text(path: Path):
    data = path.read_bytes()
    if data.startswith(b"\xef\xbb\xbf"):
        raise SystemExit(f"Unexpected BOM: {path}")
    nl = detect_nl(data)
    return data.decode("utf-8"), nl

def write_text(path: Path, text: str, nl: str):
    # Normalize to the file's original newline
    text = text.replace("\r\n", "\n").replace("\r", "\n")
    if nl != "\n":
        text = text.replace("\n", nl)
    path.write_bytes(text.encode("utf-8"))

def indent_block(block: str, tab: str = "\t") -> str:
    lines = block.split("\n")
    out = []
    for line in lines:
        if line == "":
            out.append(line)
        else:
            out.append(tab + line)
    return "\n".join(out)

ROOT_RE = re.compile(
    r'^(?P<pre>\s*)(?P<root><(?P<name>[A-Za-z0-9._-]+)>)\s*\n(?P<body>.*)(?P<close>\n</(?P=name)>)\s*$',
    re.DOTALL,
)

def wrap_file_top(text: str, cond: str) -> str:
    # Split off XML declaration if present
    decl = ""
    rest = text
    mdecl = re.match(r'^(<\?xml[^?]*\?>)\s*\n', text)
    if mdecl:
        decl = mdecl.group(1) + "\n"
        rest = text[mdecl.end():]
    # Keep a single trailing newline on the file if it had one
    had_trailing = rest.endswith("\n")
    rest_stripped = rest[:-1] if had_trailing and rest.endswith("\n") else rest
    # Re-add newline for regex that expects body then close on next lines
    work = rest if rest.endswith("\n") else rest + "\n"
    m = ROOT_RE.match(work)
    if not m:
        raise SystemExit("Could not parse root element")
    body = m.group("body")
    # Drop a single trailing newline from body (it's the one before </root>)
    if body.endswith("\n"):
        body = body[:-1]
    # If already wrapped at top with this exact condition, skip
    already = re.match(
        r'^\t<conditional>\n\t\t<if cond="' + re.escape(cond) + r'">\n',
        body,
    )
    if already:
        return text
    wrapped_body = (
        "\t<conditional>\n"
        f'\t\t<if cond="{cond}">\n'
        + indent_block(body, "\t\t")
        + "\n\t\t</if>\n"
        "\t</conditional>"
    )
    new_rest = f"{m.group('root')}\n{wrapped_body}\n</{m.group('name')}>\n"
    return decl + new_rest

IF_RE = re.compile(r'<if cond="([^"]+)">')

def add_to_existing_ifs(text: str, name: str) -> str:
    needle = f"mod_loaded('{name}')"

    def repl(m):
        cond = m.group(1)
        if needle in cond:
            return m.group(0)
        return f'<if cond="{needle} and {cond}">'

    return IF_RE.sub(repl, text)

# ---- V3Fix ----
v3fix_roots = [
    Path(r"C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die\Mods\zzzAGF-V3-CLIENT-LawnTractorV3Fix-v1.0.2"),
    Path(r"C:\GitHub\7D2D-Mods\02_ActiveBuild\zzzAGF-V3-CLIENT-LawnTractorV3Fix-v1.0.2"),
    Path(r"C:\GitHub\7D2D-Mods\03_ReleaseSource\zzzAGF-V3-CLIENT-LawnTractorV3Fix-v1.0.2"),
]
v3fix_wrap = [
    "Config/blockplaceholders.xml",
    "Config/entityclasses.xml",
    "Config/items.xml",
    "Config/progression.xml",
    "Config/sounds.xml",
]
v3_cond = "mod_loaded('OcbLawnMowing')"

for root in v3fix_roots:
    for rel in v3fix_wrap:
        path = root / rel
        text, nl = read_text(path)
        new = wrap_file_top(text, v3_cond)
        write_text(path, new, nl)
        print(f"WRAPPED {path}")
    wpath = root / "Config/XUi_InGame/windows.xml"
    text, nl = read_text(wpath)
    new = add_to_existing_ifs(text, "OcbLawnMowing")
    write_text(wpath, new, nl)
    print(f"IFS-UPDATED {wpath}")

# ---- Simplified ----
simp_roots = [
    Path(r"C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die\Mods\zzzAGF-V3-CLIENT-LawnTractorV3Simplified-v0.0.1"),
    Path(r"C:\GitHub\7D2D-Mods\01_Draft\zzzAGF-V3-CLIENT-LawnTractorV3Simplified-v0.0.2"),
]
simp_wrap = [
    "Config/items.xml",
    "Config/item_modifiers.xml",
    "Config/loot.xml",
    "Config/progression.xml",
    "Config/recipes.xml",
    "Config/traders.xml",
]
simp_cond = "mod_loaded('AGF-LawnTractorV3Fix')"

for root in simp_roots:
    for rel in simp_wrap:
        path = root / rel
        text, nl = read_text(path)
        new = wrap_file_top(text, simp_cond)
        write_text(path, new, nl)
        print(f"WRAPPED {path}")
    wpath = root / "Config/XUi_InGame/windows.xml"
    text, nl = read_text(wpath)
    new = add_to_existing_ifs(text, "AGF-LawnTractorV3Fix")
    if new == text:
        print(f"IFS-UNCHANGED (already had V3Fix) {wpath}")
    else:
        write_text(wpath, new, nl)
        print(f"IFS-UPDATED {wpath}")

