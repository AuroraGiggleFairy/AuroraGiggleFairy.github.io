import argparse
import datetime as dt
import hashlib
import json
import os
import re
import shutil
import sys
import time
import urllib.error
import urllib.request
import xml.etree.ElementTree as ET
from typing import Dict, List, Optional, Tuple

sys.dont_write_bytecode = True  # never leave a __pycache__ behind

# This script and its config/plan/template files live in NexusMods/Workflow/.
# The API key and generated ManualPackets/ModDetails output stay one level up,
# directly under NexusMods/, alongside PublishHelp/.
NEXUS_WORKFLOW_DIR = os.path.dirname(os.path.abspath(__file__))
NEXUS_ROOT_DIR = os.path.dirname(NEXUS_WORKFLOW_DIR)
VS_CODE_ROOT = os.path.dirname(os.path.dirname(NEXUS_ROOT_DIR))
RELEASE_SOURCE_DIR = os.path.join(VS_CODE_ROOT, "03_ReleaseSource")
ZIP_OUTPUT_DIR = os.path.join(VS_CODE_ROOT, "04_DownloadZips")
DEFAULT_CONFIG_PATH = os.path.join(NEXUS_WORKFLOW_DIR, "nexusmods-config.json")
DEFAULT_TEMPLATE_PATH = os.path.join(NEXUS_WORKFLOW_DIR, "TEMPLATE-NexusModsConfig.json")
DEFAULT_PLAN_OUTPUT_PATH = os.path.join(NEXUS_WORKFLOW_DIR, "nexusmods-release-plan.json")
DEFAULT_UPLOAD_PLAN_OUTPUT_PATH = os.path.join(NEXUS_WORKFLOW_DIR, "nexusmods-upload-plan.json")
DEFAULT_MANUAL_PACKET_DIR = os.path.join(NEXUS_ROOT_DIR, "ManualPackets")
DEFAULT_BBCODE_OUTPUT_DIR = os.path.join(NEXUS_ROOT_DIR, "ModDetails")
DEFAULT_PRIVATE_API_KEY_PATH = os.path.join(NEXUS_ROOT_DIR, "nexus-api-key.private.txt")
PUBLISHHELP_DIR = os.path.join(NEXUS_ROOT_DIR, "PublishHelp")
AGF_COLOR_LINE = "#5F5980"
AGF_COLOR_HEADING = "#8DB580"
AGF_COLOR_HIGHLIGHT = "#DDCDFA"
AGF_DIVIDER = "[color=#5F5980]──────────────────────────────────────────────────────────────[/color]"
DEFAULT_API_KEY_ENV_VAR = "AGF_NEXUSMODS_API_KEY"
DEFAULT_APPLICATION_NAME = "AGF-NexusMods-Automation"
DEFAULT_APPLICATION_VERSION = "0.1.0"
DEFAULT_API_BASE_URL = "https://api.nexusmods.com/v3"
DEFAULT_API_V1_BASE_URL = "https://api.nexusmods.com/v1"
DEFAULT_DOWNLOAD_BASE_URL = (
    "https://github.com/AuroraGiggleFairy/AuroraGiggleFairy.github.io/raw/main/04_DownloadZips"
)
AGF_PREFIXES = ("AGF-", "zzzAGF-")

SPECIAL_MAP = {
    "1hudplus": "hudplus1main",
    "2bmcountdown": "hudplusbmcounter",
    "2purplebook": "hudpluspurplebook",
    "2removeenteringpopup": "hudplusremoveenteringpopup",
    "2visualentitytracker": "hudplusvisualentitytracker",
    "2weekday": "hudplusweekday",
    "3visualentitytrackeraddon": "visualentitytrackeraddon",
    "2showstabilityoption": "showstabilityoption",
}


def clean_key(s: str) -> str:
    s = s.lower()
    s = re.sub(r"^(?:agf-|zzzagf-|zzzzzagf-)?", "", s)
    s = re.sub(r"^(?:v3-)?", "", s)
    s = re.sub(r"^(?:server-|client-|both-|admin-|compat-|vp-|vps-|noeac-|requested-|4modders-)?", "", s)
    s = re.sub(r"^[0-9]+", "", s)
    s = s.replace("-", "").replace("_", "")
    return s


def find_matching_entry(base: str, catalog: Dict[str, object]) -> Optional[Tuple[str, Dict[str, object]]]:
    ck = clean_key(base)
    core_alias = None
    for k_alias, v_alias in SPECIAL_MAP.items():
        if k_alias in base.lower():
            core_alias = v_alias
            break

    for k, v in catalog.items():
        if not isinstance(v, dict):
            continue
        cnk = clean_key(k)
        if ck == cnk or (core_alias and core_alias == cnk):
            return k, v
    return None

# Upload polling defaults
UPLOAD_POLL_INTERVAL_SEC = 5
UPLOAD_MAX_POLL_ATTEMPTS = 30


def load_json_file(path: str) -> Dict[str, object]:
    if not os.path.isfile(path):
        return {}
    try:
        with open(path, "r", encoding="utf-8") as handle:
            data = json.load(handle)
        return data if isinstance(data, dict) else {}
    except Exception:
        return {}


def write_json_file(path: str, payload: Dict[str, object], dry_run: bool) -> None:
    if dry_run:
        print(f"[DRYRUN] Would write JSON file: {path}")
        return
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8") as handle:
        json.dump(payload, handle, indent=2, ensure_ascii=True)
        handle.write("\n")


def load_text_file(path: str) -> str:
    if not os.path.isfile(path):
        return ""
    try:
        with open(path, "r", encoding="utf-8") as handle:
            return handle.read()
    except Exception:
        return ""


def normalize_multiline_text(text: str) -> str:
    if not text:
        return ""
    normalized = text.replace("\r\n", "\n").replace("\r", "\n").strip()
    return normalized


def normalize_single_line_text(text: str) -> str:
    return re.sub(r"\s+", " ", str(text or "")).strip()


def build_nexus_sentence_list(items: List[str], conjunction: str = "and") -> str:
    cleaned = [normalize_single_line_text(item).rstrip(".") for item in items if normalize_single_line_text(item)]
    if not cleaned:
        return ""
    if len(cleaned) == 1:
        return cleaned[0]
    if len(cleaned) == 2:
        return f"{cleaned[0]} {conjunction} {cleaned[1]}"
    return f"{', '.join(cleaned[:-1])}, {conjunction} {cleaned[-1]}"


def extract_game_version_from_text(text: str) -> str:
    normalized = normalize_multiline_text(text)
    if not normalized:
        return ""
    for line in normalized.splitlines()[:20]:
        stripped = line.strip().lstrip("- ")
        match = re.match(r"7d2d\s+Version\s*:?\s*(.+?)\s*$", stripped, re.IGNORECASE)
        if match:
            return normalize_single_line_text(match.group(1))
    return ""


def extract_feature_bullets(text: str) -> List[str]:
    normalized = normalize_multiline_text(text)
    if not normalized:
        return []

    marker_match = re.search(
        r"<!--\s*FEATURES-SUMMARY START\s*-->(.*?)<!--\s*FEATURES-SUMMARY END\s*-->",
        normalized,
        flags=re.IGNORECASE | re.DOTALL,
    )
    if marker_match:
        block = marker_match.group(1)
    else:
        section_match = re.search(
            r"(?:^|\n)(?:##\s*5\.\s*Features|5\.\s*Features)\s*(.*?)(?:\n(?:##\s*6\.|6\.\s*Changelog)|\Z)",
            normalized,
            flags=re.IGNORECASE | re.DOTALL,
        )
        if not section_match:
            return []
        block = section_match.group(1)

    bullets: List[str] = []
    for line in block.splitlines():
        stripped = line.strip()
        if not stripped.startswith("-"):
            continue
        bullet = normalize_single_line_text(stripped.lstrip("- "))
        if bullet:
            bullets.append(bullet)
    return bullets


def build_feature_driven_overview(base_summary: str, feature_bullets: List[str], tested_game_version: str) -> str:
    base = normalize_single_line_text(base_summary)
    selected_features = feature_bullets[:3]
    parts: List[str] = []
    if base:
        parts.append(f"{base.rstrip('.')}.")
    if selected_features:
        feature_lines = [normalize_single_line_text(item) for item in selected_features if normalize_single_line_text(item)]
        if feature_lines:
            feature_text = " ".join(feature_lines)
            parts.append(f"Highlights include: {feature_text} See below for the full features list.")
    if tested_game_version:
        parts.append(f"Last tested on 7d2d Version {tested_game_version}.")
    return " ".join(part.strip() for part in parts if part.strip())


def parse_version_parts(version: str) -> Tuple[int, int, int]:
    numbers = [int(part) for part in re.findall(r"\d+", version)]
    while len(numbers) < 3:
        numbers.append(0)
    return numbers[0], numbers[1], numbers[2]


def compare_versions(left: str, right: str) -> int:
    left_parts = parse_version_parts(left)
    right_parts = parse_version_parts(right)
    if left_parts < right_parts:
        return -1
    if left_parts > right_parts:
        return 1
    return 0


def scan_mod_folders(root_dir: str) -> Dict[str, str]:
    results: Dict[str, str] = {}
    if not os.path.isdir(root_dir):
        return results

    for entry in sorted(os.listdir(root_dir)):
        full_path = os.path.join(root_dir, entry)
        if not os.path.isdir(full_path):
            continue
        if not entry.startswith(AGF_PREFIXES):
            continue
        results[entry] = full_path
    return results


def get_base_mod_name(name: str) -> str:
    return re.sub(r"-v\d+(?:\.\d+)*$", "", name)


def parse_modinfo(modinfo_path: str, fallback_name: str) -> Tuple[str, str, str]:
    if not os.path.isfile(modinfo_path):
        return fallback_name, "0.0.0", ""

    try:
        tree = ET.parse(modinfo_path)
        root = tree.getroot()
    except Exception:
        return fallback_name, "0.0.0", ""

    mod_name = fallback_name
    mod_version = "0.0.0"
    description = ""

    for child in root:
        tag_name = child.tag.lower()
        value = child.attrib.get("value", "").strip()
        if tag_name == "name" and value:
            mod_name = value
        elif tag_name == "version" and value:
            mod_version = value
        elif tag_name == "description" and value:
            description = value

    return mod_name, mod_version, description


def gather_release_mods() -> Dict[str, Dict[str, str]]:
    mods: Dict[str, Dict[str, str]] = {}
    for folder_name, folder_path in scan_mod_folders(RELEASE_SOURCE_DIR).items():
        modinfo_path = os.path.join(folder_path, "ModInfo.xml")
        readme_txt_path = os.path.join(folder_path, "README.txt")
        mod_name, version, description = parse_modinfo(modinfo_path, folder_name)
        base_name = get_base_mod_name(folder_name)
        mods[base_name] = {
            "base_name": base_name,
            "folder_name": folder_name,
            "folder_path": folder_path,
            "mod_name": mod_name,
            "version": version,
            "description": description,
            "readme_path": readme_txt_path if os.path.isfile(readme_txt_path) else "",
            "readable_readme_path": "",
        }
    return mods


def gather_mod_zip_paths() -> Dict[str, str]:
    results: Dict[str, str] = {}
    if not os.path.isdir(ZIP_OUTPUT_DIR):
        return results

    for entry in sorted(os.listdir(ZIP_OUTPUT_DIR)):
        if not entry.endswith(".zip"):
            continue
        zip_base = entry[:-4]
        if not zip_base.startswith(AGF_PREFIXES):
            continue
        results[zip_base] = os.path.join(ZIP_OUTPUT_DIR, entry)
    return results


def normalize_intent(raw_value: object) -> str:
    value = str(raw_value or "review").strip().lower()
    if value in {"publish", "update", "skip", "review"}:
        return value
    return "review"


def safe_int(raw_value: object) -> int:
    try:
        return int(raw_value)
    except Exception:
        return 0


def resolve_action(intent: str, nexus_mod_id: int) -> Tuple[str, List[str]]:
    notes: List[str] = []

    if intent == "skip":
        return "skip", notes
    if intent == "publish":
        if nexus_mod_id > 0:
            notes.append("Publish intent has a Nexus mod id; verify this should not be an update.")
        return "publish", notes
    if intent == "update":
        if nexus_mod_id <= 0:
            notes.append("Update intent requires a valid nexus_mod_id.")
            return "review", notes
        return "update", notes
    notes.append("Review intent or missing config entry; decide publish vs update manually.")
    return "review", notes


