"""Local Playwright runner for 7DaysToDieMods listings (no Cursor Agent).

Uses **Google Chrome** (not bundled Chromium) and prefers your already-logged-in
Chrome via DevTools CDP (port 9222).

Commands:
  login                         Optional: log in inside a Chrome automation profile
  create <modBase>              Prep + create draft + fill → stop at publish glance
  update <modBase>              Prep + refresh description/images (optional zip/changelog)

Typical use (already logged into Chrome):
  1) Close Chrome, then RUN-7dtdmods-StartChromeDebug.bat
  2) RUN-7dtdmods-Create.bat AGF-VP-CraftStackEngBattCells

Or if Chrome is already running with --remote-debugging-port=9222, just run create/update.

By default never clicks final Publish / agree.
Pass --publish only when the user explicitly asked to publish that run.
Requires: pip install playwright
"""
from __future__ import annotations

import argparse
import json
import os
import re
import socket
import subprocess
import sys
import time
from dataclasses import dataclass
from pathlib import Path

HERE = Path(__file__).resolve().parent
UPLOAD = HERE / "_listing_upload"
PROFILE = HERE / "_playwright_profile"
CONFIG_PATH = HERE / "7dtdmods-config.json"
PREP = HERE / "SCRIPT-PrepListingUpload.py"

SITE = "https://7daystodiemods.com"
API = "https://api.7daystodiemods.com"
GAME_ID = "01KJ17JZEVXHAX9SH1VNMKZFMC"
DEFAULT_CDP = "http://127.0.0.1:9222"
CDP_PORT = 9222


def load_json(path: Path) -> dict:
    return json.loads(path.read_text(encoding="utf-8"))


