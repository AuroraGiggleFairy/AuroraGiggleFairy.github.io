
import io, os, sys
ROOT = r"C:\GitHub\7D2D-Mods"
WF = os.path.join(ROOT, "00_Support", "Automation", "workflow")
ENGINE = os.path.join(WF, "05_pipeline_engine.py")
PUBONE = os.path.join(WF, "07_publish_one_mod.py")
TEMPLATE = os.path.join(ROOT, "05_ReleaseData", "ReadmeSystem", "Templates", "TEMPLATE-MainReadMe-0GigglePack")
STEPS = os.path.join(WF, "Publish-Run-Steps.md")
OUTLINE = os.path.join(WF, "Workflow Outline of Main Script.md")

def load(path):
    with open(path, "r", encoding="utf-8", newline="") as f:
        text = f.read()
    nl = "\r\n" if "\r\n" in text else "\n"
    return text, nl

def rep(text, nl, old, new, label):
    old = old.replace("\n", nl)
    new = new.replace("\n", nl)
    count = text.count(old)
    if count != 1:
        raise SystemExit(f"ANCHOR FAIL ({count}): {label}")
    return text.replace(old, new)

def save(path, text):
    with open(path, "w", encoding="utf-8", newline="") as f:
        f.write(text)

# ---------------- ENGINE ----------------
t, nl = load(ENGINE)

t = rep(t, nl, r'''    "AGF-LootStaysOnEmpty",
})
''', r'''    "AGF-LootStaysOnEmpty",
})
GIGGLEPACK_LAWN_TRACTOR_MODINFO_PREFIX = "AGF-LawnTractor"
# Giggle Pack ships as three ready-to-unzip variants. All three share ONE Giggle Pack version and ONE changelog.
# Each row: (variant key, pack zip base name, download label, short main README description).
GIGGLEPACK_VARIANT_SERVER_EAC_FRIENDLY = "server-eac-friendly"
GIGGLEPACK_VARIANT_SERVER_EAC_OFF = "server-eac-off"
GIGGLEPACK_VARIANT_SERVER_CLIENT_EAC_OFF = "server-client-eac-off"
GIGGLEPACK_VARIANTS = (
    (
        GIGGLEPACK_VARIANT_SERVER_EAC_FRIENDLY,
        "00_GigglePack_ServerEACFriendly",
        "Giggle Pack: Server Side, EAC Friendly",
        "Install on the server only. XML mods only, so EAC can stay on. Joining players download nothing.",
    ),
    (
        GIGGLEPACK_VARIANT_SERVER_EAC_OFF,
        "00_GigglePack_ServerEACOff",
        "Giggle Pack: Server Side, EAC Off",
        "Install on the server only. Also has the server-side DLL mods, so EAC is off. Joining players download nothing.",
    ),
    (
        GIGGLEPACK_VARIANT_SERVER_CLIENT_EAC_OFF,
        "00_GigglePack_All",
        "Giggle Pack: Server & Client, EAC Off",
        "Every AGF mod. The host and every player install it, with EAC off.",
    ),
)
GIGGLEPACK_PACK_NAMES = tuple(row[1] for row in GIGGLEPACK_VARIANTS)
GIGGLEPACK_PACK_NAME_BY_VARIANT = {row[0]: row[1] for row in GIGGLEPACK_VARIANTS}
GIGGLEPACK_VARIANT_OPTIONAL_DIRS = (
    GAME_OPTIONALS_PRE33_DIR,
    GAME_OPTIONALS_REQUESTED_DIR,
    GAME_OPTIONALS_COMPAT_DIR,
    GAME_OPTIONALS_ADMIN_DIR,
)
''', "constants")

