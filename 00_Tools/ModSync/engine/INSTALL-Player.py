# ModSync player setup for Linux, SteamOS, and macOS.
# Embedded in the generated .sh by generate.py.
#
# Settings arrive as environment variables from the shell header, and the mod
# itself is decoded out of that same file, so this file needs nothing beside it.
from __future__ import annotations

import base64
import hashlib
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile
import urllib.error
import urllib.request
import zipfile
from pathlib import Path


class SetupError(Exception):
    pass


OS_NAME = (os.environ.get("MODSYNC_OS") or "").strip().lower()
SERVER = (os.environ.get("MODSYNC_SERVER_NAME") or "").strip()
IP = (os.environ.get("MODSYNC_IP") or "").strip()
PORT_TEXT = (os.environ.get("MODSYNC_PORT") or "").strip()
COPY_FOLDER = (os.environ.get("MODSYNC_COPY_FOLDER") or "").strip()
MOD_FOLDER = (os.environ.get("MODSYNC_MOD_FOLDER") or "").strip() or "AGF-NoEAC-ModSync"
EAC_ON = (os.environ.get("MODSYNC_EAC") or "").strip().lower() in ("on", "yes", "true", "1")
PACK_URLS = [p.strip() for p in re.split(r"[|;]", os.environ.get("MODSYNC_PACK_URL") or "") if p.strip()]
SCRIPT_PATH = (os.environ.get("MODSYNC_FILE") or "").strip()

LOG_FILE = Path(tempfile.gettempdir()) / "ModSync-Setup.log"
PAYLOAD_ROOT: Path | None = None
LIBRARY_CACHE: list[Path] | None = None

SKIP_VERIFY_DIRS = {"Mods", "logs", "UserData", "ModSync", "ModSync-Removed", "ModSync-Staging"}
SKIP_VERIFY_FILES = {
    "ModSync-Attempts.txt",
    "ModSync-Managed.txt",
    "ModSync-Backup.txt",
    "ModSync-Pack.txt",
    "ModSync-Hashes.txt",
    "ModSync-Apply.bat",
    "ModSync-LockList.txt",
    "ModSync-LockCheck.ps1",
    "ModSync-Locked.txt",
    "ModSync-Remove.txt",
    "ModSync-Replace.txt",
    "ModSync-Play.sh",
}


def modsync_dir(game: Path) -> Path:
    """ModSync files live in a ModSync folder next to the exe. Old root files move in."""
    home = game / "ModSync"
    home.mkdir(parents=True, exist_ok=True)
    for name in (
        "ModSync-Hashes.txt",
        "ModSync-ServerHashes.txt",
        "ModSync-Attempts.txt",
        "ModSync-Managed.txt",
        "ModSync-Backup.txt",
        "ModSync-Pack.txt",
    ):
        src = game / name
        dest = home / name
        if src.is_file():
            if dest.exists():
                src.unlink()
            else:
                src.replace(dest)
    for name in ("ModSync-Staging", "ModSync-Removed"):
        src = game / name
        dest = home / name
        if not src.is_dir():
            continue
        if not dest.exists():
            src.rename(dest)
            continue
        for child in list(src.iterdir()):
            target = dest / child.name
            if target.exists():
                continue
            child.rename(target)
        shutil.rmtree(src, ignore_errors=True)
    for src in list(game.iterdir()):
        if not src.is_file():
            continue
        name = src.name
        if (
            name.startswith("ModSync-Apply")
            or name.startswith("ModSync-Lock")
            or name in ("ModSync-Remove.txt", "ModSync-Replace.txt")
        ):
            src.unlink()
    return home


def say(text: str = "") -> None:
    print(text, flush=True)


def log(text: str) -> None:
    with LOG_FILE.open("a", encoding="utf-8") as handle:
        handle.write(text.rstrip() + "\n")


def remember_file() -> Path:
    safe = re.sub(r"[^A-Za-z0-9]", "", SERVER)
    if OS_NAME == "macos":
        base = Path.home() / "Library" / "Application Support" / "AGF-ModSync"
    else:
        data = os.environ.get("XDG_DATA_HOME")
        base = Path(data) if data else Path.home() / ".local" / "share"
        base = base / "AGF-ModSync"
    return base / (safe + ".txt")


def sh_quote(text: str) -> str:
    return "'" + text.replace("'", "'\\''") + "'"


def desktop_quote(text: str) -> str:
    escaped = text.replace("\\", "\\\\").replace('"', '\\"')
    return '"' + escaped + '"'


def is_macos() -> bool:
    return OS_NAME == "macos"


def game_marker(folder: Path) -> Path | None:
    if is_macos():
        app = folder / "7DaysToDie.app"
        return app if app.is_dir() else None
    for name in ("7DaysToDie.x86_64", "7DaysToDie.x86", "7DaysToDie.exe"):
        candidate = folder / name
        if candidate.is_file():
            return candidate
    return None


def is_game(folder: Path) -> bool:
    return folder.is_dir() and game_marker(folder) is not None


def native_binary(folder: Path) -> Path | None:
    if is_macos():
        app = folder / "7DaysToDie.app"
        macos = app / "Contents" / "MacOS"
        if not macos.is_dir():
            return None
        files = [p for p in macos.iterdir() if p.is_file() and not p.name.endswith(".dsym")]
        if not files:
            return None
        files.sort(key=lambda p: p.stat().st_size, reverse=True)
        return files[0]
    for name in ("7DaysToDie.x86_64", "7DaysToDie.x86"):
        candidate = folder / name
        if candidate.is_file():
            return candidate
    return None


def engine_ok(folder: Path) -> bool:
    if is_macos():
        managed = folder / "7DaysToDie.app" / "Contents" / "Resources" / "Data" / "Managed" / "Assembly-CSharp.dll"
    else:
        managed = folder / "7DaysToDie_Data" / "Managed" / "Assembly-CSharp.dll"
    return managed.is_file() and game_marker(folder) is not None