def create_template_config(destination_path: str, dry_run: bool) -> int:
    if os.path.exists(destination_path):
        print(f"Config already exists: {destination_path}")
        return 1
    if not os.path.isfile(DEFAULT_TEMPLATE_PATH):
        print(f"Template config missing: {DEFAULT_TEMPLATE_PATH}")
        return 1

    if dry_run:
        print(f"[DRYRUN] Would create config from template: {destination_path}")
        return 0

    os.makedirs(os.path.dirname(destination_path), exist_ok=True)
    shutil.copy2(DEFAULT_TEMPLATE_PATH, destination_path)
    print(f"Created config: {destination_path}")
    return 0


def extract_data_payload(payload: object) -> object:
    if isinstance(payload, dict) and "data" in payload:
        return payload.get("data")
    return payload


def get_api_base_url(config: Dict[str, object]) -> str:
    return str(config.get("api_base_url", DEFAULT_API_BASE_URL)).rstrip("/")


def get_api_v1_base_url(config: Dict[str, object]) -> str:
    return str(config.get("api_v1_base_url", DEFAULT_API_V1_BASE_URL)).rstrip("/")


def build_release_plan(config: Dict[str, object]) -> Dict[str, object]:
    release_mods = gather_release_mods()
    zip_paths = gather_mod_zip_paths()
    config_mods = config.get("mods", {})
    if not isinstance(config_mods, dict):
        config_mods = {}

    game_domain = str(config.get("game_domain", "7daystodie")).strip() or "7daystodie"
    download_base_url = str(config.get("default_download_base_url", DEFAULT_DOWNLOAD_BASE_URL)).rstrip("/")

    mod_entries: List[Dict[str, object]] = []
    summary = {
        "total_mods": 0,
        "publish": 0,
        "update": 0,
        "review": 0,
        "skip": 0,
        "missing_zip": 0,
        "missing_config": 0,
    }

    for base_name in sorted(release_mods.keys()):
        release_entry = release_mods[base_name]
        config_entry = config_mods.get(base_name, {})
        if not isinstance(config_entry, dict) or not config_entry:
            matched = find_matching_entry(base_name, config_mods)
            if matched:
                config_entry = matched[1]
        if not isinstance(config_entry, dict):
            config_entry = {}

        nexus_mod_id = safe_int(config_entry.get("nexus_mod_id", 0))
        # Existing Nexus pages are always treated as updates (API cannot create new mod pages).
        default_intent = "update" if nexus_mod_id > 0 else "review"
        intent = normalize_intent(config_entry.get("intent", default_intent))
        if nexus_mod_id > 0 and intent == "review":
            intent = "update"
        action, notes = resolve_action(intent, nexus_mod_id)

        zip_path = zip_paths.get(base_name, "")
        if not zip_path:
            notes = list(notes) + ["Missing individual zip artifact in 04_DownloadZips."]
            summary["missing_zip"] += 1

        if not config_entry:
            summary["missing_config"] += 1

        zip_name = os.path.basename(zip_path) if zip_path else f"{base_name}.zip"
        page_url = str(config_entry.get("page_url", "")).strip()
        summary_override = str(config_entry.get("summary_override", "")).strip()
        description_override = str(config_entry.get("description_override", "")).strip()
        brief_overview_override = str(config_entry.get("brief_overview_override", "")).strip()
        detailed_description_override = normalize_multiline_text(
            str(config_entry.get("detailed_description_override", ""))
        )
        file_description_override = normalize_multiline_text(
            str(config_entry.get("file_description_override", ""))
        )
        tested_game_version_override = normalize_single_line_text(config_entry.get("tested_game_version_override", ""))
        update_group_id = str(config_entry.get("update_group_id", "")).strip()
        update_group_name = str(config_entry.get("update_group_name", "")).strip()
        file_category = str(config_entry.get("file_category", "main")).strip().lower() or "main"
        legacy_latest_file_id = safe_int(config_entry.get("legacy_latest_file_id", 0))
        legacy_name_hint = str(config_entry.get("legacy_name_hint", "")).strip()
        markdown_readme_body = normalize_multiline_text(str(load_text_file(str(release_entry.get("readme_path", "")))))
        readable_readme_body = normalize_multiline_text(str(load_text_file(str(release_entry.get("readable_readme_path", "")))))
        feature_bullets = extract_feature_bullets(markdown_readme_body or readable_readme_body)
        tested_game_version = (
            tested_game_version_override
            or extract_game_version_from_text(readable_readme_body)
            or extract_game_version_from_text(markdown_readme_body)
        )
        base_summary = summary_override or description_override or release_entry["description"]
        generated_overview = build_feature_driven_overview(base_summary, feature_bullets, tested_game_version)
        brief_overview = brief_overview_override or generated_overview or base_summary
        detailed_description = detailed_description_override or readable_readme_body or markdown_readme_body or description_override or release_entry["description"]
        publishhelp = parse_publishhelp_details(base_name)
        publishhelp_file_name = str(publishhelp.get("file_name", "")).strip()
        publishhelp_file_description = normalize_multiline_text(
            str(publishhelp.get("file_description", "")).strip()
        )
        # Prefer PublishHelp Details.md "File Details" description (includes Mod Type).
        file_description = file_description_override or publishhelp_file_description or (
            f"{normalize_single_line_text(release_entry['description']).rstrip('.')}. Last tested on 7d2d Version {tested_game_version}."
            if tested_game_version and normalize_single_line_text(release_entry["description"])
            else description_override or release_entry["description"]
        )

        entry = {
            "mod_name": base_name,
            "folder_name": release_entry["folder_name"],
            "folder_path": release_entry["folder_path"],
            "version": release_entry["version"],
            "zip_name": zip_name,
            "zip_path": zip_path,
            "download_url": f"{download_base_url}/{zip_name}",
            "readme_path": release_entry["readme_path"],
            "readable_readme_path": release_entry["readable_readme_path"],
            "description": file_description,
            "summary": brief_overview,
            "brief_overview": brief_overview,
            "detailed_description": detailed_description,
            "file_description": file_description,
            "publishhelp_file_name": publishhelp_file_name,
            "publishhelp_details_path": str(publishhelp.get("path", "")),
            "tested_game_version": tested_game_version,
            "intent": intent,
            "action": action,
            "nexus_mod_id": nexus_mod_id,
            "page_url": page_url,
            "game_domain": game_domain,
            "update_group_id": update_group_id,
            "update_group_name": update_group_name,
            "file_category": file_category,
            "legacy_latest_file_id": legacy_latest_file_id,
            "legacy_name_hint": legacy_name_hint,
            "notes": notes,
        }
        mod_entries.append(entry)
        summary["total_mods"] += 1
        summary[action] += 1

    return {
        "generated_at": dt.datetime.now().strftime("%Y-%m-%d %H:%M:%S"),
        "game_domain": game_domain,
        "config_path": os.path.abspath(DEFAULT_CONFIG_PATH),
        "summary": summary,
        "mods": mod_entries,
    }


def print_plan_summary(plan: Dict[str, object], only: str) -> None:
    summary = plan.get("summary", {})
    print("=== NEXUS PLAN SUMMARY ===")
    print(f"Generated: {plan.get('generated_at', '')}")
    print(f"Total mods: {summary.get('total_mods', 0)}")
    print(f"Publish: {summary.get('publish', 0)}")
    print(f"Update: {summary.get('update', 0)}")
    print(f"Review: {summary.get('review', 0)}")
    print(f"Skip: {summary.get('skip', 0)}")
    print(f"Missing zip: {summary.get('missing_zip', 0)}")
    print(f"Missing config: {summary.get('missing_config', 0)}")
    print()

    mods = plan.get("mods", [])
    if not isinstance(mods, list):
        return

    print("=== NEXUS TARGETS ===")
    for entry in mods:
        if not isinstance(entry, dict):
            continue
        action = str(entry.get("action", "review"))
        if only != "all" and action != only:
            continue
        mod_name = str(entry.get("mod_name", ""))
        version = str(entry.get("version", "0.0.0"))
        nexus_mod_id = safe_int(entry.get("nexus_mod_id", 0))
        update_group_id = str(entry.get("update_group_id", "")).strip()
        suffix_parts: List[str] = []
        if nexus_mod_id > 0:
            suffix_parts.append(f"mod_id={nexus_mod_id}")
        if update_group_id:
            suffix_parts.append(f"group_id={update_group_id}")
        suffix = f" | {' | '.join(suffix_parts)}" if suffix_parts else ""
        print(f"[{action.upper()}] {mod_name} v{version}{suffix}")
        notes = entry.get("notes", [])
        if isinstance(notes, list):
            for note in notes:
                print(f"  - {note}")


def build_request_headers(config: Dict[str, object], api_key: str) -> Dict[str, str]:
    application_name = str(config.get("application_name", DEFAULT_APPLICATION_NAME)).strip()
    application_version = str(config.get("application_version", DEFAULT_APPLICATION_VERSION)).strip()
    return {
        "accept": "application/json",
        "apikey": api_key,
        "Application-Name": application_name or DEFAULT_APPLICATION_NAME,
        "Application-Version": application_version or DEFAULT_APPLICATION_VERSION,
        "User-Agent": f"{application_name or DEFAULT_APPLICATION_NAME}/{application_version or DEFAULT_APPLICATION_VERSION}",
    }


def request_json(url: str, headers: Dict[str, str], method: str = "GET", body: Optional[Dict[str, object]] = None) -> object:
    payload = None if body is None else json.dumps(body).encode("utf-8")
    request_headers = dict(headers)
    if payload is not None:
        request_headers["content-type"] = "application/json"
    request = urllib.request.Request(url, headers=request_headers, method=method, data=payload)
    with urllib.request.urlopen(request, timeout=60) as response:
        response_bytes = response.read()
    if not response_bytes:
        return {}
    return json.loads(response_bytes.decode("utf-8"))


def request_binary(url: str, headers: Dict[str, str], method: str = "PUT", data: Optional[bytes] = None) -> Tuple[int, bytes]:
    """Make a binary request and return (status_code, response_body)."""
    request_headers = dict(headers)
    request = urllib.request.Request(url, headers=request_headers, method=method, data=data)
    with urllib.request.urlopen(request, timeout=120) as response:
        return response.getcode(), response.read()


def fetch_nexus_mod_info(
    api_base_url: str,
    api_v1_base_url: str,
    game_domain: str,
    nexus_mod_id: int,
    headers: Dict[str, str],
) -> Dict[str, object]:
    url = f"{api_base_url}/games/{game_domain}/mods/{nexus_mod_id}"
    try:
        payload = request_json(url, headers)
        data = extract_data_payload(payload)
        return data if isinstance(data, dict) else {}
    except urllib.error.HTTPError as ex:
        if ex.code != 404:
            raise

    legacy_url = f"{api_v1_base_url}/games/{game_domain}/mods/{nexus_mod_id}.json"
    payload = request_json(legacy_url, headers)
    return payload if isinstance(payload, dict) else {}


def fetch_mod_update_groups(api_base_url: str, mod_id: str, headers: Dict[str, str]) -> List[Dict[str, object]]:
    url = f"{api_base_url}/mods/{mod_id}/files"
    try:
        payload = request_json(url, headers)
        data = extract_data_payload(payload)
        if isinstance(data, dict):
            mod_files = data.get("mod_files", [])
            if isinstance(mod_files, list):
                groups: List[Dict[str, object]] = []
                for mod_file in mod_files:
                    if not isinstance(mod_file, dict):
                        continue
                    groups.append(
                        {
                            "id": str(mod_file.get("id", "")).strip(),
                            "name": str(mod_file.get("name", "")).strip(),
                            "is_active": bool(mod_file.get("is_active", False)),
                            "versions_count": safe_int(mod_file.get("versions_count", 0)),
                            "source": "mod-files",
                        }
                    )
                return groups
    except urllib.error.HTTPError as ex:
        # New API first. Fall back only when the newer route is unavailable.
        if ex.code != 404:
            raise

    legacy_url = f"{api_base_url}/mods/{mod_id}/file-update-groups"
    payload = request_json(legacy_url, headers)
    data = extract_data_payload(payload)
    if not isinstance(data, dict):
        return []
    groups = data.get("groups", [])
    if not isinstance(groups, list):
        return []
    return [group for group in groups if isinstance(group, dict)]


def fetch_group_versions(api_base_url: str, group_id: str, headers: Dict[str, str]) -> List[Dict[str, object]]:
    url = f"{api_base_url}/mod-files/{group_id}/versions"
    try:
        payload = request_json(url, headers)
        data = extract_data_payload(payload)
        if isinstance(data, dict):
            versions = data.get("versions", [])
            if isinstance(versions, list):
                return [version for version in versions if isinstance(version, dict)]
    except urllib.error.HTTPError as ex:
        # New API first. Fall back only when the newer route is unavailable.
        if ex.code != 404:
            raise

    legacy_url = f"{api_base_url}/file-update-groups/{group_id}/versions"
    payload = request_json(legacy_url, headers)
    data = extract_data_payload(payload)
    if not isinstance(data, dict):
        return []
    versions = data.get("versions", [])
    if not isinstance(versions, list):
        return []
    return [version for version in versions if isinstance(version, dict)]


