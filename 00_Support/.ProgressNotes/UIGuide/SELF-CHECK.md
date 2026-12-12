# UI Self-Check

Plain markdown on purpose. It is for Cursor and saves tokens.
Run this before and after EVERY UI edit. Do not wait to be asked.
Report each line as Yes, No, Test, or N/A, with one short note.

## Before the edit
1. **Read** CHEATSHEET.md and the mod's code map.
2. **Find before edit.** Search the XML for the window or element by name. Is it already replaced or edited? Edit it THERE. Never add new lines at the bottom for something that exists.
3. **Name the target.** Say the file, line, and element name you will change.
4. **Edit, don't add.** Change the element that exists. A new layer needs Aurora's OK first.
5. **Big change?** If many lines change in one vanilla window, propose: remove it and rebuild it with the same vanilla name.
6. **Limit in the way?** Check KNOWN-TRICKS.md before saying it can't be done. Never undo a trick without asking.
7. **Icon name.** Use her exact name. Fix capitals from the game list and tell her. No match: ask.

## After the edit
8. **One background per spot.** No stacked fills. No new layer on top of an old one.
9. **Solid black border** on every new or changed window. No gradient. `globalopacitymod="0"`.
10. **Fill cap** on every new or changed fill. Test 0, empty, missing, and coming back.
11. **Fill meets border.** No gap between fill and border.
12. **Shared edges.** Where two sections touch: one line only. No double-thick line. No gap. Each background fills its own section up to that line. No overlap.
13. **Layout check:**
    - Padding inside each card is equal. Say the number.
    - Each column starts at the right height.
    - Each heading sits in the right spot and follows the gap.
    - Gaps between columns are equal. Say the number.
    - Backgrounds use the right color and solid sprite.
14. **Centering.** Both ways = `pivot="center"`. Up and down only = `pivot="left"`, y = -(height / 2).
15. **Opacity.** Readable at the lowest AND highest player opacity. Mark Test until Aurora checks in game.
16. **Both paths.** Works with HUDPlus alone. Works with the client mod (EnhancedAGF).
17. **One variant.** Only one version shows at a time. No server and client copies both visible.
18. **Conditionals.** Each `mod_loaded` name matches that mod's current ModInfo Name. Use `mod_loaded` only in patch `<if cond>`, never in a `{# ...}` binding. See TABS.md.
19. **Side effects.** Other windows that open with this one still look right (stations, loot, trader).
20. **Case.** Every attribute name and value matches vanilla spelling.
21. **XML loads.** No XPath warnings. No TabSelector-without-tabs errors. After conditionals, every `TabSelector` still has at least one `TabSelectorTab` in `tabsContents`. Mark Test until the game runs.
22. **Purple Book page?** Its own rules also pass. If they disagree, the Purple Book rule wins.

## Report
List 1-22 with a result. Only lines that are not Yes need a note.
