# Verified Facts

Plain markdown on purpose. It is for Cursor and saves tokens.
Use a fact here. Never re-guess it. Add new facts only after an in-game test. Tabs: TABS.md.

Status words:
- **Verified - in use**: in shipped, working HUDPlus XML, or in look-xui (tested by Aurora).
- **Unverified - test**: my reading of the XML. Aurora must test it.

Sources: W = HUDPlus `Config/XUi_InGame/windows.xml`. T = `Config/XUi_InGame/templates.xml`. C = `Config/XUi_Common/templates.xml`. S = `Config/XUi_Common/styles.xml`. L = HUDPlus `Config/Localization.csv`. LX = `.cursor/rules/look-xui.mdc`.

## From look-xui (all kept)
| # | Fact | Source | Status | Date |
|---|---|---|---|---|
| F1 | Vanilla first: `Data/Config/XUi_InGame`, `XUi_Menu`. Mod path `Config/XUi_InGame`, not `Config/XUi`. | LX:13 | Verified - in use | 2026-11-16 |
| F2 | Failed xpath can abort a whole include. Keep controller-required children or Init NRE. | LX:13 | Verified - in use | 2026-11-16 |
| F3 | Layout in XML units (`pos`, `width`, `height`, `font_size`). y negative is down. Default pivot TopLeft. | LX:17 | Verified - in use | 2026-11-16 |
| F4 | Scale: UIRoot PSA x `XUi.SetScale` (`1.255 * bounds * hud`). At 2560x1440 16:9, Flexible, HUD/bounds 1: 1 XML = 1.255 px. | LX:18 | Verified - in use | 2026-11-16 |
| F5 | Wrap is XML width, not 1.255. `NGUIText.regionWidth = label.width`. Do not draw CSS at `font_size / 1.255`. | LX:19 | Verified - in use | 2026-11-16 |
| F6 | `GetActiveUiScale = min(aspectCap, OptionsHudSize)`. 16:10 caps 0.9. 16:9 caps 1.0. | LX:20 | Verified - in use | 2026-11-16 |
| F7 | Mock: XML 1:1, then one CSS `scale(VIEW)` on the whole core. Arial Narrow + about -0.012em tracking. `line-height = font_size`. Never `overflow:hidden` with `line-height > height`. | LX:21 | Verified - in use | 2026-11-16 |
| F8 | Screenshots may be letterboxed (1440p shot was 1024x640 with 32px bars; content x2.5). Use the formula. Do not invent a second scale from a ~10% edge error. | LX:22 | Verified - in use | 2026-11-16 |
| F9 | Do not fake plates. Header 126 and body 714 are two plates (body at `0,-136`). No extra 414x590 column frames. No ShrinkContent simulate unless ink exceeds width. | LX:23 | Verified - in use | 2026-11-16 |
| F10 | Pause opener stays `74,33,150` / `95,89,128`. HV gold `210,178,108`. Do not restyle opener onto HV tokens. | LX:24 | Verified - in use | 2026-11-16 |
| F11 | Pixel pipeline: UIRoot Flexible, `maximumHeight` 1536, PSA 1 for screenH 320-1536; Constrained PSA = `activeHeight / screenH`; root `localScale = 2 / activeHeight`. `XUi.SetScale = xuiGlobalScaling * OptionsScreenBoundsValue * GetActiveUiScale()`. `xui.xml scale="1.255"` is xuiGlobalScaling. `stackpanel_scale` is tooltips only. px/xml = xuiScale x bounds x hud / PSA. | LX:28-30 | Verified - in use | 2026-11-16 |
| F12 | Wrap: glyph advance x `fontScale` + `spacing_x` (default 1). `crispness` unset = Never. `pixelDensity` 1. | LX:32 | Verified - in use | 2026-11-16 |
| F13 | simplebutton caption `btnLabel`: `height-2`, pivot left, overflow ShrinkContent, outline alpha 80 (not Outline8), `menu_empty2px` rim, `selectedsprite="menu_empty"`, selected `74,33,150`. | LX:36 | Verified - in use | 2026-11-16 |
| F14 | `ui_game_header_fill` sliced = rounded plate. `menu_empty2px` = thin near-square frame. `globalopacitymod="1.45"` on AGF plates. | LX:37 | Verified - in use | 2026-11-16 |
| F15 | Labels: ReferenceFont; `clampcontent` clips; `resizeheight` grows. Top-align unless pivot left/center. `Outline8` black 255. Body `220,220,220`, motto `176,176,176`. Cmd center in a tall row: `cmd_y = mean_y - (mean_h - 24) / 2`. | LX:38 | Verified - in use | 2026-11-16 |
| F16 | AGF Mods pause: `1920x1080 CenterCenter` hit area. Core `pos="-550,460"`: header 1100x126 (title 48, motto 26), body 1100x714. Tab rail `24,-92` 186x590; text `217,-80` 871x614. Sizes: page title 36, headers 26, body 24, meanings 22, lists 20, tabs 22. | LX:42 | Verified - in use | 2026-11-16 |
| F17 | Look-here: styles `agfFeat*HV` in S; menu lifecycle guide in `00_DLL-Projects/Projects/DLL_NoEAC-AudioOptionsPlus/MCP-7D2D-Menu-Influence-Guide.md`; NGUI in game `Managed/NGUI.dll`. | LX:47-49 | Verified - in use | 2026-11-16 |

