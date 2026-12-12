# 7D2D UI Cheat Sheet

Plain markdown on purpose. It is for Cursor and saves tokens.
Read this before any UI edit. Then run SELF-CHECK.md.
Facts with sources: VERIFIED-FACTS.md. Tabs: TABS.md. Tricks: KNOWN-TRICKS.md.
W = HUDPlus `Config/XUi_InGame/windows.xml`. T = `Config/XUi_InGame/templates.xml`. C = `Config/XUi_Common/templates.xml`.
HUDPlus = `02_ActiveBuild/AGF-V3-SERVER-1HUDPlus-v6.6.2/`.

## 1. Basics
- Vanilla first: `Data/Config/XUi_InGame`, `XUi_Menu`. Mod path is `Config/XUi_InGame` (not old `Config/XUi`).
- A failed xpath can stop the whole file. Keep children the controller needs, or the game errors (Init NRE).
- Names and values are case sensitive. Copy exact spelling from vanilla or HUDPlus.
- Server-side HUDPlus = XML + Localization.csv only. No DLL. No new images.
- Purple Book: use this guide AND the Purple Book rules and generator. If they disagree, the Purple Book rule wins on that page.

## 2. Coordinates
- Units are XML units: `pos`, `width`, `height`, `font_size`.
- `pos="x,y"`. x goes right. **y goes down as it gets more negative.** `pos="0,-20"` is 20 lower.
- Default pivot is TopLeft. `pos` is where the pivot point sits inside the parent.
- Pivot words used in HUDPlus: `topleft`, `center`, `left`, `right`, `topright`, `bottomleft`, `top`.
- Window `anchor` words used: `CenterCenter`, `CenterTop`, `TopRight`, `BottomLeft`, `LeftTop`, `RightCenter`, `Top`.
- `anchor` places a window on the screen. `pivot` sets which point of a sprite or label `pos` uses.

**Center both ways** (W:70, W:127-133):
- `pivot="center"`. `pos` = middle of the parent: `x = parent_w / 2`, `y = -(parent_h / 2)`.
- In a rect with its own center, `pos="0,0"` with `pivot="center"` (XP circle, W:127).

**Center up and down only** (W:71):
- `pivot="left"` = left edge, middle height.
- `pos="x, -(parent_h / 2)"`. Sample: rect height 46, label `pos="44,-23" pivot="left"`.
- Text that is too wide shrinks with `overflow="ShrinkContent"` and stays centered.

## 3. Size and scale (from look-xui)
- 1 XML unit = 1.255 px at 2560x1440, 16:9, HUD and bounds 1.
- Screen scale = `1.255 * bounds * hud`. 16:9 caps at 1.0. 16:10 caps at 0.9.
- Text wraps at the label's XML `width`. Not at width / 1.255.
- Full pipeline and mock rules: VERIFIED-FACTS.md, rows F1-F12.

## 4. Sprites
| Use | Sprite line (copy it) | Source |
|---|---|---|
| Solid black border | `sprite="menu_empty3px" color="0,0,0,255" type="sliced" fillcenter="false" globalopacity="false" globalopacitymod="0"` | W:72 |
| Solid fill (bar, plate) | `sprite="menu_empty" type="sliced" fillcenter="true" color="R,G,B,255"` | W:78 |
| Grey plate under stats | `sprite="menu_empty3px" color="110,110,110,255" type="sliced" fillcenter="true"` | W:67 |
| Card edge (black, rounded) | `sprite="ui_game_header_fill" type="sliced" color="0,0,0,255" globalopacity="false"` | W:731 |
| Card fill (rounded) | `sprite="ui_game_header_fill" type="sliced" color="62,76,50,255"` | W:732 |
| Black header bar | `sprite="ui_game_panel_header" type="sliced" color="0,0,0,255" globalopacitymod="0"` | W:1153 |
| Circle | `sprite="ui_game_filled_circle" pivot="center"` | W:127 |
| Thin menu frame (AGF Mods) | `sprite="menu_empty2px" type="sliced" fillcenter="false"` | W:2659 |
- `ui_game_header_fill` sliced = rounded plate. `menu_empty2px` = thin near-square frame.
- Solid square corners only work on rectangles. Which vanilla sprites have a gradient: unverified - test. When unsure, use `menu_empty` / `menu_empty3px`.

## 5. Opacity
- `color="R,G,B,A"`. A: 255 = solid, 0 = clear.
- `globalopacitymod="0"` = ignore the player's opacity slider. Stays solid.
- `globalopacitymod="1.5"` = 50% stronger than the slider. AGF plates use `1.45`.
- `globalopacity="false"` = also used on solid borders (W:72).
- Every edit must read well at the lowest AND highest player opacity.

## 6. Borders, fills, caps
**HUDPlus default. Never wait to be asked:**
- Every window gets a solid opaque black border. No gradient.
- Every fill (bar) gets a solid black cap at the fill's edge.

**Border on a box:** one `menu_empty3px` black sprite, `fillcenter="false"`, the same `pos`/size as the box, highest depth (W:72, depth 8).

**Fill meets the border:** fill sits inside the border by the border's width. No gap.
- Card sample (4px edge): edge `pos="-10,0" 236x212`, fill `pos="-6,-4" 228x204` (W:731-732).
- Rule: fill x = edge x + t. fill y = edge y - t. fill w = edge w - 2t. fill h = edge h - 2t.

