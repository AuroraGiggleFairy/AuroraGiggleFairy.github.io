# AGF HelpfulNames - Workflow Notes (Current)

## Primary Source Of Truth
- Execute from `WORKFLOW_Update_HelpfulNames.md`.
- Treat this file as short operational notes only.

## Active Scripts
- `Update-HelpfulNames.ps1`
- `Fill-MissingLinkedRecipeFeat.ps1`
- `Diagnose-HelpfulNamesPropagation.ps1`

## Recipe Rename Rule (Current)
- Recipe renames are driven by marked source row IDs only (`---` + `C_HelpfulNames_Modified` + `C_NewName`).
- Match/write key is recipe row ID (`recipe --- == source ---`).
- Write scope is `RecipeName` only.
- `RecipeType = Transformation` is excluded.
- `Result1ID` is not used for fuzzy final rename writes.
- `GamingTools_RecipeItem_Map_MarkedDLC_HelpfulNames.csv` (`Status = ok`) is used for explicit DLC `RecipeID` mapping.
- `AGF_RecipeTable_HelpfulNames.csv` remains a sparse override table, but mapped DLC recipe IDs may be inserted when missing.

## DLC Recipe Naming Rule
- No fuzzy recipe matching.
- No DLC recipe rename inference via loose text-only matching.
- DLC recipe rename is applied by explicit recipe IDs from the gaming.tools map.

## Merge Control Row Name Requirement
- Merge control table row name must be exactly `MergeControl_Default`.
- Applies to both ItemTable and RecipeTable merge control tables.

## Folder Hygiene Rule
- Keep `AGF_HelpfulNames` root limited to active tables, active scripts, and runbooks.
- Move backups, one-off reports, and deprecated scripts under `_Archive`.

## AI Execution Guardrails
- Before writes: create timestamped backup of any target CSV.
- During merge conflicts or schema drift: stop and report counts + options.
- After writes: output updated/inserted counts and sample verification IDs.
