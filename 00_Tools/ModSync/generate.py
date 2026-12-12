# ModSync Generator.
#
# Reads ADMIN-CONFIG.txt and writes one folder into Output\.
# The folder holds four player files, one for each system. Each file carries
# the ModSync mod inside it as base64 text.
#
#   Output\<ToolName>\Windows.<ToolName>.bat
#   Output\<ToolName>\Linux.<ToolName>.sh
#   Output\<ToolName>\SteamOS.<ToolName>.sh
#   Output\<ToolName>\macOS.<ToolName>.sh
#
# ToolName is CLIENT_BAT_NAME, or ModSync plus the server name when that is blank.
#
# Layout of a generated file:
#
#   header ... config ... run the embedded installer ... exit
#   payload lines (base64 zip of the mod; the header never runs these)
#   marker
#   installer script
from pathlib import Path
import base64
import io
import os
import re
import sys
import zipfile

ROOT = Path(__file__).resolve().parent
ENGINE = ROOT / "engine"
OUT_DIR = ROOT / "Output"
CONFIG_PATH = ROOT / "ADMIN-CONFIG.txt"
REPO_ROOT = ROOT.parent.parent

MARKER = "### AGF-POWERSHELL ###"
SHELL_MARKER = "### AGF-PYTHON ###"
B64_PREFIX = "::B64::"
SHELL_B64_PREFIX = "#B64#"
B64_WIDTH = 240

# os key, file prefix, comment lines that tell the player how to start the file.
SHELLS = (
    ("linux", "Linux", ("In a terminal, run:  sh \"{file}\"",)),
    (
        "steamos",
        "SteamOS",
        (
            "On a Steam Deck, switch to Desktop Mode first.",
            "In a terminal, run:  sh \"{file}\"",
        ),
    ),
    ("macos", "macOS", ("In Terminal, run:  sh \"{file}\"",)),
)

# Server-only or per-server files. Never shipped to players.
PAYLOAD_SKIP = {"modsync-server.txt", "modsync-join.txt"}


def read_config(path: Path) -> dict:
    if not path.is_file():
        raise SystemExit("Missing ADMIN-CONFIG.txt")
    data = {}
    # utf-8-sig: Notepad and PowerShell both like to leave a BOM on the first line,
    # which would otherwise hide whichever setting happens to be at the top.
    for raw in path.read_text(encoding="utf-8-sig").splitlines():
        line = raw.strip()
        if not line or line.startswith("#") or "=" not in line:
            continue
        key, val = line.split("=", 1)
        data[key.strip().upper()] = val.strip().strip('"')
    return data


def safe_name(name: str, what: str) -> str:
    cleaned = "".join("_" if ch in '<>:"/\\|?*' else ch for ch in name.strip()).strip()
    cleaned = cleaned.rstrip(".")
    if not cleaned:
        raise SystemExit(f"{what} is empty in ADMIN-CONFIG.txt")
    return cleaned


def find_mod_source(cfg: dict) -> Path:
    raw = cfg.get("MOD_SOURCE", "").strip()
    if raw:
        candidate = Path(raw)
        if not candidate.is_absolute():
            candidate = (ROOT / candidate).resolve()
        if not candidate.is_dir():
            raise SystemExit(f"MOD_SOURCE is not a folder: {candidate}")
        return candidate

    beside = [
        p for p in ROOT.iterdir()
        if p.is_dir() and (p / "ModSync.dll").is_file()
    ]
    if beside:
        beside.sort(key=lambda p: p.name, reverse=True)
        return beside[0]

    draft = REPO_ROOT / "01_Draft"
    matches = []
    if draft.is_dir():
        matches = sorted(
            (
                p for p in draft.iterdir()
                if p.is_dir() and "ModSync" in p.name and (p / "ModSync.dll").is_file()
            ),
            key=lambda p: p.name,
            reverse=True,
        )
    if not matches:
        raise SystemExit(
            "Could not find the ModSync mod. "
            "Build DLL_NoEAC-ModSync, or set MOD_SOURCE in ADMIN-CONFIG.txt."
        )
    return matches[0]


