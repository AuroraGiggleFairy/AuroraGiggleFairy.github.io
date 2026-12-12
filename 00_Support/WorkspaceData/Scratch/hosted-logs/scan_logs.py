import re
from collections import Counter
from pathlib import Path

root = Path(__file__).resolve().parent
files = [
    root / "current_output_log.txt",
    root / "previous_output_log_2026-11-06_1843.txt",
]
needles = re.compile(
    r"Chicken|cntChicken|Collector|Block type changed|Dropping package|"
    r"takeItem|Loot |TileEntity|LockableWorkstation|denied access|SetOwner",
    re.I,
)
skip = re.compile(
    r"Preserve attribute|DeviceId access|TelnetClient|Authenticating player|"
    r"authorization successful|Transform 'Attachments'"
)

for path in files:
    lines = path.read_text(encoding="utf-8", errors="replace").splitlines()
    print("=" * 20, path.name, "lines", len(lines))
    for line in lines[:90]:
        if "INF Version:" in line or "createWorld" in line or "GameName:" in line:
            print("HEAD", line[:220])
    print("LAST", lines[-1][:220])
    joins = [
        line
        for line in lines
        if "Teklanor" in line
        and (
            "joined the game" in line
            or "left the game" in line
            or "disconnected after" in line
            or "RequestToSpawnPlayer" in line
            or "PlayerSpawnedInWorld" in line
        )
    ]
    print("TEKLANOR", len(joins))
    for line in joins:
        print(" ", line[:200])
    hits = []
    for line in lines:
        if skip.search(line):
            continue
        if needles.search(line) and "authorization" not in line and "PlayerLogin" not in line:
            hits.append(line)
    print("INTEREST", len(hits))
    counts = Counter()
    samples = {}
    for line in hits:
        msg = re.sub(r"^\S+\s+\S+\s+", "", line)
        msg = re.sub(r"-?\d+", "#", msg)
        key = msg[:160]
        counts[key] += 1
        samples.setdefault(key, line[:240])
    for key, count in counts.most_common(40):
        print(f"  x{count} {samples[key]}")
    print()