def select_latest_group_version(versions: List[Dict[str, object]]) -> Optional[Dict[str, object]]:
    """Select the newest usable mod-file version returned by Nexus."""
    usable = [version for version in versions if str(version.get("version", "")).strip()]
    if not usable:
        return None
    return max(
        usable,
        key=lambda version: (
            parse_version_parts(str(version.get("version", "0.0.0"))),
            str(version.get("uploaded_at", "")),
            safe_int(version.get("position", 0)),
        ),
    )


def fetch_legacy_mod_files(
    api_v1_base_url: str,
    game_domain: str,
    nexus_mod_id: int,
    headers: Dict[str, str],
) -> Dict[str, object]:
    url = f"{api_v1_base_url}/games/{game_domain}/mods/{nexus_mod_id}/files.json"
    payload = request_json(url, headers)
    return payload if isinstance(payload, dict) else {}


def build_mod_keywords(mod_name: str) -> List[str]:
    lowered = mod_name.lower()
    lowered = lowered.replace("zzzagf-", "").replace("agf-", "")
    parts = [part for part in re.split(r"[^a-z0-9]+", lowered) if part]
    keywords: List[str] = []
    for part in parts:
        if part not in keywords:
            keywords.append(part)
        if part.endswith("main") and "main" not in keywords:
            keywords.append("main")
    return keywords


def summarize_legacy_file_chains(legacy_payload: Dict[str, object], mod_name: str) -> List[Dict[str, object]]:
    files = legacy_payload.get("files", [])
    file_updates = legacy_payload.get("file_updates", [])
    if not isinstance(files, list) or not isinstance(file_updates, list):
        return []

    file_by_id: Dict[int, Dict[str, object]] = {}
    next_by_old: Dict[int, int] = {}
    new_ids: set[int] = set()
    old_ids: set[int] = set()

    for file_entry in files:
        if not isinstance(file_entry, dict):
            continue
        file_id = safe_int(file_entry.get("file_id", 0))
        if file_id > 0:
            file_by_id[file_id] = file_entry

    for edge in file_updates:
        if not isinstance(edge, dict):
            continue
        old_file_id = safe_int(edge.get("old_file_id", 0))
        new_file_id = safe_int(edge.get("new_file_id", 0))
        if old_file_id > 0 and new_file_id > 0:
            next_by_old[old_file_id] = new_file_id
            old_ids.add(old_file_id)
            new_ids.add(new_file_id)

    roots: List[int] = sorted(old_ids - new_ids)
    singleton_ids = sorted(set(file_by_id.keys()) - old_ids - new_ids)
    keywords = build_mod_keywords(mod_name)
    visited: set[int] = set()
    chain_summaries: List[Dict[str, object]] = []

    def summarize_chain(file_ids: List[int]) -> Dict[str, object]:
        latest_id = file_ids[-1]
        latest_file = file_by_id.get(latest_id, {})
        chain_text = " ".join(
            f"{file_by_id.get(file_id, {}).get('name', '')} {file_by_id.get(file_id, {}).get('file_name', '')}"
            for file_id in file_ids
        ).lower()
        keyword_score = sum(1 for keyword in keywords if keyword and keyword in chain_text)
        return {
            "latest_file_id": latest_id,
            "latest_name": str(latest_file.get("name", "")).strip(),
            "latest_file_name": str(latest_file.get("file_name", "")).strip(),
            "latest_version": str(latest_file.get("version", "")).strip(),
            "latest_mod_version": str(latest_file.get("mod_version", "")).strip(),
            "latest_uploaded_timestamp": safe_int(latest_file.get("uploaded_timestamp", 0)),
            "latest_uploaded_time": str(latest_file.get("uploaded_time", "")).strip(),
            "is_primary": bool(latest_file.get("is_primary", False)),
            "category_name": str(latest_file.get("category_name", "")).strip(),
            "chain_length": len(file_ids),
            "file_ids": file_ids,
            "keyword_score": keyword_score,
        }

    for root_id in roots:
        chain_ids: List[int] = []
        current = root_id
        while current and current not in visited:
            visited.add(current)
            chain_ids.append(current)
            current = next_by_old.get(current, 0)
        if chain_ids:
            chain_summaries.append(summarize_chain(chain_ids))

    for single_id in singleton_ids:
        if single_id in visited:
            continue
        visited.add(single_id)
        chain_summaries.append(summarize_chain([single_id]))

    chain_summaries.sort(
        key=lambda item: (
            item.get("keyword_score", 0),
            1 if item.get("is_primary", False) else 0,
            item.get("latest_uploaded_timestamp", 0),
        ),
        reverse=True,
    )
    return chain_summaries


def select_legacy_chain_candidate(
    candidates: List[Dict[str, object]],
    preferred_latest_file_id: int = 0,
    preferred_name_hint: str = "",
) -> Optional[Dict[str, object]]:
    if not candidates:
        return None

    if preferred_latest_file_id > 0:
        for candidate in candidates:
            candidate_file_ids = candidate.get("file_ids", [])
            if isinstance(candidate_file_ids, list) and preferred_latest_file_id in candidate_file_ids:
                return candidate

    hint = preferred_name_hint.strip().lower()
    if hint:
        for candidate in candidates:
            latest_name = str(candidate.get("latest_name", "")).strip().lower()
            latest_file_name = str(candidate.get("latest_file_name", "")).strip().lower()
            if hint in latest_name or hint in latest_file_name:
                return candidate

    best = candidates[0]
    if safe_int(best.get("keyword_score", 0)) <= 0 and len(candidates) > 1:
        return None
    return best


def print_legacy_chain_candidates(mod_name: str, candidates: List[Dict[str, object]]) -> None:
    print(f"  Legacy file-chain candidates for {mod_name}:")
    for candidate in candidates[:5]:
        latest_file_id = safe_int(candidate.get("latest_file_id", 0))
        latest_name = str(candidate.get("latest_name", "")).strip() or "<unnamed>"
        latest_version = str(candidate.get("latest_mod_version", "")).strip() or str(candidate.get("latest_version", "")).strip()
        chain_length = safe_int(candidate.get("chain_length", 0))
        keyword_score = safe_int(candidate.get("keyword_score", 0))
        primary_note = " primary" if bool(candidate.get("is_primary", False)) else ""
        print(
            f"    - file_id={latest_file_id} | v{latest_version} | {latest_name} | "
            f"chain={chain_length} | score={keyword_score}{primary_note}"
        )


def get_env_api_key(config: Dict[str, object]) -> Tuple[str, str]:
    env_var_name = str(config.get("api_key_env_var", DEFAULT_API_KEY_ENV_VAR)).strip() or DEFAULT_API_KEY_ENV_VAR
    api_key = os.getenv(env_var_name, "").strip()
    if api_key:
        return env_var_name, api_key
    try:
        with open(DEFAULT_PRIVATE_API_KEY_PATH, "r", encoding="utf-8") as handle:
            api_key = handle.read().strip()
    except OSError:
        api_key = ""
    return env_var_name, api_key


def build_group_line(group: Dict[str, object]) -> str:
    group_id = str(group.get("id", "")).strip()
    group_name = str(group.get("name", "")).strip() or "<unnamed>"
    is_active = bool(group.get("is_active", False))
    versions_count = safe_int(group.get("versions_count", 0))
    active_suffix = " active" if is_active else ""
    return f"{group_name} | id={group_id} | versions={versions_count}{active_suffix}"


def resolve_live_state_for_entry(entry: Dict[str, object], config: Dict[str, object], headers: Dict[str, str]) -> Dict[str, object]:
    api_base_url = get_api_base_url(config)
    api_v1_base_url = get_api_v1_base_url(config)
    mod_name = str(entry.get("mod_name", ""))
    game_domain = str(entry.get("game_domain", "7daystodie"))
    nexus_mod_id = safe_int(entry.get("nexus_mod_id", 0))
    configured_group_id = str(entry.get("update_group_id", "")).strip()
    legacy_latest_file_id = safe_int(entry.get("legacy_latest_file_id", 0))
    legacy_name_hint = str(entry.get("legacy_name_hint", "")).strip()

    payload = fetch_nexus_mod_info(api_base_url, api_v1_base_url, game_domain, nexus_mod_id, headers)
    live_version = str(payload.get("version", "0.0.0"))
    live_mod_id = str(payload.get("id", payload.get("mod_id", ""))).strip()
    update_groups: List[Dict[str, object]] = []
    update_groups_error = ""
    legacy_candidates: List[Dict[str, object]] = []
    selected_legacy_chain: Optional[Dict[str, object]] = None
    selected_group_version: Optional[Dict[str, object]] = None

    if live_mod_id:
        try:
            update_groups = fetch_mod_update_groups(api_base_url, live_mod_id, headers)
        except urllib.error.HTTPError as group_ex:
            update_groups_error = f"HTTP {group_ex.code}"
            if group_ex.code == 403:
                raise

    group_id = configured_group_id
    if not group_id and update_groups:
        active_group = next((group for group in update_groups if bool(group.get("is_active", False))), update_groups[0])
        group_id = str(active_group.get("id", "")).strip()
    if group_id:
        group_versions = fetch_group_versions(api_base_url, group_id, headers)
        selected_group_version = select_latest_group_version(group_versions)
        if selected_group_version:
            live_version = str(selected_group_version.get("version", "")).strip() or live_version

    if not selected_group_version and not update_groups:
        legacy_payload = fetch_legacy_mod_files(api_v1_base_url, game_domain, nexus_mod_id, headers)
        legacy_candidates = summarize_legacy_file_chains(legacy_payload, mod_name)
        selected_legacy_chain = select_legacy_chain_candidate(
            legacy_candidates,
            preferred_latest_file_id=legacy_latest_file_id,
            preferred_name_hint=legacy_name_hint,
        )
        if selected_legacy_chain:
            live_version = (
                str(selected_legacy_chain.get("latest_mod_version", "")).strip()
                or str(selected_legacy_chain.get("latest_version", "")).strip()
                or live_version
            )

    return {
        "mod_id": live_mod_id,
        "mod_name": str(payload.get("name", "")).strip(),
        "version": live_version,
        "page_version": str(payload.get("version", "")).strip(),
        "page_summary": str(payload.get("summary", "")).strip(),
        "update_groups": update_groups,
        "update_groups_error": update_groups_error,
        "selected_group_version": selected_group_version,
        "legacy_chain_candidates": legacy_candidates,
        "selected_legacy_chain": selected_legacy_chain,
    }


def parse_publishhelp_details(mod_name: str) -> Dict[str, object]:
    """Read file name/description/changelog from PublishHelp/{mod}.md."""
    details_path = os.path.join(PUBLISHHELP_DIR, f"{mod_name}.md")
    result: Dict[str, object] = {
        "path": details_path,
        "file_name": "",
        "file_version": "",
        "file_description": "",
        "changelog_blocks": [],
    }
    if not mod_name or not os.path.isfile(details_path):
        return result

    text = load_text_file(details_path)
    if not text:
        return result

    file_section_match = re.search(
        r"(?ms)^##\s*2\)\s*File Details\s*\n(.*?)(?=^##\s*\d|\Z)",
        text,
    )
    if file_section_match:
        text_blocks = re.findall(r"```text\s*\n(.*?)```", file_section_match.group(1), re.DOTALL)
        if len(text_blocks) >= 1:
            result["file_name"] = normalize_single_line_text(text_blocks[0])
        if len(text_blocks) >= 2:
            result["file_version"] = normalize_single_line_text(text_blocks[1])
        if len(text_blocks) >= 3:
            result["file_description"] = normalize_multiline_text(text_blocks[2].strip())

    changelog_section_match = re.search(
        r"(?ms)^##\s*3\)\s*Changelog\s*\n(.*?)(?=^##\s*\d|\Z)",
        text,
    )
    changelog_blocks: List[Tuple[str, List[str]]] = []
    if changelog_section_match:
        for match in re.finditer(
            r"(?ms)^###\s*v(\d+(?:\.\d+)+)\s*\n```text\s*\n(.*?)```",
            changelog_section_match.group(1),
        ):
            version = match.group(1).strip()
            bullets = [
                normalize_single_line_text(line)
                for line in match.group(2).splitlines()
                if normalize_single_line_text(line)
            ]
            if version and bullets:
                changelog_blocks.append((version, bullets))
    result["changelog_blocks"] = changelog_blocks
    return result


