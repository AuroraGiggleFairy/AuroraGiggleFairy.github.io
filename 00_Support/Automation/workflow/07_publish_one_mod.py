r"""
Workflow Step 7 - publish ONE mod (or the GigglePack pack) with the full publish flow.

What this is
------------
The same flow as RUN-Publish.bat (00_dispatch.py --mode full, then 06_nexus,
06_7dtdmods, SCRIPT-SyncPublishingMatrix) but limited to the one mod you name.
It imports 05_pipeline_engine.py and calls the SAME engine functions, in the SAME
order as the engine's "full" mode. It does not copy or change any engine logic and
it does not edit any existing script.

How the one-mod limit works
---------------------------
Every engine step finds mods through engine.scan_mod_folders(). During the per-mod
steps this script swaps that one function for a version that only returns the named
mod, so sync / rename / README / promote / pushback only ever see that mod.
Steps that must see the whole pack (category zips, GigglePack release files, main
README, pending-changes queue) run with the normal full view, because their output
is computed from everything in 03_ReleaseSource. Steps that would delete or wipe
other mods' output (zip cleanup, PublishHelp wipe, CSV prune) have one-mod versions
here that only touch the named mod.

Usage (from the repo root; DRY RUN is the default, nothing is written):
  .venv\Scripts\python.exe 00_Support\Automation\workflow\07_publish_one_mod.py QuickAdmin
  ... 07_publish_one_mod.py AGF-V3-ADMIN-QuickAdmin
  ... 07_publish_one_mod.py QuickAdmin --live            (real run, starts immediately, no confirmation)
  ... 07_publish_one_mod.py GigglePack                    (pack-level publish, dry run)
  ... 07_publish_one_mod.py --list                        (show names it understands)
"""

from __future__ import annotations

import argparse
import contextlib
import difflib
import importlib.util
import io
import os
import re
import subprocess
import sys
from typing import Dict, List, Optional, Set, Tuple

sys.dont_write_bytecode = True

WORKFLOW_DIR = os.path.dirname(os.path.abspath(__file__))
REPO_ROOT = os.path.normpath(os.path.join(WORKFLOW_DIR, "..", "..", ".."))
ENGINE_PATH = os.path.join(WORKFLOW_DIR, "05_pipeline_engine.py")
NEXUS_PATH = os.path.join(WORKFLOW_DIR, "06_nexus.py")
SITE_DTD = os.path.join(REPO_ROOT, "06_PublishingSupport", "7DaysToDieMods", "Workflow")
DTD_PUBLISHHELP_PATH = os.path.join(SITE_DTD, "SCRIPT-7DaysToDieModsPublishHelp.py")
DTD_UPDATE_PATH = os.path.join(SITE_DTD, "SCRIPT-7DaysToDieModsUpdate.py")
MATRIX_SCRIPT = os.path.join(REPO_ROOT, "06_PublishingSupport", "SCRIPT-SyncPublishingMatrix.py")

GIGGLEPACK_ALIASES = {"gigglepack", "gigglepackall", "00gigglepackall", "agfgigglepack"}
SCHEME_RE = re.compile(r"^(?:0|z+)?AGF-V\d+-(?:SERVER|CLIENT|BOTH|ADMIN|COMPAT|TBD)-(.+)$")
LEGACY_PREFIX_RE = re.compile(r"^(?:0|z+)?AGF-")


def load_module(path: str, name: str):
    spec = importlib.util.spec_from_file_location(name, path)
    if spec is None or spec.loader is None:
        raise RuntimeError(f"Cannot load {path}")
    module = importlib.util.module_from_spec(spec)
    sys.modules[name] = module
    spec.loader.exec_module(module)
    return module


# ---------------------------------------------------------------------------
# One-mod view of the workspace
# ---------------------------------------------------------------------------
class Scope:
    def __init__(self) -> None:
        self.active = False
        self.ids: Set[str] = set()  # folder base names and ModInfo names that belong to the target(s)


SCOPE = Scope()


def install_scoped_scan(engine):
    real_scan = engine.scan_mod_folders

    def scoped_scan(base_dir: str) -> Dict[str, str]:
        found = real_scan(base_dir)
        if not SCOPE.active:
            return found
        kept: Dict[str, str] = {}
        for name, path in found.items():
            if engine.get_base_mod_name(name) in SCOPE.ids:
                kept[name] = path
                continue
            mod_name, _ = engine.parse_modinfo(os.path.join(path, "ModInfo.xml"), "")
            if mod_name and engine.get_base_mod_name(mod_name) in SCOPE.ids:
                kept[name] = path
        return kept

    engine.scan_mod_folders = scoped_scan
    return real_scan


@contextlib.contextmanager
def view(scoped: bool):
    previous = SCOPE.active
    SCOPE.active = bool(scoped)
    try:
        yield
    finally:
        SCOPE.active = previous


