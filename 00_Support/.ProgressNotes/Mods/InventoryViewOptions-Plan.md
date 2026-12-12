# Inventory View Options - Plan (Enhanced AGF)

Plan only. No mod files were changed. Written Nov 20, 2026.
Game: V3.4.0 only. No version conditionals.
Owner of this file's Enhanced AGF part: Grok Bot. Other parts: see the two helper sections.

## 1. Goal

Enhanced AGF gives each player a settings wheel on the HUD Plus inventory. It knows the bag size in use and lays the bag out to match.

| Mode | What the player sees |
|---|---|
| Vanilla (default) | Normal HUD Plus bag. 6 columns, 64px cells, scrolls. |
| Fit Current | Every slot the player has now, no scroll. 50px cells, up to 12 rows. |
| Fit Max | The server's full layout (the HUD Plus XML layout). |
| Manual | Player picks the cell size. Scrolls if it does not fit. |
| Live update (toggle) | Fit Current re-fits when the bag grows or shrinks. |
| Max width (limit) | The widest the bag may get. A limit, not a forced width. |

Rule (Aurora, t414u): HUD Plus decides what is shown. Enhanced AGF is the binding and the behavior.

## 2. What Enhanced AGF Does Today (InventoryZoom.cs)

| Item | Today |
|---|---|
| Turns on | Client only, HUD Plus (AGF-1HUDPlus) or Dishong compat loaded |
| Turns off | No Scroll Backpack loaded (whole feature off) |
| Backpack192 loaded | "authoredBase": reads the XML grid's columns and cell size as the base. Width option not used. |
| Zoom | Two cloned buttons (btnInvZoomOut, btnInvZoomIn) plus a % readout in the actions row. Ctrl + mouse wheel also zooms. |
| Zoom math | Column offset in steps of 2. Max +6, min 2 columns. cell = baseCols x baseCell / cols. |
| Width option | Video Options row "BackpackWidth": Default 6, Wide 8, Wider 10, Widest 12 columns. Adds 64 per column to the window. Hidden when Backpack192 or No Scroll is loaded. |
| Saved settings | PlayerPrefs AGF.EnhancedAGF.InventoryZoom (offset), AGF.EnhancedAGF.InventoryColumns |
| Layout moves | ApplyColumn moves card, header, and row pieces. WidenBackpack sets the window width before stack layout. Reflow re-centers the window group. ResizeSlot scales every piece inside a slot. |

What changes:

| Change | Why |
|---|---|
| Remove the No Scroll early exit | The wheel must work with every backpack mix |
| Replace the column offset with a view mode and one layout function | One math path for all modes |
| Replace the two zoom buttons and % readout with one wheel button | Aurora's design |
| Let ApplyColumn and WidenBackpack run on any target width, also on an authored base | Fit Current, Vanilla and Max width change the width on 120 and 192 too |
| Video Options "BackpackWidth" row becomes the Max width limit (or moves into the wheel) | Width is a limit now |
| Add Backpack120 to the backpack mod name list | New mod |

## 3. Knowing The Bag Size (Runtime Detection)

Use live game values first. Mod names are only a hint and a log line.

| Value | Source | Notes |
|---|---|---|
| Current slots (N) | xui.PlayerInventory.Backpack.SlotCount, same value as XUiC_Backpack.BackpackSlots (binding container_slots) | Changes when a backpack is worn or removed |
| Free slots | entityPlayer.CarryCapacity | Slots past this are locked (AttributeLock) |
| Max slots (M) | Player MaxBagSize (192 with Backpack192, 96 vanilla) | Find the exact member in step 0. EntityPlayer.CalcCurrentBackpackSize clamps to it |
| Cell count in the XML grid (C) | XUiV_Grid rows x cols at first open (CaptureBase) | The DLL cannot add cells. N must never be more than C |
| Fit Max layout | The HUD Plus XML grid as authored (cols, rows, cell) | This is the server's layout |
| Mods (hint) | ModManager.GetMod: AGF-NoScrollBackpack, AGF-Backpack192, AGF-BackpackMin60, Backpack120 name (from Mod Helper 2) | Uses the ModInfo Name, so the zzz folder rename does not matter |