## From HUDPlus XML
| # | Fact | Source | Status | Date |
|---|---|---|---|---|
| H1 | Solid black border = `menu_empty3px`, `color="0,0,0,255"`, `type="sliced"`, `fillcenter="false"`, `globalopacitymod="0"` (often also `globalopacity="false"`). Used 76 times. | W:72 | Verified - in use | 2026-11-16 |
| H2 | Section 11 forces every vanilla `menu_empty3px [black] fillcenter=false` border in listed windows to `0,0,0,255` and `globalopacitymod 0`. | W:2892-2894 | Verified - in use | 2026-11-16 |
| H3 | Solid fill = `menu_empty` or `menu_empty3px`, `type="sliced"`, `fillcenter="true"`, alpha 255. | W:66-67, W:78 | Verified - in use | 2026-11-16 |
| H4 | Card = black `ui_game_header_fill` edge, then colored `ui_game_header_fill` fill inset 4px each side (`-10,0 236x212` then `-6,-4 228x204`). Card color `62,76,50,255`. | W:731-732 | Verified - in use | 2026-11-16 |
| H5 | Fill cap = 2px `menu_empty` black. `pos = Round(1 + 167 * float(statfill), 0)`. Hidden and pos 1 when fill is `''`, `'0'`, `'NaN'`, `'Infinity'`, `'-Infinity'`. | W:79 | Verified - in use | 2026-11-16 |
| H6 | Max cap uses `statmodifiedmax` with guard `''`, `'NaN'`, `'0'`. Shows only when max < 0.98. | W:81 | Verified - in use | 2026-11-16 |
| H7 | Cap handles "value comes back" by binding re-check. | W:79 | Unverified - test | 2026-11-16 |
| H8 | Pivot words in use: `center` (215), `topleft` (164), `left`, `right`, `topright`, `top`, `bottomleft`, plus `TopRight`, `BottomLeft`, `Left`, `Right`. Mixed capitals both load, so pivot VALUES may not be case sensitive. Stay safe: copy the spelling already used. | W (all) | Unverified - test | 2026-11-16 |
| H9 | `CenterCenter` is used as a window `anchor`, not a pivot. The centering pivot is `center`. | W:2268 | Verified - in use | 2026-11-16 |
| H10 | Center up and down only: `pivot="left"`, y = -(parent height / 2). Sample 46 tall, `pos="44,-23"`. | W:65, W:71 | Unverified - test | 2026-11-16 |
| H11 | Item icon outline: 8 black copies at +-1 px around the real icon (`130,-6`), depth 4 under depth 5. | W:240-254 | Verified - in use | 2026-11-16 |
| H12 | Symbol icon border (iconbutton): black parent sprite, 8 ring children at +-1, real face child at depth 10. | C:11-20 | Verified - in use | 2026-11-16 |
| H13 | Row shared edge: 47 tall row, 1px black `rowRule` at `0,-46` with `globalopacitymod="0"`. Line only at the bottom. | T:23, T:44 | Verified - in use | 2026-11-16 |
| H14 | Pair shared edge: food and water touch at x 87. One grey plate and one black frame wrap both (171x77). | W:135-151 | Verified - in use | 2026-11-16 |
| H15 | In the food and water pair, the 2px between fills shows the grey plate, not a black line. | W:139, W:146 | Unverified - test | 2026-11-16 |
| H16 | `frameEdge` is a `filledsprite`, `fill="1"`, black, on top of each frame. Purpose not known. Do not remove. | W:73 | Unverified - test | 2026-11-16 |
| H17 | Progression rows: the 2px line becomes a 3px solid black `menu_empty3px` edge. | T:237-241 | Verified - in use | 2026-11-16 |
| H18 | Client path: `<conditional evaluator="client">` with `mod_loaded('AGF-EnhancedAGF')`. | W:152-156 | Verified - in use | 2026-11-16 |
| H19 | HUD text outline: `effect="outline8" effect_color="0,0,0,255" effect_distance="1,1"`. | W:71 | Verified - in use | 2026-11-16 |
| H20 | Cards have a 20px pad from content to card edge. | W:2053, W:2815 | Verified - in use | 2026-11-16 |
| H21 | Opacity: `globalopacitymod` values in use: `0` (167), `1.45` (34), `1.5` (13), `0.95`. | W (all) | Verified - in use | 2026-11-16 |
| H22 | Vanilla filled sprites skip fill changes smaller than 0.5% (decompiled `XUiV_Sprite.cs` ~205), so a separate cap on a filled sprite can drift. Two methods are in use. Target bar (1.2): size one black bar from the fill once and anchor the red fill inside it, 2px short (`anchor_run_once="false"`). Block health (13.1): size one grey bar from the fill once (`agfBlockGrey`, 150*fill+2, guarded) and anchor a 2px solid black cap to its right (`agfBlockCap`, `anchor_run_once="false"`), hidden at 0, full, and invalid (empty, '0', NaN, or ±Infinity). | W:1.2, W:13.1 | Verified - in use | 2026-11-17 |
| H23 | Black icon outlines made from 8 offset images under the real icon are super cheap on performance, even on 100 icons at once. XML-only performance concerns are mainly buffs and how much they must count or update. | Aurora, in-game test (also H11, H12) | Verified - in use | 2026-11-17 |