t = rep(t, nl, r'''@dataclass(frozen=True)
class GameFolderException:
''', r'''def is_gigglepack_lawn_tractor_mod(folder_name: str) -> bool:
    """Lawn Tractor mods and their patch guard need OCB Lawn Tractor, so the all-mods Giggle Pack keeps them in .Optionals-Compat."""
    if get_base_mod_name(folder_name) == LAWN_GUARD_NAME:
        return True
    return gigglepack_modinfo_name(folder_name).startswith(GIGGLEPACK_LAWN_TRACTOR_MODINFO_PREFIX)


_gigglepack_mod_type_cache: Optional[Dict[str, str]] = None


def gigglepack_mod_type_ids() -> Dict[str, str]:
    """MOD_NAME -> MOD_TYPE_ID from the compatibility CSV (read once)."""
    global _gigglepack_mod_type_cache
    if _gigglepack_mod_type_cache is None:
        type_ids: Dict[str, str] = {}
        try:
            _fields, rows = load_compat_csv()
            for row in rows:
                name = str(row.get("MOD_NAME", "")).strip()
                if name:
                    type_ids[name] = str(row.get("MOD_TYPE_ID", "")).strip()
        except Exception:
            type_ids = {}
        _gigglepack_mod_type_cache = type_ids
    return _gigglepack_mod_type_cache


def gigglepack_mod_dir(folder_name: str) -> str:
    """Folder on disk for a pack mod (ReleaseSource first), or empty when it is not on disk."""
    for root in (PUBLISH_READY, STAGING, IN_PROGRESS, BACKPACK_FINAL_DIR):
        candidate = os.path.join(root, folder_name)
        if os.path.isdir(candidate):
            return candidate
    return ""


def gigglepack_folder_has_dll(folder_name: str) -> Optional[bool]:
    """True when the mod folder has a .dll anywhere inside it, False when it has none, None when the folder is not on disk."""
    mod_dir = gigglepack_mod_dir(folder_name)
    if not mod_dir:
        return None
    for _root, _dirs, files in os.walk(mod_dir):
        if any(name.lower().endswith(".dll") for name in files):
            return True
    return False


def gigglepack_needs_eac_off(folder_name: str) -> bool:
    """True when a mod cannot ship in the EAC Friendly Giggle Pack.

    A .dll in the mod folder, or a compatibility CSV MOD_TYPE_ID of 2, 3, or 4, means EAC off.
    A mod that is missing from disk and has no type 1 row also counts as EAC off (safe side).
    """
    has_dll = gigglepack_folder_has_dll(folder_name)
    if has_dll:
        return True
    type_id = gigglepack_mod_type_ids().get(gigglepack_modinfo_name(folder_name), "")
    if type_id in ("2", "3", "4"):
        return True
    if has_dll is False:
        return False
    return type_id != "1"


def gigglepack_variant_place(folder_name: str, variant: str) -> str:
    """Where a mod sits in one Giggle Pack variant: "root", a .Optionals-* folder name, or empty when that variant leaves it out."""
    place = gigglepack_place(folder_name)
    if not place:
        return ""
    server_only = variant in (GIGGLEPACK_VARIANT_SERVER_EAC_FRIENDLY, GIGGLEPACK_VARIANT_SERVER_EAC_OFF)
    if is_gigglepack_lawn_tractor_mod(folder_name):
        return "" if server_only else GAME_OPTIONALS_COMPAT_DIR
    if place == "client":
        return "" if server_only else "root"
    if variant == GIGGLEPACK_VARIANT_SERVER_EAC_FRIENDLY:
        if place == "admin" or gigglepack_needs_eac_off(folder_name):
            return ""
    if place == "root":
        return "root"
    return {
        "pre33": GAME_OPTIONALS_PRE33_DIR,
        "requested": GAME_OPTIONALS_REQUESTED_DIR,
        "compat": GAME_OPTIONALS_COMPAT_DIR,
        "admin": GAME_OPTIONALS_ADMIN_DIR,
    }.get(place, "")


def build_gigglepack_variant_pack(
    variant: str,
    pack_name: str,
    folders: List[str],
) -> Tuple[str, List[str], Optional[Dict[str, List[str]]]]:
    """One Giggle Pack variant zip: root mods load in Mods, .Optionals-* folders stay off until moved out."""
    root: List[str] = []
    optionals: Dict[str, List[str]] = {name: [] for name in GIGGLEPACK_VARIANT_OPTIONAL_DIRS}
    seen: Set[str] = set()
    for folder in folders:
        if folder in seen:
            continue
        seen.add(folder)
        spot = gigglepack_variant_place(folder, variant)
        if spot == "root":
            root.append(folder)
        elif spot in optionals:
            optionals[spot].append(folder)
    kept = {name: mods for name, mods in optionals.items() if mods}
    return pack_name, root, kept or None


def gigglepack_versioned_zip_name(pack_name: str, release_version: str) -> str:
    """AGF-GigglePack-vX.Y.Z.zip for the all-mods pack (unchanged), AGF-GigglePack-{Variant}-vX.Y.Z.zip for the others."""
    if f"{pack_name}.zip" == GIGGLEPACK_CANONICAL_ZIP:
        return f"{GIGGLEPACK_VERSIONED_ZIP_PREFIX}{release_version}.zip"
    suffix = pack_name.replace("00_GigglePack_", "", 1)
    return f"AGF-GigglePack-{suffix}-v{release_version}.zip"


def build_gigglepack_download_line(release_version: str) -> str:
    """Main README Giggle Pack download block: one shared version, three download buttons."""
    lines: List[str] = []
    if release_version:
        lines.append(f"**GigglePack v{release_version}** - pick the one download that matches your setup:")
    else:
        lines.append("Pick the one download that matches your setup:")
    lines.append("")
    for _variant, pack_name, label, description in GIGGLEPACK_VARIANTS:
        lines.append(f"- [**\u2b07\ufe0f {label}**]({zip_download_link(pack_name + '.zip')}) - {description}")
    lines.append("")
    lines.append("Folders that start with a dot (like .Optionals-Admin) stay off until you move a mod out of them into your Mods folder.")
    return "\n".join(lines)


def gigglepack_download_text_lines() -> List[str]:
    """Plain-text download lines for the fallback Discord post."""
    return [
        f"Download ({label}): {zip_download_link(pack_name + '.zip')}"
        for _variant, pack_name, label, _description in GIGGLEPACK_VARIANTS
    ]


@dataclass(frozen=True)
class GameFolderException:
''', "helpers")

