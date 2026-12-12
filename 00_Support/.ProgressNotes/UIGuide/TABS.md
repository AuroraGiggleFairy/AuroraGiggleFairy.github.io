# TabSelector and pause-menu windows

Plain markdown on purpose. It is for Cursor and saves tokens.
Confirmed in Aurora's Progress game log on 2026-11-17, and against vanilla CharacterFrameWindow in Data/Config/XUi_InGame/windows.xml.

## Required TabSelector shape

Copy this shape from vanilla. Names are required.

- A parent `rect name="tabs" controller="TabSelector"`.
- A child `rect name="tabsHeader"` with one or more `controller="TabSelectorButton"` (or a grid that builds those buttons).
- A child `rect name="tabsContents"`.
- Each page is a **child of `tabsContents`**: `rect controller="TabSelectorTab"` with a `tab_key`.
- After all patch `<if>` blocks run, `tabsContents` must still have **at least one** `TabSelectorTab`.

Vanilla sample: CharacterFrameWindow, Progress Data/Config/XUi_InGame/windows.xml around line 1265. The pause menu itself is not a TabSelector. Vanilla ingameMenu in xui.xml only has `<window name="ingameMenu" />`. Extra pause windows are appended to that group.

## If the tabs are missing

The game logs both of these, then the window is broken:

- `Could not find any matching views for auto bind field. XUiC_TabSelector.Tabs (expected type: XUiC_TabSelectorTab, expected name: 'tabsContents.')`
- `TabSelector without any TabSelectorTabs in 'tabsContent'`

`tabsContent` in that second line is the controller's wording. The XML name is `tabsContents`.

Do not wrap every `TabSelectorTab` in `mod_loaded` unless something else guarantees at least one tab remains. A nested TabSelector (for example, pages inside an already-open details tab) has the same rule.

## Patch if versus `{#}` bindings

`mod_loaded('ModInfoName')` is a **patch** function. Use it only in `<if cond="...">` (usually inside `<conditional>`). Those run when the XML is merged.

It is **not** a runtime binding function. `{# mod_loaded('...')}` fails with:

- `Binding expression can not be evaluated: {# ... mod_loaded(...) ... }`
- `EXC Function not found` / `Parameter name: mod_loaded`
- Then `visible` becomes empty, and: `Can not parse input ('', type System.String) into target type System.Boolean for attribute 'visible'`

Runtime `{# ...}` functions come from BindingNcalcFunctions (`gamestat`, `gamepref`, `cvar`, and the like). `mod_loaded` is not in that list. See also look-conditional.mdc.

## How to show a pause window only when other mods are loaded

Do not hide the opener with `visible="{# mod_loaded(...)}"`. That binding will error even when the button should be hidden.

Gate the **window group** instead, in Config/XUi_InGame/xui.xml:

```xml
<conditional>
	<if cond="mod_loaded('AGF-EnhancedAGF') or mod_loaded('AGF-ScreamerAlert') or mod_loaded('AGF-3VisualEntityTrackerAddon') or mod_loaded('AGF-2VisualEntityTracker') or mod_loaded('AGF-LockableStations')">
		<append xpath="/xui/window_group[@name='ingameMenu']">
			<window name="windowAGFFeatures"/>
		</append>
	</if>
</conditional>
```

When the condition is false, the window is not added to the pause menu. No button. No TabSelector. No error.

Keep the same mod names in the page `<if>` blocks inside the window, so the inner TabSelector is never empty when the window is added. You may define the window in windows.xml always; unused window definitions do not open by themselves.

HUDPlus Chat Commands uses this pattern (both copies), 2026-11-17.