Why live values: a player can join a server that has Backpack192 but not have it in their own Mods folder. ModManager on that PC says "not loaded", but the bag is still 192. The EnhancedAGF note already lists the same problem for Screamer and Tracker rows.

Live update hook:
- Postfix on XUiC_Backpack.RefreshBackpackSlots (it runs when BackpackSlots or CarryCapacity changes).
- If N changed and the mode is Fit Current with Live on, re-run the layout, then Reflow.
- Only while the bag window is open. Also on every open.

The game already hides cells past N. The slot templates have visible="{# ( !defined('container_slots') or (int(${repeat_i}) < int(container_slots)) ) and matches_search }" (vanilla item_stack, HUD Plus item_stackAGF and item_stackAGF_noscroll, No Scroll item_stack_noscroll, Backpack192 item_stack_agf192).

## 4. Layout Math

HUD Plus inventory box (from Progress windows.xml, hash 46CA9A16):

| Piece | Value |
|---|---|
| Content height | 607. Grid area 600 high (3 pad top, 4 bottom) |
| Content x | 448 in the window |
| Window width | 448 + content width (854 for 406). Keeps the "box stops 20 before its card" centering rule |
| columnCardEdge | pos 428, width = content + 40 |
| columnCard | pos 432, width = content + 32 |
| Header right icons | move by (content - 406) |
| Action buttons, filters, search | move by (content - 406) / 2 |
| Fit content width | cols x cell + 6 |
| Scroll content width | cols x cell + 22 (3 pad, 3 gap, 16 scrollbar) |

### Fit (Fit Current and Fit Max)

Same pattern Aurora picked: 50px cells, 12 rows, only columns change.

- cols = max(8, ceil(N / 12)). Fit Max uses N = M.
- rows = ceil(N / cols).
- If cols x 50 + 6 is wider than the Max width limit: cols = floor((limit - 6) / 50), then shrink the cell to the biggest size where rows x cell <= 600. Still no scroll.
- Never fewer than 8 columns. The action row needs 406 (11 filter icons).

| Slots (N) | Cols x Rows | Cell | Content | Window |
|---|---|---|---|---|
| 48 | 8 x 6 | 50 | 406 | 854 |
| 60 | 8 x 8 | 50 | 406 | 854 |
| 96 | 8 x 12 | 50 | 406 | 854 |
| 100 | 9 x 12 | 50 | 456 | 904 |
| 120 | 10 x 12 | 50 | 506 | 954 |
| 144 | 12 x 12 | 50 | 606 | 1054 |
| 160 | 14 x 12 | 50 | 706 | 1154 |
| 192 | 16 x 12 | 50 | 806 | 1254 |

Bags 96, 120 and 192 match the locked XML layouts exactly, so Fit Max on those is a no-op.

Live off: Fit Current keeps its columns. It never shrinks by itself. It still grows if N would not fit, so no slot is ever hidden. (Open question Q3.)

### Vanilla

6 columns, 64px, scrolls. Content 406, window 854. Same on every bag size.

### Manual

- Player steps the column count (keeps the grid exactly as wide as the box). Width = current mode width within the limit.
- cell = floor(grid width / cols). rows = ceil(N / cols). Scrolls when rows x cell > 600.
- Ctrl + mouse wheel steps it too (as today), and switches the mode to Manual.
- Readout shows % of 64px.

### Max width

| Option | Limit |
|---|---|
| Normal | content 406 (window 854) |
| Server | the Fit Max width from the XML |
| Screen (recommended default) | widest that keeps the widest open menu (workstations) on screen, measured from the open window group at layout time |

Screen also fixes the known issue: 192 No Scroll workstations are wider than a 1920 screen at UI size 100%.

## 5. Coexisting With The HUD Plus XML