def pack_mod(mod_dir: Path) -> str:
    """Zips the mod folder contents (not the folder itself) and returns base64."""
    if not (mod_dir / "ModSync.dll").is_file():
        raise SystemExit(
            f"No ModSync.dll in {mod_dir}. Build DLL_NoEAC-ModSync first."
        )

    buffer = io.BytesIO()
    count = 0
    with zipfile.ZipFile(buffer, "w", zipfile.ZIP_DEFLATED, compresslevel=9) as zf:
        for item in sorted(mod_dir.rglob("*")):
            if not item.is_file():
                continue
            if item.name.lower() in PAYLOAD_SKIP:
                continue
            zf.write(item, item.relative_to(mod_dir).as_posix())
            count += 1

    if count == 0:
        raise SystemExit(f"Nothing to pack from {mod_dir}")

    print(f"  Packed {count} file(s) from {mod_dir.name}")
    return base64.b64encode(buffer.getvalue()).decode("ascii")


def pack_mod_folders(folders: list) -> str:
    """Zips each folder under its own name so the player .bat can carry extras."""
    buffer = io.BytesIO()
    count = 0
    with zipfile.ZipFile(buffer, "w", zipfile.ZIP_DEFLATED, compresslevel=9) as zf:
        for folder in folders:
            if not folder.is_dir():
                raise SystemExit(f"Missing folder to pack: {folder}")
            for item in sorted(folder.rglob("*")):
                if not item.is_file():
                    continue
                if item.name.lower() in PAYLOAD_SKIP:
                    continue
                zf.write(item, f"{folder.name}/{item.relative_to(folder).as_posix()}")
                count += 1
            print(f"  Packed {folder.name}")

    if count == 0:
        raise SystemExit("Nothing to pack")
    return base64.b64encode(buffer.getvalue()).decode("ascii")


def find_sendlog_source(cfg: dict) -> Path:
    raw = cfg.get("SEND_LOG_SOURCE", "").strip()
    if raw:
        candidate = Path(raw)
        if not candidate.is_absolute():
            candidate = (ROOT / candidate).resolve()
        if not candidate.is_dir() or not (candidate / "SendLog2Admin.dll").is_file():
            raise SystemExit(f"SEND_LOG_SOURCE is not a SendLog2Admin folder: {candidate}")
        return candidate

    draft = REPO_ROOT / "01_Draft"
    matches = []
    if draft.is_dir():
        matches = sorted(
            (
                p for p in draft.iterdir()
                if p.is_dir() and "SendLog2Admin" in p.name and (p / "SendLog2Admin.dll").is_file()
            ),
            key=lambda p: p.name,
            reverse=True,
        )
    if not matches:
        raise SystemExit(
            "SEND_LOG is on, but no SendLog2Admin folder with SendLog2Admin.dll was found in 01_Draft."
        )
    return matches[0]


