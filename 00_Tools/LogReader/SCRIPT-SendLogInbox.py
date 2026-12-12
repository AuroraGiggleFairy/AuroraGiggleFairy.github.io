"""
Download SendLog zips from a Discord logs channel, run LogReader, update Inbox.md.

Needs a bot that can read that channel (same idea as Fairy Bot).
Token stays on this PC: env AGF_DISCORD_BOT_TOKEN or DISCORD-BOT-TOKEN.txt.
"""
from __future__ import annotations

import importlib.util
import json
import os
import re
import sys
import urllib.error
import urllib.parse
import urllib.request
import zipfile
from datetime import datetime
from pathlib import Path


HERE = Path(__file__).resolve().parent
SUPPORT = HERE.parent.parent / "00_Support" / "SendLog2Admin"
DOWNLOADS = HERE / "Downloads"
INBOX_MD = HERE / "Inbox.md"
PROCESSED = DOWNLOADS / ".processed"
API = "https://discord.com/api/v10"
SENDLOG_NAME = re.compile(r".+_\d{4}-\d{2}-\d{2}_\d{6}\.zip$", re.I)
HEADERS = ["When", "Player", "Their note", "Mod errors", "Record", "Status", "Your note"]


def load_logreader():
    path = HERE / "SCRIPT-LogReader.py"
    spec = importlib.util.spec_from_file_location("agf_logreader", path)
    if spec is None or spec.loader is None:
        raise SystemExit("SCRIPT-LogReader.py is missing")
    mod = importlib.util.module_from_spec(spec)
    sys.modules[spec.name] = mod
    spec.loader.exec_module(mod)
    return mod


def read_text(path: Path) -> str:
    if not path.is_file():
        return ""
    return path.read_text(encoding="utf-8").strip()


def bot_token() -> str:
    token = os.environ.get("AGF_DISCORD_BOT_TOKEN", "").strip()
    if token:
        return token
    return read_text(SUPPORT / "DISCORD-BOT-TOKEN.txt")


def channel_id() -> str:
    env = os.environ.get("AGF_DISCORD_LOGS_CHANNEL", "").strip()
    if env:
        return env
    return read_text(SUPPORT / "DISCORD-CHANNEL.txt")


def api_json(token: str, url: str) -> object:
    req = urllib.request.Request(
        url,
        headers={
            "Authorization": f"Bot {token}",
            "User-Agent": "AGF-SendLogInbox/0.0.1",
        },
    )
    with urllib.request.urlopen(req, timeout=30) as resp:
        return json.loads(resp.read().decode("utf-8"))


def download_bytes(token: str, url: str) -> bytes:
    req = urllib.request.Request(
        url,
        headers={
            "Authorization": f"Bot {token}",
            "User-Agent": "AGF-SendLogInbox/0.0.1",
        },
    )
    with urllib.request.urlopen(req, timeout=60) as resp:
        return resp.read()


def parse_meta(content: str, fallback_when: str, fallback_player: str) -> tuple[str, str, str]:
    player = fallback_player
    when = fallback_when
    note = ""
    for raw in (content or "").replace("\r\n", "\n").split("\n"):
        line = raw.strip()
        if line.lower().startswith("player:"):
            player = line.split(":", 1)[1].strip() or player
        elif line.lower().startswith("when:"):
            when = line.split(":", 1)[1].strip() or when
        elif line.lower().startswith("note:"):
            note = line.split(":", 1)[1].strip()
    return when, player, note


def discord_when(iso: str) -> str:
    if not iso:
        return ""
    try:
        dt = datetime.fromisoformat(iso.replace("Z", "+00:00")).astimezone()
        return dt.strftime("%Y-%m-%d %H:%M:%S")
    except ValueError:
        return iso.replace("T", " ")[:19]


def is_sendlog_message(msg: dict) -> bool:
    content = msg.get("content") or ""
    if "SendLog2Admin" in content:
        return True
    for att in msg.get("attachments") or []:
        name = (att.get("filename") or "").lower()
        if name.endswith(".zip"):
            return True
    return False