t = rep(t, nl, r'''    giggle_root: List[str] = []
    giggle_client: List[str] = []
    giggle_pre33: List[str] = list(backpackplus_mods)
    giggle_requested: List[str] = []
    giggle_compat: List[str] = []
    giggle_admin: List[str] = []
    for folder in all_folders:
        place = gigglepack_place(folder)
        if place == "root":
            giggle_root.append(folder)
        elif place == "client":
            giggle_client.append(folder)
        elif place == "requested":
            giggle_requested.append(folder)
        elif place == "compat":
            giggle_compat.append(folder)
        elif place == "admin":
            giggle_admin.append(folder)
    giggle_optionals = {
        GAME_OPTIONALS_CLIENT_DIR: giggle_client,
        GAME_OPTIONALS_PRE33_DIR: giggle_pre33,
        GAME_OPTIONALS_REQUESTED_DIR: giggle_requested,
        GAME_OPTIONALS_COMPAT_DIR: giggle_compat,
        GAME_OPTIONALS_ADMIN_DIR: giggle_admin,
    }
    giggle_optionals = {k: v for k, v in giggle_optionals.items() if v}
    packs.append(("00_GigglePack_All", giggle_root, giggle_optionals or None))
''', r'''    # Giggle Pack: three variant zips (Server EAC Friendly, Server EAC Off, Server & Client EAC Off = all mods).
    giggle_candidates: List[str] = list(all_folders)
    for folder in backpackplus_mods:
        if folder not in giggle_candidates:
            giggle_candidates.append(folder)
    if any(is_gigglepack_lawn_tractor_mod(f) for f in giggle_candidates) and not any(
        get_base_mod_name(f) == LAWN_GUARD_NAME for f in giggle_candidates
    ):
        guard_path = find_lawn_guard_dir()
        if guard_path:
            giggle_candidates.append(os.path.basename(guard_path))
    for variant_key, variant_pack_name, _label, _description in GIGGLEPACK_VARIANTS:
        packs.append(build_gigglepack_variant_pack(variant_key, variant_pack_name, giggle_candidates))
''', "build_pack_definitions")