def check_config(cfg: dict) -> dict:
    """Everything the admin must get right, checked before any packing work."""
    server_name = cfg.get("SERVER_NAME", "").strip()
    if not server_name or re.search(r"SERVERNAME", server_name, re.I):
        raise SystemExit("Set SERVER_NAME in ADMIN-CONFIG.txt to your server's name.")

    ip = cfg.get("SERVER_IP", "").strip()
    if not ip:
        raise SystemExit("Set SERVER_IP in ADMIN-CONFIG.txt.")

    port_text = cfg.get("SERVER_PORT", "").strip()
    if not port_text.isdigit() or not (1 <= int(port_text) <= 65535):
        raise SystemExit("Set SERVER_PORT in ADMIN-CONFIG.txt to the server's port number.")

    copy_folder = cfg.get("COPY_FOLDER_NAME", "").strip()
    if not copy_folder:
        copy_folder = f"7 Days to Die - {server_name}"

    stem = cfg.get("CLIENT_BAT_NAME", "").strip()
    if not stem:
        stem = "ModSync." + re.sub(r"[^A-Za-z0-9]", "", server_name)
    if stem.lower().endswith(".bat"):
        stem = stem[:-4]
    if re.search(r"SERVERNAME", stem, re.I):
        raise SystemExit("Change CLIENT_BAT_NAME in ADMIN-CONFIG.txt, or leave it blank.")

    eac_text = cfg.get("EAC", "off").strip().lower()
    if eac_text in ("on", "yes", "true", "1"):
        eac_on = True
    elif eac_text in ("off", "no", "false", "0", ""):
        eac_on = False
    else:
        raise SystemExit("Set EAC in ADMIN-CONFIG.txt to on or off.")

    send_log_text = cfg.get("SEND_LOG", "off").strip().lower()
    if send_log_text in ("on", "yes", "true", "1"):
        send_log = True
    elif send_log_text in ("off", "no", "false", "0", ""):
        send_log = False
    else:
        raise SystemExit("Set SEND_LOG in ADMIN-CONFIG.txt to on or off.")

    pack_urls = []
    for key in ("PACK_URL", "PACK_URL2", "PACK_URL3"):
        raw = cfg.get(key, "").strip()
        if not raw:
            continue
        for part in re.split(r"[|;]", raw):
            url = part.strip()
            if not url:
                continue
            if not url.lower().startswith(("http://", "https://")):
                raise SystemExit("PACK_URL must start with http:// or https://, or be left blank.")
            pack_urls.append(url)

    return {
        "server_name": server_name,
        "ip": ip,
        "port": int(port_text),
        "copy_folder": safe_name(copy_folder, "COPY_FOLDER_NAME"),
        "stem": safe_name(stem, "CLIENT_BAT_NAME"),
        "eac_on": eac_on,
        "send_log": send_log,
        "pack_urls": pack_urls,
    }


def windows_header(opt: dict, mod_dir: Path) -> str:
    server_name = opt["server_name"]
    ip = opt["ip"]
    copy_folder = opt["copy_folder"]

    header = f'''@echo off
setlocal
net session >nul 2>&1
if not errorlevel 1 goto :elevated
echo.
echo   Asking Windows for administrator...
echo Set sh = CreateObject("Shell.Application") > "%TEMP%\\ModSync-Elevate.vbs"
echo sh.ShellExecute "cmd.exe", "/c ""%~f0""", "", "runas", 1 >> "%TEMP%\\ModSync-Elevate.vbs"
cscript //nologo "%TEMP%\\ModSync-Elevate.vbs"
set "EL=%ERRORLEVEL%"
del "%TEMP%\\ModSync-Elevate.vbs" >nul 2>&1
if not "%EL%"=="0" (
    echo.
    echo  Windows needs administrator for this file.
    echo  Click Yes when asked, or right-click and choose Run as administrator.
    echo.
    pause
)
exit /b

:elevated
cd /d "%~dp0"
title ModSync - {server_name}

REM ============================================================
REM  ModSync for {server_name}
REM
REM  Double-click this file. It sets up your game for this
REM  server and puts a shortcut on your desktop.
REM  Windows will ask for administrator.
REM  The mods themselves come from the server when you play.
REM
REM  Close 7 Days to Die before running this.
REM ============================================================

set "MODSYNC_SERVER_NAME={server_name}"
set "MODSYNC_IP={ip}"
set "MODSYNC_PORT={opt["port"]}"
set "MODSYNC_COPY_FOLDER={copy_folder}"
set "MODSYNC_MOD_FOLDER={mod_dir.name}"
set "MODSYNC_EAC={"on" if opt["eac_on"] else "off"}"
set "MODSYNC_PACK_URL={("|".join(opt["pack_urls"])).replace("%", "%%")}"
set "MODSYNC_BAT_PATH=%~f0"

set "MODSYNC_PS=%TEMP%\\ModSync-Setup-%RANDOM%.ps1"
powershell.exe -NoProfile -ExecutionPolicy Bypass -Command "$t=[IO.File]::ReadAllText($env:MODSYNC_BAT_PATH); $m='{MARKER}'; $i=$t.LastIndexOf($m); if($i -lt 0){{ Write-Error 'This file is damaged.'; exit 1 }}; $enc=New-Object System.Text.UTF8Encoding $false; [IO.File]::WriteAllText($env:MODSYNC_PS, $t.Substring($i+$m.Length), $enc)"
if errorlevel 1 (
    echo.
    echo  Could not start ModSync. Ask the admin to send the file again.
    echo.
    pause
    exit /b 1
)

powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%MODSYNC_PS%"
set "EXIT_CODE=%ERRORLEVEL%"
del "%MODSYNC_PS%" >nul 2>&1
if not "%EXIT_CODE%"=="0" (
    echo.
    echo  ModSync did not finish. Nothing was broken.
    echo.
)
pause
exit /b %EXIT_CODE%

'''
    return header


