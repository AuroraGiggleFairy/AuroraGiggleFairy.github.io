# AGF ClutterStacks Update Workflow

## Purpose
This runbook defines the repeatable process to refresh:
- `AGF_ItemTable_IncreasedClutterStacks.csv`

from marked rows in:
- `_WorkingData/Working_Export-ItemTable.csv`

Use this as the authoritative reference when asking AI to perform ClutterStacks updates.

## Scope And Guardrails
- Edit scope: only files inside `AGF_ClutterStacks`.
- Source scope: read `_WorkingData/Working_Export-ItemTable.csv`.
- Do not read other mod folders unless explicitly requested.
- Do not move files.
- If schema drift appears (missing `---`, `MaxStackSize`, `C_ClutterStacks_*` columns), stop and report before writing.

## Dev Kit Merge Control Requirement (Critical)
- For DataTable merge-control assets used by ClutterStacks, the control row name must be exactly `MergeControl_Default`.
- If the row name differs, runtime can fall back to broad/full-row behavior.

## Source Columns Used
From `_WorkingData/Working_Export-ItemTable.csv`:
- `---` (item ID key)
- `C_ClutterStacks_Modified` (selection flag)
- `C_ClutterStacks_Stack_NewSize` (required desired stack size)
- `C_DLC_NonVanilla_Flag` (optional validation/reporting only)

## Standard Refresh Sequence
1. Build source set from working table:
   - Include rows where `C_ClutterStacks_Modified` is set (for example `x`).
   - Keep both vanilla and DLC rows if marked.
   - Exclude marked rows where `C_ClutterStacks_Stack_NewSize` is blank.

2. Build export rows for ItemTable format:
   - Keep only ItemTable columns (starting at `---` and everything to the right).
   - Do not include helper columns (`C_*`, `DIVIDER*`, notes) in output.

3. Set output stack value:
   - For each selected row, set `MaxStackSize` to `C_ClutterStacks_Stack_NewSize`.

4. Write output file:
   - Target: `AGF_ClutterStacks/AGF_ItemTable_IncreasedClutterStacks.csv`
   - Overwrite target with the selected transformed rows.

5. Validation report (required):
   - Count of marked source rows.
   - Count of rows written to output.
   - Count of rows with explicit `C_ClutterStacks_Stack_NewSize` values.
   - Count of marked rows skipped because `C_ClutterStacks_Stack_NewSize` is blank.
   - Count of marked DLC rows (`C_DLC_NonVanilla_Flag`).
   - Sample IDs/names from output.

## Scripted Command (Preferred)
- `powershell -ExecutionPolicy Bypass -File .\AGF_ClutterStacks\Update-ClutterStacks.ps1`

Optional flags:
- `-CreateBackup` (creates timestamped backup in `AGF_ClutterStacks/_Backup` before overwrite)

## Beginner-Friendly Manual Steps
1. Open `_WorkingData/Working_Export-ItemTable.csv`.
2. Find rows where `C_ClutterStacks_Modified` has `x`.
3. Confirm each marked row has the intended value in `C_ClutterStacks_Stack_NewSize`.
4. Run:
   - `powershell -ExecutionPolicy Bypass -File .\AGF_ClutterStacks\Update-ClutterStacks.ps1 -CreateBackup`
5. Open `AGF_ClutterStacks/AGF_ItemTable_IncreasedClutterStacks.csv` and spot-check a few rows.

## Reusable AI Prompt
"Apply `AGF_ClutterStacks/WORKFLOW_Update_ClutterStacks.md`.
Refresh `AGF_ItemTable_IncreasedClutterStacks.csv` from `_WorkingData/Working_Export-ItemTable.csv` using rows where `C_ClutterStacks_Modified` is set.
For each selected row, set `MaxStackSize` from `C_ClutterStacks_Stack_NewSize`.
Skip any marked row where `C_ClutterStacks_Stack_NewSize` is blank.
Output only ItemTable columns (from `---` onward), include marked DLC rows, and return a validation report with counts and sample IDs."

## Notes
- This workflow requires both conditions: marked plus non-blank `C_ClutterStacks_Stack_NewSize`.
- If a target file is locked, close it first, then rerun.