def extract_changelog_blocks(readme_path: str) -> List[Tuple[str, List[str]]]:
    text = load_text_file(readme_path)
    if not text:
        return []

    start_marker = "<!-- CHANGELOG START -->"
    if start_marker in text:
        text = text.split(start_marker, 1)[1]

    lines = text.splitlines()
    blocks: List[Tuple[str, List[str]]] = []
    current_version = ""
    current_lines: List[str] = []

    for raw_line in lines:
        line = raw_line.rstrip()
        version_match = re.match(r"^v(\d+(?:\.\d+)+)\s*$", line.strip(), re.IGNORECASE)
        if version_match:
            if current_version:
                blocks.append((current_version, current_lines))
            current_version = version_match.group(1)
            current_lines = []
            continue
        if current_version:
            current_lines.append(line)

    if current_version:
        blocks.append((current_version, current_lines))
    return blocks


def bullets_from_readme_changelog_lines(lines: List[str]) -> List[str]:
    """Turn README changelog lines into full bullets, joining wrapped continuations."""
    bullets: List[str] = []
    current = ""
    for line in lines:
        stripped = line.strip()
        if not stripped or re.match(r"^-{2,}$", stripped):
            if current:
                bullets.append(normalize_single_line_text(current))
                current = ""
            continue
        if stripped.startswith("- "):
            if current:
                bullets.append(normalize_single_line_text(current))
            current = stripped[2:]
            continue
        if current:
            # Wrapped continuation (e.g. "performance." on the next indented line).
            current = f"{current} {stripped}"
    if current:
        bullets.append(normalize_single_line_text(current))
    return bullets


def filter_changelog_delta(
    blocks: List[Tuple[str, List[str]]],
    from_version: str,
    to_version: str,
    *,
    lines_are_bullets: bool = False,
) -> List[Dict[str, object]]:
    """Keep changelog versions strictly after from_version up through to_version."""
    delta: List[Dict[str, object]] = []
    for version, lines in blocks:
        if compare_versions(version, from_version) <= 0:
            continue
        if compare_versions(version, to_version) > 0:
            continue
        if lines_are_bullets:
            bullets = [normalize_single_line_text(item) for item in lines if normalize_single_line_text(item)]
        else:
            bullets = bullets_from_readme_changelog_lines(lines)
        if bullets:
            delta.append({"version": version, "bullets": bullets})
    return delta


def build_changelog_delta(readme_path: str, from_version: str, to_version: str) -> List[Dict[str, object]]:
    blocks = extract_changelog_blocks(readme_path)
    return filter_changelog_delta(blocks, from_version, to_version, lines_are_bullets=False)


def build_changelog_delta_for_mod(
    mod_name: str,
    readme_path: str,
    from_version: str,
    to_version: str,
) -> List[Dict[str, object]]:
    """Prefer PublishHelp Details.md changelog (already unwrapped), else README."""
    publishhelp = parse_publishhelp_details(mod_name)
    help_blocks = publishhelp.get("changelog_blocks", [])
    if isinstance(help_blocks, list) and help_blocks:
        typed_blocks: List[Tuple[str, List[str]]] = []
        for item in help_blocks:
            if not isinstance(item, tuple) or len(item) != 2:
                continue
            version, bullets = item
            if isinstance(bullets, list):
                typed_blocks.append((str(version), [str(b) for b in bullets]))
        delta = filter_changelog_delta(typed_blocks, from_version, to_version, lines_are_bullets=True)
        if delta:
            return delta
    return build_changelog_delta(readme_path, from_version, to_version)


def build_file_changelog_summary(changelog_delta: List[Dict[str, object]]) -> str:
    if not changelog_delta:
        return ""

    lines: List[str] = []
    for block in changelog_delta:
        version = str(block.get("version", "")).strip()
        bullets = block.get("bullets", [])
        if version:
            lines.append(f"v{version}")
        if isinstance(bullets, list):
            for bullet in bullets:
                bullet_text = str(bullet).strip()
                if bullet_text:
                    lines.append(bullet_text)
        lines.append("")
    return "\n".join(lines).strip()


def sanitize_filename(value: str) -> str:
    cleaned = re.sub(r"[^A-Za-z0-9._-]+", "_", value or "")
    cleaned = cleaned.strip("._")
    return cleaned or "mod"


def build_manual_packet_markdown(target: Dict[str, object]) -> str:
    mod_name = str(target.get("mod_name", "")).strip() or "Unknown Mod"
    page_url = str(target.get("page_url", "")).strip() or "(not set)"
    local_version = str(target.get("local_version", "")).strip() or "0.0.0"
    live_version = str(target.get("live_version", "")).strip() or "unknown"
    live_file_name = str(target.get("live_latest_file_name", "")).strip() or "(unknown)"
    live_file_id = safe_int(target.get("live_latest_file_id", 0))
    tested_game_version = str(target.get("tested_game_version", "")).strip() or "(not detected)"
    file_category = str(target.get("file_category", "main")).strip() or "main"
    zip_name = str(target.get("zip_name", "")).strip() or "(missing)"
    zip_path = str(target.get("zip_path", "")).strip() or "(missing)"

    short_description = normalize_single_line_text(str(target.get("summary", "")).strip())
    if not short_description:
        short_description = "(empty - fill manually)"

    full_description = normalize_multiline_text(str(target.get("detailed_description", "")).strip())
    if not full_description:
        full_description = "(empty - fill manually)"

    file_notes = normalize_multiline_text(str(target.get("file_description", "")).strip())
    if not file_notes:
        file_notes = "(empty - fill manually)"

    changelog_summary = normalize_multiline_text(str(target.get("file_changelog_summary", "")).strip())
    if not changelog_summary:
        changelog_summary = "(no delta detected)"

    return f"""# Nexus Manual Update Packet - {mod_name}

Generated: {dt.datetime.now().strftime('%Y-%m-%d %H:%M:%S')}

## 1) General
- Mod name: {mod_name}
- Nexus page: {page_url}
- Local version: {local_version}
- Live version: {live_version}
- Live latest file: {live_file_name}
- Live latest file id: {live_file_id or '(unknown)'}
- Tested game version: {tested_game_version}
- File category: {file_category}
- Zip name: {zip_name}
- Zip path: {zip_path}

## 2) Short Description (copy/paste)
UI note: Nexus currently shows a 350 character limit in the short description editor.

Length: {len(short_description)} / 350

```text
{short_description}
```

## 3) Full Description (copy/paste)
UI note: Nexus full description editor is rich text.

```text
{full_description}
```

## 4) File Notes / File Description (copy/paste)
UI note: File description field currently shows a 255 character limit in file edit modal.

Length: {len(file_notes)} / 255

```text
{file_notes}
```

## 5) Changelog Delta (copy/paste)

```text
{changelog_summary}
```

## 6) Manual Checklist
- [ ] General section verified (name/category/version)
- [ ] Short description updated
- [ ] Full description updated
- [ ] File details updated (display name/version/category)
- [ ] File notes updated
- [ ] Changelog/notes updated for this release
- [ ] Media (thumbnail/gallery) reviewed and updated manually if needed
"""


def generate_manual_packets(upload_plan: Dict[str, object], output_dir: str, dry_run: bool) -> int:
    targets = upload_plan.get("prepared_targets", [])
    if not isinstance(targets, list):
        return 1

    if not targets:
        print("No prepared targets available; manual packets were not generated.")
        return 0

    if dry_run:
        print(f"[DRYRUN] Would generate {len(targets)} Nexus manual packet files in: {output_dir}")
        return 0

    os.makedirs(output_dir, exist_ok=True)
    written = 0
    for target in targets:
        if not isinstance(target, dict):
            continue
        mod_name = str(target.get("mod_name", "")).strip() or "mod"
        local_version = str(target.get("local_version", "0.0.0")).strip() or "0.0.0"
        filename = f"{sanitize_filename(mod_name)}-v{sanitize_filename(local_version)}-NexusManualPacket.md"
        packet_path = os.path.join(output_dir, filename)
        packet_text = build_manual_packet_markdown(target)
        with open(packet_path, "w", encoding="utf-8") as handle:
            handle.write(packet_text)
            if not packet_text.endswith("\n"):
                handle.write("\n")
        written += 1

    print(f"Generated {written} Nexus manual packet files in: {output_dir}")
    return 0


def discover_live_update_groups(plan: Dict[str, object], config: Dict[str, object], only_updates: bool) -> int:
    env_var_name, api_key = get_env_api_key(config)
    if not api_key:
        print(f"Missing Nexus API key. Set environment variable {env_var_name}.")
        return 1

    headers = build_request_headers(config, api_key)
    api_base_url = get_api_base_url(config)
    api_v1_base_url = get_api_v1_base_url(config)
    mods = plan.get("mods", [])
    if not isinstance(mods, list):
        return 1

    print("=== NEXUS UPDATE GROUP DISCOVERY ===")
    failures = 0
    for entry in mods:
        if not isinstance(entry, dict):
            continue
        if only_updates and str(entry.get("action", "")) != "update":
            continue

        nexus_mod_id = safe_int(entry.get("nexus_mod_id", 0))
        if nexus_mod_id <= 0:
            continue

        mod_name = str(entry.get("mod_name", ""))
        game_domain = str(entry.get("game_domain", "7daystodie"))
        legacy_latest_file_id = safe_int(entry.get("legacy_latest_file_id", 0))
        legacy_name_hint = str(entry.get("legacy_name_hint", "")).strip()
        try:
            mod_payload = fetch_nexus_mod_info(api_base_url, api_v1_base_url, game_domain, nexus_mod_id, headers)
            live_mod_id = str(mod_payload.get("id", "")).strip()
            live_mod_name = str(mod_payload.get("name", "")).strip()
            groups: List[Dict[str, object]] = []
            legacy_candidates: List[Dict[str, object]] = []
            selected_legacy_chain: Optional[Dict[str, object]] = None
            update_groups_error = ""

            if live_mod_id:
                try:
                    groups = fetch_mod_update_groups(api_base_url, live_mod_id, headers)
                except urllib.error.HTTPError as group_ex:
                    update_groups_error = f"HTTP {group_ex.code}"
                    if group_ex.code == 403:
                        raise

            if not groups:
                legacy_payload = fetch_legacy_mod_files(api_v1_base_url, game_domain, nexus_mod_id, headers)
                legacy_candidates = summarize_legacy_file_chains(legacy_payload, mod_name)
                selected_legacy_chain = select_legacy_chain_candidate(
                    legacy_candidates,
                    preferred_latest_file_id=legacy_latest_file_id,
                    preferred_name_hint=legacy_name_hint,
                )

            entry["live"] = {
                "mod_id": live_mod_id,
                "mod_name": live_mod_name,
                "update_groups": groups,
                "update_groups_error": update_groups_error,
                "legacy_chain_candidates": legacy_candidates,
                "selected_legacy_chain": selected_legacy_chain,
            }

            if groups:
                print(f"[{mod_name}] nexus_mod_id={nexus_mod_id} | live_id={live_mod_id or 'unknown'} | groups={len(groups)}")
                for group in groups:
                    print(f"  - {build_group_line(group)}")
            else:
                print(
                    f"[{mod_name}] nexus_mod_id={nexus_mod_id} | live_id={live_mod_id or 'unknown'} | "
                    f"groups unavailable ({update_groups_error or 'no groups'})"
                )
                print_legacy_chain_candidates(mod_name, legacy_candidates)
        except urllib.error.HTTPError as ex:
            failures += 1
            print(f"[HTTP {ex.code}] {mod_name}: could not discover update groups")
        except urllib.error.URLError as ex:
            failures += 1
            print(f"[NETWORK ERROR] {mod_name}: {ex}")
        except Exception as ex:
            failures += 1
            print(f"[ERROR] {mod_name}: {ex}")

    return 0 if failures == 0 else 1