def build_bat(opt: dict, mod_dir: Path, payload: str) -> str:
    installer = (ENGINE / "INSTALL-ServerSync.ps1").read_text(encoding="utf-8")
    lines = [
        B64_PREFIX + payload[i : i + B64_WIDTH]
        for i in range(0, len(payload), B64_WIDTH)
    ]
    return windows_header(opt, mod_dir) + "\n".join(lines) + "\n\n" + MARKER + "\n" + installer


def sh_single(value: str) -> str:
    return "'" + value.replace("'", "'\\''") + "'"


def build_shell(opt: dict, mod_dir: Path, payload: str, os_key: str, file_name: str, how: tuple) -> str:
    installer = (ENGINE / "INSTALL-Player.py").read_text(encoding="utf-8")
    if SHELL_MARKER in installer:
        raise SystemExit("INSTALL-Player.py contains the shell marker. Rename that marker.")

    server_name = opt["server_name"]
    how_lines = "\n".join("#  " + line.format(file=file_name) for line in how)
    extractor = (
        "import os, pathlib, sys, tempfile\n"
        "text = pathlib.Path(os.environ['MODSYNC_FILE']).read_text(encoding='utf-8')\n"
        "marker = '### AGF-PYTHON ###'\n"
        "i = text.rfind(marker)\n"
        "if i < 0:\n"
        "    sys.stderr.write('  Could not start ModSync. Ask the admin to send the file again.\\n')\n"
        "    sys.exit(1)\n"
        "dest = pathlib.Path(tempfile.gettempdir()) / 'ModSync-Setup.py'\n"
        "dest.write_text(text[i + len(marker):].lstrip('\\n'), encoding='utf-8')\n"
        "os.execv(sys.executable, [sys.executable, str(dest)])\n"
    )

    header = f'''#!/bin/sh
# ============================================================
#  ModSync for {server_name}
#
{how_lines}
#  It sets up your game for this server and puts a shortcut
#  on your desktop.
#  The mods themselves come from the server when you play.
#
#  Close 7 Days to Die before running this.
# ============================================================

export MODSYNC_SERVER_NAME={sh_single(server_name)}
export MODSYNC_IP={sh_single(opt["ip"])}
export MODSYNC_PORT={sh_single(str(opt["port"]))}
export MODSYNC_COPY_FOLDER={sh_single(opt["copy_folder"])}
export MODSYNC_MOD_FOLDER={sh_single(mod_dir.name)}
export MODSYNC_EAC={sh_single("on" if opt["eac_on"] else "off")}
export MODSYNC_PACK_URL={sh_single("|".join(opt["pack_urls"]))}
export MODSYNC_OS={sh_single(os_key)}
export MODSYNC_PY={sh_single(extractor)}

case "$0" in
  /*) MODSYNC_FILE=$0 ;;
  *) MODSYNC_FILE=$(CDPATH= cd "$(dirname "$0")" && pwd)/$(basename "$0") ;;
esac
export MODSYNC_FILE

if command -v python3 >/dev/null 2>&1; then
  PY=python3
elif command -v python >/dev/null 2>&1; then
  PY=python
else
  echo
  echo "  ModSync needs Python 3 for this system."
  echo "  Install Python 3, then run this file again."
  echo
  exit 1
fi

"$PY" -c "$MODSYNC_PY"
status=$?
if [ "$status" -ne 0 ]; then
  echo
  echo "  ModSync did not finish. Nothing was broken."
fi
echo
printf "  Press Enter to close. "
read _ || true
exit "$status"

'''

    lines = [
        SHELL_B64_PREFIX + payload[i : i + B64_WIDTH]
        for i in range(0, len(payload), B64_WIDTH)
    ]
    return header + "\n".join(lines) + "\n\n" + SHELL_MARKER + "\n" + installer


