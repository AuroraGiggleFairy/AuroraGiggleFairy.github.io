# Known Tricks

Plain markdown on purpose. It is for Cursor and saves tokens.
A trick gets around a hard game limit. Check here before saying "can't be done."
Never remove or "fix" a trick without asking Aurora.

| # | Limit | Trick | Where | Side effects | Source | Status | Date |
|---|---|---|---|---|---|---|---|
| K1 | Max 3 columns in a window group. | Inventory and insight show as 2 separate columns. | Inventory, inspect panels | Can break other interactable windows that open (loot, stations). Check them. | Aurora; W:1286 (6.9) | Unverified - test (exact XML not traced) | 2026-11-16 |
| K2 | XP circle hides on a vehicle. | The XP cluster is rebuilt inside `HUDLeftStatBars` (not the toolbelt). The fill borrows `controller="ToolbeltWindow"` to get `{xp}`. Maybe this is why it stays on a vehicle. "XP circle" = the whole cluster. | W:126-133 | Toolbelt changes may affect it. | Aurora; W:130 | Unverified - test | 2026-11-16 |
| K3 | No outline option for item icons. | 8 black copies at +-1 px under the real icon. Not even. Best XML-only way. | Ammo popup | Do not "perfect" it with non-XML. | W:240-254 | Verified - in use | 2026-11-16 |
| K4 | No border option for symbol icons. | Black parent copy, real icon as child on top (iconbutton uses 8 ring children too). | Paging icons | Hover scale grows both. | C:11-20 | Verified - in use | 2026-11-16 |
| K5 | Player opacity fades borders. | `globalopacitymod="0"` + alpha 255 on black borders. | Every window | None known. | W:72, W:2892 | Verified - in use | 2026-11-16 |
| K6 | Plate must draw behind window pieces. | Put the card window LAST in the group (or a spacer first). | Stations, spotlight, map, quests | Order in `xui.xml` matters. | xui.xml 31-35, 97-120; W:2152 | Verified - in use | 2026-11-16 |
| K7 | Recipe inspect pushes inventory down. | Window `height="1"`. Content still draws. | Recipe inspect, buff inspect | None known. | W:1458, W:1787-1790 | Verified - in use | 2026-11-16 |
| K8 | Controller needs a child you want gone. | Keep it, hide it. | Buff inspect action list | Removing it breaks the window. | W:1455 (6.12) | Verified - in use | 2026-11-16 |
| K9 | One conditional keeps only the first true `if`. | Give each check its own `<conditional>`. | Right HUD without EnhancedAGF | None known. | W:663 (2.4b) | Verified - in use | 2026-11-16 |

## Wishlist (not now)
- Even black border on item icons: make a black-border image per icon. Client-side only. Needs checking.