def learn_renames(engine, renames) -> None:
    """If a folder of the target is renamed to a new base name, keep following it."""
    for old, new, _ in renames:
        if engine.get_base_mod_name(old) in SCOPE.ids:
            SCOPE.ids.add(engine.get_base_mod_name(new))


# ---------------------------------------------------------------------------
# Name resolution
# ---------------------------------------------------------------------------
def lane_listing(engine, real_scan) -> List[Tuple[str, str, str]]:
    rows: List[Tuple[str, str, str]] = []
    for lane, root in (
        ("01_Draft", engine.IN_PROGRESS),
        ("02_ActiveBuild", engine.STAGING),
        ("03_ReleaseSource", engine.PUBLISH_READY),
    ):
        for folder, path in sorted(real_scan(root).items()):
            rows.append((lane, folder, path))
    return rows


def short_names(engine, folder: str, path: str) -> Tuple[str, Set[str]]:
    base = engine.get_base_mod_name(folder)
    shorts: Set[str] = set()
    match = SCHEME_RE.match(base)
    if match:
        shorts.add(match.group(1).lower())
    shorts.add(LEGACY_PREFIX_RE.sub("", base).lower())
    mod_name, _ = engine.parse_modinfo(os.path.join(path, "ModInfo.xml"), "")
    names: Set[str] = set()
    if mod_name:
        names.add(mod_name.lower())
        names.add(LEGACY_PREFIX_RE.sub("", mod_name).lower())
    return base, shorts | names


def resolve_target(engine, real_scan, raw: str):
    """Return ("pack", None) or ("mod", {base, ids, rows}). Exits with a clear error otherwise."""
    cleaned = raw.strip().strip("\"'")
    cleaned = re.sub(r"\.zip$", "", cleaned, flags=re.IGNORECASE)
    cleaned = re.sub(r"-v\d+(?:\.\d+)*$", "", cleaned)
    wanted = cleaned.lower()
    squashed = re.sub(r"[\s_\-]+", "", wanted)

    if squashed in GIGGLEPACK_ALIASES:
        return "pack", None
    if re.match(r"^00_.+_all$", wanted):
        sys.exit(f"ERROR: '{raw}' is a pack zip. Only GigglePack is supported as a pack; name one mod instead.")
    if not wanted:
        sys.exit("ERROR: no mod name given. Example: 07_publish_one_mod.py QuickAdmin")

    rows = lane_listing(engine, real_scan)
    by_base: Dict[str, List[Tuple[str, str, str]]] = {}
    keys_by_base: Dict[str, Set[str]] = {}
    for lane, folder, path in rows:
        base, keys = short_names(engine, folder, path)
        by_base.setdefault(base, []).append((lane, folder, path))
        keys_by_base.setdefault(base, set()).update(keys)

    tiers = (
        {b for b in by_base if b.lower() == wanted},
        {b for b, keys in keys_by_base.items() if wanted in keys},
    )
    matched: Set[str] = set()
    for tier in tiers:
        if tier:
            matched = tier
            break

    if not matched:
        universe = sorted(set(by_base) | {k for keys in keys_by_base.values() for k in keys})
        close = difflib.get_close_matches(wanted, [u.lower() for u in universe], n=5, cutoff=0.5)
        hint = f" Did you mean: {', '.join(close)}?" if close else ""
        sys.exit(
            f"ERROR: '{raw}' matches 0 mods in 01_Draft, 02_ActiveBuild or 03_ReleaseSource.{hint}\n"
            "       Run with --list to see every name this script understands."
        )
    if len(matched) > 1:
        listing = "\n".join(f"         - {b}" for b in sorted(matched))
        sys.exit(f"ERROR: '{raw}' matches {len(matched)} mods. Use the full folder name of one:\n{listing}")

    base = next(iter(matched))
    ids: Set[str] = {base}
    for _, folder, path in by_base[base]:
        mod_name, _ = engine.parse_modinfo(os.path.join(path, "ModInfo.xml"), "")
        if mod_name:
            ids.add(engine.get_base_mod_name(mod_name))
    return "mod", {"base": base, "ids": ids, "rows": by_base[base]}


def pack_member_bases(engine, real_scan) -> Set[str]:
    """Mods that sit in the GigglePack (from ActiveBuild and ReleaseSource folder names)."""
    folders: Set[str] = set()
    for root in (engine.STAGING, engine.PUBLISH_READY):
        folders.update(real_scan(root))
    members: Set[str] = set()
    for folder in folders:
        if engine.gigglepack_place(folder):
            members.add(engine.get_base_mod_name(folder))
    return members