def fetch_messages(token: str, channel: str) -> list[dict]:
    out: list[dict] = []
    before = ""
    pages = 0
    while pages < 8:
        pages += 1
        params = {"limit": "100"}
        if before:
            params["before"] = before
        url = f"{API}/channels/{channel}/messages?{urllib.parse.urlencode(params)}"
        try:
            batch = api_json(token, url)
        except urllib.error.HTTPError as exc:
            body = exc.read().decode("utf-8", errors="replace")
            raise SystemExit(f"Discord HTTP {exc.code}: {body[:200]}") from exc
        if not isinstance(batch, list) or not batch:
            break
        out.extend(batch)
        before = batch[-1].get("id", "")
        if len(batch) < 100:
            break
    out.sort(key=lambda m: m.get("id", ""))
    return out


def read_processed() -> set[str]:
    if not PROCESSED.is_file():
        return set()
    return {line.strip() for line in PROCESSED.read_text(encoding="utf-8").splitlines() if line.strip()}


def write_processed(seen: set[str]) -> None:
    DOWNLOADS.mkdir(parents=True, exist_ok=True)
    PROCESSED.write_text("\n".join(sorted(seen)) + ("\n" if seen else ""), encoding="utf-8")


def cell(text: str) -> str:
    return (text or "").replace("\r", " ").replace("\n", " ").replace("|", "/").strip()


def parse_inbox() -> list[dict[str, str]]:
    if not INBOX_MD.is_file():
        return []
    rows: list[dict[str, str]] = []
    for line in INBOX_MD.read_text(encoding="utf-8").splitlines():
        if not line.startswith("|"):
            continue
        parts = [p.strip() for p in line.strip().strip("|").split("|")]
        if len(parts) < 7:
            continue
        if parts[0] in {"When", "---"} or parts[0].startswith("---"):
            continue
        rows.append(
            {
                "When": parts[0],
                "Player": parts[1],
                "Their note": parts[2],
                "Mod errors": parts[3],
                "Record": parts[4],
                "Status": parts[5],
                "Your note": parts[6],
            }
        )
    return rows


def record_key(row: dict[str, str]) -> str:
    rec = row.get("Record") or ""
    start = rec.rfind("(")
    end = rec.rfind(")")
    if start >= 0 and end > start:
        rec = rec[start + 1 : end]
    return Path(Path(rec).name).stem.lower()


def write_inbox(rows: list[dict[str, str]]) -> None:
    lines = [
        "# SendLog inbox",
        "",
        "Newest first. Edit **Status** and **Your note** only. `RUN-SendLogInbox.bat` pulls from Discord.",
        "",
        "| " + " | ".join(HEADERS) + " |",
        "|" + "|".join(["---"] * len(HEADERS)) + "|",
    ]
    for row in rows:
        lines.append("| " + " | ".join(cell(row.get(h, "")) for h in HEADERS) + " |")
    lines.append("")
    INBOX_MD.write_text("\n".join(lines), encoding="utf-8")


def find_log(folder: Path) -> Path | None:
    logs = [
        p
        for p in folder.rglob("*")
        if p.is_file() and p.suffix.lower() in {".log", ".txt"} and "__macosx" not in str(p).lower()
    ]
    if not logs:
        return None
    logs.sort(key=lambda p: p.stat().st_size, reverse=True)
    return logs[0]