**Shared edges** (two sections touch):
- They share ONE solid line. No double-thick line. No gap.
- Draw the line once: one frame around the whole group, or a line on one side only (bottom of each row).
- Row sample: 47 tall rows, one 1px black `rowRule` at `pos="0,-46"` (T:44). The next row draws no top line.
- Pair sample: food (`pos 1`, w 86) and water (`pos 87`, w 85) touch at x 87. One frame wraps both (W:135-151).
- Each background fills only its own section, up to the shared line. No overlap. No gap.
- How thick the shared line is in W:135-151: unverified - test.

**Fill cap** (W:79):
- 2px wide black `menu_empty` sprite. Depth above the fill.
- `pos x = Round(1 + fill_w * fill, 0)`.
- Guard: if fill is `''`, `'0'`, `'NaN'`, `'Infinity'`, or `'-Infinity'` then pos = 1 and `visible` = false.
- Max cap uses the same guard on `statmodifiedmax` and hides when max >= 0.98 (W:81).
- Vertical bars: cap is 2px tall, y moves with fill (W:138).
- Test all four: 0, empty, missing, and value coming back after it was gone.

## 7. Spacing
- Padding = space from a box's edge to its content.
- Default: same padding on all sides.
- Gaps between items in a row are equal. They match the edge padding.
- Variant: bigger outer padding, equal gaps between icons.
- HUDPlus cards use a 20px pad (W:2815, W:2053).
- State the padding and gap numbers you use. Keep them the same.
- **Standard window header:** 43 tall `<headerbg />`; title font 32 at y -6, height 32 (XUi_Common styles.xml `header.name`); content starts 3 below the header.

## 8. Icons
- Two kinds: game symbols (`ui_game_symbol_*`, `server_*`) and item or block icons (`atlas="ItemIconAtlas"` or `{staticonatlas}`).
- Use the EXACT name Aurora gives. Never pick one that "sounds right."
- Wrong capitals: find the match ignoring case. Use the real spelling. Tell her the spelling.
- No match: ask.

**Symbol icon border** (C:11-20): parent = black copy (`color="0,0,0,255" globalopacitymod="0"`). Children = 8 black copies at 1px offsets, then the real icon as a child on top (`depth="10"`).

**Item icon outline** (W:244-254): 8 black copies at depth 4, then the real icon at depth 5.
- Real icon at `130,-6`. Copies at x 129/130/131 and y -5/-6/-7 (all 8 around it).
- Not perfectly even. It is the best XML-only way. Do not "improve" it with non-XML methods.

## 9. Colors (exact)
| Use | Hex | Source |
|---|---|---|
| Prompt key (green) | `00ff00` | Localization line 2 |
| Prompt off (red) | `ff0000` | Localization line 6 |
| Game gold (names) | `DECEA3` | Localization line 2 |
| Prompt text | `FFFFFF` | Localization line 2 |
| Softer green (in use) | `33CC33` | Localization line 175 |
| Alert red (server message) | `FF5555` | ScreamerAlert Localization 16 |
| Alert orange (time, horde) | `FFA94D` | ScreamerAlert 14, GlobalStormTracker 2 |
| Chat green (options) | `86A67F` | ScreamerAlert 5 |
| Chat lavender (status) | `B8A3D8` | ScreamerAlert 6 |
| Chat pink (error) | `C38FAE` | ScreamerAlert 2 |
| AGF title green | `8DB580` (141,181,128) | styles.xml 18 |
| HV gold | `D2B26C` (210,178,108) | look-xui |
- The dimmer green and red for prompts, and the dimmer ones for lockable slots: not found yet. Ask Aurora. Do not guess.
- Localization color tag: `[RRGGBB]text[-]`.

## 10. Text
- **Label outline (when Aurora asks):** `effect="Outline8" effect_color="0,0,0,255" effect_distance="1,1"` = solid black outline. Her XML has both `Outline8` (W:2660) and `outline8` (W:71); use `Outline8`. Case need: unverified - test.
- Labels top-align unless pivot is left or center.

## 11. Two paths
- Server-only path: HUDPlus alone.
- Client path: `<conditional evaluator="client">` + `mod_loaded('AGF-EnhancedAGF')` shows the client version (W:152-156).
- Only one version shows at a time. Test both.
- Conditional rules: `look-conditional.mdc`.
- `mod_loaded` belongs in patch `<if cond>` only. Never in `{# ...}` bindings. See TABS.md.

## 12. Tabs and the pause menu
- A `TabSelector` needs `tabsHeader`, `tabsContents`, and at least one `TabSelectorTab` child of `tabsContents` after patch `<if>` blocks run. Empty tabs error the window. Vanilla sample: `CharacterFrameWindow`.
- Extra pause windows are appended to `/xui/window_group[@name='ingameMenu']` in `xui.xml`. To show one only when other mods are loaded, wrap that append in `<conditional><if cond="mod_loaded('Name') or ...">`. Do not hide it with `visible="{# mod_loaded(...)}"`.
- Full guide: TABS.md. Facts T1-T3 in VERIFIED-FACTS.md.