def build_update_bat(mod_dir: Path, payload: str) -> str:
    installer = (ENGINE / "UPDATE-ModSync.ps1").read_text(encoding="utf-8")
    installer = installer.replace("\r\n", "\n").replace("\r", "\n")

    header = f"""@echo off
setlocal
cd /d "%~dp0"
title UpdateModSync

set "MODSYNC_MOD_FOLDER={mod_dir.name}"
set "MODSYNC_BAT_PATH=%~f0"
set "MODSYNC_PS=%TEMP%\\UpdateModSync-%RANDOM%.ps1"
powershell.exe -NoProfile -ExecutionPolicy Bypass -Command "$t=[IO.File]::ReadAllText($env:MODSYNC_BAT_PATH); $m='{MARKER}'; $i=$t.LastIndexOf($m); if($i -lt 0){{ exit 1 }}; $enc=New-Object System.Text.UTF8Encoding $false; [IO.File]::WriteAllText($env:MODSYNC_PS, $t.Substring($i+$m.Length), $enc)"
if not errorlevel 1 powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%MODSYNC_PS%"
set "EXIT_CODE=%ERRORLEVEL%"
del "%MODSYNC_PS%" >nul 2>&1
echo.
pause
exit /b %EXIT_CODE%

"""

    lines = [
        B64_PREFIX + payload[i : i + B64_WIDTH]
        for i in range(0, len(payload), B64_WIDTH)
    ]
    return header + "\n".join(lines) + "\n\n" + MARKER + "\n" + installer


def build_manda_bat(opt: dict, mod_dir: Path, payload: str) -> str:
    installer = (ENGINE / "UPDATE-Manda.ps1").read_text(encoding="utf-8")
    installer = installer.replace("\r\n", "\n").replace("\r", "\n")

    header = f"""@echo off
setlocal
cd /d "%~dp0"
title Update Manda

set "MODSYNC_SERVER_NAME={opt["server_name"]}"
set "MODSYNC_COPY_FOLDER={opt["copy_folder"]}"
set "MODSYNC_MOD_FOLDER={mod_dir.name}"
set "MODSYNC_BAT_PATH=%~f0"
set "MODSYNC_PS=%TEMP%\\UpdateManda-%RANDOM%.ps1"
powershell.exe -NoProfile -ExecutionPolicy Bypass -Command "$t=[IO.File]::ReadAllText($env:MODSYNC_BAT_PATH); $m='{MARKER}'; $i=$t.LastIndexOf($m); if($i -lt 0){{ exit 1 }}; $enc=New-Object System.Text.UTF8Encoding $false; [IO.File]::WriteAllText($env:MODSYNC_PS, $t.Substring($i+$m.Length), $enc)"
if not errorlevel 1 powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%MODSYNC_PS%"
set "EXIT_CODE=%ERRORLEVEL%"
del "%MODSYNC_PS%" >nul 2>&1
echo.
pause
exit /b %EXIT_CODE%

"""

    lines = [
        B64_PREFIX + payload[i : i + B64_WIDTH]
        for i in range(0, len(payload), B64_WIDTH)
    ]
    return header + "\n".join(lines) + "\n\n" + MARKER + "\n" + installer