def run_live_check(plan: Dict[str, object], config: Dict[str, object]) -> int:
    env_var_name, api_key = get_env_api_key(config)
    if not api_key:
        print(f"Missing Nexus API key. Set environment variable {env_var_name}.")
        return 1

    headers = build_request_headers(config, api_key)
    api_base_url = get_api_base_url(config)
    api_v1_base_url = get_api_v1_base_url(config)
    mods = plan.get("mods", [])
    if not isinstance(mods, list):
        return 1

    print("=== NEXUS LIVE CHECK ===")
    failures = 0
    for entry in mods:
        if not isinstance(entry, dict):
            continue
        if str(entry.get("action", "")) != "update":
            continue

        mod_name = str(entry.get("mod_name", ""))
        nexus_mod_id = safe_int(entry.get("nexus_mod_id", 0))
        local_version = str(entry.get("version", "0.0.0"))
        configured_group_id = str(entry.get("update_group_id", "")).strip()

        try:
            live = resolve_live_state_for_entry(entry, config, headers)
            live_version = str(live.get("version", "0.0.0"))
            live_mod_id = str(live.get("mod_id", "")).strip()
            update_groups = live.get("update_groups", [])
            if not isinstance(update_groups, list):
                update_groups = []
            selected_legacy_chain = live.get("selected_legacy_chain")

            matching_group = next(
                (group for group in update_groups if str(group.get("id", "")).strip() == configured_group_id),
                None,
            )
            comparison = compare_versions(local_version, live_version)
            if comparison > 0:
                status = "LOCAL_NEWER"
            elif comparison < 0:
                status = "NEXUS_NEWER"
            else:
                status = "IN_SYNC"
            group_note = ""
            if configured_group_id:
                group_note = " | group=FOUND" if matching_group else " | group=MISSING"
            elif update_groups:
                group_note = f" | groups={len(update_groups)}"
            elif selected_legacy_chain:
                group_note = f" | legacy_file_id={safe_int(selected_legacy_chain.get('latest_file_id', 0))}"

            live["matching_update_group"] = matching_group
            entry["live"] = live
            print(
                f"[{status}] {mod_name}: local v{local_version} | nexus v{live_version} | mod_id={nexus_mod_id}{group_note}"
            )
        except urllib.error.HTTPError as ex:
            failures += 1
            print(f"[HTTP {ex.code}] {mod_name}: live check failed for mod_id={nexus_mod_id}")
        except urllib.error.URLError as ex:
            failures += 1
            print(f"[NETWORK ERROR] {mod_name}: {ex}")
        except Exception as ex:
            failures += 1
            print(f"[ERROR] {mod_name}: {ex}")

    return 0 if failures == 0 else 1


def prepare_upload_plan(plan: Dict[str, object], config: Dict[str, object], only: str) -> Tuple[int, Dict[str, object]]:
    env_var_name, api_key = get_env_api_key(config)
    mods = plan.get("mods", [])
    if not isinstance(mods, list):
        return 1, {}

    prepared_targets: List[Dict[str, object]] = []
    failures = 0
    print("=== NEXUS UPLOAD PREPARATION ===")

    for entry in mods:
        if not isinstance(entry, dict):
            continue
        action = str(entry.get("action", "review"))
        if only != "all" and action != only:
            continue
        if action != "update":
            continue

        mod_name = str(entry.get("mod_name", ""))
        zip_path = str(entry.get("zip_path", ""))
        if not os.path.isfile(zip_path):
            failures += 1
            print(f"[MISSING ZIP] {mod_name}: {zip_path}")
            continue

        try:
            # Live state is optional — without API key, use "0.0.0" so all changelog shows
            if api_key:
                headers = build_request_headers(config, api_key)
                live = resolve_live_state_for_entry(entry, config, headers)
                entry["live"] = live
                live_version = str(live.get("version", "0.0.0"))
            else:
                entry["live"] = {}
                live_version = "0.0.0"
            local_version = str(entry.get("version", "0.0.0"))
            selected_chain = None
            if api_key and 'live' in entry and isinstance(entry.get('live'), dict):
                selected_chain = entry['live'].get("selected_legacy_chain")
            latest_file_id = 0
            latest_file_name = ""
            if isinstance(selected_chain, dict):
                latest_file_id = safe_int(selected_chain.get("latest_file_id", 0))
                latest_file_name = str(selected_chain.get("latest_file_name", "")).strip()

            changelog_delta = build_changelog_delta_for_mod(
                mod_name,
                str(entry.get("readme_path", "")),
                live_version,
                local_version,
            )
            file_size_bytes = os.path.getsize(zip_path)
            brief_overview = str(entry.get("brief_overview", "")).strip()
            detailed_description = normalize_multiline_text(str(entry.get("detailed_description", "")))
            # Refresh from PublishHelp at prepare-time so File Details stay authoritative.
            publishhelp = parse_publishhelp_details(mod_name)
            publishhelp_file_name = str(publishhelp.get("file_name", "")).strip() or str(
                entry.get("publishhelp_file_name", "")
            ).strip()
            file_description = normalize_multiline_text(
                str(publishhelp.get("file_description", "")).strip()
                or str(entry.get("file_description", "")).strip()
            )
            tested_game_version = normalize_single_line_text(str(entry.get("tested_game_version", "")))
            file_changelog_summary = build_file_changelog_summary(changelog_delta)
            upload_target = {
                "mod_name": mod_name,
                "nexus_mod_id": safe_int(entry.get("nexus_mod_id", 0)),
                "page_url": str(entry.get("page_url", "")).strip(),
                "local_version": local_version,
                "live_version": live_version,
                "live_page_version": str(live.get("page_version", "")).strip(),
                "live_latest_file_id": latest_file_id,
                "live_latest_file_name": latest_file_name,
                "zip_path": zip_path,
                "zip_name": os.path.basename(zip_path),
                "size_bytes": file_size_bytes,
                "file_category": str(entry.get("file_category", "main")).strip().lower() or "main",
                "summary": brief_overview,
                "description": file_description,
                "brief_overview": brief_overview,
                "detailed_description": detailed_description,
                "file_description": file_description,
                "publishhelp_file_name": publishhelp_file_name,
                "tested_game_version": tested_game_version,
                "file_changelog_summary": file_changelog_summary,
                "changelog_delta": changelog_delta,
                "selected_legacy_chain": selected_chain,
            }
            prepared_targets.append(upload_target)
            print(
                f"[READY] {mod_name}: local v{local_version} -> live v{live_version} | "
                f"file_id={latest_file_id or 'unknown'} | {file_size_bytes} bytes"
            )
        except Exception as ex:
            failures += 1
            print(f"[ERROR] {mod_name}: {ex}")

    return (
        0 if failures == 0 else 1,
        {
            "generated_at": dt.datetime.now().strftime("%Y-%m-%d %H:%M:%S"),
            "config_path": str(plan.get("config_path", "")),
            "prepared_targets": prepared_targets,
        },
    )


def parse_readme_sections(readme_text: str) -> Dict[str, str]:
    """Extract MOD SCOPE, FEATURES, OTHER DETAILS, and AGF MOD GUIDE from a standard AGF README."""
    sections: Dict[str, str] = {}
    if not readme_text:
        return sections
    text = normalize_multiline_text(readme_text)
    scope_match = re.search(
        r"MOD SCOPE\s*[-=]+\s*(.*?)(?=\n\s*[-=]+\s*\n\s*(?:FEATURES|OTHER DETAILS))",
        text, re.IGNORECASE | re.DOTALL
    )
    if scope_match:
        sections["mod_scope"] = scope_match.group(1).strip()
    features_match = re.search(
        r"FEATURES\s*[-=]+\s*(.*?)(?=\n\s*[-=]+\s*\n\s*(?:OTHER DETAILS|AGF MOD GUIDE))",
        text, re.IGNORECASE | re.DOTALL
    )
    if features_match:
        sections["features"] = features_match.group(1).strip()
    other_match = re.search(
        r"OTHER DETAILS\s*[-=]+\s*(.*?)(?=\n\s*[-=]+\s*\n\s*(?:AGF MOD GUIDE))",
        text, re.IGNORECASE | re.DOTALL
    )
    if other_match:
        sections["other_details"] = other_match.group(1).strip()
    guide_match = re.search(
        r"AGF MOD GUIDE\s*[-=]+\s*(.*?)(?:\n\s*[-=]+\s*\n\s*(?:CHANGELOG)|$)",
        text, re.IGNORECASE | re.DOTALL
    )
    if guide_match:
        sections["mod_guide"] = guide_match.group(1).strip()
    return sections


def sanitize_scope_label(text: str) -> str:
    """Format a MOD SCOPE entry line to BBCode with highlighted labels."""
    stripped = text.strip().lstrip("- ")
    if ":" in stripped:
        label, value = stripped.split(":", 1)
        label = label.strip()
        value = value.strip()
        if label == "Mod Version":
            return ""
        if label in ("Mod Type", "Website"):
            return f"[*][color={AGF_COLOR_HIGHLIGHT}][b]{label}:[/b][/color] {value}"
        return f"[*][color={AGF_COLOR_HIGHLIGHT}][b]{label}:[/b][/color] {value}[/*]"
    return ""