# ---------------------------------------------------------------------------
# One-mod versions of the pack-wide helpers
# ---------------------------------------------------------------------------
def scoped_zips(engine, ids: Set[str], dry_run: bool, log) -> List[str]:
    """Replacement for create_all_zips: never deletes other zips; only rebuilds what this mod feeds."""
    log.info("Step 6 (one-mod): zip this mod and every pack zip that contains it")
    if not dry_run:
        os.makedirs(engine.ZIP_OUTPUT, exist_ok=True)

    with view(False):
        release_all = sorted(engine.scan_mod_folders(engine.PUBLISH_READY))
        release_zippable = engine.collect_publishready_folders()
    mine = [f for f in release_all if engine.get_base_mod_name(f) in ids]
    if not mine:
        log.warn("No zip built: the mod is not in 03_ReleaseSource (draft v0.x mods are not promoted).")
        return []

    carriers: List[str] = []
    for folder in mine:
        if engine.get_base_mod_name(folder) == engine.LAWN_GUARD_NAME:
            carriers += [c for c in release_zippable if engine.get_base_mod_name(c) == engine.LAWN_TRACTOR_ZIP_BASE]

    created: List[str] = []
    to_zip: List[str] = []
    for folder in [f for f in mine if f in release_zippable] + carriers:
        if folder not in to_zip:
            to_zip.append(folder)
    for folder in to_zip:
        zip_name, ok = engine.zip_mod_folder(folder, dry_run, log)
        if ok:
            created.append(zip_name)
            log.stats.mod_zips_created += 1

    involved = set(mine) | set(carriers)
    for pack_name, root_mods, optionals_map in engine.build_pack_definitions(release_zippable):
        in_pack = bool(involved & set(root_mods))
        if optionals_map:
            in_pack = in_pack or any(involved & set(mods) for mods in optionals_map.values())
        if not in_pack:
            continue
        if engine.zip_category(pack_name, root_mods, optionals_map, dry_run, log):
            log.stats.pack_zips_created += 1
            created.append(f"{pack_name}.zip")
    return sorted(set(created))


def pack_only_zip(engine, dry_run: bool, log) -> List[str]:
    """GigglePack publish: rebuild only the three Giggle Pack variant zips (plus the legacy snapshot if it is missing)."""
    log.info("Step 6 (GigglePack): rebuild the three Giggle Pack variant zips only: " + ", ".join(engine.GIGGLEPACK_PACK_NAMES))
    if not dry_run:
        os.makedirs(engine.ZIP_OUTPUT, exist_ok=True)
    created: List[str] = []
    with view(False):
        release_zippable = engine.collect_publishready_folders()
        for pack_name, root_mods, optionals_map in engine.build_pack_definitions(release_zippable):
            if pack_name not in engine.GIGGLEPACK_PACK_NAMES:
                continue
            if engine.zip_category(pack_name, root_mods, optionals_map, dry_run, log):
                log.stats.pack_zips_created += 1
                created.append(f"{pack_name}.zip")
    legacy = os.path.join(engine.ZIP_OUTPUT, engine.LEGACY_FINAL_GIGGLEPACK_ZIP)
    canonical = os.path.join(engine.ZIP_OUTPUT, engine.GIGGLEPACK_CANONICAL_ZIP)
    if not os.path.isfile(legacy) and os.path.isfile(canonical) and not dry_run:
        import shutil
        shutil.copy2(canonical, legacy)
        log.info(f"Created preserved legacy final GigglePack zip: {engine.LEGACY_FINAL_GIGGLEPACK_ZIP}")
    return created


def scoped_thumbnails(engine, ids: Set[str], dry_run: bool, log) -> None:
    log.info("Generating thumbnail images for this mod only")
    root = engine.IMAGES_GENERATED_ROOT
    if not os.path.isdir(root):
        log.warn(f"Images directory not found: {root}")
        return
    if not dry_run:
        os.makedirs(engine.IMAGES_THUMBNAIL_ROOT, exist_ok=True)
    generated = skipped = 0
    for filename in os.listdir(root):
        if not filename.endswith("_01.png") or not engine.is_agf_mod(filename) or "-COMPAT-" in filename:
            continue
        base_name = engine.get_base_mod_name(filename.replace("_01.png", ""))
        if base_name not in ids:
            continue
        thumb_path = os.path.join(engine.IMAGES_THUMBNAIL_ROOT, f"Thumbnail_{base_name}.png")
        full_path = os.path.join(root, filename)
        if os.path.isfile(thumb_path) and os.path.getmtime(thumb_path) >= os.path.getmtime(full_path):
            skipped += 1
            continue
        if dry_run:
            log.info(f"[DRYRUN] Would generate thumbnail: Thumbnail_{base_name}.png <- {filename}")
            generated += 1
            continue
        try:
            from PIL import Image
            img = Image.open(full_path)
            width, height = img.size
            if width > 640:
                img.thumbnail((640, int(height * (640 / width))), Image.Resampling.LANCZOS)
            img.save(thumb_path, "PNG", optimize=True)
            generated += 1
        except Exception as ex:
            log.warn(f"Failed generating thumbnail for {filename}: {ex}")
    log.info(f"Thumbnail generation complete: {generated} generated, {skipped} up-to-date")