def main_manda() -> None:
    cfg = read_config(CONFIG_PATH)
    opt = check_config(cfg)
    mod_dir = find_mod_source(cfg)
    payload = pack_mod(mod_dir)
    text = build_manda_bat(opt, mod_dir, payload)
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    out_path = OUT_DIR / "UpdateManda.bat"
    out_path.write_bytes(text.replace("\n", "\r\n").encode("ascii", "strict"))
    size_kb = out_path.stat().st_size / 1024.0
    print(f"  Wrote {out_path}  ({size_kb:.0f} KB)")
    print("  Send that one file to players. Nothing else is needed.")


def main_update() -> None:
    mod_dir = find_mod_source({})
    payload = pack_mod(mod_dir)
    text = build_update_bat(mod_dir, payload)
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    out_path = OUT_DIR / "UpdateModSync.bat"
    out_path.write_bytes(text.replace("\n", "\r\n").encode("ascii", "strict"))
    size_kb = out_path.stat().st_size / 1024.0
    print(f"  Wrote {out_path}  ({size_kb:.0f} KB)")
    print("  Send that one file to players. Nothing else is needed.")


def build_universal(opt: dict, mod_dir: Path, payload: str) -> str:
    """One file. cmd runs the Windows setup. sh detects the system and runs that setup."""
    ps1 = (ENGINE / "INSTALL-ServerSync.ps1").read_text(encoding="utf-8")
    ps1 = ps1.replace("\r\n", "\n").replace("\r", "\n")
    py = (ENGINE / "INSTALL-Player.py").read_text(encoding="utf-8")
    py = py.replace("\r\n", "\n").replace("\r", "\n")
    if "\nAGF_END_WINDOWS\n" in ps1 or "\nAGF_END_WINDOWS\n" in py:
        raise SystemExit("An installer contains the line AGF_END_WINDOWS.")
    if SHELL_MARKER in py or MARKER in py:
        raise SystemExit("INSTALL-Player.py contains a file marker.")

    file_name = opt["stem"] + ".bat"
    extractor = (
        "import os, pathlib, sys, tempfile\n"
        "text = pathlib.Path(os.environ['MODSYNC_FILE']).read_text(encoding='utf-8')\n"
        "marker = '### AGF-PYTHON ###'\n"
        "stop = '### AGF-POWERSHELL ###'\n"
        "i = text.rfind(marker)\n"
        "if i < 0:\n"
        "    sys.stderr.write('  Could not start ModSync. Ask the admin to send the file again.\\n')\n"
        "    sys.exit(1)\n"
        "j = text.find(stop, i + len(marker))\n"
        "body = text[i + len(marker): j if j >= 0 else None].lstrip('\\n')\n"
        "dest = pathlib.Path(tempfile.gettempdir()) / 'ModSync-Setup.py'\n"
        "dest.write_text(body, encoding='utf-8')\n"
        "os.execv(sys.executable, [sys.executable, str(dest)])\n"
    )
    server_name = opt["server_name"]
    shell = f'''# On Linux or a Mac, run:  sh "{file_name}"
# On a Steam Deck, switch to Desktop Mode first, then run that same command.
# The file checks the operating system and continues.

export MODSYNC_SERVER_NAME={sh_single(server_name)}
export MODSYNC_IP={sh_single(opt["ip"])}
export MODSYNC_PORT={sh_single(str(opt["port"]))}
export MODSYNC_COPY_FOLDER={sh_single(opt["copy_folder"])}
export MODSYNC_MOD_FOLDER={sh_single(mod_dir.name)}
export MODSYNC_EAC={sh_single("on" if opt["eac_on"] else "off")}
export MODSYNC_PACK_URL={sh_single("|".join(opt["pack_urls"]))}
export MODSYNC_PY={sh_single(extractor)}

case "$0" in
  /*) MODSYNC_FILE=$0 ;;
  *) MODSYNC_FILE=$(CDPATH= cd "$(dirname "$0")" && pwd)/$(basename "$0") ;;
esac
export MODSYNC_FILE

MODSYNC_OS=linux
uname_s=$(uname 2>/dev/null || echo unknown)
if [ "$uname_s" = "Darwin" ]; then
  MODSYNC_OS=macos
elif [ -f /etc/os-release ] && grep -q 'ID=steamos' /etc/os-release; then
  MODSYNC_OS=steamos
fi
export MODSYNC_OS

if command -v python3 >/dev/null 2>&1; then
  PY=python3
elif command -v python >/dev/null 2>&1; then
  PY=python
else
  echo
  echo "  ModSync needs Python 3 for this system."
  echo "  Install Python 3, then run this file again."
  echo
  exit 1
fi

"$PY" -c "$MODSYNC_PY"
status=$?
if [ "$status" -ne 0 ]; then
  echo
  echo "  ModSync did not finish. Nothing was broken."
fi
echo
printf "  Press Enter to close. "
read _ || true
exit "$status"

'''
    lines = [
        B64_PREFIX + payload[i : i + B64_WIDTH]
        for i in range(0, len(payload), B64_WIDTH)
    ]
    return (
        ": << 'AGF_END_WINDOWS'\n"
        + windows_header(opt, mod_dir)
        + "AGF_END_WINDOWS\n"
        + shell
        + "\n".join(lines)
        + "\n\n"
        + SHELL_MARKER
        + "\n"
        + py
        + "\n"
        + MARKER
        + "\n"
        + ps1
    )


