import csv
import json
from pathlib import Path
from urllib.request import urlopen

ROOT = Path(__file__).resolve().parents[1]
OUT_DIR = ROOT / "AGF_HelpfulNames"

ITEMS_URL = "https://ool.iota-plus.com/api/items_data"
KNOWLEDGE_URL = "https://ool.iota-plus.com/api/knowledge"


def fetch_json(url: str):
    with urlopen(url, timeout=90) as resp:
        return json.loads(resp.read().decode("utf-8"))


def safe_num(value):
    if value is None:
        return ""
    return value


def list_to_str(value):
    if isinstance(value, list):
        return ";".join(str(x) for x in value)
    return "" if value is None else str(value)


def build_itemtable(items: dict, out_path: Path) -> None:
    fields = [
        "---",
        "Name",
        "Category",
        "DLC",
        "Tier",
        "Tags",
        "Weight",
        "Durability",
        "Armor",
        "Damage",
        "ArmorPenetration",
        "ArmorType",
        "WeaponType",
        "Mod",
        "DescriptionShort",
        "DescriptionLong",
        "Icon",
        "HasCraftingRecipe",
    ]
    rows = []
    for item_id, item in items.items():
        rows.append(
            {
                "---": item_id,
                "Name": item.get("n", ""),
                "Category": item.get("c", ""),
                "DLC": item.get("dlc", ""),
                "Tier": safe_num(item.get("t")),
                "Tags": list_to_str(item.get("tg")),
                "Weight": safe_num(item.get("w")),
                "Durability": safe_num(item.get("du")),
                "Armor": safe_num(item.get("a")),
                "Damage": safe_num(item.get("d")),
                "ArmorPenetration": safe_num(item.get("ap")),
                "ArmorType": item.get("at", ""),
                "WeaponType": item.get("wt", ""),
                "Mod": item.get("m", ""),
                "DescriptionShort": item.get("ds", ""),
                "DescriptionLong": item.get("ld", ""),
                "Icon": item.get("i", ""),
                "HasCraftingRecipe": "x" if isinstance(item.get("cr"), dict) else "",
            }
        )

    rows.sort(key=lambda r: int(r["---"]) if str(r["---"]).lstrip("-").isdigit() else str(r["---"]))
    with out_path.open("w", encoding="utf-8-sig", newline="") as f:
        writer = csv.DictWriter(f, fieldnames=fields)
        writer.writeheader()
        writer.writerows(rows)


def build_recipetable(items: dict, knowledge_rows: list[dict], out_path: Path) -> None:
    # Base recipe rows from knowledge unlocks (includes recipe_id + result item_id).
    recipes = {}

    for feat in knowledge_rows:
        feat_id = feat.get("feat_id", "")
        feat_name = feat.get("name", "")
        for unlock in feat.get("unlocks") or []:
            recipe_id = str(unlock.get("recipe_id", "")).strip()
            result_id = str(unlock.get("item_id", "")).strip()
            if not recipe_id:
                continue

            item_info = items.get(result_id, {})
            rec = recipes.setdefault(
                recipe_id,
                {
                    "---": recipe_id,
                    "Result1ID": result_id,
                    "RecipeName": unlock.get("recipe_name", ""),
                    "Result1Name": unlock.get("item_name", "") or item_info.get("n", ""),
                    "DLC": item_info.get("dlc", ""),
                    "Category": unlock.get("category", "") or item_info.get("c", ""),
                    "CraftingStation": "",
                    "CraftXP": "",
                    "CraftTime": "",
                    "IngredientCount": "",
                    "Ingredients": "",
                    "Source": "knowledge",
                    "FeatIDs": set(),
                    "FeatNames": set(),
                },
            )
            rec["FeatIDs"].add(str(feat_id))
            rec["FeatNames"].add(feat_name)

    # Enrich recipes with crafting details from item.cr when available.
    for recipe_id, rec in recipes.items():
        result_id = rec["Result1ID"]
        item_info = items.get(result_id, {})
        cr = item_info.get("cr")
        if isinstance(cr, dict):
            rec["CraftingStation"] = cr.get("station", "")
            rec["CraftXP"] = safe_num(cr.get("xp"))
            rec["CraftTime"] = safe_num(cr.get("craft_time"))
            ings = cr.get("ingredients") or []
            rec["IngredientCount"] = len(ings)
            rec["Ingredients"] = "; ".join(f"{i.get('amount', '')}x {i.get('name', '')}" for i in ings)
            rec["Source"] = "knowledge+item_cr"

    fields = [
        "---",
        "Result1ID",
        "RecipeName",
        "Result1Name",
        "DLC",
        "Category",
        "CraftingStation",
        "CraftXP",
        "CraftTime",
        "IngredientCount",
        "Ingredients",
        "Source",
        "FeatIDs",
        "FeatNames",
    ]

    rows = []
    for rec in recipes.values():
        rows.append(
            {
                "---": rec["---"],
                "Result1ID": rec["Result1ID"],
                "RecipeName": rec["RecipeName"],
                "Result1Name": rec["Result1Name"],
                "DLC": rec["DLC"],
                "Category": rec["Category"],
                "CraftingStation": rec["CraftingStation"],
                "CraftXP": rec["CraftXP"],
                "CraftTime": rec["CraftTime"],
                "IngredientCount": rec["IngredientCount"],
                "Ingredients": rec["Ingredients"],
                "Source": rec["Source"],
                "FeatIDs": ";".join(sorted(rec["FeatIDs"], key=lambda x: int(x) if x.isdigit() else x)),
                "FeatNames": ";".join(sorted(rec["FeatNames"])),
            }
        )

    rows.sort(key=lambda r: int(r["---"]) if str(r["---"]).lstrip("-").isdigit() else str(r["---"]))
    with out_path.open("w", encoding="utf-8-sig", newline="") as f:
        writer = csv.DictWriter(f, fieldnames=fields)
        writer.writeheader()
        writer.writerows(rows)