MEDIA_STATUS_FIELDS = ["MOD_NAME", "HAS_IMAGE_PREPARED", "IMAGE_FILE"]
MEDIA_STATUS_DEFAULT = os.path.join(REPO_ROOT, "00_Images", "01_ImageWorkflow", "Data", "media-status.csv")


def media_status_path(engine) -> str:
    """Where SCRIPT-GenerateModImages.py writes media-status.csv (from its layout file, else the default)."""
    try:
        import json
        layout_path = os.path.join(REPO_ROOT, "00_Images", "01_ImageWorkflow", "modimage-layout.json")
        with open(layout_path, "r", encoding="utf-8") as f:
            value = str(json.load(f).get("paths", {}).get("media_status_csv", ""))
        if value:
            return os.path.normpath(os.path.join(REPO_ROOT, value))
    except Exception:
        pass
    return MEDIA_STATUS_DEFAULT


def read_media_status(path: str) -> Optional[bytes]:
    try:
        with open(path, "rb") as f:
            return f.read()
    except OSError:
        return None


def merge_media_status_bytes(old_bytes: Optional[bytes], new_bytes: bytes, bases: Set[str]) -> bytes:
    """Keep every row of the old file; replace or add only the rows for `bases` taken from the new file.

    The image script rewrites the whole file with only the mods it was asked about. This puts all the
    other rows back exactly as they were. Same header, same column order, UTF-8 (no BOM), CRLF line ends
    (what csv.DictWriter writes in SCRIPT-GenerateModImages.py). A new mod's row is inserted in the
    image script's own order (case-insensitive by name), an existing row keeps its place.
    """
    import csv
    if old_bytes is None:
        return new_bytes
    old_rows = list(csv.DictReader(io.StringIO(old_bytes.decode("utf-8-sig"), newline="")))
    new_rows = list(csv.DictReader(io.StringIO(new_bytes.decode("utf-8-sig"), newline="")))
    if not old_rows:
        return new_bytes
    for row in new_rows:
        name = (row.get("MOD_NAME") or "").strip()
        if not name or name not in bases:
            continue
        clean = {k: (row.get(k) or "") for k in MEDIA_STATUS_FIELDS}
        for idx, existing in enumerate(old_rows):
            if (existing.get("MOD_NAME") or "") == name:
                old_rows[idx] = clean
                break
        else:
            key = name.lower()
            at = len(old_rows)
            for idx, existing in enumerate(old_rows):
                if (existing.get("MOD_NAME") or "").lower() > key:
                    at = idx
                    break
            old_rows.insert(at, clean)
    out = io.StringIO(newline="")
    writer = csv.DictWriter(out, fieldnames=MEDIA_STATUS_FIELDS)
    writer.writeheader()
    for row in old_rows:
        writer.writerow({k: (row.get(k) or "") for k in MEDIA_STATUS_FIELDS})
    return out.getvalue().encode("utf-8")


def protect_media_status(path: str, before: Optional[bytes], bases: Set[str], dry_run: bool, log) -> None:
    """After one image-script run: put back every row it dropped (dry run: put the file back untouched)."""
    after = read_media_status(path)
    if after == before:
        return
    try:
        if dry_run:
            result = before
        else:
            result = merge_media_status_bytes(before, after if after is not None else b"", bases)
        if result is None:
            if os.path.isfile(path):
                os.remove(path)
        elif result != after:
            with open(path, "wb") as f:
                f.write(result)
        if dry_run:
            log.info("[ImageGen] media-status.csv left exactly as it was (dry run).")
        else:
            log.info("[ImageGen] media-status.csv: kept all other mods' rows; only this mod's row was updated.")
    except Exception as ex:
        log.warn(f"Could not merge media-status.csv ({ex}); restoring the previous file.")
        try:
            if before is not None:
                with open(path, "wb") as f:
                    f.write(before)
        except OSError as ex2:
            log.warn(f"Could not restore media-status.csv: {ex2}")


def make_scoped_image_step(engine, bases: Set[str]):
    """engine.generate_mod_images runs the image script for every changed mod; this one passes --mod.

    The image script rewrites media-status.csv with only the rows of the mods it was given, so each run is
    wrapped: the file is read first and the other rows are put back afterwards (see protect_media_status).
    """
    def scoped_images(dry_run: bool, log) -> None:
        script = os.path.join(engine.WORKFLOW_DIR, "SCRIPT-GenerateModImages.py")
        if not os.path.isfile(script):
            log.warn(f"Image generation script not found: {script}")
            return
        status_path = media_status_path(engine)
        for base in sorted(bases):
            cmd = [sys.executable, script, "--mod", base, "--changed-only"]
            if dry_run:
                cmd.append("--dry-run")
            log.info(f"Generating mod images: {' '.join(cmd)}")
            before = read_media_status(status_path)
            try:
                result = subprocess.run(cmd, check=False, capture_output=True, text=True)
                for line in (result.stdout or "").splitlines():
                    log.info(f"[ImageGen] {line}")
                for line in (result.stderr or "").splitlines():
                    if line.strip():
                        log.warn(f"[ImageGen] {line}")
                if result.returncode != 0:
                    log.warn(f"Image generation script exited with code {result.returncode}")
            except Exception as ex:
                log.warn(f"Failed to run image generation script: {ex}")
            finally:
                protect_media_status(status_path, before, {base}, dry_run, log)
    return scoped_images