## Colors
| # | Fact | Source | Status | Date |
|---|---|---|---|---|
| C1 | Prompt key green `00ff00`. Game gold `DECEA3`. Text `FFFFFF`. | L:2 | Verified - in use | 2026-11-16 |
| C2 | Prompt red `ff0000`. | L:6 | Verified - in use | 2026-11-16 |
| C3 | Softer green `33CC33` (chicken coop). | L:175 | Verified - in use | 2026-11-16 |
| C4 | Collector colors: water `00ADD8`, dirty water `CABE21`, honey `FFA500`. | L:4-5, apiaryHasHoney | Verified - in use | 2026-11-16 |
| C5 | Server alert red `FF5555`, orange `FFA94D`. | ScreamerAlert L:14-17, GlobalStormTracker L:2 | Verified - in use | 2026-11-16 |
| C6 | Chat: green `86A67F`, lavender `B8A3D8`, pink `C38FAE`. | ScreamerAlert L:2-13 | Verified - in use | 2026-11-16 |
| C7 | AGF title `141,181,128` (`8DB580`). Lock button selected red `255,0,0`. | S:14, S:18 | Verified - in use | 2026-11-16 |
| C8 | Prompts stay 00FF00 / FF0000 for now. Test in game: soft green 86A67F and soft red FF5555 vs current; lockable slots 185,25,30,135 and 0,180,60,135 dim enough? | T:104-105 | Unverified - test | 2026-11-16 |

## Tabs (pause menu and TabSelector)
| # | Fact | Source | Status | Date |
|---|---|---|---|---|
| T1 | A TabSelector needs tabsHeader, tabsContents, and at least one child TabSelectorTab under tabsContents after patch if blocks run. Empty tabsContents logs XUiC_TabSelector.Tabs / TabSelector without any TabSelectorTabs in 'tabsContent'. Vanilla shape: CharacterFrameWindow. Full guide: TABS.md. | Vanilla W ~1265; Progress log 2026-11-17 | Verified - in use | 2026-11-17 |
| T2 | mod_loaded('Name') works only in patch if cond. It is not a {# ...} binding function. That binding logs Function not found / Parameter name: mod_loaded, then an empty visible boolean parse error. | Progress log 2026-11-17; BindingNcalcFunctions | Verified - in use | 2026-11-17 |
| T3 | To show a pause-menu window only when other mods are loaded, wrap the xui.xml append to /xui/window_group[@name='ingameMenu'] in conditional/if cond=mod_loaded(...) or .... Do not use visible="{# mod_loaded(...)}". Keep the same names in the page if blocks so the inner TabSelector is never empty. HUDPlus Chat Commands uses this. | HUDPlus xui.xml section 3; TABS.md | Verified - in use | 2026-11-17 |

## Not yet found
- Which vanilla sprites have a gradient. Unverified - test.
- How `anchor` and `pivot` together change `pos`, with numbers. Unverified - test.