t = rep(t, nl, r'''    if dry_run:
        log.info(f"[DRYRUN] Would copy {GIGGLEPACK_CANONICAL_ZIP} -> {versioned_zip_name}")
    else:
        shutil.copy2(canonical_zip_path, versioned_zip_path)
''', r'''    variant_versioned_zips: Dict[str, str] = {}
    for _variant_key, variant_pack_name, _label, _description in GIGGLEPACK_VARIANTS:
        variant_source_name = f"{variant_pack_name}.zip"
        variant_target_name = gigglepack_versioned_zip_name(variant_pack_name, release_version)
        variant_versioned_zips[variant_pack_name] = variant_target_name
        variant_source_path = os.path.join(ZIP_OUTPUT, variant_source_name)
        if dry_run:
            log.info(f"[DRYRUN] Would copy {variant_source_name} -> {variant_target_name}")
        elif os.path.isfile(variant_source_path):
            shutil.copy2(variant_source_path, os.path.join(ZIP_OUTPUT, variant_target_name))
        else:
            log.warn(f"GigglePack variant zip missing, versioned copy skipped: {variant_source_name}")
''', "versioned copy")

t = rep(t, nl, r'''        "versioned_zip": versioned_zip_name,
''', r'''        "versioned_zip": versioned_zip_name,
        "variant_zips": variant_versioned_zips,
''', "state payload")

t = rep(t, nl, r'''            f"Download: {zip_download_link(GIGGLEPACK_CANONICAL_ZIP)}",
''', r'''            *gigglepack_download_text_lines(),
''', "fallback discord")

t = rep(t, nl, r'''        "DOWNLOAD_FILE_LABEL": release_file_label,
''', r'''        "DOWNLOAD_FILE_LABEL": release_file_label,
        "SERVER_EAC_FRIENDLY_URL": zip_download_link(
            GIGGLEPACK_PACK_NAME_BY_VARIANT[GIGGLEPACK_VARIANT_SERVER_EAC_FRIENDLY] + ".zip"
        ),
        "SERVER_EAC_OFF_URL": zip_download_link(GIGGLEPACK_PACK_NAME_BY_VARIANT[GIGGLEPACK_VARIANT_SERVER_EAC_OFF] + ".zip"),
        "SERVER_CLIENT_EAC_OFF_URL": zip_download_link(
            GIGGLEPACK_PACK_NAME_BY_VARIANT[GIGGLEPACK_VARIANT_SERVER_CLIENT_EAC_OFF] + ".zip"
        ),
''', "discord tokens")

t = rep(t, nl, '''    giggle_download_label = f"[**\u2b07\ufe0f DOWNLOAD ALL AGF MODS**]({zip_download_link('00_GigglePack_All.zip')})"
    if giggle_release_version:
        giggle_download_label += f" **(GigglePack v{giggle_release_version})**"
''', r'''    giggle_download_label = build_gigglepack_download_line(giggle_release_version)
''', "readme label")

t = rep(t, nl, r'''    record("client and both share the client optional", set(giggle_optionals.get(".Optionals-Client", [])) == {
        "AGF-V3-CLIENT-MapPlus-v1.1.2",
        "AGF-V3-BOTH-Toolbelt12Slots-v2.3.0",
    })
''', r'''    record(
        "client and both load from the all-mods gigglepack root",
        {"AGF-V3-CLIENT-MapPlus-v1.1.2", "AGF-V3-BOTH-Toolbelt12Slots-v2.3.0"} <= set(giggle_roots)
        and ".Optionals-Client" not in giggle_optionals,
    )
    record("all three gigglepack variant zips are defined", all(name in packs for name in GIGGLEPACK_PACK_NAMES))
''', "selftest client")