def protected_name(name: str) -> bool:
    lowered = name.lower()
    if lowered == "0_tfp_harmony":
        return True
    if "modsync" in lowered or "sendlog2admin" in lowered:
        return True
    return False


def has_modinfo(folder: Path) -> bool:
    if not folder.is_dir():
        return False
    for child in folder.iterdir():
        if child.is_file() and child.name.lower() == "modinfo.xml":
            return True
    return False


def ask(prompt: str) -> str:
    try:
        return input(prompt).strip()
    except EOFError:
        return ""


def expand_embedded() -> Path:
    global PAYLOAD_ROOT
    script = Path(SCRIPT_PATH)
    if not SCRIPT_PATH or not script.is_file():
        raise SetupError("Could not find the ModSync file to read the mod out of.")
    parts: list[str] = []
    for line in script.read_text(encoding="utf-8", errors="replace").splitlines():
        if line.startswith("::B64::"):
            parts.append(line[7:])
        elif line.startswith("#B64#"):
            parts.append(line[5:])
    if not parts:
        raise SetupError("The ModSync file is incomplete. Ask the admin to send it again.")
    try:
        raw = base64.b64decode("".join(parts))
    except Exception as ex:
        raise SetupError("The ModSync file is damaged. Ask the admin to send it again.") from ex

    work = Path(tempfile.mkdtemp(prefix="ModSync-Payload-"))
    archive = work / "mod.zip"
    archive.write_bytes(raw)
    out = work / "mod"
    out.mkdir()
    try:
        with zipfile.ZipFile(archive) as zf:
            zf.extractall(out)
    except zipfile.BadZipFile as ex:
        raise SetupError("The ModSync file is damaged. Ask the admin to send it again.") from ex
    archive.unlink(missing_ok=True)
    PAYLOAD_ROOT = out
    if (out / "ModSync.dll").is_file():
        return out
    for dll in out.rglob("ModSync.dll"):
        return dll.parent
    raise SetupError("The ModSync file is damaged. Ask the admin to send it again.")


def load_remembered() -> Path | None:
    path = remember_file()
    if not path.is_file():
        return None
    for line in path.read_text(encoding="utf-8", errors="replace").splitlines():
        text = line.strip().strip('"')
        if text and not text.startswith("#"):
            folder = Path(text)
            return folder if is_game(folder) else None
    return None


def save_remembered(folder: Path) -> None:
    path = remember_file()
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(
        f"# ModSync remembers which game {SERVER} uses.\n{folder}\n",
        encoding="utf-8",
    )


def unescape_vdf(value: str) -> str:
    return value.replace("\\\\", "\\").replace("\\", "/")


def steam_roots() -> list[Path]:
    home = Path.home()
    if is_macos():
        guesses = [home / "Library" / "Application Support" / "Steam"]
    else:
        guesses = [
            home / ".steam" / "steam",
            home / ".steam" / "root",
            home / ".local" / "share" / "Steam",
            home / ".var" / "app" / "com.valvesoftware.Steam" / ".local" / "share" / "Steam",
            home / ".var" / "app" / "com.valvesoftware.Steam" / "data" / "Steam",
        ]
        if OS_NAME == "steamos":
            guesses = [
                Path("/home/deck/.local/share/Steam"),
                Path("/home/deck/.steam/steam"),
            ] + guesses
    found: list[Path] = []
    for guess in guesses:
        try:
            resolved = guess.resolve()
        except OSError:
            continue
        if resolved.is_dir() and resolved not in found:
            found.append(resolved)
    return found


def steam_libraries() -> list[Path]:
    global LIBRARY_CACHE
    if LIBRARY_CACHE is not None:
        return LIBRARY_CACHE
    libs: list[Path] = []

    def add(path: Path) -> None:
        try:
            resolved = path.resolve()
        except OSError:
            return
        if resolved.is_dir() and resolved not in libs:
            libs.append(resolved)

    for root in steam_roots():
        add(root)
        sources = (
            (root / "steamapps" / "libraryfolders.vdf", (r'"path"\s*"([^"]+)"', r'"\d+"\s*"([^"]+)"')),
            (root / "config" / "config.vdf", (r'"BaseInstallFolder_\d+"\s*"([^"]+)"',)),
        )
        for file, patterns in sources:
            if not file.is_file():
                continue
            try:
                text = file.read_text(encoding="utf-8", errors="replace")
            except OSError:
                continue
            for pattern in patterns:
                for match in re.finditer(pattern, text):
                    raw = unescape_vdf(match.group(1)).strip()
                    if raw and not raw.lower().startswith("http"):
                        add(Path(raw))
    LIBRARY_CACHE = libs
    return libs


def installdir_from_manifest(manifest: Path) -> str:
    try:
        text = manifest.read_text(encoding="utf-8", errors="replace")
    except OSError:
        return ""
    match = re.search(r'"installdir"\s*"([^"]+)"', text)
    return match.group(1) if match else ""


def find_steam_game() -> Path | None:
    for lib in steam_libraries():
        manifest = lib / "steamapps" / "appmanifest_251570.acf"
        install = installdir_from_manifest(manifest) if manifest.is_file() else ""
        if install:
            game = lib / "steamapps" / "common" / install
            if is_game(game):
                return game
    for lib in steam_libraries():
        for name in ("7 Days To Die", "7 Days to Die"):
            game = lib / "steamapps" / "common" / name
            if is_game(game):
                return game
    return None