# ---------------------------------------------------------------------------
# Site steps (06 Nexus, 06b 7DaysToDieMods, 06c matrix) - one mod
# ---------------------------------------------------------------------------
def site_steps(bases: Set[str], args, dry_run: bool) -> int:
    nexus = load_module(NEXUS_PATH, "nexus_step6_one")
    entries = [e for e in nexus.find_mod_entries() if e["base_name"] in bases]
    problems = 0

    print("\n" + "=" * 60)
    print("  STEP 6 - NEXUS PUBLISHHELP (one mod, no wipe of other packets)")
    print("=" * 60)
    if not entries:
        print("  Nothing to do: the mod is not in 03_ReleaseSource.")
    template_text = ""
    if entries and os.path.isfile(nexus.TEMPLATE_DETAILS_PATH):
        with open(nexus.TEMPLATE_DETAILS_PATH, "r", encoding="utf-8") as handle:
            template_text = handle.read()
    elif entries:
        print(f"  [WARN] Template not found: {nexus.TEMPLATE_DETAILS_PATH}")
        problems += 1
    mod_type_map = nexus.load_mod_type_map() if entries and template_text else {}
    for entry in (entries if template_text else []):
        base = entry["base_name"]
        if dry_run:
            print(f"  [DRYRUN] Would write PublishHelp/{base}.md")
            continue
        readme = nexus.load_readme_text(entry["folder_path"])
        if not readme:
            print(f"  [SKIP] {base}: no README.txt found")
            continue
        sections = nexus.parse_readme_sections(readme)
        mod_info = nexus.load_modinfo_xml(entry["folder_path"])
        listing_title = nexus.format_nexus_listing_title(base, mod_info)
        file_display_name = nexus.format_file_display_name(base, "3")
        short_desc = mod_info.get("description", "")
        full_desc = nexus.generate_bbcode_full_description(file_display_name, "3", short_desc, sections)
        file_desc = nexus.resolve_file_description(short_desc, nexus.extract_mod_type_from_readme(readme), mod_type_map)
        changelog = nexus.extract_changelog_entries(readme)
        packet = nexus.generate_details_md(
            template_text, mod_info, listing_title, short_desc, file_desc, changelog, full_desc, file_display_name
        )
        os.makedirs(nexus.PUBLISHHELP_DIR, exist_ok=True)
        with open(os.path.join(nexus.PUBLISHHELP_DIR, f"{base}.md"), "w", encoding="utf-8") as handle:
            handle.write(packet if packet.endswith("\n") else packet + "\n")
        print(f"  [PublishHelp] {base}")

    print("\n" + "=" * 60)
    print("  STEP 6b - 7DAYSTODIEMODS PUBLISHHELP (one mod, no wipe)")
    print("=" * 60)
    dtd = load_module(DTD_PUBLISHHELP_PATH, "dtd_publishhelp_one")
    config = dtd.load_config()
    defaults = config.get("defaults") if isinstance(config.get("defaults"), dict) else {}
    mods_cfg = config.get("mods") if isinstance(config.get("mods"), dict) else {}
    for entry in entries:
        base = entry["base_name"]
        if dry_run:
            print(f"  [DRYRUN] Would write 7DaysToDieMods PublishHelp/{base}.md")
            continue
        cfg_entry = mods_cfg.get(base, {})
        cfg_entry = cfg_entry if isinstance(cfg_entry, dict) else {}
        packet = dtd.build_packet(nexus, entry, cfg_entry, defaults)
        os.makedirs(dtd.PUBLISH_HELP_DIR, exist_ok=True)
        with open(os.path.join(dtd.PUBLISH_HELP_DIR, f"{base}.md"), "w", encoding="utf-8") as handle:
            handle.write(packet if packet.endswith("\n") else packet + "\n")
        print(f"  [PublishHelp] {base}")

    if args.skip_repos:
        print("  Skipping satellite repo step (--skip-repos).")
    else:
        print("\n  Satellite GitHub repo (creates a PUBLIC repo only if it does not exist yet; no Releases)...")
        updater = load_module(DTD_UPDATE_PATH, "dtd_update_one")
        for entry in entries:
            try:
                code = updater.process_mods(
                    dry_run=dry_run, repos_only=True, releases_only=False, only_mod=entry["base_name"]
                )
                if code != 0:
                    print("  [WARN] Satellite repo step had errors; PublishHelp packets were still written.")
            except Exception as exc:
                print(f"  [WARN] Satellite repo step skipped: {exc}")

    print("\n" + "=" * 60)
    print("  STEP 6c - PUBLISHING MATRIX SYNC (whole matrix, derived from Publish-State.json)")
    print("=" * 60)
    if args.skip_matrix:
        print("  Skipped (--skip-matrix).")
    elif dry_run:
        print(f"  [DRYRUN] Would run: {MATRIX_SCRIPT}")
    elif os.path.isfile(MATRIX_SCRIPT):
        result = subprocess.run([sys.executable, MATRIX_SCRIPT], check=False)
        if result.returncode != 0:
            print(f"  [WARN] Matrix sync exited with code {result.returncode}")
            problems += 1
    else:
        print(f"  [WARN] Not found: {MATRIX_SCRIPT}")
    return problems