def main() -> None:
    cfg = read_config(CONFIG_PATH)
    opt = check_config(cfg)
    mod_dir = find_mod_source(cfg)
    extras = []
    if opt["send_log"]:
        extras.append(find_sendlog_source(cfg))
    if extras:
        payload = pack_mod_folders([mod_dir] + extras)
    else:
        payload = pack_mod(mod_dir)

    pack_dir = OUT_DIR / opt["stem"]
    pack_dir.mkdir(parents=True, exist_ok=True)
    loose = OUT_DIR / (opt["stem"] + ".bat")
    if loose.is_file():
        loose.unlink()

    written = []
    bat_name = "Windows." + opt["stem"] + ".bat"
    bat_path = pack_dir / bat_name
    bat_path.write_bytes(build_bat(opt, mod_dir, payload).replace("\n", "\r\n").encode("ascii", "strict"))
    written.append(bat_path)

    for os_key, prefix, how in SHELLS:
        file_name = prefix + "." + opt["stem"] + ".sh"
        shell_path = pack_dir / file_name
        shell_path.write_bytes(build_shell(opt, mod_dir, payload, os_key, file_name, how).encode("utf-8"))
        os.chmod(shell_path, 0o755)
        written.append(shell_path)

    print(f"  Wrote {pack_dir.name}\\")
    for path in written:
        size_kb = path.stat().st_size / 1024.0
        print(f"    {path.name}  ({size_kb:.0f} KB)")
    print("  Send that folder. Each player runs the file for their system.")


if __name__ == "__main__":
    try:
        if "--manda" in sys.argv:
            main_manda()
        elif "--update" in sys.argv:
            main_update()
        else:
            main()
    except SystemExit as ex:
        if ex.code not in (0, None):
            print(f"\n  {ex.code}\n", file=sys.stderr)
            raise SystemExit(1)
        raise