def build_feattree(knowledge_rows: list[dict], out_path: Path) -> None:
    fields = [
        "---",
        "FeatName",
        "KnowledgeCategory",
        "FeatCategory",
        "Tier",
        "LevelRequirement",
        "KnowledgeCost",
        "DLC",
        "Mod",
        "RecipeCount",
        "RewardRecipe",
        "UnlockItemIDs",
        "UnlockRecipeNames",
        "UnlockItemNames",
        "Command",
    ]

    rows = []
    for feat in knowledge_rows:
        unlocks = feat.get("unlocks") or []
        recipe_ids = []
        unlock_item_ids = []
        unlock_recipe_names = []
        unlock_item_names = []

        for u in unlocks:
            rid = u.get("recipe_id")
            iid = u.get("item_id")
            if rid is not None and str(rid).strip() != "":
                recipe_ids.append(str(rid))
            if iid is not None and str(iid).strip() != "":
                unlock_item_ids.append(str(iid))
            if u.get("recipe_name"):
                unlock_recipe_names.append(str(u.get("recipe_name")))
            if u.get("item_name"):
                unlock_item_names.append(str(u.get("item_name")))

        reward_recipe = f"({','.join(recipe_ids)})" if recipe_ids else ""

        rows.append(
            {
                "---": feat.get("feat_id", ""),
                "FeatName": feat.get("name", ""),
                "KnowledgeCategory": feat.get("category", ""),
                "FeatCategory": feat.get("feat_category", ""),
                "Tier": feat.get("tier", ""),
                "LevelRequirement": feat.get("level_req", ""),
                "KnowledgeCost": feat.get("cost", ""),
                "DLC": feat.get("dlc", ""),
                "Mod": feat.get("mod", ""),
                "RecipeCount": feat.get("recipe_count", ""),
                "RewardRecipe": reward_recipe,
                "UnlockItemIDs": ";".join(unlock_item_ids),
                "UnlockRecipeNames": ";".join(unlock_recipe_names),
                "UnlockItemNames": ";".join(unlock_item_names),
                "Command": feat.get("command", ""),
            }
        )

    rows.sort(key=lambda r: int(r["---"]) if str(r["---"]).isdigit() else str(r["---"]))
    with out_path.open("w", encoding="utf-8-sig", newline="") as f:
        writer = csv.DictWriter(f, fieldnames=fields)
        writer.writeheader()
        writer.writerows(rows)


def main() -> None:
    OUT_DIR.mkdir(parents=True, exist_ok=True)

    items = fetch_json(ITEMS_URL)
    knowledge = fetch_json(KNOWLEDGE_URL)

    item_out = OUT_DIR / "OOL_Export-ItemTable_AllDLC.csv"
    recipe_out = OUT_DIR / "OOL_Export-RecipesTable_AllDLC.csv"
    feat_out = OUT_DIR / "OOL_Export-FeatTreeTable_AllDLC.csv"

    build_itemtable(items, item_out)
    build_recipetable(items, knowledge, recipe_out)
    build_feattree(knowledge, feat_out)

    print(f"ITEM_ROWS={len(items)} FILE={item_out.as_posix()}")
    print(f"FEAT_ROWS={len(knowledge)} FILE={feat_out.as_posix()}")

    # recipe count derived from knowledge unlocks unique recipe IDs
    recipe_ids = set()
    for feat in knowledge:
        for u in feat.get("unlocks") or []:
            rid = u.get("recipe_id")
            if rid is not None and str(rid).strip() != "":
                recipe_ids.add(str(rid))
    print(f"RECIPE_ROWS={len(recipe_ids)} FILE={recipe_out.as_posix()}")


if __name__ == "__main__":
    main()