def category_for_target(engine, target):
    """(effective scope, MOD_TYPE_ID) from the helper CSV, using the engine's shared scope logic."""
    try:
        _, rows = engine.load_compat_csv()
    except Exception:
        return "unknown", ""
    keys = {target["base"], *target.get("ids", [])}
    for row in rows:
        if str(row.get("MOD_NAME", "")).strip() in keys or str(row.get("FOLDER_BASE", "")).strip() in keys:
            return engine.effective_scope(row), (str(row.get("MOD_TYPE_ID", "")).strip() or "TBD")
    return "TBD", "TBD"  # no helper row yet


# ---------------------------------------------------------------------------
# The publish run (mirrors engine.run_pipeline, mode "full")
# ---------------------------------------------------------------------------
def run_publish(engine, real_scan, args, kind: str, target) -> int:
    dry_run = args.dry_run
    engine.FAIL_FAST_ENABLED = args.fail_fast
    engine.CURRENT_TRANSACTION = engine.create_transaction(args.transaction_rollback and not dry_run)
    run_success = False
    log = engine.Logger(verbose=args.verbose, dry_run=dry_run)
    label = "GigglePack" if kind == "pack" else target["base"]
    mode_label = f"full-one:{label}"
    log.info(f"Starting single-mod publish for: {label}")
    log.info("Scope policy: only AGF-/zzzAGF-/zzzzAGF-prefixed mods are managed in workspace and game folders")
    if dry_run:
        log.info("Dry-run mode enabled: no file system changes will be written")

    def bail(code: int = 1) -> int:
        log_path = log.write_log_file()
        manifest = engine.write_run_manifest(log, mode_label, dry_run, code, log_path)
        if log_path:
            print(f"Log file: {log_path}")
        if manifest:
            print(f"Run manifest: {manifest}")
        return code

    def notepad_ok_for_game() -> bool:
        return engine.ensure_notepadpp_closed_for_game_sync(dry_run, log)

    try:
        if not engine.validate_required_paths(strict=args.strict, log=log, mode="full"):
            log.error("Path validation failed in strict mode")
            return bail()
        engine.cleanup_game_quarantine(args.quarantine_retention_days, dry_run, log)
        if args.enforce_agf_csv and not engine.validate_agf_rows_in_csv(log):
            return bail()
        if args.preflight_write_check and not engine.run_writeability_preflight("full", dry_run, log):
            log.error("Preflight writeability check failed")
            return bail()

        # Which mods get the per-mod steps (sync, rename, README, promote, zip, site packets)?
        if kind == "mod":
            SCOPE.ids = set(target["ids"])
            per_mod = True
        else:
            members = pack_member_bases(engine, real_scan) if args.with_members else set()
            SCOPE.ids = set(members)
            per_mod = bool(members)
            if not args.with_members:
                log.info(
                    "GigglePack is a pack, not a mod folder: skipping per-mod sync/promote/README steps. "
                    "Members are used exactly as they are in 03_ReleaseSource (use --with-members to run "
                    "the per-mod steps for every member first)."
                )

        if per_mod:
            engine.generate_mod_images = make_scoped_image_step(engine, set(SCOPE.ids))
            with view(True):
                pulled: List[Tuple[str, str]] = []
                if not notepad_ok_for_game():
                    return bail()
                pulled.extend(engine.sync_game_and_draft(dry_run, log))

                plan = engine.plan_mod_folder_renames((engine.IN_PROGRESS,), log)
                if not engine.ensure_notepadpp_closed_for_version_bumps(plan, dry_run, log):
                    return bail()
                pre_promote_draft_renames = engine.rename_mod_folders_to_modinfo(
                    dry_run, log, mod_dirs=(engine.IN_PROGRESS,)
                )
                learn_renames(engine, pre_promote_draft_renames)
                engine.update_mod_loaded_references_for_renames(pre_promote_draft_renames, dry_run, log)
                engine.migrate_draft_promotion_baseline_for_renames(pre_promote_draft_renames, dry_run, log)

                engine.sync_draft_to_staging_latest(dry_run, log)
                engine.enforce_staging_major_policy(dry_run, log)

                plan = engine.plan_mod_folder_renames((engine.STAGING, engine.IN_PROGRESS), log)
                if not engine.ensure_notepadpp_closed_for_version_bumps(plan, dry_run, log):
                    return bail()
                pre_sync_staging = engine.rename_mod_folders_to_modinfo(dry_run, log, mod_dirs=(engine.STAGING,))
                pre_sync_draft = engine.rename_mod_folders_to_modinfo(dry_run, log, mod_dirs=(engine.IN_PROGRESS,))
                pre_sync_renames = pre_sync_staging + pre_sync_draft
                learn_renames(engine, pre_sync_renames)
                engine.update_mod_loaded_references_for_renames(pre_sync_renames, dry_run, log)

                if not notepad_ok_for_game():
                    return bail()
                pulled.extend(engine.sync_staging_and_game(dry_run, log))

                staging_renames = engine.prep_names_and_readmes_for_dirs((engine.STAGING,), dry_run, log)
                learn_renames(engine, staging_renames)
                engine.update_mod_loaded_references_for_renames(staging_renames, dry_run, log)
                engine.cleanup_legacy_4modders_renames_in_dir(engine.STAGING, dry_run, log)
                engine.cleanup_older_versions_in_dir(engine.STAGING, dry_run, log)
                engine.generate_mod_images(dry_run, log)
                if not notepad_ok_for_game():
                    return bail()
                engine.push_staging_mods_to_game(set(), dry_run, log, reason="mod image refresh")

                engine.promote_staging_to_publish_ready(dry_run, log)

                engine.cleanup_release_legacy_4modders_renames(dry_run, log)
                engine.cleanup_legacy_4modders_renames_in_dir(
                    engine.PUBLISH_READY, dry_run, log, staging_dir=engine.STAGING
                )
                engine.cleanup_older_versions_in_dir(engine.PUBLISH_READY, dry_run, log)

                release_renames = engine.rename_mod_folders_to_modinfo(
                    dry_run, log, mod_dirs=(engine.PUBLISH_READY,)
                )
                draft_renames = engine.rename_mod_folders_to_modinfo(dry_run, log, mod_dirs=(engine.IN_PROGRESS,))
                learn_renames(engine, release_renames + draft_renames)
                engine.cleanup_older_versions_in_dir(engine.IN_PROGRESS, dry_run, log)
                all_renames = pre_promote_draft_renames + release_renames + draft_renames
                # prune_to_mods_now=False: the one-mod view must not delete every other mod's CSV row.
                csv_rows = engine.normalize_compat_csv(
                    all_renames,
                    dry_run,
                    log,
                    mod_dirs=(engine.PUBLISH_READY, engine.IN_PROGRESS),
                    prune_to_mods_now=False,
                )
                engine.normalize_quote_files(csv_rows, all_renames, dry_run, log)
                engine.generate_mod_readmes(csv_rows, dry_run, log, mod_dirs=(engine.PUBLISH_READY,))
                engine.generate_mod_readmes(csv_rows, dry_run, log, mod_dirs=(engine.IN_PROGRESS,))
                engine.update_mod_loaded_references_for_renames(all_renames, dry_run, log)

                pulled = engine.remap_pulled_mods_after_renames(pulled, all_renames, log)
                if not notepad_ok_for_game():
                    return bail()
                engine.push_back_pulled_mods(pulled, dry_run, log)

        # ---- Packaging (full view where the output is pack-wide) ----
        with view(False):
            if kind == "mod":
                scoped_zips(engine, SCOPE.ids, dry_run, log)
            elif per_mod:
                scoped_zips(engine, SCOPE.ids, dry_run, log)
                pack_only_zip(engine, dry_run, log)
            else:
                pack_only_zip(engine, dry_run, log)

            # GigglePack action is fixed to "queue" for every run. It is never asked, never finalized,
            # and never appended: only the pending-changes queue is updated.
            log.info("GigglePack action fixed to 'queue': no prompt, no finalize, no append; updating pending changes queue only.")
            engine.update_gigglepack_pending_changes(dry_run, log, args.pending_updates_consolidation_label)
            log.action_needed("GigglePack release remains queued (this script always queues).")

        if SCOPE.ids:
            scoped_thumbnails(engine, SCOPE.ids, dry_run, log)
        with view(False):
            engine.generate_main_readme(dry_run, log)

        run_success = log.stats.errors == 0
    except Exception as ex:
        log.error(f"Single-mod publish aborted by unhandled exception: {ex}")
        return bail()
    finally:
        engine.finalize_transaction(success=run_success, log=log)

    print("\n=== RUN SUMMARY ===")
    for key, value in log.stats.__dict__.items():
        print(f"{key}: {value}")
    needed = log.get_action_needed_lines()
    if needed:
        print("\n=== ACTION NEEDED ===")
        for line in needed:
            print(f"- {line}")
    print("\n=== MOD CHANGES ===")
    for line in log.get_mod_change_summary_lines():
        print(line)

    site_problems = 0
    if kind == "mod" or SCOPE.ids:
        site_problems = site_steps(set(SCOPE.ids), args, dry_run)
    else:
        print("\nSteps 6 / 6b (Nexus and 7DaysToDieMods PublishHelp, satellite repo): not applicable to the pack itself.")
        if args.skip_matrix:
            print("Step 6c (publishing matrix): skipped (--skip-matrix).")
        elif dry_run:
            print(f"[DRYRUN] Step 6c would run: {MATRIX_SCRIPT}")
        elif os.path.isfile(MATRIX_SCRIPT):
            subprocess.run([sys.executable, MATRIX_SCRIPT], check=False)

    log_path = log.write_log_file()
    exit_code = 0 if log.stats.errors == 0 and site_problems == 0 else 1
    manifest = engine.write_run_manifest(log, mode_label, dry_run, exit_code, log_path)
    if log_path:
        print(f"Log file: {log_path}")
    if manifest:
        print(f"Run manifest: {manifest}")
    return exit_code