t = rep(t, nl, r'''    record("menu colors zip inside HUDPlus/.OptionalColors only", self_test_hudplus_color_folder_zip(log))

    log.info(f"self-test summary: passed={passed}, failed={failed}")
''', r'''    record("menu colors zip inside HUDPlus/.OptionalColors only", self_test_hudplus_color_folder_zip(log))

    for check_name, check_ok in self_test_gigglepack_variants(log):
        record(check_name, check_ok)

    log.info(f"self-test summary: passed={passed}, failed={failed}")
''', "selftest hook")

t = rep(t, nl, r'''def run_self_tests(log: Logger) -> bool:
''', r'''def self_test_gigglepack_live_active_build() -> List[Tuple[str, bool]]:
    """Read-only check on the real Active Build folder names. Nothing is written."""
    if not os.path.isdir(STAGING):
        return [("live active build gigglepack check skipped (no Active Build folder)", True)]
    folders = sorted(
        name
        for name in os.listdir(STAGING)
        if os.path.isdir(os.path.join(STAGING, name)) and name.startswith(AGF_PREFIXES) and not is_hudplus_color_mod(name)
    )
    packs = {name: (roots, optionals or {}) for name, roots, optionals in build_pack_definitions(folders)}
    all_name = GIGGLEPACK_PACK_NAME_BY_VARIANT[GIGGLEPACK_VARIANT_SERVER_CLIENT_EAC_OFF]
    friendly_name = GIGGLEPACK_PACK_NAME_BY_VARIANT[GIGGLEPACK_VARIANT_SERVER_EAC_FRIENDLY]
    all_roots, all_optionals = packs.get(all_name, ([], {}))
    counts: Dict[str, int] = {}
    for folder in list(all_roots) + [f for mods in all_optionals.values() for f in mods]:
        counts[folder] = counts.get(folder, 0) + 1
    lawn = {f for f in folders if is_gigglepack_lawn_tractor_mod(f)}
    admin = {f for f in folders if readme_scope_from_folder(f) == "ADMIN"}
    requested = {f for f in folders if gigglepack_place(f) == "requested"}
    friendly_roots, friendly_optionals = packs.get(friendly_name, ([], {}))
    friendly_all = list(friendly_roots) + [f for mods in friendly_optionals.values() for f in mods]
    return [
        (
            f"live active build: all {len(folders)} mods are in the all-mods gigglepack exactly once",
            bool(folders) and all(counts.get(f, 0) == 1 for f in folders),
        ),
        ("live active build: lawn tractor mods sit in .Optionals-Compat", lawn <= set(all_optionals.get(GAME_OPTIONALS_COMPAT_DIR, []))),
        ("live active build: admin mods sit in .Optionals-Admin", admin == set(all_optionals.get(GAME_OPTIONALS_ADMIN_DIR, []))),
        ("live active build: requested mods sit in .Optionals-Requested", requested == set(all_optionals.get(GAME_OPTIONALS_REQUESTED_DIR, []))),
        ("live active build: no DLL mod in the EAC friendly gigglepack", not any(gigglepack_folder_has_dll(f) for f in friendly_all)),
    ]


def self_test_gigglepack_variants(log: Logger) -> List[Tuple[str, bool]]:
    """Build and zip the three Giggle Pack variants from temp fixtures and check where every mod lands."""
    global PUBLISH_READY, ZIP_OUTPUT, STAGING, IN_PROGRESS, BACKPACK_FINAL_DIR
    results: List[Tuple[str, bool]] = list(self_test_gigglepack_live_active_build())
    saved_paths = (PUBLISH_READY, ZIP_OUTPUT, STAGING, IN_PROGRESS, BACKPACK_FINAL_DIR)
    xml_only = "AGF-V3-SERVER-XmlOnly-v1.0.0"
    dll_server = "AGF-V3-SERVER-DllServer-v1.0.0"
    requested = "AGF-V3-SERVER-SmallerInteractionPrompt-v2.0.2"
    client_only = "AGF-V3-CLIENT-ClientOnly-v1.0.0"
    both_sides = "AGF-V3-BOTH-BothSides-v1.0.0"
    admin_tool = "AGF-V3-ADMIN-AdminTool-v1.0.0"
    xml_compat = "zzzzzAGF-V3-COMPAT-XmlCompat-v1.0.0"
    lawn_guard = "0AGF-V3-CLIENT-LawnTractorPatchGuard-v1.0.2"
    lawn_fix = "zzzAGF-V3-CLIENT-LawnTractorV3Fix-v1.1.0"
    lawn_simple = "zzzAGF-V3-CLIENT-LawnTractorV3Simplified-v1.0.0"
    fixtures = {
        xml_only: ("AGF-XmlOnly", False),
        dll_server: ("AGF-DllServer", True),
        requested: ("AGF-SmallerInteractionPrompt", False),
        client_only: ("AGF-ClientOnly", True),
        both_sides: ("AGF-BothSides", True),
        admin_tool: ("AGF-AdminTool", True),
        xml_compat: ("AGF-COMPAT-XmlCompat", False),
        lawn_guard: ("AGF-LawnTractorPatchGuard", True),
        lawn_fix: ("AGF-LawnTractorV3Fix", True),
        lawn_simple: ("AGF-LawnTractorV3Simplified", False),
    }
    expected = {
        GIGGLEPACK_VARIANT_SERVER_EAC_FRIENDLY: {
            "root": {xml_only},
            GAME_OPTIONALS_REQUESTED_DIR: {requested},
            GAME_OPTIONALS_COMPAT_DIR: {xml_compat},
        },
        GIGGLEPACK_VARIANT_SERVER_EAC_OFF: {
            "root": {xml_only, dll_server},
            GAME_OPTIONALS_REQUESTED_DIR: {requested},
            GAME_OPTIONALS_COMPAT_DIR: {xml_compat},
            GAME_OPTIONALS_ADMIN_DIR: {admin_tool},
        },
        GIGGLEPACK_VARIANT_SERVER_CLIENT_EAC_OFF: {
            "root": {xml_only, dll_server, client_only, both_sides},
            GAME_OPTIONALS_REQUESTED_DIR: {requested},
            GAME_OPTIONALS_COMPAT_DIR: {xml_compat, lawn_guard, lawn_fix, lawn_simple},
            GAME_OPTIONALS_ADMIN_DIR: {admin_tool},
        },
    }
    with tempfile.TemporaryDirectory() as temp_root:
        try:
            PUBLISH_READY = os.path.join(temp_root, "release")
            STAGING = PUBLISH_READY
            IN_PROGRESS = os.path.join(temp_root, "draft")
            BACKPACK_FINAL_DIR = os.path.join(temp_root, "backpacks")
            ZIP_OUTPUT = os.path.join(temp_root, "zips")
            os.makedirs(ZIP_OUTPUT, exist_ok=True)
            for folder, (mod_name, has_dll) in fixtures.items():
                atomic_write_text(
                    os.path.join(PUBLISH_READY, folder, "ModInfo.xml"),
                    f"<xml>\n  <Name value=\"{mod_name}\"/>\n  <Version value=\"1.0.0\"/>\n</xml>\n",
                    encoding="utf-8",
                )
                if has_dll:
                    atomic_write_text(os.path.join(PUBLISH_READY, folder, "Fixture.dll"), "fixture\n", encoding="utf-8")
            folders = collect_publishready_folders()
            results.append(("gigglepack variant fixtures are release folders", set(folders) == set(fixtures)))
            packs = {name: (roots, optionals or {}) for name, roots, optionals in build_pack_definitions(folders)}
            for variant_key, pack_name, label, _description in GIGGLEPACK_VARIANTS:
                roots, optionals = packs.get(pack_name, ([], {}))
                actual: Dict[str, Set[str]] = {"root": set(roots)}
                actual.update({name: set(mods) for name, mods in optionals.items()})
                results.append((f"{label}: exact mod placement", actual == expected[variant_key]))
                names: List[str] = []
                if zip_category(pack_name, roots, optionals or None, False, log):
                    zip_path = os.path.join(ZIP_OUTPUT, f"{pack_name}.zip")
                    if os.path.isfile(zip_path):
                        with zipfile.ZipFile(zip_path) as zipf:
                            names = zipf.namelist()
                results.append((f"{label}: zip is written", bool(names)))
                spots_by_mod: Dict[str, Set[str]] = {}
                for entry in names:
                    parts = entry.split("/")
                    if parts[0].startswith(".") and len(parts) > 2:
                        spots_by_mod.setdefault(parts[1], set()).add(parts[0])
                    else:
                        spots_by_mod.setdefault(parts[0], set()).add("root")
                zip_layout: Dict[str, Set[str]] = {}
                for mod_folder, spots in spots_by_mod.items():
                    for spot in spots:
                        zip_layout.setdefault(spot, set()).add(mod_folder)
                results.append((f"{label}: zip layout matches the placement", zip_layout == expected[variant_key]))
                results.append((f"{label}: every mod appears once", all(len(s) == 1 for s in spots_by_mod.values())))
                if variant_key == GIGGLEPACK_VARIANT_SERVER_EAC_FRIENDLY:
                    results.append((f"{label}: no DLL anywhere in the zip", not any(n.lower().endswith(".dll") for n in names)))
                if variant_key == GIGGLEPACK_VARIANT_SERVER_EAC_OFF:
                    results.append(
                        (
                            f"{label}: no client or both mods",
                            not any(readme_scope_from_folder(f) in ("CLIENT", "BOTH") for f in spots_by_mod),
                        )
                    )
                if variant_key == GIGGLEPACK_VARIANT_SERVER_CLIENT_EAC_OFF:
                    results.append((f"{label}: carries every mod", set(spots_by_mod) == set(fixtures)))
            results.append(
                (
                    "all-mods versioned zip name is unchanged",
                    gigglepack_versioned_zip_name("00_GigglePack_All", "1.2.3") == "AGF-GigglePack-v1.2.3.zip",
                )
            )
            results.append(
                (
                    "server variant versioned zip name",
                    gigglepack_versioned_zip_name("00_GigglePack_ServerEACOff", "1.2.3") == "AGF-GigglePack-ServerEACOff-v1.2.3.zip",
                )
            )
            results.append(("individual mod zip is still built", zip_mod_folder(xml_only, False, log)[1]))
            results.append(
                ("category download zips are still defined", all(name in packs for _key, name, _label in SECTION_DOWNLOAD_PACKS))
            )
        finally:
            PUBLISH_READY, ZIP_OUTPUT, STAGING, IN_PROGRESS, BACKPACK_FINAL_DIR = saved_paths
    return results


def run_self_tests(log: Logger) -> bool:
''', "selftest funcs")