def generate_bbcode_full_description(
    plan_entry: Dict[str, object],
    sections: Dict[str, str]
) -> str:
    """Generate a branded BBCode full description for a mod."""
    game_ver = str(plan_entry.get("tested_game_version", ""))
    mod_name_code = str(plan_entry.get("mod_name", ""))
    # Strip AGF- prefix then split on hyphens and rejoin with " - "
    clean = mod_name_code
    if clean.startswith("AGF-"):
        clean = clean[4:]
    if clean.startswith("zzzAGF-"):
        clean = clean[7:]
    parts = [p for p in clean.split("-") if p]
    mod_name_display = " - ".join(parts)
    description = str(plan_entry.get("description", ""))
    m_one = re.match(r"^(.*?\.)(?:\s|$)", description.strip())
    one_liner = m_one.group(1) if m_one else description.strip()

    lines: List[str] = []

    def w(text: str = "") -> None:
        lines.append(text)

    w(AGF_DIVIDER)
    w(AGF_DIVIDER)
    w(f"[color={AGF_COLOR_HEADING}][size=6][b]AGF - V{game_ver} - {mod_name_display}[/b][/size][/color]")
    w()
    w(f"[size=4]{one_liner}[/size]")
    w()
    w(AGF_DIVIDER)

    # MOD SCOPE
    scope = sections.get("mod_scope", "")
    if scope:
        w(f"[color={AGF_COLOR_HEADING}][heading][size=5][b]Mod Scope[/b][/size][/heading][/color]")
        w("[list]")
        sub_items = False
        for line in scope.splitlines():
            stripped = line.strip()
            if not stripped or stripped.startswith("- Mod Version:"):
                continue
            if ":" in stripped.lstrip("- "):
                label, value = stripped.lstrip("- ").split(":", 1)
                label_s = label.strip()
                value_s = value.strip()
                if label_s == "Mod Type":
                    w(f"[*][color={AGF_COLOR_HIGHLIGHT}][b]{label_s}:[/b][/color] {value_s}")
                    sub_items = True
                elif label_s == "Website":
                    continue
                else:
                    w(f"[*][color={AGF_COLOR_HIGHLIGHT}][b]{label_s}:[/b][/color] {value_s}[/*]")
            elif stripped.startswith("- ") and sub_items:
                w(f"[*]{stripped.lstrip('- ')}[/*]")
        if sub_items:
            pass  # sub-list handled by manual rendering
        w("[/list]")
        w()
        w(AGF_DIVIDER)

    # FEATURES
    features = sections.get("features", "")
    if features:
        w(f"[color={AGF_COLOR_HEADING}][heading][size=5][b]Features[/b][/size][/heading][/color]")
        w("[list]")
        for line in features.splitlines():
            bullet = line.strip().lstrip("- ")
            if bullet:
                w(f"[*]{bullet}[/*]")
        w("[/list]")
        w()
        w(AGF_DIVIDER)

    # OTHER DETAILS (compact single-bullet format)
    other = sections.get("other_details", "")
    if other:
        w(f"[color={AGF_COLOR_HEADING}][heading][size=4][b]Other Details[/b][/size][/heading][/color]")
        w("[list]")
        current_bullet = ""
        for raw_line in other.splitlines():
            stripped = raw_line.strip()
            if not stripped:
                continue
            if stripped.startswith("- ") or stripped.startswith("-"):
                content = stripped.lstrip("- ")
                if content.startswith("- "):
                    current_bullet += (" " + content.lstrip("- "))
                elif current_bullet:
                    w(f"[*][size=3]{current_bullet.strip()}[/size][/*]")
                    current_bullet = content
                else:
                    current_bullet = content
        if current_bullet:
            w(f"[*][size=3]{current_bullet.strip()}[/size][/*]")
        w("[/list]")
        w()
        w(AGF_DIVIDER)

    # ASK AURORAGIGGLEFAIRY FOR HELP (standalone before Mod Guide)
    w(AGF_DIVIDER)
    w(f"[color={AGF_COLOR_HEADING}][heading][size=5][b]Ask AuroraGiggleFairy for Help[/b][/size][/heading][/color]")
    w("[list=1]")
    w("[*]Join AGF's [url=https://discord.gg/Vm5eyW6N4r]Discord[/url].")
    w("[list]")
    w("[*]AGF checks website messages often, but Discord is the fastest and best way to get help.[/*]")
    w("[/list]")
    w("[/*]")
    w("[*]Find [color=#DDCDFA][b]#ask-for-help-here[/b][/color] under the [color=#DDCDFA][b]NEED HELP?[/b][/color] section.")
    w("[list]")
    w("[*]All questions are welcome, whether you are new or experienced.[/*]")
    w("[*]This includes mod conflicts, features not working as expected, server or admin issues, translation errors, and other mod-related problems.[/*]")
    w("[/list]")
    w("[/*]")
    w("[*]Post your help request in [color=#DDCDFA][b]#ask-for-help-here[/b][/color]:")
    w("[list]")
    w("[*]Share a brief message about what is happening.[/*]")
    w("[*]Attach your latest log file.")
    w("[list]")
    w("[*]Enter the game, then press [color=#DDCDFA][b]F1[/b][/color] to open the console.[/*]")
    w("[*]Click [color=#DDCDFA][b]Open logs folder[/b][/color] in the top-right.[/*]")
    w("[*]The correct log file should already be selected. Drag and drop it into [color=#DDCDFA][b]#ask-for-help-here[/b][/color].[/*]")
    w("[/list]")
    w("[/*]")
    w("[*]A screenshot can also help.")
    w("[list]")
    w("[*]Use [color=#DDCDFA][b]PrtSc[/b][/color] (Print Screen) or your system screenshot tool, then paste the image into Discord chat.[/*]")
    w("[/list]")
    w("[/*]")
    w("[*]If preferred, DMs are open and you are welcome to message AGF directly.[/*]")
    w("[/list]")
    w("[/*]")
    w("[/list]")
    w()
    w(AGF_DIVIDER)
    w(AGF_DIVIDER)

    # AGF MOD GUIDE
    w(f"[color={AGF_COLOR_HEADING}][heading][size=5][b]AGF Mod Guide[/b][/size][/heading][/color]")
    guide = sections.get("mod_guide", "")
    if guide:
        section_letters: List[str] = []
        current_section_lines: List[str] = []
        for line in guide.splitlines():
            stripped = line.strip()
            if re.match(r"^[A-Z]\.\s", stripped):
                if section_letters:
                    section_letters[-1] = "\n".join(current_section_lines)
                section_letters.append(stripped)
                current_section_lines = [stripped]
            elif stripped:
                current_section_lines.append(stripped)
        if section_letters:
            section_letters[-1] = "\n".join(current_section_lines)

        for section_block in section_letters:
            block_lines = section_block.splitlines()
            if not block_lines:
                continue
            header = block_lines[0]
            letter = header[0]
            title = re.sub(r"^[A-Z]\.\s+", "", header)
            w()
            w(f"[color={AGF_COLOR_HEADING}][b][size=4]{letter}. {title}[/size][/b][/color]")

            body_lines = block_lines[1:]
            numbered = any(line.strip().startswith(("1.", "2.", "3.", "4.", "5.", "6.")) for line in body_lines)
            if numbered:
                w("[list=1]")
            else:
                w("[list]")
            for body_line in body_lines:
                bl = body_line.strip()
                if not bl or re.match(r"^[A-Z]\.\s", bl):
                    continue
                if bl.startswith("- Warning:"):
                    w(f"[*][b]Warning:[/b]{bl[len('- Warning:'):]}[/*]")
                elif bl.startswith("- "):
                    w(f"[*]{bl[2:]}[/*]")
                elif bl.startswith(("1.", "2.", "3.", "4.", "5.", "6.")):
                    w(f"[*]{bl.split('.', 1)[1].strip()}[/*]")
                elif bl:
                    w(f"[*]{bl}[/*]")
            if numbered:
                w("[/list]")
            else:
                w("[/list]")

    w()
    w(AGF_DIVIDER)
    w(AGF_DIVIDER)

    # SUPPORT
    w(f"[color={AGF_COLOR_HEADING}][heading][size=5][b]Support AuroraGiggleFairy[/b][/size][/heading][/color]")
    w("[list]")
    w("[*]I have been actively creating and supporting 7 Days to Die mods since Alpha 18 (2019), and I genuinely love doing this work.[/*]")
    w("[*]I spend a lot of time fixing complex issues, keeping everything up to date, and helping players, modders, and server communities.[/*]")
    w("[*]If my work helps you, here are ways to support me:")
    w("[list]")
    w("[*]Help spread my mods by sharing them with others, creating content, or sharing my [url=https://auroragigglefairy.github.io/]GitHub page[/url].[/*]")
    w("[*]Join my [url=https://discord.gg/Vm5eyW6N4r]Discord[/url] to share feedback, keep up with updates, or volunteer as a tester.[/*]")
    w("[*]Support me on [url=https://www.twitch.tv/auroragigglefairy]Twitch[/url].[/*]")
    w("[*]Need hosting? Use my [url=https://pingperfect.com/aff.php?aff=1834]PingPerfect Referral Link[/url].[/*]")
    w("[*]Support me directly by donating to my [url=https://www.paypal.com/donate/?hosted_button_id=3B7BCQAZ6KHXC]PayPal[/url].[/*]")
    w("[/list]")
    w("[/*]")
    w("[*]From the bottom of my heart, thank you. [img]https://static.nexusmods.com/mods/130/images/emoji/200x200/2764.png[/img][/*]")
    w("[/list]")
    w()
    w(AGF_DIVIDER)
    w()
    w(f"[i][size=3]This mod is part of [color={AGF_COLOR_HIGHLIGHT}][b]The Giggle Pack[/b][/color]. For the full catalog, visit [url=https://auroragigglefairy.github.io/]https://auroragigglefairy.github.io/[/url][/size][/i]")
    return "\n".join(lines)


def generate_bbcode_packets(plan: Dict[str, object], output_dir: str, dry_run: bool) -> int:
    """Generate branded BBCode Nexus Mod Details packets for all mods in the release plan."""
    mods = plan.get("mods", [])
    if not isinstance(mods, list):
        return 1
    if dry_run:
        print(f"[DRYRUN] Would generate {len(mods)} BBCode packet files in: {output_dir}")
        return 0
    os.makedirs(output_dir, exist_ok=True)
    written = 0
    for entry in mods:
        if not isinstance(entry, dict):
            continue
        mod_name = str(entry.get("mod_name", ""))
        version = str(entry.get("version", "0.0.0"))
        readable_path = str(entry.get("readable_readme_path", ""))
        readme_path = str(entry.get("readme_path", ""))
        readme_text = load_text_file(readable_path) or load_text_file(readme_path)
        if not readme_text:
            # Fallback: check for README.txt in the mod folder
            folder_path = str(entry.get("folder_path", "") or "")
            if folder_path:
                txt_path = os.path.join(folder_path, "README.txt")
                if os.path.isfile(txt_path):
                    readme_text = load_text_file(txt_path)
        if not readme_text:
            print(f"  [SKIP] {mod_name}: no README found")
            continue
        sections = parse_readme_sections(readme_text)
        bbcode = generate_bbcode_full_description(entry, sections)
        filename = f"{sanitize_filename(mod_name)}-v{sanitize_filename(version)}-NexusModDetails.md"
        filepath = os.path.join(output_dir, filename)
        with open(filepath, "w", encoding="utf-8") as handle:
            handle.write(bbcode)
            if not bbcode.endswith("\n"):
                handle.write("\n")
        written += 1
        print(f"  [GENERATED] {filename}")
    print(f"Generated {written} BBCode packet files in: {output_dir}")
    return 0


# ---------------------------------------------------------------------------
# Upload Automation (v3 API)
# ---------------------------------------------------------------------------

def create_upload_session(
    api_base_url: str,
    headers: Dict[str, str],
    size_bytes: int,
    filename: str,
    dry_run: bool,
) -> Optional[Dict[str, object]]:
    """POST /uploads — create an upload session, get presigned_url + upload_id."""
    if dry_run:
        print(f"[DRYRUN] Would create upload session: filename={filename}, size={size_bytes} bytes")
        print(f"[DRYRUN]   POST {api_base_url}/uploads")
        return {"id": "dryrun-uuid", "presigned_url": "https://dryrun.example.com/upload"}

    url = f"{api_base_url}/uploads"
    body = {"size_bytes": size_bytes, "filename": filename}
    payload = request_json(url, headers, method="POST", body=body)
    data = extract_data_payload(payload)
    if not isinstance(data, dict):
        print(f"[ERROR] Failed to create upload session: unexpected response")
        return None
    upload_id = str(data.get("id", "")).strip()
    presigned_url = str(data.get("presigned_url", "")).strip()
    if not upload_id or not presigned_url:
        print(f"[ERROR] Upload response missing id or presigned_url")
        return None
    print(f"[UPLOAD] Created upload session: id={upload_id}")
    return {"id": upload_id, "presigned_url": presigned_url}


def upload_file_to_presigned_url(presigned_url: str, file_path: str, dry_run: bool) -> bool:
    """PUT to presigned URL — upload using PowerShell with all signed headers."""
    if dry_run:
        print(f"[DRYRUN] Would PUT file to presigned URL: {file_path} ({os.path.getsize(file_path)} bytes)")
        return True

    print(f"[UPLOAD] Uploading {file_path} to presigned URL ...")
    try:
        import subprocess
        import tempfile
        
        filename = os.path.basename(file_path)
        
        ps_file = tempfile.mktemp(suffix=".ps1", prefix="nexus_upload_")
        ps_content = (
            'param([string]$url, [string]$file)\n'
            'try {\n'
            '  $bytes = [System.IO.File]::ReadAllBytes($file)\n'
            '  $req = [System.Net.HttpWebRequest]::Create($url)\n'
            '  $req.Method = "PUT"\n'
            '  $req.ContentType = "application/octet-stream"\n'
            '  $req.Headers["Content-Disposition"] = \'attachment; filename="' + filename + '"\'\n'
            '  $req.ContentLength = $bytes.Length\n'
            '  $req.AutomaticDecompression = [System.Net.DecompressionMethods]::None\n'
            '  $req.Accept = $null\n'
            '  $req.UserAgent = $null\n'
            '  [System.Net.ServicePointManager]::Expect100Continue = $false\n'
            '  $stream = $req.GetRequestStream()\n'
            '  $stream.Write($bytes, 0, $bytes.Length)\n'
            '  $stream.Close()\n'
            '  $resp = $req.GetResponse()\n'
            '  Write-Output ("HTTP:" + [int]$resp.StatusCode)\n'
            '  $resp.Close()\n'
            '} catch [System.Net.WebException] {\n'
            '  try { $resp = $_.Exception.Response; Write-Output ("ERROR:" + [int]$resp.StatusCode) } catch { Write-Output ("ERROR:" + $_.Exception.Message) }\n'
            '} catch {\n'
            '  Write-Output ("ERROR:" + $_.Exception.Message)\n'
            '}\n'
        )
        with open(ps_file, "w", encoding="ascii") as f:
            f.write(ps_content)
        
        result = subprocess.run(
            ["powershell.exe", "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", ps_file, "-url", presigned_url, "-file", file_path],
            capture_output=True, timeout=120
        )
        try:
            os.remove(ps_file)
        except:
            pass
        
        stdout = result.stdout.decode("utf-8", errors="replace") if result.stdout else ""
        stderr = result.stderr.decode("utf-8", errors="replace") if result.stderr else ""

        for line in stdout.splitlines():
            line = line.strip()
            if line.startswith("HTTP:"):
                status_code = int(line.split(":")[1])
                if 200 <= status_code < 300:
                    print(f"[UPLOAD] File uploaded successfully (HTTP {status_code})")
                    return True
                else:
                    print(f"[ERROR] File upload failed (HTTP {status_code})")
                    return False
            elif line.startswith("ERROR:"):
                error_msg = line[6:].strip()
                print(f"[ERROR] File upload failed: {error_msg[:200]}")
                return False

        if stderr.strip():
            print(f"[ERROR] Upload script error: {stderr[:200]}")
            return False
        print(f"[ERROR] File upload failed: no response received")
        return False
    except subprocess.TimeoutExpired:
        print(f"[ERROR] File upload timed out")
        return False
    except Exception as ex:
        print(f"[ERROR] File upload exception: {ex}")
        return False


def finalise_upload(api_base_url: str, headers: Dict[str, str], upload_id: str, dry_run: bool) -> bool:
    """POST /uploads/{id}/finalise — close the upload session."""
    if dry_run:
        print(f"[DRYRUN] Would finalise upload: id={upload_id}")
        print(f"[DRYRUN]   POST {api_base_url}/uploads/{upload_id}/finalise")
        return True

    url = f"{api_base_url}/uploads/{upload_id}/finalise"
    payload = request_json(url, headers, method="POST")
    data = extract_data_payload(payload)
    if not isinstance(data, dict):
        print(f"[ERROR] Failed to finalise upload")
        return False
    print(f"[UPLOAD] Finalised upload: id={upload_id}")
    return True


