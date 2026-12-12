param(
    [string]$RecipeTablePath = "C:\GitHub\Conan\AGF_HelpfulNames\AGF_RecipeTable_HelpfulNames.csv",
    [string]$ItemTablePath = "C:\GitHub\Conan\AGF_HelpfulNames\AGF_ItemTable_HelpfulNames.csv",
    [string]$WorkingItemTablePath = "C:\GitHub\Conan\_WorkingData\Working_Export-ItemTable.csv",
    [string]$RecipeMapPath = "C:\GitHub\Conan\AGF_HelpfulNames\GamingTools_RecipeItem_Map_MarkedDLC_HelpfulNames.csv",
    [switch]$AppendMissingRows
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

foreach ($p in @($RecipeTablePath, $ItemTablePath, $WorkingItemTablePath, $RecipeMapPath)) {
    if (-not (Test-Path $p)) {
        throw "Missing required file: $p"
    }
}

$recipeTable = Import-Csv $RecipeTablePath
if ($recipeTable.Count -eq 0) {
    throw "Recipe table is empty: $RecipeTablePath"
}

$columns = @($recipeTable[0].PSObject.Properties.Name)
if (-not ($columns -contains "---") -or -not ($columns -contains "RecipeName")) {
    throw "Recipe table must include columns '---' and 'RecipeName'"
}

# Build ItemID -> HelpfulName map, preferring explicitly marked C_NewName from working data.
$itemNameById = @{}
$working = Import-Csv $WorkingItemTablePath
foreach ($row in $working) {
    $id = $row."---"
    if ($null -eq $id) { continue }
    $idStr = [string]$id
    if ([string]::IsNullOrWhiteSpace($idStr)) { continue }
    if ($idStr -notmatch "^\d+$") { continue }
    if ($row.C_HelpfulNames_Modified -notmatch "^(?i:x|true|1|yes)$") { continue }
    if ([string]::IsNullOrWhiteSpace($row.C_NewName)) { continue }
    $itemNameById[$idStr] = [string]$row.C_NewName
}

$itemHelpful = Import-Csv $ItemTablePath
foreach ($row in $itemHelpful) {
    $id = $row."---"
    if ($null -eq $id) { continue }
    $idStr = [string]$id
    if ([string]::IsNullOrWhiteSpace($idStr)) { continue }
    if ($idStr -notmatch "^\d+$") { continue }
    if ([string]::IsNullOrWhiteSpace($row.Name)) { continue }
    if (-not $itemNameById.ContainsKey($idStr)) {
        $itemNameById[$idStr] = [string]$row.Name
    }
}

# Build RecipeID -> HelpfulName from the gaming.tools map.
$mapRows = Import-Csv $RecipeMapPath | Where-Object {
    $_.Status -eq "ok" -and $_.RecipeID -match "^\d+$" -and $_.ItemID -match "^\d+$"
}

$recipeNameById = @{}
foreach ($row in $mapRows) {
    $recipeId = [string]$row.RecipeID
    $itemId = [string]$row.ItemID
    if ($itemNameById.ContainsKey($itemId) -and -not [string]::IsNullOrWhiteSpace($itemNameById[$itemId])) {
        $recipeNameById[$recipeId] = $itemNameById[$itemId]
    }
}

if ($recipeNameById.Keys.Count -eq 0) {
    throw "No RecipeID -> HelpfulName mappings could be built from the provided files"
}

$recipeById = @{}
foreach ($row in $recipeTable) {
    $id = $row."---"
    if ($null -eq $id) { continue }
    $idStr = [string]$id
    if ([string]::IsNullOrWhiteSpace($idStr)) { continue }
    if (-not $recipeById.ContainsKey($idStr)) {
        $recipeById[$idStr] = $row
    }
}

$updated = 0
$added = 0
foreach ($recipeId in $recipeNameById.Keys) {
    $newName = $recipeNameById[$recipeId]
    if ($recipeById.ContainsKey($recipeId)) {
        $row = $recipeById[$recipeId]
        if ([string]$row.RecipeName -ne [string]$newName) {
            $row.RecipeName = $newName
            $updated++
        }
        continue
    }

    if (-not $AppendMissingRows) {
        continue
    }

    $ordered = [ordered]@{}
    foreach ($c in $columns) { $ordered[$c] = "" }
    $ordered["---"] = $recipeId
    $ordered["RecipeName"] = $newName
    if ($ordered.Contains("ShortDesc")) { $ordered["ShortDesc"] = "Imported from gaming.tools mapping" }
    if ($ordered.Contains("Rank")) { $ordered["Rank"] = "Common" }
    if ($ordered.Contains("RecipeType")) { $ordered["RecipeType"] = "None" }
    if ($ordered.Contains("TimeToCraft")) { $ordered["TimeToCraft"] = "0.000000" }
    if ($ordered.Contains("Tier")) { $ordered["Tier"] = "0" }
    if ($ordered.Contains("CraftXP")) { $ordered["CraftXP"] = "0" }
    if ($ordered.Contains("CraftingStations")) { $ordered["CraftingStations"] = "0" }
    if ($ordered.Contains("RequiredFuel")) { $ordered["RequiredFuel"] = "0" }
    if ($ordered.Contains("DestroyStationOnComplete")) { $ordered["DestroyStationOnComplete"] = "False" }
    if ($ordered.Contains("RecipeItemFlags")) { $ordered["RecipeItemFlags"] = "0" }
    if ($ordered.Contains("Result1ID")) { $ordered["Result1ID"] = $recipeId }
    if ($ordered.Contains("Result1Quantity")) { $ordered["Result1Quantity"] = "1" }
    if ($ordered.Contains("IsThrallMachineRecipe")) { $ordered["IsThrallMachineRecipe"] = "False" }
    # Keep appended placeholder rows non-craftable; they exist for display-name mapping.
    if ($ordered.Contains("IsRecipeEnabled")) { $ordered["IsRecipeEnabled"] = "False" }
    if ($ordered.Contains("IsCraftingTimeUnaffectedByServerSettings")) { $ordered["IsCraftingTimeUnaffectedByServerSettings"] = "False" }
    if ($ordered.Contains("DLCPackage")) { $ordered["DLCPackage"] = "Unknown_DLC_From_GamingTools" }

    $newRow = [pscustomobject]$ordered
    $recipeTable += $newRow
    $recipeById[$recipeId] = $newRow
    $added++
}

$stamp = Get-Date -Format "yyyyMMdd_HHmmss"
$backup = [System.IO.Path]::Combine(
    [System.IO.Path]::GetDirectoryName($RecipeTablePath),
    "AGF_RecipeTable_HelpfulNames.backup_before_dlc_merge_$stamp.csv"
)
Copy-Item -Path $RecipeTablePath -Destination $backup -Force
$recipeTable | Export-Csv -Path $RecipeTablePath -NoTypeInformation

Write-Host "Backup: $backup"
Write-Host "Recipe IDs mapped: $($recipeNameById.Keys.Count)"
Write-Host "Rows updated: $updated"
Write-Host "Rows added: $added"
Write-Host "Final rows: $((Import-Csv $RecipeTablePath).Count)"
