# AGF ClutterStacks - Workflow Notes (Current)

## Primary Source Of Truth
- Execute from `WORKFLOW_Update_ClutterStacks.md`.
- Treat this file as short operational notes only.

## Active Script
- `Update-ClutterStacks.ps1`

## Inclusion Rule
- Include rows from `_WorkingData/Working_Export-ItemTable.csv` where `C_ClutterStacks_Modified` is set.
- Include marked DLC rows the same as vanilla rows.
- Exclude marked rows when `C_ClutterStacks_Stack_NewSize` is blank.

## Stack Assignment Rule
- `MaxStackSize <- C_ClutterStacks_Stack_NewSize`.

## Merge Control Row Name Requirement
- Merge control table row name must be exactly `MergeControl_Default`.

## AI Execution Guardrails
- Optional but recommended: create a timestamped backup before overwriting output.
- Store backups under `AGF_ClutterStacks/_Backup`.
- On schema drift or missing required columns: stop and report.
- After write: report row counts and sample IDs.