def ask_game_folder() -> Path | None:
    say("")
    say("  ModSync could not find 7 Days to Die by itself.")
    say("")
    roots = steam_roots()
    libs = steam_libraries()
    if not roots:
        say("  It could not find Steam itself on this PC.")
    else:
        say("  Steam folders it checked:")
        for lib in libs:
            say("    " + str(lib))
    say("")
    say("  In Steam, right-click 7 Days to Die, choose Manage, then")
    say("  Browse local files. Copy the folder path and paste it below.")
    say("")
    while True:
        typed = ask("  Paste the folder path (or press Enter to quit)").strip().strip('"')
        if not typed:
            return None
        folder = Path(typed)
        if is_game(folder):
            return folder
        if is_macos():
            say("  That folder has no 7DaysToDie.app in it. Try again.")
        else:
            say("  That folder has no 7 Days to Die game in it. Try again.")


def other_installs(steam_game: Path) -> list[Path]:
    parents: list[Path] = []
    for parent in [steam_game.parent] + [lib / "steamapps" / "common" for lib in steam_libraries()]:
        try:
            resolved = parent.resolve()
        except OSError:
            continue
        if resolved.is_dir() and resolved not in parents:
            parents.append(resolved)
    found: list[Path] = []
    steam_resolved = steam_game.resolve()
    for parent in parents:
        try:
            children = list(parent.iterdir())
        except OSError:
            continue
        for child in children:
            if not child.is_dir():
                continue
            try:
                if child.resolve() == steam_resolved:
                    continue
            except OSError:
                continue
            if is_game(child) and child.resolve() not in found:
                found.append(child.resolve())
    return found


def same_folder(left: Path, right: Path) -> bool:
    try:
        return left.resolve() == right.resolve()
    except OSError:
        return str(left) == str(right)


def run_rsync(source: Path, dest: Path, skip_dirs: set[str], skip_files: set[str], report: bool = False) -> bool:
    dest.mkdir(parents=True, exist_ok=True)
    changed = False
    if shutil.which("rsync"):
        cmd = ["rsync", "-a"]
        if report:
            cmd.append("--out-format=%n")
        for name in sorted(skip_dirs):
            cmd += ["--exclude", name]
        for name in sorted(skip_files):
            cmd += ["--exclude", name]
        cmd += [str(source) + "/", str(dest) + "/"]
        result = subprocess.run(cmd, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)
        log(result.stdout or "")
        if result.returncode != 0:
            raise SetupError(f"Copy failed. Details: {LOG_FILE}")
        return bool((result.stdout or "").strip())

    for root, dirs, files in os.walk(source):
        rel = Path(root).relative_to(source)
        dirs[:] = [d for d in dirs if d not in skip_dirs]
        target = dest / rel
        target.mkdir(parents=True, exist_ok=True)
        for name in files:
            if name in skip_files:
                continue
            src_file = Path(root) / name
            dst_file = target / name
            try:
                if dst_file.is_file() and src_file.stat().st_size == dst_file.stat().st_size:
                    if int(src_file.stat().st_mtime) == int(dst_file.stat().st_mtime):
                        continue
                shutil.copy2(src_file, dst_file)
                changed = True
            except OSError as ex:
                log(str(ex))
                raise SetupError(f"Copy failed. Details: {LOG_FILE}") from ex
    return changed


def copy_tree(source: Path, dest: Path) -> None:
    if dest.exists():
        shutil.rmtree(dest)
    run_rsync(source, dest, set(), set())


def is_modsync_folder(folder: Path) -> bool:
    if "modsync" in folder.name.lower():
        return True
    return (folder / "ModSync.dll").is_file()


def remove_other_modsyncs(game: Path) -> None:
    mods = game / "Mods"
    if not mods.is_dir():
        return
    for child in mods.iterdir():
        if not child.is_dir() or child.name.lower() == MOD_FOLDER.lower():
            continue
        if is_modsync_folder(child):
            shutil.rmtree(child, ignore_errors=True)
            say("  Removed older ModSync: " + child.name)


def install_extras(game: Path) -> None:
    if PAYLOAD_ROOT is None or not PAYLOAD_ROOT.is_dir():
        return
    mods = game / "Mods"
    mods.mkdir(parents=True, exist_ok=True)
    extras: list[Path] = []
    if (PAYLOAD_ROOT / "ModSync.dll").is_file():
        for child in PAYLOAD_ROOT.iterdir():
            if child.is_dir() and has_modinfo(child):
                extras.append(child)
    else:
        for child in PAYLOAD_ROOT.iterdir():
            if not child.is_dir():
                continue
            if (child / "ModSync.dll").is_file():
                continue
            if has_modinfo(child):
                extras.append(child)
    for folder in extras:
        dest = mods / folder.name
        copy_tree(folder, dest)
        say("  Installed " + folder.name)
        if "sendlog2admin" in folder.name.lower():
            for old in list(mods.iterdir()):
                if not old.is_dir() or old.resolve() == dest.resolve():
                    continue
                if "sendlog2admin" in old.name.lower() or (old / "SendLog2Admin.dll").is_file():
                    shutil.rmtree(old, ignore_errors=True)
                    say("  Removed older Send Log: " + old.name)


def install_helper(game: Path, source: Path) -> None:
    dest = game / "Mods" / MOD_FOLDER
    copy_tree(source, dest)
    join_file = dest / "modsync-join.txt"
    if join_file.is_file():
        join_file.unlink()
    remove_other_modsyncs(game)
    install_extras(game)


def set_managed(game: Path) -> None:
    marker = modsync_dir(game) / "ModSync-Managed.txt"
    marker.write_text(
        f"# This game folder is kept matching {SERVER} by ModSync.\n"
        "# Mods the server does not use will be removed from it.\n"
        f"SERVER={SERVER}\n",
        encoding="ascii",
        errors="replace",
    )


def foreign_mods(game: Path) -> list[str]:
    mods = game / "Mods"
    if not mods.is_dir():
        return []
    names = []
    for entry in mods.iterdir():
        if not protected_name(entry.name):
            names.append(entry.name)
    return names