def poll_upload_available(api_base_url: str, headers: Dict[str, str], upload_id: str, dry_run: bool) -> bool:
    """GET /uploads/{id} — poll until state is 'available'."""
    if dry_run:
        print(f"[DRYRUN] Would poll upload state: id={upload_id}")
        return True

    url = f"{api_base_url}/uploads/{upload_id}"
    for attempt in range(1, UPLOAD_MAX_POLL_ATTEMPTS + 1):
        try:
            payload = request_json(url, headers)
            data = extract_data_payload(payload)
            if isinstance(data, dict):
                state = str(data.get("state", "")).strip()
                print(f"[UPLOAD] Poll attempt {attempt}/{UPLOAD_MAX_POLL_ATTEMPTS}: state={state}")
                if state == "available":
                    return True
                if state == "created":
                    time.sleep(UPLOAD_POLL_INTERVAL_SEC)
                    continue
                print(f"[ERROR] Unexpected upload state: {state}")
                return False
        except Exception as ex:
            print(f"[ERROR] Poll exception: {ex}")
        time.sleep(UPLOAD_POLL_INTERVAL_SEC)

    print(f"[ERROR] Upload did not become available after {UPLOAD_MAX_POLL_ATTEMPTS} polls")
    return False


FILE_NAME_MAX_LEN = 50
FILE_NAME_PATTERN = re.compile(r"^[a-zA-Z0-9 _'().-]+$")
FILE_VERSION_PATTERN = re.compile(r"^[a-zA-Z0-9.-]+$")


def build_publishhelp_display_name(mod_name: str, tested_game_version: str = "3") -> str:
    """Match SCRIPT-NexusPublishHelp / PublishHelp Details.md page+file title wording."""
    parts = mod_name.split("-", 2)
    if len(parts) >= 3:
        name_part = parts[2].replace("-", " ")
        name_display = f"{parts[1]} - {name_part}"
    else:
        name_display = mod_name.replace("-", " ")
    game = re.sub(r"[^a-zA-Z0-9.-]+", "", str(tested_game_version or "3")).strip() or "3"
    return f"AGF - V{game} - {name_display}"


def build_safe_file_name(mod_name: str, version: str, tested_game_version: str = "") -> str:
    """Build a Nexus file name from PublishHelp wording, fitting maxLength=50 + charset."""
    # PublishHelp uses titles like: AGF - V3 - NoEAC - Toolbelt12Slots
    # Version is a separate Nexus field, so keep it out of the name when possible.
    game = str(tested_game_version or "3").strip() or "3"
    primary = build_publishhelp_display_name(mod_name, game)
    version_clean = re.sub(r"[^a-zA-Z0-9.-]+", "", version or "").strip() or "0.0.0"

    candidates = [
        primary,
        re.sub(r"\s*-\s*", " ", primary).strip(),  # shorter spacing if needed
        f"{primary} {version_clean}",
    ]

    # Progressive shortening: drop leading "AGF - V3 - " pieces if still too long.
    short_body = primary
    if short_body.upper().startswith("AGF - V"):
        short_body = re.sub(r"^AGF\s*-\s*V\d+\s*-\s*", "", short_body, flags=re.IGNORECASE).strip()
        candidates.append(f"AGF {short_body}")
        candidates.append(short_body)

    for candidate in candidates:
        cleaned = re.sub(r"[^a-zA-Z0-9 _'().-]+", " ", candidate)
        cleaned = re.sub(r"\s+", " ", cleaned).strip()
        if cleaned and len(cleaned) <= FILE_NAME_MAX_LEN and FILE_NAME_PATTERN.fullmatch(cleaned):
            return cleaned

    fallback = re.sub(r"[^a-zA-Z0-9 _'().-]+", "", primary).strip()
    fallback = re.sub(r"\s+", " ", fallback)
    return fallback[:FILE_NAME_MAX_LEN].rstrip(" .-_")


def validate_file_version_fields(name: str, version: str) -> List[str]:
    errors: List[str] = []
    if not name:
        errors.append("file name is empty")
    elif len(name) > FILE_NAME_MAX_LEN:
        errors.append(f"file name length {len(name)} > {FILE_NAME_MAX_LEN}")
    elif not FILE_NAME_PATTERN.fullmatch(name):
        errors.append(f"file name has invalid characters: {name!r}")
    if not version:
        errors.append("version is empty")
    elif len(version) > FILE_NAME_MAX_LEN:
        errors.append(f"version length {len(version)} > {FILE_NAME_MAX_LEN}")
    elif not FILE_VERSION_PATTERN.fullmatch(version):
        errors.append(f"version has invalid characters: {version!r}")
    return errors


def changelog_entries_from_delta(changelog_delta: object) -> List[str]:
    entries: List[str] = []
    if not isinstance(changelog_delta, list):
        return entries
    for block in changelog_delta:
        if not isinstance(block, dict):
            continue
        bullets = block.get("bullets", [])
        if not isinstance(bullets, list):
            continue
        for bullet in bullets:
            text = str(bullet).strip()
            if text:
                entries.append(text)
    # API allows max 50 entries
    return entries[:50]


def resolve_upload_file_name(mod_name: str, local_version: str, tested_ver: str, preferred_name: str = "") -> str:
    """Prefer PublishHelp File Details name; fall back to safe generated name."""
    candidate = normalize_single_line_text(preferred_name)
    if candidate and not validate_file_version_fields(candidate, local_version):
        return candidate
    publishhelp_name = str(parse_publishhelp_details(mod_name).get("file_name", "")).strip()
    if publishhelp_name and not validate_file_version_fields(publishhelp_name, local_version):
        return publishhelp_name
    return build_safe_file_name(mod_name, local_version, tested_ver)


def append_changelog_delta(
    api_base_url: str,
    headers: Dict[str, str],
    mod_id: str,
    changelog_delta: object,
    dry_run: bool,
) -> bool:
    """Append every version block in the delta (oldest first) so Nexus gets the full span."""
    if not isinstance(changelog_delta, list) or not changelog_delta:
        print("[CHANGELOG] No changelog entries to append.")
        return True

    blocks = [block for block in changelog_delta if isinstance(block, dict)]
    blocks.sort(key=lambda block: version_sort_key(str(block.get("version", "0.0.0"))))

    for block in blocks:
        version = str(block.get("version", "")).strip()
        bullets = block.get("bullets", [])
        entries = [str(item).strip() for item in bullets if str(item).strip()] if isinstance(bullets, list) else []
        if not version or not entries:
            continue
        if not add_mod_changelog_entries(api_base_url, headers, mod_id, version, entries, dry_run):
            return False
    return True


def version_sort_key(version: str) -> Tuple[int, ...]:
    parts = re.findall(r"\d+", str(version or "0"))
    return tuple(int(part) for part in parts) if parts else (0,)


def resolve_mod_file_id(mod_entry: Optional[Dict[str, object]], entry_live: Dict[str, object]) -> str:
    if mod_entry:
        configured = str(mod_entry.get("update_group_id", "")).strip()
        if configured:
            return configured
    update_groups = entry_live.get("update_groups", [])
    if isinstance(update_groups, list) and update_groups:
        active = next((group for group in update_groups if isinstance(group, dict) and bool(group.get("is_active", False))), None)
        chosen = active if isinstance(active, dict) else (
            update_groups[0] if isinstance(update_groups[0], dict) else {}
        )
        return str(chosen.get("id", "")).strip()
    return ""


def create_mod_file_version(
    api_base_url: str,
    headers: Dict[str, str],
    mod_file_id: str,
    upload_id: str,
    name: str,
    version: str,
    file_category: str,
    description: Optional[str],
    dry_run: bool,
) -> bool:
    """POST /mod-files/{id}/versions — create the new version on the mod file."""
    field_errors = validate_file_version_fields(name, version)
    if field_errors:
        for err in field_errors:
            print(f"[ERROR] Invalid file version fields: {err}")
        return False

    if dry_run:
        print(f"[DRYRUN] Would create mod file version:")
        print(f"[DRYRUN]   POST {api_base_url}/mod-files/{mod_file_id}/versions")
        print(f"[DRYRUN]   upload_id={upload_id}, name={name}, version={version}, category={file_category}")
        if description:
            print(f"[DRYRUN]   description length={len(description)}")
        return True

    url = f"{api_base_url}/mod-files/{mod_file_id}/versions"
    body: Dict[str, object] = {
        "upload_id": upload_id,
        "name": name,
        "version": version,
        "file_category": file_category,
        "primary_mod_manager_download": True,
        "allow_mod_manager_download": True,
        "archive_existing_file": True,
        "update_mod_version": True,
    }
    if description:
        body["description"] = description

    payload = request_json(url, headers, method="POST", body=body)
    data = extract_data_payload(payload)
    if not isinstance(data, dict):
        print(f"[ERROR] Failed to create mod file version")
        return False

    created_version = data.get("version", {})
    if isinstance(created_version, dict):
        version_id = str(created_version.get("id", "")).strip()
        print(f"[UPLOAD] Created mod file version: id={version_id or 'unknown'}")
    else:
        print(f"[UPLOAD] Mod file version created successfully")
    return True


def add_mod_changelog_entries(
    api_base_url: str,
    headers: Dict[str, str],
    mod_id: str,
    version: str,
    entries: List[str],
    dry_run: bool,
) -> bool:
    """POST /mods/{id}/changelogs — append changelog text for a version (additive).

    Nexus schema AddModChangelogEntriesRequest requires:
      - version (string)
      - changelog (string)  — the copy/paste text from PublishHelp Details.md
    """
    cleaned = [str(item).strip() for item in entries if str(item).strip()]
    if not cleaned:
        print("[CHANGELOG] No changelog text to append.")
        return True
    if not mod_id:
        print("[ERROR] Cannot append changelog: missing mod id")
        return False
    if not FILE_VERSION_PATTERN.fullmatch(version or ""):
        print(f"[ERROR] Cannot append changelog: invalid version {version!r}")
        return False

    # API takes one changelog string (max 65535), matching Details.md ```text``` blocks.
    changelog_text = "\n".join(cleaned)
    if len(changelog_text) > 65535:
        print(f"[ERROR] Changelog text too long for v{version}: {len(changelog_text)} / 65535")
        return False

    if dry_run:
        print(f"[DRYRUN] Would append changelog text for v{version}:")
        print(f"[DRYRUN]   POST {api_base_url}/mods/{mod_id}/changelogs")
        preview = changelog_text if len(changelog_text) <= 240 else changelog_text[:240] + "…"
        print(f"[DRYRUN]   changelog={preview!r}")
        return True

    url = f"{api_base_url}/mods/{mod_id}/changelogs"
    body = {"version": version, "changelog": changelog_text}
    try:
        payload = request_json(url, headers, method="POST", body=body)
        data = extract_data_payload(payload)
        if not isinstance(data, dict):
            print("[ERROR] Failed to append changelog")
            return False
        print(f"[CHANGELOG] Appended changelog for v{version} ({len(changelog_text)} chars)")
        return True
    except urllib.error.HTTPError as ex:
        print(f"[ERROR] Changelog append failed: HTTP {ex.code}")
        try:
            detail = ex.read().decode("utf-8", errors="replace")
            if detail:
                print(f"          {detail[:300]}")
        except Exception:
            pass
        return False


def filter_plan_mods_by_name(plan: Dict[str, object], mod_filter: str) -> None:
    """In-place filter plan mods to a single base name when --mod is set."""
    wanted = (mod_filter or "").strip()
    if not wanted:
        return
    mods = plan.get("mods", [])
    if not isinstance(mods, list):
        return
    wanted_ck = clean_key(wanted)
    plan["mods"] = [
        entry for entry in mods
        if isinstance(entry, dict) and (
            str(entry.get("mod_name", "")).strip() == wanted
            or clean_key(str(entry.get("mod_name", ""))) == wanted_ck
        )
    ]


def persist_update_group_to_config(config_path: str, mod_name: str, update_group_id: str, update_group_name: str = "") -> None:
    """Write a discovered update_group_id back into nexusmods-config.json."""
    if not config_path or not os.path.isfile(config_path) or not update_group_id:
        return
    try:
        with open(config_path, "r", encoding="utf-8") as handle:
            config = json.load(handle)
    except Exception:
        return
    if not isinstance(config, dict):
        return
    mods = config.get("mods", {})
    if not isinstance(mods, dict):
        return
    entry = mods.get(mod_name)
    if not isinstance(entry, dict):
        matched = find_matching_entry(mod_name, mods)
        if matched:
            entry = matched[1]
    if not isinstance(entry, dict):
        return
    current = str(entry.get("update_group_id", "") or "").strip()
    if current == update_group_id:
        return
    entry["update_group_id"] = update_group_id
    if update_group_name:
        entry["update_group_name"] = update_group_name
    try:
        with open(config_path, "w", encoding="utf-8") as handle:
            json.dump(config, handle, indent=2, ensure_ascii=True)
            handle.write("\n")
        print(f"  [CONFIG] Saved update_group_id={update_group_id} for {mod_name}")
    except OSError as ex:
        print(f"  [CONFIG WARN] Could not save update_group_id for {mod_name}: {ex}")