# ---------------------------------------------------------------------------
# CLI
# ---------------------------------------------------------------------------
def build_parser() -> argparse.ArgumentParser:
    p = argparse.ArgumentParser(
        description="Publish ONE mod (or the GigglePack) with the full publish flow. DRY RUN is the default."
    )
    p.add_argument("mod", nargs="?", default="", help="Mod folder name or short name (QuickAdmin), or GigglePack")
    p.add_argument("--dry-run", action=argparse.BooleanOptionalAction, default=True,
                   help="Show what would happen without writing anything (DEFAULT ON; use --live to publish)")
    p.add_argument("--live", action="store_true", help="Real run. Same as --no-dry-run. Starts immediately; there is no confirmation question.")
    p.add_argument("--list", action="store_true", help="List the names this script understands, then exit")
    p.add_argument("--with-members", action="store_true",
                   help="GigglePack only: also run the per-mod steps for every pack member first")
    p.add_argument("--pending-updates-consolidation-label", default="")
    p.add_argument("--skip-repos", action="store_true", help="Skip the satellite GitHub repo step (6b)")
    p.add_argument("--skip-matrix", action="store_true", help="Skip the publishing matrix sync (6c)")
    p.add_argument("--verbose", action="store_true")
    p.add_argument("--strict", action="store_true")
    p.add_argument("--fail-fast", action=argparse.BooleanOptionalAction, default=True)
    p.add_argument("--transaction-rollback", action=argparse.BooleanOptionalAction, default=True)
    p.add_argument("--quarantine-retention-days", type=int, default=7)
    p.add_argument("--enforce-agf-csv", action=argparse.BooleanOptionalAction, default=True)
    p.add_argument("--preflight-write-check", action=argparse.BooleanOptionalAction, default=True)
    return p