def write_backup(game: Path, names: list[str], backup: Path) -> None:
    game.mkdir(parents=True, exist_ok=True)
    lines = ["", f"# {SERVER} setup ran."]
    if names:
        lines.append(f"# These were moved out of Mods to: {backup}")
        lines.append("# Nothing was deleted. Move them back any time.")
        lines.extend(f"MOVED={name}" for name in names)
    else:
        lines.append("# There were no mods of your own here, so nothing was moved.")
    record = modsync_dir(game) / "ModSync-Backup.txt"
    block = "\n".join(lines) + "\n"
    if record.is_file():
        with record.open("a", encoding="utf-8") as handle:
            handle.write(block)
    else:
        record.write_text(
            f"# What ModSync moved aside before letting {SERVER} manage this game.\n" + block,
            encoding="utf-8",
        )


def confirm_target(game: Path, is_server_copy: bool) -> bool:
    if (modsync_dir(game) / "ModSync-Managed.txt").is_file():
        return True
    foreign = foreign_mods(game)
    if is_server_copy and not foreign:
        return True
    say("")
    say("  Please read this before continuing.")
    say("")
    say(f"  You picked:  {game}")
    say("")
    say(f"  {SERVER} will decide which mods this game uses.")
    say("  Files it replaces, and mods it does not use, are moved to:")
    say(f"  {modsync_dir(game) / 'ModSync-Removed'}")
    say("  Nothing is deleted. Each join keeps its own dated folder.")
    if PACK_URLS:
        say("")
        say("  This setup downloads a server pack first.")
        say("  That pack is compared the same way before it is copied in.")
        say("  Anything it would replace, and anything that is not in the pack,")
        say("  is moved into ModSync-Removed first.")
    if foreign:
        say("")
        say(f"  This game already has {len(foreign)} mod(s) of your own:")
        shown = foreign[:10]
        for name in shown:
            say("    - " + name)
        if len(foreign) > len(shown):
            say(f"    ...and {len(foreign) - len(shown)} more")
    say("")
    say("  Type YES to use this game, or press Enter to pick a different one.")
    answer = ask("  ")
    if answer.lower() != "yes":
        say("")
        say("  Nothing was changed.")
        return False
    return True


def is_tool_copy(game: Path) -> bool:
    return game.name == COPY_FOLDER


def ensure_harmony(game: Path) -> None:
    dest = game / "Mods" / "0_TFP_Harmony"
    if (dest / "0Harmony.dll").is_file():
        return
    steam = find_steam_game()
    src = (steam / "Mods" / "0_TFP_Harmony") if steam else None
    if src and (src / "0Harmony.dll").is_file():
        copy_tree(src, dest)
        say("  Installed 0_TFP_Harmony from Steam.")
        return
    say("  0_TFP_Harmony is missing. In Steam: Verify integrity of game files, then run this again.")


def verify_tool_copy(game: Path) -> None:
    if not is_tool_copy(game):
        return
    steam = find_steam_game()
    if steam is None:
        return
    if not engine_ok(steam):
        say("")
        say("  Steam 7 Days to Die is missing files Unity needs.")
        say("  In Steam: right-click 7 Days to Die, Properties, Installed Files,")
        say("  Verify integrity of game files. Then run this file again.")
        say("")
        return
    say("  Checking this copy against Steam...")
    if run_rsync(steam, game, SKIP_VERIFY_DIRS, SKIP_VERIFY_FILES, report=True):
        say("  Updated game files that did not match Steam.")
    else:
        say("  This copy matches Steam.")


def launch_args(game: Path) -> list[str]:
    args = ["-skipintro", "-skipnewsscreen=true"]
    if not EAC_ON:
        args.append("-noeac")
    if is_tool_copy(game):
        user_data = game / "UserData"
        user_data.mkdir(parents=True, exist_ok=True)
        args.append("-UserDataFolder=" + str(user_data))
    safe_name = SERVER.replace('"', "")
    args += ["-modsyncjoin", f"{IP}:{PORT_TEXT}", "-modsyncname", safe_name]
    return args


def find_proton() -> tuple[Path, Path] | None:
    found: list[Path] = []
    client = None
    for lib in steam_libraries():
        if client is None and (lib / "steamapps").is_dir():
            client = lib
        common = lib / "steamapps" / "common"
        if not common.is_dir():
            continue
        for child in common.iterdir():
            proton = child / "proton"
            if child.is_dir() and proton.is_file() and "proton" in child.name.lower():
                found.append(proton)
    if not found or client is None:
        return None
    found.sort(key=lambda p: p.parent.name)
    return found[-1], client


