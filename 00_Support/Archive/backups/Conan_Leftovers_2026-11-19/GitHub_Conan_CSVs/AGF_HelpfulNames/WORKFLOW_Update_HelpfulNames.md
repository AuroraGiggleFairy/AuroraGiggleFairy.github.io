# AGF HelpfulNames Update Workflow

## Purpose
This runbook defines the repeatable process to refresh:
- `AGF_ItemTable_HelpfulNames.csv`
- `AGF_RecipeTable_HelpfulNames.csv`
- `AGF_FeatTreeTable_HelpfulNames.csv`

from marked rows in:
- `_WorkingData/Working_Export-ItemTable.csv`

Use this as the authoritative reference when asking AI to perform HelpfulNames updates.

## Scope And Guardrails
- Edit scope: only files inside `AGF_HelpfulNames`.
- Source scope: read `_WorkingData/Working_Export-ItemTable.csv` and, when needed, `_EnhancedData` for reference checks.
- Do not read other mod folders unless explicitly requested.
- If an unaccounted scenario appears (missing keys, duplicate IDs, schema drift, conflicting values), stop and report before applying destructive changes.

## Dev Kit Merge Control Requirement (Critical)
- For DataTable merge-control assets used by HelpfulNames, the control row name must be exactly `MergeControl_Default`.
- This applies to both ItemTable and RecipeTable merge control tables.
- If the row name is different (for example `NewRow`), runtime can fall back to broad/full-row behavior.

## Source Columns Used
From `_WorkingData/Working_Export-ItemTable.csv`:
- `---` (item ID key)
- `C_HelpfulNames_Modified` (selection flag)
- `C_NewName` (desired HelpfulName value)
- Any downstream reference fields needed for copy-through consistency

## Standard Refresh Sequence
1. Build source set from working table:
   - Include rows where `C_HelpfulNames_Modified` is set (for example `x`).
   - Ignore rows where `C_NewName` is blank.

2. Refresh `AGF_ItemTable_HelpfulNames.csv`:
   - Match on item ID: source `---` -> target `---`.
   - Set target `Name = source C_NewName` for matched/selected rows.
   - Keep other target columns unchanged unless explicitly requested.
   - If selected source row is missing in target, report count and sample IDs before insert decisions.

3. Refresh `AGF_RecipeTable_HelpfulNames.csv` using updated item names:
   - Build rename map from marked working rows: source `---` -> `C_NewName`.
   - Apply direct rename where recipe row ID matches source ID (`recipe --- == source ---`).
   - Also apply DLC recipe-ID mapping using `GamingTools_RecipeItem_Map_MarkedDLC_HelpfulNames.csv`:
     - Use map rows with `Status = ok`.
     - For each map row, set `RecipeName` by `RecipeID` from the marked source item's `C_NewName` via `ItemID`.
     - Insert missing `RecipeID` rows when needed for mapped DLC coverage.
   - Set only `RecipeName` from these mappings.
   - Exclude transformation recipes from rename propagation (`RecipeType = Transformation`).
   - Do not infer final recipe renames via fuzzy text matching.
   - Keep this file as a sparse override table: include explicitly mapped rows only.

4. Refresh `AGF_FeatTreeTable_HelpfulNames.csv` using updated recipe names:
   - Build recipe ID -> recipe name map from updated HelpfulNames recipe table (`---` -> `RecipeName`).
   - Parse `RewardRecipe` list values and collect linked recipe IDs.
   - For feats with exactly one linked recipe that resolves to a mapped name, set `FeatName` to that mapped recipe name.
   - For feats with multiple recipe links or no resolvable mapping, do not overwrite automatically; report them.

5. Validation report (required):
   - Count of selected source items.
   - Count of item rows updated.
   - Count of recipe rows updated.
   - Count of recipe rows skipped as transformation.
   - Count of recipe rows retained in sparse override table.
   - Count of feat rows updated.
   - Count/list samples for unresolved, missing, duplicate, or ambiguous links.

## DLC Note
For this workflow state, DLC recipe names are applied from explicit recipe-ID mapping.
- Use `GamingTools_RecipeItem_Map_MarkedDLC_HelpfulNames.csv` (`Status = ok`) as recipe-ID source.
- Do not infer final recipe renames from fuzzy name-only matching.
- Appending missing recipe rows is allowed when a mapped `RecipeID` is missing from `AGF_RecipeTable_HelpfulNames.csv`.

## Conflict Handling
If both source and target contain competing non-empty values not covered by rules above:
- Stop and provide a short conflict report.
- Ask for explicit rule selection before continuing.

Allowed rule choices:
- Fill-blank only
- Replace matched field(s)
- Replace all mapped fields for matched rows
- Custom user rule

## Reusable AI Prompt
Use this prompt to run the workflow consistently:

"Apply `AGF_HelpfulNames/WORKFLOW_Update_HelpfulNames.md`.
Refresh HelpfulNames from `_WorkingData/Working_Export-ItemTable.csv` using rows where `C_HelpfulNames_Modified` is set and `C_NewName` is non-empty.
Update item names first (`Name <- C_NewName` by `---`), then update recipe `RecipeName` by both direct recipe ID matches and `GamingTools_RecipeItem_Map_MarkedDLC_HelpfulNames.csv` (`RecipeID` from mapped `ItemID`).
Skip `RecipeType = Transformation` for recipe renames.
Do not overwrite unresolved/ambiguous links.
Return a validation report with update counts and unresolved samples."

## Notes
- This workflow is intentionally conservative: deterministic updates first, ambiguity reported for approval.
- If schema changes in any CSV, update this document before the next run.