save(ENGINE, t)
print("engine patched")

# ---------------- 07 publish one ----------------
t, nl = load(PUBONE)
t = rep(t, nl, r'''    """GigglePack publish: rebuild only 00_GigglePack_All.zip (plus the legacy snapshot if it is missing)."""
    log.info("Step 6 (GigglePack): rebuild 00_GigglePack_All.zip only")
''', r'''    """GigglePack publish: rebuild only the three Giggle Pack variant zips (plus the legacy snapshot if it is missing)."""
    log.info("Step 6 (GigglePack): rebuild the three Giggle Pack variant zips only: " + ", ".join(engine.GIGGLEPACK_PACK_NAMES))
''', "pubone doc")
t = rep(t, nl, r'''            if pack_name != "00_GigglePack_All":
                continue
''', r'''            if pack_name not in engine.GIGGLEPACK_PACK_NAMES:
                continue
''', "pubone filter")
save(PUBONE, t)
print("07 patched")

# ---------------- template comment ----------------
t, nl = load(TEMPLATE)
t = rep(t, nl, '''    {{CATEGORY_DOWNLOAD_LINE}}
        The download button with version number appended.
        Example: "[**\u2b07\ufe0f DOWNLOAD ALL AGF MODS**](https://...) **(GigglePack v1.5.0)**"
''', '''    {{CATEGORY_DOWNLOAD_LINE}}
        The shared GigglePack version plus three download buttons, one per variant
        (Server Side EAC Friendly, Server Side EAC Off, Server & Client EAC Off = all mods).
        Built by build_gigglepack_download_line() from GIGGLEPACK_VARIANTS in 05_pipeline_engine.py.
        Example:
          **GigglePack v1.5.0** - pick the one download that matches your setup:
          - [**\u2b07\ufe0f Giggle Pack: Server Side, EAC Friendly**](https://.../00_GigglePack_ServerEACFriendly.zip) - ...
          - [**\u2b07\ufe0f Giggle Pack: Server Side, EAC Off**](https://.../00_GigglePack_ServerEACOff.zip) - ...
          - [**\u2b07\ufe0f Giggle Pack: Server & Client, EAC Off**](https://.../00_GigglePack_All.zip) - ...
''', "template placeholder doc")
t = rep(t, nl, '''    \u2b07\ufe0f DOWNLOAD ALL AGF MODS (GigglePack v1.5.0)
''', '''    GigglePack v1.5.0 - pick the one download that matches your setup:
    - Giggle Pack: Server Side, EAC Friendly
    - Giggle Pack: Server Side, EAC Off
    - Giggle Pack: Server & Client, EAC Off
''', "template structure doc")
save(TEMPLATE, t)
print("template patched")