def run_upload_pipeline(
    plan: Dict[str, object],
    config: Dict[str, object],
    only: str,
    dry_run: bool,
    mod_filter: str = "",
    force: bool = False,
) -> int:
    """
    Update existing Nexus mod pages with a newer file version.
    Cannot create brand-new mod pages (that stays manual).

    Steps per mod:
      1. Resolve live version / file group
      2. Skip if local is not newer
      3. Validate name/version/mod_file_id/zip
      4. Create upload session → PUT zip → finalise → poll
      5. Create mod file version
      6. Append changelog entries
    """
    env_var_name, api_key = get_env_api_key(config)
    filter_plan_mods_by_name(plan, mod_filter)
    mods = plan.get("mods", [])
    if not isinstance(mods, list):
        return 1
    if mod_filter and not mods:
        print(f"No plan entry matched --mod {mod_filter!r}")
        return 1

    mode_label = "DRY RUN / VALIDATE" if dry_run else "LIVE"
    print(f"=== NEXUS UPDATE PIPELINE ({mode_label}) ===")
    print("Updates existing Nexus pages only. New pages must be created manually on the site.")
    if mod_filter:
        print(f"Filter: --mod {mod_filter}")

    if not api_key:
        print(f"Missing Nexus API key. Set environment variable {env_var_name} or nexus-api-key.private.txt.")
        return 1

    headers = build_request_headers(config, api_key)
    api_base_url = get_api_base_url(config)
    config_path = str(plan.get("config_path", "") or DEFAULT_CONFIG_PATH)

    result, upload_plan = prepare_upload_plan(plan, config, only)
    targets = upload_plan.get("prepared_targets", [])
    if not isinstance(targets, list) or not targets:
        print("No configured mods with update intent / Nexus IDs to process.")
        print("Run RUN-Nexus-Status.bat first so discovered IDs are saved into config.")
        return 0 if result == 0 else result

    ready = 0
    skipped = 0
    blocked = 0
    failures = 0

    for target in targets:
        if not isinstance(target, dict):
            continue

        mod_name = str(target.get("mod_name", ""))
        if mod_filter and mod_name != mod_filter:
            continue

        # Check Publishing Matrix skip status
        matrix_state_path = os.path.join(VS_CODE_ROOT, "06_PublishingSupport", "Publish-State.json")
        if os.path.isfile(matrix_state_path):
            try:
                with open(matrix_state_path, "r", encoding="utf-8") as sf:
                    s_data = json.load(sf)
                if s_data.get(mod_name, {}).get("mode") == "skip" and not mod_filter:
                    skipped += 1
                    print(f"[SKIP] {mod_name}: mode is set to 'skip' in Publishing Matrix")
                    continue
            except Exception:
                pass

        zip_path = str(target.get("zip_path", ""))
        local_version = str(target.get("local_version", "0.0.0"))
        live_version = str(target.get("live_version", "0.0.0"))
        file_category = str(target.get("file_category", "main"))
        nexus_mod_id = safe_int(target.get("nexus_mod_id", 0))

        mod_entry = None
        entry_live: Dict[str, object] = {}
        for entry in mods:
            if isinstance(entry, dict) and str(entry.get("mod_name", "")) == mod_name:
                mod_entry = entry
                live_obj = entry.get("live", {})
                entry_live = live_obj if isinstance(live_obj, dict) else {}
                break

        # Only push when local is newer than Nexus (unless force is set).
        if not force and compare_versions(local_version, live_version) <= 0:
            skipped += 1
            print(f"[SKIP] {mod_name}: local v{local_version} is not newer than Nexus v{live_version} (use --force to override)")
            continue

        mod_file_id = resolve_mod_file_id(mod_entry, entry_live)
        live_mod_id = str(entry_live.get("mod_id", "")).strip() or str(nexus_mod_id)
        if mod_file_id and mod_entry is not None and not str(mod_entry.get("update_group_id", "")).strip():
            group_name = ""
            for group in entry_live.get("update_groups", []) if isinstance(entry_live.get("update_groups"), list) else []:
                if isinstance(group, dict) and str(group.get("id", "")).strip() == mod_file_id:
                    group_name = str(group.get("name", "")).strip()
                    break
            persist_update_group_to_config(config_path, mod_name, mod_file_id, group_name)

        tested_ver = str(target.get("tested_game_version", "")).strip()
        preferred_name = str(target.get("publishhelp_file_name", "")).strip()
        display_name = resolve_upload_file_name(mod_name, local_version, tested_ver, preferred_name)
        file_description_text = str(target.get("file_description", "")).strip()
        if not file_description_text:
            file_description_text = str(
                parse_publishhelp_details(mod_name).get("file_description", "")
            ).strip() or str(target.get("description", "")).strip()
        changelog_delta = target.get("changelog_delta", [])
        problems: List[str] = []
        if nexus_mod_id <= 0:
            problems.append("missing nexus_mod_id (page must already exist on Nexus)")
        if not mod_file_id:
            problems.append("missing update_group_id / mod file id (could not discover file chain)")
        if not os.path.isfile(zip_path):
            problems.append(f"missing zip: {zip_path or '(empty)'}")
        problems.extend(validate_file_version_fields(display_name, local_version))
        if problems:
            blocked += 1
            print(f"[BLOCKED] {mod_name}: local v{local_version} -> Nexus v{live_version}")
            for problem in problems:
                print(f"           - {problem}")
            continue

        ready += 1
        print(f"\n--- {'Would update' if dry_run else 'Updating'}: {mod_name} v{live_version} -> v{local_version} ---")
        print(f"  file_name={display_name!r}")
        print(f"  file_description={file_description_text!r}")
        print(f"  mod_file_id={mod_file_id}")
        print(f"  changelog versions: {len(changelog_delta) if isinstance(changelog_delta, list) else 0}")
        if isinstance(changelog_delta, list):
            for block in changelog_delta:
                if not isinstance(block, dict):
                    continue
                version = str(block.get("version", "")).strip()
                bullets = block.get("bullets", [])
                if not isinstance(bullets, list):
                    continue
                print(f"    v{version}:")
                for bullet in bullets:
                    print(f"      - {bullet}")

        if dry_run:
            print(f"  zip={zip_path}")
            continue

        file_size = os.path.getsize(zip_path)
        zip_basename = os.path.basename(zip_path)
        session = create_upload_session(api_base_url, headers, file_size, zip_basename, False)
        if session is None:
            failures += 1
            continue

        upload_id = str(session.get("id", ""))
        presigned_url = str(session.get("presigned_url", ""))

        if not upload_file_to_presigned_url(presigned_url, zip_path, False):
            failures += 1
            continue
        if not finalise_upload(api_base_url, headers, upload_id, False):
            failures += 1
            continue
        if not poll_upload_available(api_base_url, headers, upload_id, False):
            failures += 1
            continue

        if not create_mod_file_version(
            api_base_url,
            headers,
            mod_file_id,
            upload_id,
            display_name,
            local_version,
            file_category,
            file_description_text or None,
            False,
        ):
            failures += 1
            continue

        if not append_changelog_delta(
            api_base_url,
            headers,
            live_mod_id,
            changelog_delta,
            False,
        ):
            failures += 1
            print(f"[WARN] {mod_name}: file version updated, but changelog append failed.")
            continue

        print(f"[SUCCESS] {mod_name} updated to v{local_version}")
        page_url = str(target.get("page_url", "")).strip()
        if page_url:
            print(f"          Page: {page_url}")

        # Refresh Nexus-Status.json entry and trigger checklist/canvas sync
        try:
            status_json_path = os.path.join(NEXUS_WORKFLOW_DIR, "Nexus-Status.json")
            if os.path.isfile(status_json_path):
                with open(status_json_path, "r", encoding="utf-8") as sf:
                    st_data = json.load(sf)
                for sm in st_data.get("mods", []):
                    if sm.get("base_name") == mod_name:
                        sm["live_version"] = local_version
                        sm["status"] = "Matches"
                        sm["bucket"] = "Matches"
                        break
                with open(status_json_path, "w", encoding="utf-8") as sf:
                    json.dump(st_data, sf, indent=2)
            gen_script = os.path.join(VS_CODE_ROOT, "06_PublishingSupport", "SCRIPT-GeneratePublishChecklist.py")
            if os.path.isfile(gen_script):
                subprocess.run([sys.executable, gen_script], capture_output=True, check=False)
        except Exception:
            pass

    print()
    print(f"Ready/updated: {ready} | Already current (skipped): {skipped} | Blocked: {blocked} | Failed: {failures}")
    if dry_run:
        print("Dry-run only — no Nexus pages were changed.")
    return 0 if failures == 0 and blocked == 0 else 1


def build_arg_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(description="Dedicated Nexus Mods planning and live-check workflow")
    parser.add_argument(
        "--mode",
        choices=[
            "init-config", "build-plan", "check-live", "discover-groups",
            "prepare-upload", "prepare-manual-docs", "generate-bbcode", "upload",
        ],
        default="build-plan",
        help="Create config, build plan, run live checks, prepare upload payloads, generate docs, or upload directly",
    )
    parser.add_argument(
        "--config",
        default=DEFAULT_CONFIG_PATH,
        help="Path to nexusmods-config.json",
    )
    parser.add_argument(
        "--plan-output",
        default=DEFAULT_PLAN_OUTPUT_PATH,
        help="Where to write the generated Nexus release plan JSON",
    )
    parser.add_argument(
        "--upload-plan-output",
        default=DEFAULT_UPLOAD_PLAN_OUTPUT_PATH,
        help="Where to write the prepared Nexus upload plan JSON",
    )
    parser.add_argument(
        "--manual-doc-output-dir",
        default=DEFAULT_MANUAL_PACKET_DIR,
        help="Directory where per-mod Nexus manual packet markdown files are written",
    )
    parser.add_argument(
        "--only",
        choices=["all", "publish", "update", "review", "skip"],
        default="all",
        help="Filter the printed plan summary by action",
    )
    parser.add_argument(
        "--mod",
        default="",
        help="Optional single base mod name filter for upload mode (e.g. AGF-NoEAC-Toolbelt12Slots)",
    )
    parser.add_argument(
        "--dry-run",
        action="store_true",
        help="Preview file writes or upload operations without making changes",
    )
    parser.add_argument(
        "--force",
        action="store_true",
        help="Force upload even if local version is not newer than live version",
    )
    return parser


def main() -> int:
    parser = build_arg_parser()
    args = parser.parse_args()

    config_path = os.path.abspath(args.config)
    if args.mode == "init-config":
        return create_template_config(config_path, args.dry_run)

    if not os.path.isfile(config_path):
        print(f"Config not found: {config_path}")
        print("Run --mode init-config first, then fill in publish/update intents and Nexus mod ids.")
        return 1

    config = load_json_file(config_path)
    if not config:
        print(f"Could not read config: {config_path}")
        return 1

    plan = build_release_plan(config)
    plan["config_path"] = config_path

    # For upload mode, the pipeline handles its own plan output
    if args.mode == "upload":
        return run_upload_pipeline(plan, config, args.only, args.dry_run, mod_filter=str(args.mod or ""), force=args.force)


    plan_output = os.path.abspath(args.plan_output)
    write_json_file(plan_output, plan, args.dry_run)
    print_plan_summary(plan, args.only)

    if args.mode == "check-live":
        result = run_live_check(plan, config)
        write_json_file(plan_output, plan, args.dry_run)
        return result
    if args.mode == "discover-groups":
        result = discover_live_update_groups(plan, config, only_updates=True)
        write_json_file(plan_output, plan, args.dry_run)
        return result
    if args.mode == "prepare-upload":
        result, upload_plan = prepare_upload_plan(plan, config, args.only)
        write_json_file(plan_output, plan, args.dry_run)
        if upload_plan:
            write_json_file(os.path.abspath(args.upload_plan_output), upload_plan, args.dry_run)
        return result
    if args.mode == "generate-bbcode":
        bbcode_output = os.path.join(NEXUS_ROOT_DIR, "ModDetails")
        return generate_bbcode_packets(plan, bbcode_output, args.dry_run)
    if args.mode == "prepare-manual-docs":
        result, upload_plan = prepare_upload_plan(plan, config, args.only)
        write_json_file(plan_output, plan, args.dry_run)
        if upload_plan:
            write_json_file(os.path.abspath(args.upload_plan_output), upload_plan, args.dry_run)
            packet_result = generate_manual_packets(
                upload_plan,
                os.path.abspath(args.manual_doc_output_dir),
                args.dry_run,
            )
            if result != 0:
                return result
            return packet_result
        return result
    return 0


if __name__ == "__main__":
    sys.exit(main())