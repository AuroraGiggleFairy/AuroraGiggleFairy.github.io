import csv
import json
from pathlib import Path
from urllib.request import urlopen

API_URL = "https://ool.iota-plus.com/api/items_data"
ROOT = Path(__file__).resolve().parents[1]
OUT_DIR = ROOT / "AGF_HelpfulNames"
WORKING_ITEMTABLE = ROOT / "_WorkingData" / "Working_Export-ItemTable.csv"


def fetch_items_data() -> dict:
    with urlopen(API_URL, timeout=60) as resp:
        return json.loads(resp.read().decode("utf-8"))


def write_json(path: Path, data: dict) -> None:
    path.write_text(json.dumps(data, ensure_ascii=False, indent=2), encoding="utf-8")


def write_flat_csv(path: Path, data: dict) -> None:
    fields = [
        "ItemID",
        "n",
        "c",
        "dlc",
        "t",
        "w",
        "du",
        "a",
        "d",
        "ap",
        "at",
        "i",
        "tg",
        "wt",
        "m",
        "ds",
    ]
    with path.open("w", encoding="utf-8-sig", newline="") as f:
        writer = csv.DictWriter(f, fieldnames=fields)
        writer.writeheader()
        for item_id, item in sorted(data.items(), key=lambda kv: int(kv[0]) if kv[0].lstrip("-").isdigit() else kv[0]):
            writer.writerow(
                {
                    "ItemID": item_id,
                    "n": item.get("n", ""),
                    "c": item.get("c", ""),
                    "dlc": item.get("dlc", ""),
                    "t": item.get("t", ""),
                    "w": item.get("w", ""),
                    "du": item.get("du", ""),
                    "a": item.get("a", ""),
                    "d": item.get("d", ""),
                    "ap": item.get("ap", ""),
                    "at": item.get("at", ""),
                    "i": item.get("i", ""),
                    "tg": ";".join(item.get("tg", [])) if isinstance(item.get("tg", []), list) else item.get("tg", ""),
                    "wt": item.get("wt", ""),
                    "m": item.get("m", ""),
                    "ds": item.get("ds", ""),
                }
            )


def load_marked_items(path: Path) -> list[dict]:
    with path.open("r", encoding="utf-8-sig", newline="") as f:
        rows = list(csv.DictReader(f))
    return [r for r in rows if (r.get("C_HelpfulNames_Modified") or "").strip().lower() == "x"]


def write_marked_match_csv(path: Path, marked_rows: list[dict], ool_data: dict) -> None:
    fields = [
        "ItemTableID",
        "C_DisplayName",
        "C_NewName",
        "ItemName",
        "FoundInOol",
        "OolName",
        "OolCategory",
        "OolDlc",
        "OolTier",
        "OolTags",
    ]
    with path.open("w", encoding="utf-8-sig", newline="") as f:
        writer = csv.DictWriter(f, fieldnames=fields)
        writer.writeheader()
        for row in sorted(marked_rows, key=lambda r: int((r.get("---") or "0")) if (r.get("---") or "").isdigit() else 10**12):
            item_id = (row.get("---") or "").strip()
            ool = ool_data.get(item_id, {})
            writer.writerow(
                {
                    "ItemTableID": item_id,
                    "C_DisplayName": (row.get("C_Display Name") or "").strip(),
                    "C_NewName": (row.get("C_NewName") or "").strip(),
                    "ItemName": (row.get("Name") or "").strip(),
                    "FoundInOol": "x" if ool else "",
                    "OolName": ool.get("n", "") if ool else "",
                    "OolCategory": ool.get("c", "") if ool else "",
                    "OolDlc": ool.get("dlc", "") if ool else "",
                    "OolTier": ool.get("t", "") if ool else "",
                    "OolTags": ";".join(ool.get("tg", [])) if isinstance(ool.get("tg", []), list) else ool.get("tg", "") if ool else "",
                }
            )


def main() -> None:
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    ool = fetch_items_data()

    raw_json = OUT_DIR / "OOL_items_data.json"
    flat_csv = OUT_DIR / "OOL_items_data_flat.csv"
    marked_match_csv = OUT_DIR / "OOL_marked_helpfulnames_match.csv"

    write_json(raw_json, ool)
    write_flat_csv(flat_csv, ool)

    marked = load_marked_items(WORKING_ITEMTABLE)
    write_marked_match_csv(marked_match_csv, marked, ool)

    found = sum(1 for r in marked if (r.get("---") or "").strip() in ool)
    print(f"API_URL={API_URL}")
    print(f"OOL_ITEMS_TOTAL={len(ool)}")
    print(f"MARKED_TOTAL={len(marked)}")
    print(f"MARKED_FOUND_IN_OOL={found}")
    print(f"RAW_JSON={raw_json.as_posix()}")
    print(f"FLAT_CSV={flat_csv.as_posix()}")
    print(f"MARKED_MATCH_CSV={marked_match_csv.as_posix()}")


if __name__ == "__main__":
    main()