# ---------------- docs ----------------
t, nl = load(STEPS)
t = rep(t, nl, r'''| GigglePack canonical | `00_GigglePack_All.zip` | Root mods + all `.Optionals-{Category}` subfolders |
| GigglePack versioned | `AGF-GigglePack-v{X}.{Y}.{Z}.zip` | Same as canonical, named for this release |
''', r'''| GigglePack: Server Side, EAC Friendly | `00_GigglePack_ServerEACFriendly.zip` | SERVER mods with no DLL in the root; XML-only `.Optionals-Requested` / `.Optionals-Compat` / `.Optionals-Pre3.3` |
| GigglePack: Server Side, EAC Off | `00_GigglePack_ServerEACOff.zip` | All SERVER mods (XML + DLL) in the root; `.Optionals-Requested` / `.Optionals-Compat` / `.Optionals-Admin` / `.Optionals-Pre3.3` |
| GigglePack canonical: Server & Client, EAC Off | `00_GigglePack_All.zip` | Every mod: SERVER + CLIENT + BOTH in the root; Lawn Tractor + COMPAT in `.Optionals-Compat`, ADMIN in `.Optionals-Admin`, requested in `.Optionals-Requested`, `.Optionals-Pre3.3` |
| GigglePack versioned | `AGF-GigglePack-v{X}.{Y}.{Z}.zip`, `AGF-GigglePack-ServerEACFriendly-v{X}.{Y}.{Z}.zip`, `AGF-GigglePack-ServerEACOff-v{X}.{Y}.{Z}.zip` | Copies of the three variant zips, named for this release (one shared version) |
''', "steps table")
save(STEPS, t)
t, nl = load(OUTLINE)
t = rep(t, nl, r'''1. After pack zips are created, treat `00_GigglePack_All.zip` as the canonical build source.
''', r'''1. After pack zips are created, treat `00_GigglePack_All.zip` (Server & Client, EAC Off = every mod) as the canonical build source. The two server-side variants (`00_GigglePack_ServerEACFriendly.zip`, `00_GigglePack_ServerEACOff.zip`) share the same version and changelog and get their own versioned copies.
''', "outline")
save(OUTLINE, t)
print("docs patched")