def main() -> int:
    args = build_parser().parse_args()
    if args.live:
        args.dry_run = False

    engine = load_module(ENGINE_PATH, "pipeline_engine_one")
    real_scan = install_scoped_scan(engine)

    if args.list:
        print("GigglePack   (pack-level; not a mod folder)")
        seen: Set[str] = set()
        for lane, folder, path in lane_listing(engine, real_scan):
            base, keys = short_names(engine, folder, path)
            if base in seen:
                continue
            seen.add(base)
            short = SCHEME_RE.match(base).group(1) if SCHEME_RE.match(base) else LEGACY_PREFIX_RE.sub("", base)
            print(f"{short:36s} {base}")
        return 0

    if not args.mod:
        print("ERROR: give a mod name, e.g.  07_publish_one_mod.py QuickAdmin   (or --list)")
        return 2

    kind, target = resolve_target(engine, real_scan, args.mod)

    print("=" * 66)
    print(f"  PUBLISH ONE: {'GigglePack (pack-level)' if kind == 'pack' else target['base']}")
    print(f"  MODE: {'DRY RUN - nothing will be written' if args.dry_run else 'LIVE - files WILL change'}")
    print("=" * 66)
    if kind == "mod":
        for lane, folder, _ in target["rows"]:
            print(f"  found in {lane}: {folder}")
        place = engine.gigglepack_place(target["base"])
        print(f"  GigglePack placement: {place or 'not in the pack'}")
        scope_value, type_id = category_for_target(engine, target)
        print(f"  Mod category: {scope_value}")
        if scope_value in ("TBD", "unknown") or type_id.upper() in ("TBD", "MISSINGDATA", "0", ""):
            print(
                "  [WARN] Category or MOD_TYPE_ID is TBD in HELPER_ModCompatibility.csv "
                "(needs Aurora's decision). This does not block publishing."
            )

    if not engine.acquire_run_lock():
        print(f"Another pipeline run is already active (lock file exists: {engine.RUN_LOCK_PATH}).")
        return 1
    try:
        return run_publish(engine, real_scan, args, kind, target)
    finally:
        engine.release_run_lock()


if __name__ == "__main__":
    sys.exit(main())