def write_launcher(game: Path) -> Path:
    args = " ".join(sh_quote(arg) for arg in launch_args(game))
    if is_macos():
        binary = native_binary(game)
        if binary is None:
            raise SetupError("That game folder has no Mac game to start.")
        desktop = Path.home() / "Desktop"
        desktop.mkdir(parents=True, exist_ok=True)
        app = desktop / f"{SERVER}.app"
        macos = app / "Contents" / "MacOS"
        if app.exists():
            shutil.rmtree(app)
        macos.mkdir(parents=True)
        plist_name = (
            SERVER.replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;").replace('"', "&quot;")
        )
        (app / "Contents" / "Info.plist").write_text(
            '<?xml version="1.0" encoding="UTF-8"?>\n'
            '<plist version="1.0"><dict>\n'
            "<key>CFBundleExecutable</key><string>ModSync-Play</string>\n"
            f"<key>CFBundleName</key><string>{plist_name}</string>\n"
            "<key>CFBundleIdentifier</key><string>com.agf.modsync.play</string>\n"
            "<key>CFBundlePackageType</key><string>APPL</string>\n"
            "<key>CFBundleVersion</key><string>1</string>\n"
            "</dict></plist>\n",
            encoding="utf-8",
        )
        play = macos / "ModSync-Play"
        play.write_text(f"#!/bin/sh\nexec {sh_quote(str(binary))} {args}\n", encoding="utf-8")
        play.chmod(0o755)
        return app

    script = game / "ModSync-Play.sh"
    native = native_binary(game)
    if native is not None:
        body = f"#!/bin/sh\nexec {sh_quote(str(native))} {args}\n"
    else:
        exe = game / "7DaysToDie.exe"
        proton = find_proton()
        compat = None
        for lib in steam_libraries():
            candidate = lib / "steamapps" / "compatdata" / "251570"
            if candidate.is_dir():
                compat = candidate
                break
        if proton and compat and exe.is_file():
            proton_bin, client = proton
            body = (
                "#!/bin/sh\n"
                f"export STEAM_COMPAT_CLIENT_INSTALL_PATH={sh_quote(str(client))}\n"
                f"export STEAM_COMPAT_DATA_PATH={sh_quote(str(compat))}\n"
                f"exec {sh_quote(str(proton_bin))} run {sh_quote(str(exe))} {args}\n"
            )
        else:
            body = (
                "#!/bin/sh\n"
                "echo\n"
                "echo '  This shortcut could not start 7 Days to Die.'\n"
                "echo '  Install the Linux version in Steam, then run the ModSync file again.'\n"
                "echo\n"
                "exit 1\n"
            )
    script.write_text(body, encoding="utf-8")
    script.chmod(0o755)

    desktop = Path.home() / "Desktop"
    xdg = shutil.which("xdg-user-dir")
    if xdg:
        result = subprocess.run([xdg, "DESKTOP"], stdout=subprocess.PIPE, stderr=subprocess.DEVNULL, text=True)
        if result.returncode == 0 and result.stdout.strip():
            desktop = Path(result.stdout.strip())
    desktop.mkdir(parents=True, exist_ok=True)
    link = desktop / f"{SERVER}.desktop"
    link.write_text(
        "[Desktop Entry]\n"
        "Type=Application\n"
        "Version=1.0\n"
        f"Name={SERVER.replace(chr(10), ' ')}\n"
        f"Comment={SERVER.replace(chr(10), ' ')}\n"
        f"Exec={desktop_quote(str(script))}\n"
        f"Path={desktop_quote(str(game))}\n"
        "Terminal=false\n"
        "Categories=Game;\n",
        encoding="utf-8",
    )
    link.chmod(0o755)
    if shutil.which("gio"):
        subprocess.run(["gio", "set", str(link), "metadata::trusted", "true"], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    return link


def repair_leftovers(game: Path) -> list[str]:
    cleared: list[str] = []
    attempts = modsync_dir(game) / "ModSync-Attempts.txt"
    if attempts.is_file():
        attempts.unlink()
        cleared.append("a stuck join lock")
    staging = modsync_dir(game) / "ModSync-Staging"
    if staging.is_dir():
        shutil.rmtree(staging, ignore_errors=True)
        cleared.append("an unfinished download")
    names = [
        "ModSync-Apply.bat",
        "ModSync-LockList.txt",
        "ModSync-LockCheck.ps1",
        "ModSync-Locked.txt",
        "ModSync-Remove.txt",
        "ModSync-Replace.txt",
    ]
    gone = False
    for child in game.iterdir():
        if not child.is_file():
            continue
        lower = child.name.lower()
        if lower.startswith("modsync-apply-") or lower.startswith("modsync-locklist-") or lower.startswith("modsync-lockcheck-") or lower.startswith("modsync-locked-"):
            try:
                child.unlink()
                gone = True
            except OSError:
                say("  A leftover join file is still in use. Close the game and run this again.")
    for name in names:
        path = game / name
        if path.is_file():
            try:
                path.unlink()
                gone = True
            except OSError:
                say("  A leftover join file is still in use. Close the game and run this again.")
    home = modsync_dir(game)
    for child in home.iterdir():
        if not child.is_file():
            continue
        lower = child.name.lower()
        if lower.startswith("modsync-apply-") or lower.startswith("modsync-locklist-") or lower.startswith("modsync-lockcheck-") or lower.startswith("modsync-locked-"):
            try:
                child.unlink()
                gone = True
            except OSError:
                say("  A leftover join file is still in use. Close the game and run this again.")
    for name in names:
        path = home / name
        if path.is_file():
            try:
                path.unlink()
                gone = True
            except OSError:
                say("  A leftover join file is still in use. Close the game and run this again.")
    if gone:
        cleared.append("leftover join files")
    return cleared


def write_all_set(repaired: list[str]) -> None:
    say("")
    say("  All set.")
    say("")
    if repaired:
        say("  A previous join did not finish. That is cleared now.")
        for item in repaired:
            say("    - " + item)
        say("")
    say(f'  A shortcut named "{SERVER}" is on your desktop.')
    if OS_NAME == "steamos":
        say("  On a Steam Deck, open Desktop Mode to see that shortcut.")
    say("  Use it to play.")
    say("  If the server asks for a password, type it in the game.")
    say("")


def archive_kind(path: Path) -> str:
    ext = path.suffix.lower().lstrip(".")
    if ext in ("zip", "rar", "7z"):
        return ext
    head = path.read_bytes()[:8]
    if head.startswith(b"PK"):
        return "zip"
    if head.startswith(b"Rar"):
        return "rar"
    if head.startswith(b"7z"):
        return "7z"
    raise SetupError("That download is not a zip or rar file.")


def expand_archive(archive: Path, dest: Path) -> None:
    dest.mkdir(parents=True, exist_ok=True)
    kind = archive_kind(archive)
    if kind == "zip":
        with zipfile.ZipFile(archive) as zf:
            zf.extractall(dest)
        return
    seven = shutil.which("7z") or shutil.which("7zz")
    if seven:
        result = subprocess.run([seven, "x", "-y", f"-o{dest}", str(archive)], stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)
        log(result.stdout or "")
        if result.returncode != 0:
            raise SetupError(f"Could not unzip the pack. Details: {LOG_FILE}")
        return
    if kind == "rar":
        unrar = shutil.which("unrar") or shutil.which("unar")
        if not unrar:
            raise SetupError("A .rar pack needs 7-Zip or unrar on this PC. Install one, or ask the admin for a .zip.")
        if Path(unrar).name == "unar":
            cmd = [unrar, "-o", str(dest), str(archive)]
        else:
            cmd = [unrar, "x", "-y", str(archive), str(dest) + "/"]
        result = subprocess.run(cmd, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)
        log(result.stdout or "")
        if result.returncode != 0:
            raise SetupError(f"Could not unzip the pack. Details: {LOG_FILE}")
        return
    raise SetupError("A .7z pack needs 7-Zip on this PC. Install it, or ask the admin for a .zip.")


def inside_mod(path: Path, root: Path) -> bool:
    current = path if path.is_dir() else path.parent
    root_text = str(root.resolve())
    while True:
        if has_modinfo(current):
            return True
        if str(current) == root_text:
            return False
        parent = current.parent
        if parent == current:
            return False
        current = parent


def loose_archives(root: Path) -> list[Path]:
    found = []
    for child in root.rglob("*"):
        if child.is_file() and child.suffix.lower() in (".zip", ".rar", ".7z") and not inside_mod(child, root):
            found.append(child)
    return found


def expand_nested(root: Path) -> None:
    for round_n in (1, 2):
        loose = loose_archives(root)
        if not loose:
            return
        for index, archive in enumerate(loose, start=1):
            stem = archive.stem or f"pack{index}"
            dest = root / "_unpacked" / str(round_n) / stem
            if dest.exists():
                dest = root / "_unpacked" / str(round_n) / f"{stem}-{index}"
            try:
                expand_archive(archive, dest)
            except SetupError:
                say("  Could not open " + archive.name + ". Skipping it.")
            archive.unlink(missing_ok=True)


def mod_roots(extract: Path) -> list[Path]:
    hits: list[Path] = []
    if has_modinfo(extract):
        hits.append(extract.resolve())
    for dirpath, dirnames, filenames in os.walk(extract):
        folder = Path(dirpath)
        if folder != extract and has_modinfo(folder):
            hits.append(folder.resolve())
    hits.sort(key=lambda p: len(str(p)), reverse=True)
    kept: list[Path] = []
    for path in hits:
        prefix = str(path).rstrip("/\\") + os.sep
        if any(str(have).lower().startswith(prefix.lower()) or str(have).lower() == str(path).lower() for have in kept):
            continue
        kept.append(path)
    return kept


def file_md5(path: Path) -> str:
    digest = hashlib.md5()
    with path.open("rb") as handle:
        for chunk in iter(lambda: handle.read(1024 * 1024), b""):
            digest.update(chunk)
    return digest.hexdigest()


def same_file(left: Path, right: Path) -> bool:
    if left.stat().st_size != right.stat().st_size:
        return False
    return file_md5(left) == file_md5(right)


def install_mod_roots(roots: list[Path], mods: Path) -> int:
    mods.mkdir(parents=True, exist_ok=True)
    count = 0
    used: set[str] = set()
    for root in roots:
        name = root.name
        if not name or name.lower() in ("mods", "_unpacked"):
            continue
        if protected_name(name):
            if name.lower() == "0_tfp_harmony" and not (mods / name).exists():
                copy_tree(root, mods / name)
            continue
        key = name.lower()
        if key in used:
            say("  Pack has two folders named " + name + ". Using the last one.")
        used.add(key)
        copy_tree(root, mods / name)
        count += 1
    if count == 0:
        raise SetupError("The pack had no mod folders with ModInfo.xml in them.")
    return count


def install_pack_like_join(game: Path, roots: list[Path]) -> int:
    mods = game / "Mods"
    mods.mkdir(parents=True, exist_ok=True)
    pack_files: dict[str, tuple[str, Path]] = {}
    pack_mods: set[str] = set()
    for root in roots:
        name = root.name
        if not name or name.lower() in ("mods", "_unpacked") or protected_name(name):
            continue
        pack_mods.add(name.lower())
        for file in root.rglob("*"):
            if not file.is_file():
                continue
            tail = file.relative_to(root).as_posix()
            rel = name + "/" + tail
            pack_files[rel.lower()] = (rel, file)

    stamp = tempfile_stamp()
    removed = modsync_dir(game) / "ModSync-Removed" / stamp
    moved_mods: list[str] = []
    moved_files: list[str] = []
    ready = False

    def ensure() -> None:
        nonlocal ready
        if not ready:
            removed.mkdir(parents=True, exist_ok=True)
            ready = True

    for child in list(mods.iterdir()):
        if not child.is_dir() or protected_name(child.name) or child.name.lower() in pack_mods:
            continue
        ensure()
        dest = removed / child.name
        if dest.exists():
            shutil.rmtree(dest)
        shutil.move(str(child), str(dest))
        moved_mods.append(child.name)

    for file in list(mods.rglob("*")):
        if not file.is_file():
            continue
        rel = file.relative_to(mods).as_posix()
        top = rel.split("/", 1)[0]
        if "/" in rel:
            if protected_name(top) or top.lower() not in pack_mods:
                continue
        if rel.lower() in pack_files:
            continue
        ensure()
        dest = removed / rel
        dest.parent.mkdir(parents=True, exist_ok=True)
        shutil.move(str(file), str(dest))
        moved_files.append(rel)

    for rel, source in pack_files.values():
        dest = mods / rel
        if not dest.is_file() or same_file(dest, source):
            continue
        ensure()
        aside = removed / rel
        aside.parent.mkdir(parents=True, exist_ok=True)
        shutil.move(str(dest), str(aside))
        moved_files.append(rel)

    if moved_mods or moved_files:
        say(f"  Keeping the previous copies in ModSync-Removed/{stamp}")
        if moved_mods:
            say(f"  Setting aside {len(moved_mods)} mod(s) this pack does not include...")
        if moved_files:
            say(f"  Saving {len(moved_files)} file(s) the pack will replace or that are not in the pack...")
        write_backup(game, moved_mods + moved_files, removed)

    for folder in sorted([p for p in mods.rglob("*") if p.is_dir()], key=lambda p: len(str(p)), reverse=True):
        try:
            folder.rmdir()
        except OSError:
            pass
    return install_mod_roots(roots, mods)


def tempfile_stamp() -> str:
    from datetime import datetime
    return datetime.now().strftime("%Y-%m-%d %H%M%S")


def pack_marker(game: Path) -> Path:
    return modsync_dir(game) / "ModSync-Pack.txt"


def pack_already(game: Path) -> bool:
    marker = pack_marker(game)
    if not marker.is_file():
        return False
    have = []
    for line in marker.read_text(encoding="utf-8", errors="replace").splitlines():
        if line.lower().startswith("pack_url="):
            have.append(line.split("=", 1)[1].strip())
    return all(url in have for url in PACK_URLS)


def save_pack_marker(game: Path) -> None:
    lines = [f"# Pack downloaded for {SERVER}."]
    lines += [f"PACK_URL={url}" for url in PACK_URLS]
    pack_marker(game).write_text("\n".join(lines) + "\n", encoding="ascii", errors="replace")


def pack_file_name(url: str) -> str:
    name = Path(urllib.request.urlparse(url).path).name
    return name or "server-pack.zip"


def is_onedrive(url: str) -> bool:
    return bool(re.search(r"(?i)(1drv\.ms|onedrive\.live\.com|my\.microsoftpersonalcontent\.com)", url))


def onedrive_share_id(url: str) -> str:
    raw = base64.urlsafe_b64encode(url.strip().encode("utf-8")).decode("ascii").rstrip("=")
    return "u!" + raw


def http_json(url: str, token: str = "", data: bytes | None = None) -> dict:
    headers = {"Accept": "application/json", "User-Agent": "AGF-ModSync", "Prefer": "autoredeem"}
    if token:
        headers["Authorization"] = "Badger " + token
    if data is not None:
        headers["Content-Type"] = "application/json"
    request = urllib.request.Request(url, data=data, headers=headers)
    with urllib.request.urlopen(request, timeout=60) as response:
        return json.loads(response.read().decode("utf-8"))


def badger_token() -> str:
    try:
        payload = http_json(
            "https://api-badgerp.svc.ms/v1.0/token",
            data=b'{"appId":"5cbed6ac-a083-4e14-b191-b4ba07653de2"}',
        )
    except Exception:
        return ""
    return str(payload.get("token") or "")


def expand_share_url(url: str) -> str:
    class _NoRedirect(urllib.request.HTTPRedirectHandler):
        def redirect_request(self, req, fp, code, msg, headers, newurl):
            return None

    opener = urllib.request.build_opener(_NoRedirect)
    request = urllib.request.Request(url, headers={"User-Agent": "AGF-ModSync"})
    try:
        with opener.open(request, timeout=20) as response:
            return response.headers.get("Location") or url
    except urllib.error.HTTPError as ex:
        return ex.headers.get("Location") or url
    except Exception:
        return url


def connect_onedrive(url: str) -> dict:
    if "sharepoint.com" in url.lower():
        raise SetupError("That looks like work/school OneDrive. Use a personal 1drv.ms link set to Anyone with the link can view.")
    token = badger_token()
    candidates = [url.strip()]
    expanded = expand_share_url(url)
    if expanded and expanded != url:
        candidates.append(expanded)
    last = ""
    for candidate in candidates:
        share_id = onedrive_share_id(candidate)
        try:
            root = http_json(f"https://api.onedrive.com/v1.0/shares/{share_id}/driveItem", token)
            drive_id = str((root.get("parentReference") or {}).get("driveId") or "")
            item_id = str(root.get("id") or "")
            if not drive_id or not item_id:
                raise SetupError("OneDrive did not return file ids.")
            return {
                "token": token,
                "drive_id": drive_id,
                "item_id": item_id,
                "is_file": "file" in root and root["file"] is not None,
                "is_folder": "folder" in root and root["folder"] is not None,
            }
        except SetupError:
            raise
        except Exception as ex:
            last = str(ex)
    raise SetupError("Could not open the OneDrive link. Share it as Anyone with the link can view. Details: " + last)


def download_url(url: str, dest: Path, token: str = "") -> None:
    dest.parent.mkdir(parents=True, exist_ok=True)
    headers = {"User-Agent": "AGF-ModSync"}
    if token:
        headers["Authorization"] = "Badger " + token
    request = urllib.request.Request(url, headers=headers)
    try:
        with urllib.request.urlopen(request, timeout=120) as response, dest.open("wb") as handle:
            shutil.copyfileobj(response, handle)
    except Exception as ex:
        raise SetupError("Could not download the server pack. Check the link or try again.") from ex
    if not dest.is_file() or dest.stat().st_size < 32:
        raise SetupError("Could not download the server pack. Check the link or try again.")
    if dest.stat().st_size <= 512000:
        head = dest.read_bytes()[:400].lstrip().lower()
        if head.startswith((b"<!doctype", b"<html", b"<head")) or head.startswith(b'"error"'):
            raise SetupError("Could not download the server pack. Check the link or try again.")


def onedrive_item_to(session: dict, item_id: str, dest: Path) -> None:
    url = f"https://api.onedrive.com/v1.0/drives/{session['drive_id']}/items/{item_id}/content"
    download_url(url, dest, session["token"])


def onedrive_tree(session: dict, item_id: str, dest: Path) -> None:
    dest.mkdir(parents=True, exist_ok=True)
    uri = f"https://api.onedrive.com/v1.0/drives/{session['drive_id']}/items/{item_id}/children?$top=200"
    while uri:
        page = http_json(uri, session["token"])
        for item in page.get("value") or []:
            name = str(item.get("name") or "")
            if not name:
                continue
            child = dest / name
            if item.get("folder") is not None:
                onedrive_tree(session, str(item.get("id")), child)
            else:
                onedrive_item_to(session, str(item.get("id")), child)
        uri = page.get("@odata.nextLink") or ""


def install_pack(game: Path) -> bool:
    if not PACK_URLS:
        return False
    if pack_already(game):
        say("  Server pack is already in this folder.")
        return True
    say("  Downloading the server pack. This can take a while...")
    work = Path(tempfile.mkdtemp(prefix="ModSync-Pack-"))
    try:
        extract = work / "extract"
        for index, url in enumerate(PACK_URLS, start=1):
            one = extract / f"download-{index}"
            if is_onedrive(url):
                say("  OneDrive share - opening the real download...")
                session = connect_onedrive(url)
                if session["is_file"]:
                    archive = work / f"{index}-onedrive.bin"
                    onedrive_item_to(session, session["item_id"], archive)
                    expand_archive(archive, one)
                else:
                    say("  OneDrive folder - downloading files...")
                    onedrive_tree(session, session["item_id"], one)
            else:
                archive = work / f"{index}-{pack_file_name(url)}"
                download_url(url, archive)
                expand_archive(archive, one)
            expand_nested(one)
        count = install_pack_like_join(game, mod_roots(extract))
        save_pack_marker(game)
        say(f"  Installed {count} mod folder(s). Extra files in the pack were left out.")
    finally:
        shutil.rmtree(work, ignore_errors=True)
    return True


def finish(game: Path, helper: Path) -> None:
    verify_tool_copy(game)
    repaired = repair_leftovers(game)
    if repaired:
        say("")
        say("  Found a leftover from a failed join. Clearing it.")
    install_pack(game)
    ensure_harmony(game)
    install_helper(game, helper)
    set_managed(game)
    write_launcher(game)
    save_remembered(game)
    write_all_set(repaired)


def make_copy(steam_game: Path, dest: Path) -> None:
    say("  Copying the game. This is big, so it can take a while...")
    dest.mkdir(parents=True, exist_ok=True)
    run_rsync(steam_game, dest, {"logs", "Mods"}, set())
    harmony = steam_game / "Mods" / "0_TFP_Harmony"
    if (harmony / "0Harmony.dll").is_file():
        copy_tree(harmony, dest / "Mods" / "0_TFP_Harmony")
    else:
        say("  Note: 0_TFP_Harmony was not found in your Steam game.")
    (dest / "UserData").mkdir(parents=True, exist_ok=True)
    say("  Copy finished.")


def run() -> None:
    if OS_NAME not in ("linux", "steamos", "macos"):
        raise SetupError("This file is not meant to be run directly. Use the ModSync file for your system.")
    if not SERVER:
        raise SetupError("This file is not meant to be run directly. Use the ModSync file for your system.")
    try:
        port = int(PORT_TEXT)
    except ValueError:
        port = 0
    if not IP or port <= 0:
        raise SetupError(f"The server address is missing. Ask {SERVER}'s admin for a new ModSync file.")

    LOG_FILE.write_text("", encoding="utf-8")
    steam_game = find_steam_game() or ask_game_folder()
    if steam_game is None:
        raise SetupError("No 7 Days to Die folder was given, so nothing was changed.")

    work = None
    try:
        helper = expand_embedded()
        work = helper
        while work.parent != work and not work.name.startswith("ModSync-Payload-"):
            work = work.parent
        existing = other_installs(steam_game)
        new_copy = steam_game.parent / COPY_FOLDER

        say("")
        say(f"  {SERVER}")
        say("")

        remembered = load_remembered()
        if remembered is not None:
            say("  Last time you used: " + remembered.name)
            say("  Press Enter to use it again, or type C to choose a different one.")
            answer = ask("  ")
            if not re.fullmatch(r"[Cc]", answer):
                if confirm_target(remembered, same_folder(remembered, new_copy)):
                    finish(remembered, helper)
                    return
            say("")

        target = None
        while target is None:
            say("  Which game should this server use?")
            say("")
            options: list[tuple[str, Path, bool]] = []
            if is_game(new_copy):
                options.append((f"{COPY_FOLDER}  (already set up for this server)", new_copy, False))
            else:
                options.append(("Make a copy just for this server  (recommended)", new_copy, True))
            options.append((f"{steam_game.name}  (your main Steam game)", steam_game, False))
            for folder in existing:
                if not same_folder(folder, new_copy):
                    options.append((folder.name, folder, False))
            for index, (label, _path, _make) in enumerate(options, start=1):
                say(f"    {index}) {label}")
            say("")
            say("  A copy just for this server is safest. Your main game keeps its own mods.")
            say("")
            choice = None
            while choice is None:
                typed = ask("  Type a number")
                if typed.isdigit():
                    number = int(typed)
                    if 1 <= number <= len(options):
                        choice = options[number - 1]
                if choice is None:
                    say("  Please type one of the numbers above.")
            picked = choice[1]
            say("")
            if not confirm_target(picked, same_folder(picked, new_copy)):
                say("")
                continue
            if choice[2]:
                make_copy(steam_game, picked)
            else:
                say("  Using: " + picked.name)
            target = picked
        finish(target, helper)
    finally:
        if work is not None and work.name.startswith("ModSync-Payload-") and work.is_dir():
            shutil.rmtree(work, ignore_errors=True)


def main() -> None:
    try:
        run()
    except SetupError as ex:
        say("")
        say("  " + str(ex))
        say("")
        raise SystemExit(1)


if __name__ == "__main__":
    main()
