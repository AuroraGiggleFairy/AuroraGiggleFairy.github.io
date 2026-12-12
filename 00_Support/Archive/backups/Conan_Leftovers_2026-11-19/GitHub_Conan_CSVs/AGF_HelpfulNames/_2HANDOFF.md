# AGF AI Handoff Rules

## Purpose
This file is a compact handoff for using AI as an execution tool during this project.

## Hard Rules For AI
- Only edit files inside `AGF_HelpfulNames`.
- Read sources from `_WorkingData` and `_EnhancedData` as required by `WORKFLOW_Update_HelpfulNames.md`.
- Do not read other mod folders unless explicitly instructed.
- Do not move files from `_EnhancedData`.
- Prefer small, testable edits over large refactors.
- Treat assumptions as unverified until tested.
- If an unaccounted scenario appears, stop and escalate before applying value changes.
- Never choose merge conflict behavior without explicit user approval.
- For Dev Kit merge-control DataTables, row name must be exactly `MergeControl_Default`.
- For recipe renames: match/write by recipe row ID (`---`) only; never infer final renames from `Result1ID`.
- For recipe renames: update `RecipeName` only, skip `RecipeType = Transformation`.
- DLC recipe-ID mapping from `GamingTools_RecipeItem_Map_MarkedDLC_HelpfulNames.csv` is allowed.
- Appending missing mapped DLC recipe rows is allowed when `RecipeID` is explicit in the map.

## Working Style
- Keep changes incremental and reversible.
- Record key findings in `_1WORKFLOW_NOTES.md`.
- Keep language direct, concise, and structured.
- Avoid speculative "final" architecture until test results confirm behavior.

## Merge Conflict Approval Gate (Mandatory)
Before applying merge edits where source and target both have values:
- Provide a short conflict report with counts.
- Ask user to choose rule(s) for matched rows.
- Apply only approved rule(s).

Allowed rule types to present:
- DLC-only: write DLC column only.
- Fill-blank: write only where target field is blank.
- Replace-specific: replace only named columns.
- Replace-all-matched: replace all mapped fields for matched rows.
- Custom user rule.

## Current Proven Method (RecipeName)
- Recipe rename source is marked rows in `_WorkingData/Working_Export-ItemTable.csv`.
- Final write key is recipe row ID (`---`) with direct ID match and explicit mapped DLC `RecipeID` rows.
- `AGF_RecipeTable_HelpfulNames.csv` remains a sparse override table for explicitly renamed/mapped recipe rows only.

## Root Folder Cleanliness
- Keep only active runbooks, active scripts, and active tables in `AGF_HelpfulNames` root.
- Move backups/reports/deprecated files into `_Archive` with dated subfolders.