def save_json(path: Path, data: dict) -> None:
    path.write_text(json.dumps(data, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


def port_open(host: str = "127.0.0.1", port: int = CDP_PORT) -> bool:
    with socket.socket(socket.AF_INET, socket.SOCK_STREAM) as s:
        s.settimeout(0.4)
        return s.connect_ex((host, port)) == 0


def find_chrome_exe() -> Path | None:
    candidates = [
        Path(os.environ.get("PROGRAMFILES", r"C:\Program Files"))
        / "BraveSoftware/Brave-Browser/Application/brave.exe",
        Path(os.environ.get("PROGRAMFILES(X86)", r"C:\Program Files (x86)"))
        / "BraveSoftware/Brave-Browser/Application/brave.exe",
        Path(os.environ.get("LOCALAPPDATA", "")) / "BraveSoftware/Brave-Browser/Application/brave.exe",
        Path(os.environ.get("PROGRAMFILES", r"C:\Program Files"))
        / "Google/Chrome/Application/chrome.exe",
        Path(os.environ.get("PROGRAMFILES(X86)", r"C:\Program Files (x86)"))
        / "Google/Chrome/Application/chrome.exe",
        Path(os.environ.get("LOCALAPPDATA", "")) / "Google/Chrome/Application/chrome.exe",
    ]
    for p in candidates:
        if p.is_file():
            return p
    return None


def chrome_user_data_dir() -> Path:
    # Dedicated automation profile: allows Brave automation to run alongside personal Brave
    # without closing or interrupting personal browser windows.
    auto_profile = HERE.parent.parent / "_brave_profile"
    auto_profile.mkdir(parents=True, exist_ok=True)
    return auto_profile


def run_prep(mod: str) -> dict:
    cmd = [sys.executable, str(PREP), mod]
    print("prep:", " ".join(cmd))
    subprocess.check_call(cmd, cwd=str(HERE))
    fill_path = UPLOAD / "fill.json"
    if not fill_path.is_file():
        raise SystemExit("prep did not write fill.json")
    return load_json(fill_path)


def load_fill(mod: str | None, *, do_prep: bool) -> dict:
    if do_prep:
        if not mod:
            raise SystemExit("mod base required for prep")
        return run_prep(mod)
    fill_path = UPLOAD / "fill.json"
    if not fill_path.is_file():
        raise SystemExit(f"Missing {fill_path} — run with prep or pass --prep")
    return load_json(fill_path)


def ensure_playwright():
    try:
        from playwright.sync_api import sync_playwright  # noqa: F401
    except ImportError as e:
        raise SystemExit(
            "Playwright not installed. Run:\n"
            "  python -m pip install playwright"
        ) from e


@dataclass
class BrowserSession:
    """Owns Playwright browser/context. close() only kills browsers we launched."""

    playwright: object
    context: object
    page: object
    mode: str  # "cdp" | "launch"
    browser: object | None = None

    def close(self) -> None:
        if self.mode == "cdp":
            # Leave Chrome/Brave running in the background; do not call self.browser.close()
            # because that terminates the remote browser process and forces a focus-stealing relaunch.
            return
        try:
            self.context.close()
        except Exception:
            pass


def try_connect_cdp(playwright, cdp_url: str) -> BrowserSession | None:
    if not port_open():
        return None
    try:
        browser = playwright.chromium.connect_over_cdp(cdp_url)
        context = browser.contexts[0] if browser.contexts else browser.new_context()
        page = context.pages[0] if context.pages else context.new_page()
        try:
            page.add_init_script("""
                window.addEventListener('beforeunload', (e) => {
                    delete e['returnValue'];
                }, { capture: true });
                Object.defineProperty(window, 'onbeforeunload', {
                    get: () => null,
                    set: () => {}
                });
            """)
        except Exception:
            pass
        print(f"attached to Chrome via CDP {cdp_url}")
        return BrowserSession(
            playwright=playwright,
            context=context,
            page=page,
            mode="cdp",
            browser=browser,
        )
    except Exception as e:
        print(f"CDP connect failed ({e})")
        return None


def start_system_chrome_debug(minimized: bool = False) -> bool:
    """Launch Brave with remote debugging using the dedicated automation profile."""
    exe = find_chrome_exe()
    if not exe:
        print("Brave.exe not found")
        return False
    user_data = chrome_user_data_dir()
    cmd = [
        str(exe),
        f"--remote-debugging-port={CDP_PORT}",
        "--remote-allow-origins=*",
        f"--user-data-dir={user_data}",
        "--profile-directory=Default",
        "--no-first-run",
        "--no-default-browser-check",
        "--disable-background-mode",
    ]
    if minimized:
        cmd.append("--start-minimized")
    cmd.append(f"{SITE}/mods")

    print("starting Brave with debugging:", " ".join(cmd[:3]), "...")
    startupinfo = None
    if sys.platform == "win32" and minimized:
        startupinfo = subprocess.STARTUPINFO()
        startupinfo.dwFlags |= subprocess.STARTF_USESHOWWINDOW
        startupinfo.wShowWindow = 7  # SW_SHOWMINNOACTIVE: minimized, does not steal window focus
    subprocess.Popen(
        cmd,
        stdout=subprocess.DEVNULL,
        stderr=subprocess.DEVNULL,
        startupinfo=startupinfo,
    )
    for _ in range(40):
        if port_open():
            return True
        time.sleep(0.25)
    return False


def open_session(playwright, *, headless: bool, cdp_url: str, use_system_profile: bool) -> BrowserSession:
    # 1) Prefer already-running Chrome with CDP
    sess = try_connect_cdp(playwright, cdp_url)
    if sess:
        return sess

    # 2) Try starting system Chrome (your login) with CDP
    if use_system_profile and not headless:
        if start_system_chrome_debug():
            sess = try_connect_cdp(playwright, cdp_url)
            if sess:
                return sess
        print(
            "Could not attach to your Chrome profile.\n"
            "Close ALL Chrome windows, then run RUN-7dtdmods-StartChromeDebug.bat\n"
            "and retry. Falling back to a separate Chrome automation profile…"
        )

    # 3) Fallback: dedicated Chrome channel profile (needs login once)
    PROFILE.mkdir(parents=True, exist_ok=True)
    print("launching Chrome channel with profile", PROFILE)
    context = playwright.chromium.launch_persistent_context(
        user_data_dir=str(PROFILE),
        channel="chrome",
        headless=headless,
        viewport={"width": 1400, "height": 900},
        accept_downloads=True,
    )
    page = context.pages[0] if context.pages else context.new_page()
    return BrowserSession(
        playwright=playwright,
        context=context,
        page=page,
        mode="launch",
        browser=None,
    )


def wait_logged_in(page, timeout_ms: int = 120_000) -> None:
    try:
        page.evaluate("window.onbeforeunload = null;")
    except Exception:
        pass
    page.goto(f"{SITE}/mods", wait_until="domcontentloaded")
    deadline = time.time() + timeout_ms / 1000
    while time.time() < deadline:
        text = page.locator("body").inner_text(timeout=2000)
        if "New Draft" in text or "AuroraGiggleFairy" in text or "Back to drafts" in text:
            print("logged in OK")
            return
        if "Sign in" in text or "Log in" in text:
            time.sleep(1)
            continue
        time.sleep(0.5)
    raise SystemExit(
        "Not logged in (timed out).\n"
        "Close Chrome, run RUN-7dtdmods-StartChromeDebug.bat, log in if needed, retry."
    )


def cmd_login(args: argparse.Namespace) -> None:
    ensure_playwright()
    from playwright.sync_api import sync_playwright

    with sync_playwright() as p:
        sess = open_session(
            p,
            headless=False,
            cdp_url=args.cdp,
            use_system_profile=not args.automation_profile,
        )
        page = sess.page
        page.goto(f"{SITE}/mods", wait_until="domcontentloaded")
        print("Log in in the Chrome window if needed.")
        print("When you see your drafts / New Draft, return here and press Enter.")
        input()
        wait_logged_in(page, timeout_ms=10_000)
        print("OK")
        sess.close()


def cmd_start_chrome_debug(args: argparse.Namespace) -> None:
    if port_open():
        print(f"Brave CDP already listening on {CDP_PORT}")
        return
    if start_system_chrome_debug(minimized=False):
        print(f"Brave started with remote debugging on {CDP_PORT}")
        print("Keep this Brave automation window open, then run Create/Update.")
        return
    raise SystemExit(
        "Failed to start Brave automation window on port 9222."
    )


def set_input_value(page, selector: str, value: str) -> None:
    page.locator(selector).first.fill(value)


def set_comments_off(page) -> None:
    switches = page.locator('[role="switch"]')
    for i in range(switches.count()):
        sw = switches.nth(i)
        aria = sw.get_attribute("aria-label") or ""
        parent_text = ""
        try:
            parent_text = sw.evaluate("el => (el.parentElement && el.parentElement.innerText) || ''")
        except Exception:
            pass
        if aria == "Comments" or parent_text.startswith("Comments"):
            if sw.get_attribute("aria-checked") == "true":
                sw.click()
            return


def open_combobox_by_index(page, index: int) -> None:
    """Reka comboboxes: 0=categories, 1=versions, 2=server-side (typical Details order)."""
    page.locator('[role="combobox"]').nth(index).click(timeout=5_000)
    page.wait_for_timeout(120)


def select_combobox_option(page, combo_index: int, option_text: str, *, search: str | None = None) -> None:
    open_combobox_by_index(page, combo_index)
    if search:
        search_box = page.locator(
            'input[placeholder*="Search categories"], input[placeholder*="Search versions"]'
        )
        if search_box.count():
            search_box.first.fill(search)
            page.wait_for_timeout(100)
    page.get_by_role("option", name=option_text, exact=True).first.click()
    page.keyboard.press("Escape")
    page.wait_for_timeout(100)


def select_server_side(page, side: str) -> None:
    # Prefer labeled combo; fall back to Details order index 2
    try:
        page.get_by_role("combobox", name="Server-side").click(timeout=1200)
    except Exception:
        open_combobox_by_index(page, 2)
    page.wait_for_timeout(120)
    page.get_by_role("option", name=side, exact=True).click()
    page.keyboard.press("Escape")
    page.wait_for_timeout(100)


def clear_and_import_description(page, html: str) -> None:
    # Clear existing description (Import appends)
    pm = page.locator(".ProseMirror").first
    if pm.count():
        pm.click()
        page.keyboard.press("Control+a")
        page.keyboard.press("Backspace")
        page.wait_for_timeout(80)

    bb = page.get_by_role("tab", name="BBCode")
    bb.scroll_into_view_if_needed()
    bb.click()
    page.wait_for_timeout(120)

    page.get_by_role("button", name="Import", exact=True).first.click()
    ta = page.locator('[role="dialog"] textarea').first
    ta.wait_for(state="visible", timeout=10_000)
    # insertFromPaste pattern (plain fill can leave Import disabled)
    ta.evaluate(
        """(el, html) => {
          const setter = Object.getOwnPropertyDescriptor(
            HTMLTextAreaElement.prototype, 'value').set;
          setter.call(el, html);
          el.dispatchEvent(new InputEvent('input', {
            bubbles: true, inputType: 'insertFromPaste', data: html
          }));
          el.dispatchEvent(new Event('change', { bubbles: true }));
        }""",
        html,
    )
    confirm = page.locator('[role="dialog"]').get_by_role("button", name="Import", exact=True)
    for _ in range(40):
        if confirm.is_enabled():
            break
        page.wait_for_timeout(80)
    if not confirm.is_enabled():
        raise SystemExit("Import confirm stayed disabled — paste recipe failed")

    confirm.click()
    page.wait_for_timeout(500)

    edit = page.get_by_role("tab", name="Edit").first
    if edit.count():
        edit.click()
        page.wait_for_timeout(300)


def fill_details(page, fill: dict, html: str) -> None:
    page.wait_for_selector("#mod-title", timeout=15_000)
    print("  title/summary/comments...")
    set_input_value(page, "#mod-title", fill["title"])
    summary = page.get_by_placeholder("A short description shown in mod listings")
    summary.fill(fill["summary"])
    set_comments_off(page)

    print("  categories...")
    for cat in fill.get("categories") or []:
        # Always open by index — accessible name changes after selection and caused 1.5s×N hangs
        open_combobox_by_index(page, 0)
        search_box = page.locator('input[placeholder*="Search categories"]')
        if search_box.count():
            search_box.first.fill(cat.split()[0][:8])
            page.wait_for_timeout(80)
        opt = page.get_by_role("option", name=cat, exact=True).first
        # Skip re-click if already selected
        aria = opt.get_attribute("aria-selected")
        if aria != "true":
            opt.click()
        page.keyboard.press("Escape")
        page.wait_for_timeout(100)

    print("  game version...")
    select_combobox_option(page, 1, fill["game_version"], search="V3")

    print("  server-side...")
    select_server_side(page, fill["server_side"])

    print("  description Import...")
    clear_and_import_description(page, html)

    # Restore summary/title if wiped by Import/editor quirks
    if not summary.input_value():
        summary.fill(fill["summary"])
    if page.locator("#mod-title").input_value() != fill["title"]:
        set_input_value(page, "#mod-title", fill["title"])
    print("  details done")


def media_image_inputs(page):
    """Image file inputs on Media page: [0]=Thumbnail, [1]=Featured, [2]=Gallery (+ more)."""
    return page.locator('input[type="file"][accept*="image"]')


def wait_cdn_images(page, minimum: int, timeout_ms: int = 20_000) -> None:
    page.wait_for_function(
        """(min) => [...document.querySelectorAll('img')]
            .filter(i => /\\/images\\//.test(i.src)).length >= min""",
        arg=minimum,
        timeout=timeout_ms,
    )


def count_gallery_cdn_images(page) -> int:
    """Visible CDN imgs that follow the Gallery Images heading (not thumb/featured)."""
    return page.evaluate(
        """() => {
          const gh = [...document.querySelectorAll('h3,h4')]
            .find(h => (h.textContent || '').includes('Gallery Images'));
          if (!gh) return 0;
          return [...document.querySelectorAll('img')]
            .filter(i => /\\/images\\//.test(i.src))
            .filter(img => {
              const r = img.getBoundingClientRect();
              if (r.width < 8 || r.height < 8) return false;
              return (gh.compareDocumentPosition(img) & Node.DOCUMENT_POSITION_FOLLOWING) !== 0;
            }).length;
        }"""
    )


def confirm_delete_menu(page) -> bool:
    for name in ("Delete", "Remove"):
        btn = page.get_by_role("menuitem", name=name)
        if btn.count():
            btn.first.click()
            page.wait_for_timeout(250)
            return True
        b = page.get_by_role("button", name=name, exact=True)
        if b.count() and b.last.is_visible():
            b.last.click()
            page.wait_for_timeout(250)
            return True
    return False


def clear_featured_slot(page) -> None:
    """Best-effort remove Featured image cards."""
    page.evaluate(
        """() => {
          const labels = [...document.querySelectorAll('p,span,div,label,h4,h5')];
          const feat = labels.find(el => {
            const t = (el.textContent || '').trim();
            return t === 'Featured (1280x720)' || t.startsWith('Featured (1280');
          });
          if (!feat) return;
          let n = feat.parentElement;
          for (let d = 0; d < 8 && n; d++) {
            const hasImg = [...n.querySelectorAll('img')].some(i => /\\/images\\//.test(i.src));
            if (!hasImg) { n = n.parentElement; continue; }
            const btns = [...n.querySelectorAll('button')].filter(b => !b.textContent.trim());
            if (btns.length) { btns[0].click(); return; }
            n = n.parentElement;
          }
        }"""
    )
    page.wait_for_timeout(300)
    confirm_delete_menu(page)


def clear_gallery_images(page, *, max_rounds: int = 20) -> None:
    """Delete all Gallery Images cards so update can replace instead of append."""
    for _ in range(max_rounds):
        before = count_gallery_cdn_images(page)
        if before == 0:
            print("  gallery cleared (0)")
            return
        opened = page.evaluate(
            """() => {
              const gh = [...document.querySelectorAll('h3,h4')]
                .find(h => (h.textContent || '').includes('Gallery Images'));
              if (!gh) return false;
              const imgs = [...document.querySelectorAll('img')]
                .filter(i => /\\/images\\//.test(i.src))
                .filter(img => {
                  const r = img.getBoundingClientRect();
                  if (r.width < 8 || r.height < 8) return false;
                  return (gh.compareDocumentPosition(img) & Node.DOCUMENT_POSITION_FOLLOWING) !== 0;
                });
              if (!imgs.length) return false;
              const img = imgs[0];
              let n = img.parentElement;
              for (let d = 0; d < 10 && n; d++) {
                const btns = [...n.querySelectorAll('button')].filter(b => !(b.textContent || '').trim());
                if (btns.length) { btns[0].click(); return true; }
                n = n.parentElement;
              }
              return false;
            }"""
        )
        if not opened:
            print(f"  gallery clear: could not open menu (still {before})")
            return
        page.wait_for_timeout(200)
        if not confirm_delete_menu(page):
            print(f"  gallery clear: Delete menu missing (still {before})")
            return
        page.wait_for_timeout(400)
    print(f"  gallery clear stopped with {count_gallery_cdn_images(page)} left")


def fill_media(page, fill: dict) -> None:
    page.locator('input[type="file"]').first.wait_for(state="attached", timeout=15_000)

    # Proven Media slot map (do not use heading walk — Featured can steal):
    #   [0] accept without gif -> Thumbnail
    #   [1] accept+gif, single -> Featured (NEVER)
    #   [2] accept+gif, multiple -> Gallery
    inputs = page.locator('input[type="file"]')
    n = inputs.count()
    print(f"  file inputs: {n}")
    if n < 3:
        raise SystemExit(f"Expected >=3 file inputs on Media, got {n}")

    clear_featured_slot(page)
    print("  clearing existing gallery (replace, not append)...")
    clear_gallery_images(page)

    thumb_path = UPLOAD / fill["thumb"]
    print("  thumb -> input[0] set_input_files")
    try:
        with page.expect_response(
            lambda r: "/revisions/" in r.url and r.request.method in ("PATCH", "POST") and r.status == 200,
            timeout=15_000,
        ):
            inputs.nth(0).set_input_files(str(thumb_path))
    except Exception:
        inputs.nth(0).set_input_files(str(thumb_path))
    page.wait_for_timeout(1000)
    wait_cdn_images(page, 1)

    before = count_gallery_cdn_images(page)
    for gname in fill.get("gallery") or []:
        gpath = UPLOAD / gname
        print(f"  gallery -> input[2] set_input_files ({gname})")
        try:
            with page.expect_response(
                lambda r: "/revisions/" in r.url and r.request.method in ("PATCH", "POST") and r.status == 200,
                timeout=20_000,
            ):
                inputs.nth(2).set_input_files(str(gpath))
        except Exception:
            inputs.nth(2).set_input_files(str(gpath))
        page.wait_for_timeout(1000)
        page.wait_for_function(
            """(prev) => {
              const gh = [...document.querySelectorAll('h3,h4')]
                .find(h => (h.textContent || '').includes('Gallery Images'));
              if (!gh) return false;
              const following = [...document.querySelectorAll('img')]
                .filter(i => /\\/images\\//.test(i.src))
                .filter(img => {
                  const r = img.getBoundingClientRect();
                  if (r.width < 8 || r.height < 8) return false;
                  return (gh.compareDocumentPosition(img) & Node.DOCUMENT_POSITION_FOLLOWING) !== 0;
                });
              return following.length > prev;
            }""",
            arg=before,
            timeout=45_000,
        )
        before = count_gallery_cdn_images(page)

    got = count_gallery_cdn_images(page)
    need = len(fill.get("gallery") or [])
    print(f"  gallery CDN images: {got} (need {need})")
    if need and got < need:
        raise SystemExit(f"Gallery still empty after upload (got {got}, need {need}).")
    if need and got > need:
        print(f"  WARNING: gallery has extras ({got} > {need}) — delete extras manually")
    page.wait_for_timeout(1500)


def fill_changelog(page, fill: dict) -> None:
    page.get_by_role("button", name="New Entry").click()
    ver = page.get_by_placeholder("2.0.0")
    if ver.count() == 0:
        ver = page.locator("#new-version")
    ver.first.wait_for(state="visible", timeout=10_000)
    ver.first.fill(fill["version"])
    create = page.get_by_role("button", name="Create Entry").last
    page.wait_for_function(
        """() => {
          const btns = [...document.querySelectorAll('button')]
            .filter(b => b.textContent.trim() === 'Create Entry');
          return btns.some(b => !b.disabled);
        }""",
        timeout=10_000,
    )
    create.click()
    page.wait_for_timeout(400)

    # Prefer typing into the empty editor via Playwright keyboard
    empty = page.locator(".ProseMirror.is-empty").first
    if empty.count():
        empty.click()
        page.keyboard.type(fill["changelog_body"], delay=5)
    else:
        page.evaluate(
            """(body) => {
              let editor = [...document.querySelectorAll('.ProseMirror')]
                .find(p => !p.innerText.includes('Mod Scope') && p.innerText.length < 200);
              if (!editor) throw new Error('changelog editor not found');
              editor.focus();
              document.execCommand('selectAll');
              document.execCommand('delete');
              document.execCommand('insertText', false, body);
            }""",
            fill["changelog_body"],
        )


def open_zip_row_editor(page, zip_name: str) -> None:
    """Click the edit (pencil) icon on the existing zip row — never the delete icon."""
    opened = page.evaluate(
        """(zipName) => {
          const rows = document.querySelectorAll('.space-y-2 > div.border');
          for (const r of rows) {
            if ((r.innerText || '').includes(zipName)) {
              const edit = r.querySelector('button[aria-label="Toggle file details"]')
                || [...r.querySelectorAll('button')].find(b => !/destructive|danger/i.test(b.className || ''))
                || r.querySelector('button');
              if (edit) { edit.click(); return true; }
            }
          }
          let zipEl = null;
          const walk = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
          while (walk.nextNode()) {
            if ((walk.currentNode.textContent || '').includes(zipName)) {
              zipEl = walk.currentNode.parentElement;
              break;
            }
          }
          if (!zipEl) return false;
          let n = zipEl;
          for (let d = 0; d < 12 && n; d++) {
            const text = n.innerText || '';
            if (text.includes(zipName) && text.length < 900) {
              const edit = n.querySelector('button[aria-label="Toggle file details"]')
                || [...n.querySelectorAll('button')].find(b => !/destructive|danger/i.test(b.className || ''))
                || n.querySelector('button');
              if (edit) { edit.click(); return true; }
            }
            n = n.parentElement;
          }
          return false;
        }""",
        zip_name,
    )
    if not opened:
        raise SystemExit(f"Could not open existing zip row editor (pencil) for {zip_name}")
    page.wait_for_timeout(400)


def check_rate_limit(page, timeout_sec: int = 65) -> bool:
    """Check if the page or recent responses hit rate limiting.
    If so, wait the required 60-65 seconds for the window to reset and reload/continue.
    """
    is_limited = False
    try:
        if page.locator("text=going too fast").count() > 0 or page.locator("text=rate limited").count() > 0:
            is_limited = True
    except Exception:
        pass
    if is_limited:
        print(f"\n  [Site Rate Limit Detected] 'going too fast' message visible.")
        print(f"  Cooling down for {timeout_sec}s for the 1-minute site window to reset...")
        for remaining in range(timeout_sec, 0, -10):
            print(f"    {remaining}s remaining...")
            page.wait_for_timeout(10_000)
        return True
    return False


def remove_superseded_files(page, keep_zip_name: str) -> int:
    """Find and remove any file row in the Mod Files section that does not match keep_zip_name.
    Returns count of removed files.
    """
    page.wait_for_timeout(500)
    removed_count = 0
    for _ in range(10):
        if check_rate_limit(page):
            page.reload()
            page.wait_for_timeout(2000)

        removed_name = page.evaluate(
            """(keepName) => {
              const rows = document.querySelectorAll('.space-y-2 > div.border');
              for (const r of rows) {
                const text = r.innerText || '';
                if ((text.includes('.zip') || text.includes('.7z') || text.includes('.rar')) && !text.includes(keepName)) {
                  const btn = r.querySelector('button[aria-label="Remove file"]') || r.querySelector('button[aria-label="Remove"]');
                  if (btn) {
                    btn.click();
                    return text.split('\\n')[0].trim();
                  }
                }
              }
              return null;
            }""",
            keep_zip_name,
        )
        if not removed_name:
            break

        print(f"    Removing superseded file: {removed_name}")
        page.wait_for_timeout(500)
        dialogs = page.locator('[role="dialog"], [role="alertdialog"]')
        if dialogs.count():
            confirm_btn = dialogs.first.get_by_role("button", name="Remove", exact=True)
            if not confirm_btn.count():
                confirm_btn = dialogs.first.locator(
                    'button:has-text("Remove"), button:has-text("Delete"), button:has-text("Confirm")'
                )
            if confirm_btn.count():
                confirm_btn.first.click()
                try:
                    dialogs.first.wait_for(state="hidden", timeout=8_000)
                except Exception:
                    if check_rate_limit(page):
                        page.reload()
                        page.wait_for_timeout(2000)
        page.wait_for_timeout(1000)
        removed_count += 1
    return removed_count


def fill_existing_zip_meta(page, fill: dict) -> None:
    """Open the existing Main Mod row pencil and set Label / Description / Version.

    Does not upload a new zip (update path). Uses Playwright fill, not CDP .value=
    alone — empty saves were a known bug.
    """
    print("  zip meta (existing file)...")
    open_zip_row_editor(page, fill["zip"])

    label = page.get_by_placeholder("Name of your file")
    desc = page.get_by_placeholder("Any special instructions relating to the mod file")
    ver = page.get_by_placeholder("e.g. v2.5")
    label.first.wait_for(state="visible", timeout=10_000)

    label.first.fill(fill["zip_label"])
    desc.first.fill(fill["zip_description"])
    ver.first.fill(fill["zip_version"])

    main = page.get_by_role("button", name="Main Mod", exact=True)
    if main.count():
        main.first.click()

    saves = page.locator("button:text-is('Save')")
    clicked = False
    for i in range(saves.count()):
        btn = saves.nth(i)
        try:
            if btn.is_visible() and btn.is_enabled():
                btn.click()
                clicked = True
                break
        except Exception:
            continue
    if not clicked:
        raise SystemExit("Zip row Save button not found")
    page.wait_for_timeout(500)

    # Re-open and verify full description
    open_zip_row_editor(page, fill["zip"])
    got = desc.first.input_value() if desc.count() else ""
    need = fill["zip_description"]
    if got.strip() != need.strip():
        print("  zip description mismatch — retrying fill")
        label.first.fill(fill["zip_label"])
        desc.first.fill(need)
        ver.first.fill(fill["zip_version"])
        saves = page.locator("button:text-is('Save')")
        for i in range(saves.count()):
            btn = saves.nth(i)
            if btn.is_visible() and btn.is_enabled():
                btn.click()
                break
        page.wait_for_timeout(400)
        open_zip_row_editor(page, fill["zip"])
        got = desc.first.input_value() if desc.count() else ""
    print(f"  zip description lines: {len(got.splitlines())} (need {len(need.splitlines())})")
    if got.strip() != need.strip():
        print("  WARNING: zip description still does not match packet exactly")
        print("  got:", repr(got[:180]))
    else:
        print("  zip meta OK")
    page.keyboard.press("Escape")


def set_permissions_disallow(page) -> None:
    """Show permissions on mod page ON, then Disallow all four rows."""
    print("  permissions -> Show on, Disallow x4...")
    show = page.get_by_role("switch", name="Show permissions on mod page")
    if show.count():
        if show.get_attribute("aria-checked") != "true":
            show.click()
            page.wait_for_timeout(300)
    else:
        page.evaluate(
            """() => {
              const sw = [...document.querySelectorAll('[role=switch]')].find(s => {
                const t = (s.parentElement?.innerText || '') + (s.getAttribute('aria-label') || '');
                return /permission/i.test(t) || /Spell out what others/i.test(t);
              });
              if (sw && sw.getAttribute('aria-checked') !== 'true') sw.click();
            }"""
        )
        page.wait_for_timeout(300)

    for heading in ("Reuploading", "Editing", "Asset Use", "Commercial"):
        ok = page.evaluate(
            """(h) => {
              const el = [...document.querySelectorAll('h3,h4,div,p,span,label')]
                .find(e => (e.textContent||'').trim().startsWith(h));
              if (!el) return 'missing-heading';
              let row = el;
              for (let i = 0; i < 8 && row; i++) {
                const d = [...row.querySelectorAll('button')]
                  .find(b => b.textContent.trim() === 'Disallow');
                if (d) {
                  d.click();
                  // Selected Disallow uses bg-destructive
                  const selected = /bg-destructive/.test(d.className || '');
                  return selected ? 'disallow' : 'clicked';
                }
                row = row.parentElement;
              }
              return 'missing-btn';
            }""",
            heading,
        )
        print(f"    {heading}: {ok}")
        page.wait_for_timeout(80)


def fill_files_and_perms(page, fill: dict) -> None:
    # Remove any old/superseded files from previous versions
    remove_superseded_files(page, fill["zip"])

    # Check if target zip is already on the page
    has_target = page.evaluate(
        """(zipName) => {
          const rows = document.querySelectorAll('.space-y-2 > div.border');
          return [...rows].some(r => (r.innerText || '').includes(zipName));
        }""",
        fill["zip"],
    )

    if not has_target:
        print(f"  uploading {fill['zip']}...")
        zip_input = page.locator('input[type="file"][accept*="zip"]').first
        if zip_input.count() == 0:
            zip_input = page.locator('input[type="file"]').last
        zip_input.wait_for(state="attached", timeout=15_000)
        zip_input.set_input_files(str(UPLOAD / fill["zip"]))
        page.get_by_text(fill["zip"], exact=False).first.wait_for(
            state="visible", timeout=30_000
        )
        if check_rate_limit(page):
            page.reload()
            page.wait_for_selector('input[type="file"]', state="attached", timeout=20_000)
            zip_input = page.locator('input[type="file"][accept*="zip"]').first
            zip_input.set_input_files(str(UPLOAD / fill["zip"]))
            page.get_by_text(fill["zip"], exact=False).first.wait_for(
                state="visible", timeout=30_000
            )
    else:
        print(f"  {fill['zip']} already present on page, ensuring details open...")

    # Ensure details editor is open (pencil clicked if collapsed)
    label_input = page.get_by_placeholder("Name of your file")
    if label_input.count() == 0 or not label_input.first.is_visible():
        open_zip_row_editor(page, fill["zip"])

    label = page.get_by_placeholder("Name of your file")
    label.first.wait_for(state="visible", timeout=10_000)
    label.first.fill(fill["zip_label"])
    page.get_by_placeholder("Any special instructions relating to the mod file").fill(
        fill["zip_description"]
    )
    page.get_by_placeholder("e.g. v2.5").fill(fill["zip_version"])
    main = page.get_by_role("button", name="Main Mod", exact=True)
    if main.count():
        main.first.click()

    # File-row Save — prefer enabled Save near the zip editor
    saves = page.locator("button:text-is('Save')")
    for i in range(saves.count()):
        btn = saves.nth(i)
        try:
            if btn.is_visible() and btn.is_enabled():
                btn.click()
                break
        except Exception:
            continue
    page.wait_for_timeout(500)

    # Re-open pencil and confirm non-empty meta
    open_zip_row_editor(page, fill["zip"])
    page.wait_for_timeout(300)
    label = page.get_by_placeholder("Name of your file")
    if label.count() and label.first.input_value() != fill["zip_label"]:
        label.first.fill(fill["zip_label"])
        page.get_by_placeholder("Any special instructions relating to the mod file").fill(
            fill["zip_description"]
        )
        page.get_by_placeholder("e.g. v2.5").fill(fill["zip_version"])
        saves = page.locator("button:text-is('Save')")
        for i in range(saves.count()):
            btn = saves.nth(i)
            try:
                if btn.is_visible() and btn.is_enabled():
                    btn.click()
                    break
            except Exception:
                continue
        page.wait_for_timeout(300)

    # Always verify full description (summary + blank + Mod Type)
    desc = page.get_by_placeholder("Any special instructions relating to the mod file")
    if desc.count():
        got = desc.first.input_value()
        if got.strip() != fill["zip_description"].strip():
            desc.first.fill(fill["zip_description"])
            saves = page.locator("button:text-is('Save')")
            for i in range(saves.count()):
                btn = saves.nth(i)
                try:
                    if btn.is_visible() and btn.is_enabled():
                        btn.click()
                        break
                except Exception:
                    continue
            page.wait_for_timeout(300)

    set_permissions_disallow(page)
    remove_superseded_files(page, fill["zip"])


def fill_credits_on_publish(page, credits: str) -> None:
    page.wait_for_timeout(500)
    page.evaluate(
        """(credits) => {
          const heads = [...document.querySelectorAll('h1,h2,h3,h4,label,legend,div,span,p')];
          const credHead = heads.find(h => h.textContent.trim() === 'Credits');
          if (!credHead) throw new Error('Credits heading not found');
          let editor = null;
          let n = credHead.parentElement;
          for (let d=0; d<8 && n && !editor; d++) {
            const pms = [...n.querySelectorAll('.ProseMirror')];
            editor = pms.find(pm => {
              const t = pm.innerText.trim();
              return t.length < 80 && !t.includes('Download');
            }) || pms[0];
            n = n.parentElement;
          }
          if (!editor) throw new Error('Credits editor not found');
          editor.focus();
          document.execCommand('selectAll');
          document.execCommand('delete');
          document.execCommand('insertText', false, credits);
        }""",
        credits,
    )


def click_final_publish(page) -> None:
    """Agree to terms + Publish. Only call when user explicitly requested publish."""
    print("  agree + Publish...")
    agreed = False
    boxes = page.locator('input[type="checkbox"]')
    if boxes.count() == 0:
        boxes = page.locator('[role="checkbox"]')
    for i in range(boxes.count()):
        box = boxes.nth(i)
        try:
            label = box.evaluate(
                """el => {
                  const id = el.id;
                  if (id) {
                    const lab = document.querySelector('label[for=\"' + id + '\"]');
                    if (lab) return (lab.textContent || '').trim();
                  }
                  const wrap = el.closest('label');
                  if (wrap) return (wrap.innerText || '').trim();
                  return (el.parentElement && el.parentElement.innerText) || '';
                }"""
            )
        except Exception:
            label = ""
        # Publish page: prefer agree/terms; if only one checkbox, use it
        if boxes.count() > 1 and not re.search(r"agree|terms|confirm", label or "", re.I):
            continue
        try:
            if box.get_attribute("role") == "checkbox":
                if box.get_attribute("aria-checked") != "true":
                    box.click()
            else:
                if not box.is_checked():
                    box.check(force=True)
            agreed = True
            break
        except Exception:
            continue
    if not agreed:
        for pat in (re.compile(r"agree", re.I), re.compile(r"terms", re.I)):
            lab = page.get_by_text(pat)
            if lab.count():
                lab.first.click()
                agreed = True
                break
    if not agreed:
        raise SystemExit("Could not find Terms/agree checkbox on publish page")

    page.wait_for_timeout(300)
    pub = page.get_by_role("button", name=re.compile(r"^(?:Push Live|Publish)$", re.I))
    if pub.count() == 0:
        pub = page.get_by_role("button", name=re.compile(r"Push Live|Publish", re.I))
    if pub.count() == 0:
        raise SystemExit("Push Live / Publish button not found")
    btn = pub.last
    for _ in range(40):
        if btn.is_enabled():
            break
        page.wait_for_timeout(100)
    if not btn.is_enabled():
        raise SystemExit("Publish button stayed disabled after agree")
    btn.click()
    page.wait_for_timeout(1000)

    # Confirmation modal handling ("Push draft live?"):
    # On updates, 7dtdmods opens a modal dialog requiring a second "Push Live" click.
    dialog_btn = page.locator('[data-slot="dialog-footer"] button, [role="dialog"] button, [role="alertdialog"] button').filter(
        has_text=re.compile(r"Push Live|Publish|Confirm", re.I)
    )
    for _ in range(25):
        if dialog_btn.count() > 0 and dialog_btn.last.is_visible():
            print("  confirming modal dialog ('Push draft live?')...")
            dialog_btn.last.click()
            page.wait_for_timeout(2500)
            break
        page.wait_for_timeout(100)

    print("  Push Live / Publish clicked")


def api_create_draft(page, title: str) -> tuple[str, str | None]:
    result = page.evaluate(
        """async ({ api, gameId, title }) => {
          const res = await fetch(api + '/v1/mods', {
            method: 'POST',
            credentials: 'include',
            headers: { 'Content-Type': 'application/json', 'Accept': 'application/json' },
            body: JSON.stringify({ game_id: gameId, title })
          });
          const data = await res.json();
          if (!res.ok) throw new Error('create failed ' + res.status + ' ' + JSON.stringify(data));
          return { mod_id: data.mod_id, slug: data.slug || null };
        }""",
        {"api": API, "gameId": GAME_ID, "title": title},
    )
    print("created draft", result["mod_id"], result.get("slug"))
    return result["mod_id"], result.get("slug")


def remember_mod_id(base: str, mod_id: str, slug: str | None = None) -> None:
    cfg = load_json(CONFIG_PATH) if CONFIG_PATH.is_file() else {"mods": {}}
    mods = cfg.setdefault("mods", {})
    entry = mods.setdefault(base, {})
    entry["site_mod_id"] = mod_id
    if slug:
        entry["site_slug"] = slug
    save_json(CONFIG_PATH, cfg)
    print("saved site_mod_id to 7dtdmods-config.json ->", base)


def remember_version(base: str, version: str, title: str = "") -> None:
    cfg = load_json(CONFIG_PATH) if CONFIG_PATH.is_file() else {"mods": {}}
    mods = cfg.setdefault("mods", {})
    ck = clean_key(base)
    target_mid = None
    for k, v in mods.items():
        if isinstance(v, dict) and clean_key(k) == ck and v.get("site_mod_id"):
            target_mid = v["site_mod_id"]
            break

    found = False
    for k, v in mods.items():
        if isinstance(v, dict):
            if clean_key(k) == ck or (target_mid and v.get("site_mod_id") == target_mid):
                if version:
                    v["last_release_tag"] = version
                if title:
                    v["last_published_title"] = title
                found = True
    if not found:
        entry = mods.setdefault(base, {})
        if version:
            entry["last_release_tag"] = version
        if title:
            entry["last_published_title"] = title
    save_json(CONFIG_PATH, cfg)
    print(f"saved last_release_tag ({version}) to 7dtdmods-config.json -> {base}")


def clean_key(s: str) -> str:
    s = s.lower()
    s = re.sub(r"^(?:agf-|zzzagf-|zzzzzagf-)?", "", s)
    s = re.sub(r"^(?:v3-)?", "", s)
    s = re.sub(r"^(?:server-|client-|both-|admin-|compat-|vp-|vps-|noeac-|requested-|4modders-)?", "", s)
    s = re.sub(r"^[0-9]+", "", s)
    s = s.replace("-", "").replace("_", "")
    return s


def resolve_mod_id(base: str, override: str | None) -> str:
    if override:
        return override
    cfg = load_json(CONFIG_PATH)
    mods = cfg.get("mods") or {}
    entry = mods.get(base) or {}
    mid = entry.get("site_mod_id")
    if not mid:
        ck = clean_key(base)
        for k, v in mods.items():
            if isinstance(v, dict) and clean_key(k) == ck and v.get("site_mod_id"):
                mid = v["site_mod_id"]
                break
    if not mid:
        raise SystemExit(
            f"No site_mod_id for {base} in 7dtdmods-config.json.\n"
            "Pass --mod-id … or run create first."
        )
    return mid


def goto_edit(page, mod_id: str, section: str) -> None:
    try:
        page.evaluate("window.onbeforeunload = null;")
    except Exception:
        pass
    page.goto(f"{SITE}/mods/{mod_id}/edit/{section}", wait_until="domcontentloaded")
    if section == "details":
        page.wait_for_selector("#mod-title", timeout=20_000)
    elif section in ("media", "files"):
        # Site file inputs are class=hidden — wait attached, not visible
        page.wait_for_selector('input[type="file"]', state="attached", timeout=20_000)
        page.wait_for_timeout(400)
    else:
        page.wait_for_timeout(800)


def clear_upload_scratch() -> None:
    if not UPLOAD.is_dir():
        return
    for p in UPLOAD.iterdir():
        if p.is_file() and p.name not in (
            "SCRIPT-PrepListingUpload.py",
            "SCRIPT-LocalCorsFileServer.py",
            "SCRIPT-7dtdmods-Playwright.py",
        ):
            # only clear listing copies
            if p.suffix.lower() in {".json", ".html", ".png", ".zip", ".jpg", ".jpeg", ".webp"}:
                p.unlink()


def cmd_create(args: argparse.Namespace) -> None:
    ensure_playwright()
    from playwright.sync_api import sync_playwright

    fill = load_fill(args.mod, do_prep=not args.no_prep)
    html = (UPLOAD / "description.html").read_text(encoding="utf-8")
    base = fill.get("base") or args.mod

    with sync_playwright() as p:
        sess = open_session(
            p,
            headless=args.headless,
            cdp_url=args.cdp,
            use_system_profile=not args.automation_profile,
        )
        page = sess.page
        wait_logged_in(page)
        existing_mid = args.mod_id
        if not existing_mid:
            cfg = load_json(CONFIG_PATH) if CONFIG_PATH.is_file() else {"mods": {}}
            existing_mid = cfg.get("mods", {}).get(base, {}).get("site_mod_id")

        if existing_mid:
            mod_id = existing_mid
            print("using existing draft/mod", mod_id)
            remember_mod_id(base, mod_id)
        else:
            mod_id, slug = api_create_draft(page, fill["title"])
            remember_mod_id(base, mod_id, slug)

        goto_edit(page, mod_id, "details")
        print("details...")
        fill_details(page, fill, html)

        goto_edit(page, mod_id, "media")
        print("media...")
        fill_media(page, fill)

        goto_edit(page, mod_id, "changelog")
        print("changelog...")
        fill_changelog(page, fill)

        goto_edit(page, mod_id, "files")
        print("files...")
        fill_files_and_perms(page, fill)

        goto_edit(page, mod_id, "publish")
        print("publish glance...")
        fill_credits_on_publish(page, fill.get("credits") or "AuroraGiggleFairy")
        page.wait_for_timeout(500)

        url = f"{SITE}/mods/{mod_id}/edit/publish"
        live = f"{SITE}/mods/{mod_id}"
        if getattr(args, "publish", False):
            click_final_publish(page)
            remember_version(base, fill["version"], fill["title"])
            print()
            print("PUBLISHED - double-check live page:")
            print(" ", live)
            print(" ", url)
        else:
            print()
            print("DONE - review publish page (do not auto-Publish):")
            print(" ", url)
        if args.keep_open:
            print("Press Enter here when finished (Chrome stays open if attached via CDP).")
            try:
                input()
            except EOFError:
                page.wait_for_timeout(60_000)
        clear_upload_scratch()
        sess.close()


def cmd_update(args: argparse.Namespace) -> None:
    ensure_playwright()
    from playwright.sync_api import sync_playwright

    fill = load_fill(args.mod, do_prep=not args.no_prep)
    html = (UPLOAD / "description.html").read_text(encoding="utf-8")
    base = fill.get("base") or args.mod
    mod_id = resolve_mod_id(base, args.mod_id)
    if args.mod_id:
        remember_mod_id(base, mod_id)

    with sync_playwright() as p:
        sess = open_session(
            p,
            headless=args.headless,
            cdp_url=args.cdp,
            use_system_profile=not args.automation_profile,
        )
        page = sess.page
        wait_logged_in(page)

        if getattr(args, "files_only", False):
            # Skip details/media; files block below handles zip meta + perms
            pass
        else:
            if not args.images_only:
                goto_edit(page, mod_id, "details")
                print("update details/description...")
                page.wait_for_selector("#mod-title", timeout=15_000)
                set_input_value(page, "#mod-title", fill["title"])
                page.get_by_placeholder("A short description shown in mod listings").fill(fill["summary"])
                set_comments_off(page)
                clear_and_import_description(page, html)

            if not args.desc_only and not getattr(args, "no_media", False):
                goto_edit(page, mod_id, "media")
                print("update media...")
                fill_media(page, fill)

        if args.changelog:
            goto_edit(page, mod_id, "changelog")
            print("add changelog...")
            fill_changelog(page, fill)

        # Files: default update refreshes zip Label/Description/Version + Disallow perms.
        # --zip also uploads a new zip. --files-only skips desc/media. --no-media updates details+files.
        do_files = (
            args.zip
            or getattr(args, "files_only", False)
            or getattr(args, "no_media", False)
            or (
                not args.desc_only
                and not args.images_only
                and not getattr(args, "no_files", False)
            )
        )
        if do_files:
            goto_edit(page, mod_id, "files")
            has_target = page.evaluate(
                """(zipName) => {
                  const rows = document.querySelectorAll('.space-y-2 > div.border');
                  return [...rows].some(r => (r.innerText || '').includes(zipName));
                }""",
                fill["zip"],
            )
            if args.zip or not has_target:
                print("upload/verify zip + meta/perms...")
                fill_files_and_perms(page, fill)
            else:
                print("update zip meta + permissions...")
                remove_superseded_files(page, fill["zip"])
                fill_existing_zip_meta(page, fill)
                set_permissions_disallow(page)

        goto_edit(page, mod_id, "publish")
        fill_credits_on_publish(page, fill.get("credits") or "AuroraGiggleFairy")
        url = f"{SITE}/mods/{mod_id}/edit/publish"
        print()
        print("DONE - review:", url)
        if getattr(args, "publish", False):
            click_final_publish(page)
            remember_version(base, fill["version"], fill["title"])
            print("PUBLISHED - live:", f"{SITE}/mods/{mod_id}")
        elif args.keep_open:
            print("Press Enter here when finished.")
            try:
                input()
            except EOFError:
                page.wait_for_timeout(60_000)
        clear_upload_scratch()
        sess.close()


def add_browser_args(p: argparse.ArgumentParser) -> None:
    p.add_argument(
        "--cdp",
        default=DEFAULT_CDP,
        help=f"Chrome DevTools URL (default {DEFAULT_CDP})",
    )
    p.add_argument(
        "--automation-profile",
        action="store_true",
        help="Use Workflow/_playwright_profile instead of your real Chrome login",
    )


def build_parser() -> argparse.ArgumentParser:
    ap = argparse.ArgumentParser(description="7dtdmods Playwright listing helper (Chrome)")
    sub = ap.add_subparsers(dest="cmd", required=True)

    p_chrome = sub.add_parser(
        "start-chrome-debug",
        help="Start system Chrome with --remote-debugging-port=9222 (close Chrome first)",
    )
    p_chrome.set_defaults(func=cmd_start_chrome_debug)

    p_login = sub.add_parser("login", help="Confirm login in Chrome")
    add_browser_args(p_login)
    p_login.set_defaults(func=cmd_login)

    p_create = sub.add_parser("create", help="Create + fill draft; stop at publish unless --publish")
    p_create.add_argument("mod", help="Mod base, e.g. AGF-VP-FuelBurnPlus")
    p_create.add_argument("--mod-id", help="Fill an existing draft instead of POST /v1/mods")
    p_create.add_argument("--no-prep", action="store_true", help="Reuse existing _listing_upload")
    p_create.add_argument("--headless", action="store_true")
    p_create.add_argument("--no-keep-open", dest="keep_open", action="store_false", default=True)
    p_create.add_argument(
        "--publish",
        action="store_true",
        help="After fill: check Terms and click Publish (only when user asked)",
    )
    add_browser_args(p_create)
    p_create.set_defaults(func=cmd_create)

    p_update = sub.add_parser("update", help="Update description/images/zip-meta/perms")
    p_update.add_argument("mod", help="Mod base")
    p_update.add_argument("--mod-id", help="Override site_mod_id")
    p_update.add_argument("--no-prep", action="store_true")
    p_update.add_argument("--headless", action="store_true")
    p_update.add_argument("--desc-only", action="store_true", help="Skip media and files")
    p_update.add_argument("--no-media", action="store_true", help="Skip media upload; update details/description and files")
    p_update.add_argument("--images-only", action="store_true", help="Skip description and files")
    p_update.add_argument(
        "--files-only",
        action="store_true",
        help="Only refresh zip Label/Description/Version + permissions",
    )
    p_update.add_argument(
        "--no-files",
        action="store_true",
        help="Skip zip meta/permissions on a full update",
    )
    p_update.add_argument("--changelog", action="store_true", help="Also add changelog entry")
    p_update.add_argument("--zip", action="store_true", help="Upload a new zip then set meta/perms")
    p_update.add_argument("--publish", action="store_true", help="Agree and click Push Live / Publish after updating")
    p_update.add_argument("--no-keep-open", dest="keep_open", action="store_false", default=True)
    add_browser_args(p_update)
    p_update.set_defaults(func=cmd_update)

    p_pub = sub.add_parser(
        "publish",
        help="Agree + Publish an already-filled draft (only when user asked)",
    )
    p_pub.add_argument("mod", help="Mod base")
    p_pub.add_argument("--mod-id", help="Override site_mod_id")
    p_pub.add_argument("--headless", action="store_true")
    p_pub.add_argument("--no-keep-open", dest="keep_open", action="store_false", default=True)
    add_browser_args(p_pub)
    p_pub.set_defaults(func=cmd_publish)

    return ap


def cmd_publish(args: argparse.Namespace) -> None:
    ensure_playwright()
    from playwright.sync_api import sync_playwright

    base = args.mod
    mod_id = resolve_mod_id(base, args.mod_id)
    try:
        fill = load_fill(base, do_prep=True)
        ver = fill.get("version", "")
        title = fill.get("title", "")
    except Exception:
        ver, title = "", ""

    with sync_playwright() as p:
        sess = open_session(
            p,
            headless=args.headless,
            cdp_url=args.cdp,
            use_system_profile=not args.automation_profile,
        )
        page = sess.page
        wait_logged_in(page)
        goto_edit(page, mod_id, "publish")
        print("publish...")
        click_final_publish(page)
        remember_version(base, ver, title)
        live = f"{SITE}/mods/{mod_id}"
        print()
        print("PUBLISHED - double-check live page:")
        print(" ", live)
        if args.keep_open:
            try:
                input()
            except EOFError:
                page.wait_for_timeout(30_000)
        sess.close()


def main() -> None:
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(line_buffering=True)
    if hasattr(sys.stderr, "reconfigure"):
        sys.stderr.reconfigure(line_buffering=True)
    ap = build_parser()
    args = ap.parse_args()
    args.func(args)


if __name__ == "__main__":
    main()