def process_zip(lr, zip_path: Path, meta: dict[str, str]) -> dict[str, str] | None:
    work = DOWNLOADS / "_unpack" / zip_path.stem
    if work.exists():
        for old in work.rglob("*"):
            if old.is_file():
                old.unlink()
    work.mkdir(parents=True, exist_ok=True)
    try:
        with zipfile.ZipFile(zip_path) as zf:
            zf.extractall(work)
    except zipfile.BadZipFile:
        print(f"Skip bad zip: {zip_path.name}")
        return None
    log_path = find_log(work)
    if log_path is None:
        print(f"Skip, no log in {zip_path.name}")
        return None
    catalog = lr.load_knowledge()
    parsed = lr.parse_log(log_path, catalog)
    who = (meta.get("player") or "").strip()
    if who:
        parsed.who = who
        if not parsed.ingame:
            parsed.ingame = who
    dest = lr.write_record(parsed, catalog)
    lr.rebuild_index()
    when = (meta.get("when") or "").strip() or lr.nice_ts(parsed.first_ts)
    return {
        "When": when,
        "Player": who or parsed.ingame or parsed.who,
        "Their note": (meta.get("note") or "").strip(),
        "Mod errors": lr.mod_error_summary(parsed),
        "Record": f"[{dest.name}](Records/{dest.name})",
        "Status": "New",
        "Your note": "",
    }


def safe_zip_name(message_id: str, name: str) -> str:
    base = Path(name or "log.zip").name
    if not base.lower().endswith(".zip"):
        base += ".zip"
    if base.lower() == "log.zip" or not SENDLOG_NAME.match(base):
        return f"{message_id}_{base}"
    return base


def pull_discord(token: str, channel: str) -> list[tuple[Path, dict[str, str], str]]:
    DOWNLOADS.mkdir(parents=True, exist_ok=True)
    messages = fetch_messages(token, channel)
    pulled: list[tuple[Path, dict[str, str], str]] = []
    for msg in messages:
        mid = msg.get("id") or ""
        if not is_sendlog_message(msg):
            continue
        content = msg.get("content") or ""
        when, player, note = parse_meta(content, discord_when(msg.get("timestamp") or ""), "")
        for att in msg.get("attachments") or []:
            name = att.get("filename") or "log.zip"
            url = att.get("url") or att.get("proxy_url") or ""
            if not name.lower().endswith(".zip") or not url:
                continue
            dest = DOWNLOADS / safe_zip_name(mid, name)
            key = f"{mid}_{Path(name).name}".lower()
            if not dest.is_file():
                dest.write_bytes(download_bytes(token, url))
                dest.with_suffix(".json").write_text(
                    json.dumps(
                        {"when": when, "player": player or dest.stem, "note": note, "zip": dest.name},
                        ensure_ascii=False,
                    ),
                    encoding="utf-8",
                )
                print(f"Pulled {dest.name}")
            if not player and SENDLOG_NAME.match(name):
                player = name.rsplit("_", 2)[0].replace("_", " ")
            pulled.append((dest, {"when": when, "player": player or dest.stem, "note": note}, key))
    return pulled


def main() -> int:
    print("SendLog inbox (Discord)")
    token = bot_token()
    channel = channel_id()
    if not token:
        print("Missing Discord bot token.")
        print("Put it in 00_Support/SendLog2Admin/DISCORD-BOT-TOKEN.txt")
        print("or set AGF_DISCORD_BOT_TOKEN (same token as Fairy Bot).")
        print("The bot must be able to read your logs channel, with Message Content Intent on.")
        return 1
    if not channel:
        print("Missing channel id. Put it in 00_Support/SendLog2Admin/DISCORD-CHANNEL.txt")
        return 1

    try:
        found = pull_discord(token, channel)
    except SystemExit:
        raise
    except Exception as ex:
        print(f"Pull failed: {type(ex).__name__}: {str(ex)[:200]}")
        return 1
    print(f"SendLog zips found: {len(found)}")

    lr = load_logreader()
    seen = read_processed()
    existing = parse_inbox()
    have = {record_key(row) for row in existing}
    added = 0
    for zip_path, meta, stem in found:
        if stem in seen:
            continue
        row = process_zip(lr, zip_path, meta)
        if row is None:
            continue
        key = record_key(row)
        if key not in have:
            existing.insert(0, row)
            have.add(key)
            added += 1
            print(f"Filed {row['Player']}  {row['Mod errors']}")
        seen.add(stem)
    write_processed(seen)
    write_inbox(existing)
    print(f"New inbox rows: {added}")
    print(f"Inbox: {INBOX_MD}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