| Rule | Detail |
|---|---|
| XML is Fit Max | HUD Plus 6.14, 6.14.1 and 6.14.2 (plus the new 120 section) stay the server-only look. No Enhanced AGF = no change |
| Enhanced AGF changes on top | Runtime only: grid cols and cell, piece widths and positions, window width, then RecenterWindowGroup |
| A scrollview is needed | No Scroll layouts remove the scrollview. Vanilla and Manual need one. HUD Plus keeps a scrollview when Enhanced AGF is on, with the bar shown only when needed |
| Client gate | Enhanced AGF only XML uses the client path: conditional evaluator="client" plus mod_loaded('AGF-EnhancedAGF') (CHEATSHEET section 11). One variant shows at a time |
| Wheel in XML | The wheel button and the small menu are HUD Plus XML in that client gate. The DLL gives the bindings and the click handlers (Aurora's rule) |
| Cell count | Each HUD Plus grid must have at least M cells. Today: scroll grid 6 x 32 = 192, No Scroll 8 x 12 = 96, 192 No Scroll 16 x 12 = 192. The 120 grid needs 120 or more |
| Templates | Any slot size change updates the item_stack templates in templates.xml in the same pass. At runtime, ResizeSlot must scale the same pieces (icon, count, badges, bars, overlays) |
| Related files | Check windows.xml, templates.xml, xui.xml, No Scroll, Backpack192, Backpack120 before and after each edit. Run UIGuide SELF-CHECK 1-22 |
| Old Width option | Remove the 64-per-column widen when a fit mode is on, so it never adds width twice (the Backpack192 note warns about this) |
| Vanilla HUD (no HUD Plus) | No wheel. Out of scope for now |

### Wheel UI

| Piece | Plan |
|---|---|
| Button | One gear-style icon where the zoom buttons sit now, icon30px style like the sort button |
| Menu | Small card next to the button. Rows: Vanilla, Fit Current, Fit Max, Manual (with - and + and %), Live update on/off, Max width |
| Look | Solid black border, globalopacitymod="0", one fill, fill cap. Same row height as the actions row |
| Saved | PlayerPrefs: AGF.EnhancedAGF.InventoryView, .InventoryLive, .InventoryManualCols, .InventoryMaxWidth. Old InventoryZoom and InventoryColumns are read once and moved over |
| Words | New keys in Enhanced AGF Localization.csv, all languages |

## 6. 120 Backpack (Mod Helper 2)

Placeholder. Mod Helper 2 fills this in (built in the workspace only, not Progress).

Inputs Enhanced AGF needs from this part:
- ModInfo Name of the 120 mod.
- Start slots and max slots (MaxBagSize).
- HUD Plus 120 layouts: fit (expected 10 x 12 at 50, content 506, window 954) and scrolling (6 or 8 columns at 64).
- Grid cell count in each 120 layout (must be 120 or more).
- Which mod wins when 120 and 192 are both loaded.

## 7. 192 Fixes (Mod Helper 1)

Placeholder. Mod Helper 1 fills this in.

Inputs Enhanced AGF needs from this part:
- The final folder name (the zzz prefix question). Enhanced AGF uses the ModInfo Name AGF-Backpack192, so a folder rename does not break it.
- Any change to the 6.14.2 layouts or the 192 cell counts.

## 8. Test Matrix (Enhanced AGF)

Setups. Each one is a restart. Use xui reload only inside a setup.

| # | HUD | Enhanced AGF | No Scroll | Bag mod | Bag sizes to try |
|---|---|---|---|---|---|
| S1 | HUD Plus | Off | Off | none | 48, 96 |
| S2 | HUD Plus | Off | On | none | 48, 96 |
| S3 | HUD Plus | On | Off | none | 48, 60 (Min60), 96 |
| S4 | HUD Plus | On | On | none | 48, 60 (Min60), 96 |
| S5 | HUD Plus | On | Off | 120 | 60, 96, 120 |
| S6 | HUD Plus | On | On | 120 | 60, 96, 120 |
| S7 | HUD Plus | On | Off | 192 | 96, 128, 192 |
| S8 | HUD Plus | On | On | 192 | 96, 128, 192 |
| S9 | Vanilla HUD | On | Off and On | none, 120, 192 | one each |
| S10 | HUD Plus | On | On | 192 on server only (not on this PC) | 96, 192 |

In S3 to S8, try every mode: Vanilla, Fit Current (Live off), Fit Current (Live on), Fit Max, Manual (min, mid, max), and each Max width option.

What to check:

| # | Check | Pass |
|---|---|---|
| C1 | Off setups (S1, S2) | Look exactly like today. No wheel. No errors |
| C2 | Wheel | Shows only with HUD Plus + Enhanced AGF. Old zoom buttons gone. Menu opens and closes |
| C3 | Numbers | Cols, rows, cell and window width match the tables in section 4 |
| C4 | No hidden slots | Every slot up to N can be reached in every mode |
| C5 | No extra cells | Cells past N are hidden |
| C6 | Locked slots | Slots past free slots still show the lock color |
| C7 | Live on | Put on or take off a backpack with the bag open. Layout follows |
| C8 | Live off | Layout stays. It grows only if slots would be hidden |
| C9 | Scroll | Vanilla and Manual scroll when needed. Fit modes never scroll. No scrollbar in fit modes |
| C10 | Centering | Outer gaps equal in crafting, workbench, forge, campfire, chem station, cement mixer, loot, trader, quest turn-in, vehicle, drone, generator, dew collector. Card seams meet, no overlap |
| C11 | Screen width | Max width Screen keeps workstations on a 1920 screen at UI size 100% |
| C12 | Slot pieces | Icon, count, durability bar, badges, lock and favorite scale with the cell |
| C13 | Restart | Mode, Live, Manual step and Max width stay after a restart |
| C14 | Old settings | Old Wide or zoom setting moves over once |
| C15 | Search and filters | Search hides non-matches in every mode |
| C16 | Multiplayer | Single player, P2P host, P2P client, client on dedicated. S10: live values still give the right layout |
| C17 | EAC on | Game skips Enhanced AGF, HUD Plus XML still works |
| C18 | Log | No XPath warnings, no "exceeds backpack window's stack slot count" warning, no null refs |
| C19 | Frame rate | No drop with the bag open |
| C20 | Opacity | Wheel and menu readable at lowest and highest opacity |

## 9. Build Order (Enhanced AGF)

Small steps. Each step ends with a game test before the next.

| Step | Work | Files |
|---|---|---|
| 0 | Spikes: client evaluator gate on XUi (single player, P2P, dedicated). Scrollview with the bar hidden when it fits. MaxBagSize member name. S10 join test | none (notes only) |
| 1 | BagInfo: read N, free slots, M, C. One log line on bag open. No look change | InventoryZoom.cs |
| 2 | Layout function: input mode, N, M, limit. Output cols, rows, cell, content, window. Log the result for each mode | InventoryZoom.cs |
| 3 | Make ApplyColumn and WidenBackpack take a target width. Allow it on an authored base. Remove the No Scroll early exit | InventoryZoom.cs |
| 4 | Vanilla mode on every bag | InventoryZoom.cs |
| 5 | Fit Max (check it matches the XML), then Fit Current with Live off | InventoryZoom.cs |
| 6 | Live update hook | InventoryZoom.cs |
| 7 | Manual mode and Ctrl + wheel | InventoryZoom.cs |
| 8 | Max width limit and Screen cap | InventoryZoom.cs, VideoUiOptions.cs |
| 9 | HUD Plus XML: scrollview kept and wheel plus menu, client gate. Template pass in the same edit | HUD Plus windows.xml, templates.xml |
| 10 | Wheel controller and bindings. Remove the old zoom button code | new WheelMenu file, InventoryZoom.cs |
| 11 | Saved settings and old setting move | InventoryZoom.cs, VideoUiOptions.cs |
| 12 | Localization, all languages | Enhanced AGF Localization.csv |
| 13 | Full test matrix (section 8). Then copy to Progress | - |

Steps 9 and later need the 120 inputs from Mod Helper 2.

## 10. Open Questions For Aurora

| # | Question | My pick |
|---|---|---|
| Q1 | Fit Current with a small bag (48 or 60): keep 50px cells with empty space below, or grow the cells (up to 64) to fill the height? | Keep 50px. Same look as every fit layout |
| Q2 | Max width default: Normal, Server, or Screen? | Screen |
| Q3 | Live off: may it still grow when slots would be hidden? | Yes |
| Q4 | Vanilla mode with the 192 bag: 6 columns (854) or the 192 scrolling 8 columns (982)? | 6 columns, true HUD Plus look |
| Q5 | Keep a scrollview in No Scroll layouts when Enhanced AGF is on (needed for Vanilla and Manual)? | Yes, bar hidden when it fits |
| Q6 | Keep Ctrl + mouse wheel zoom? | Yes, it switches to Manual |
| Q7 | Move the Video Options width row into the wheel, or keep it in Video Options as the Max width? | Move it into the wheel |
