$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$workingPath = Join-Path $root '_WorkingData\Working_Export-ItemTable.csv'
$agfRecipePath = Join-Path $PSScriptRoot 'AGF_RecipeTable_HelpfulNames.csv'
$exportRecipePath = Join-Path $root '_EnhancedData\Export-RecipesTable.csv'
$oolRecipePath = Join-Path $root '_EnhancedData\Workflows\OOL\OOL_Export-RecipesTable_AllDLC.csv'
$oolItemPath = Join-Path $root '_EnhancedData\Workflows\OOL\OOL_Export-ItemTable_AllDLC.csv'
$outPath = Join-Path $PSScriptRoot 'DLC_RecipeCoverage_Report.csv'

$working = Import-Csv -Path $workingPath
$agfRecipes = Import-Csv -Path $agfRecipePath
$exportRecipes = Import-Csv -Path $exportRecipePath
$oolRecipes = Import-Csv -Path $oolRecipePath
$oolItems = Import-Csv -Path $oolItemPath

$selectedDlc = $working | Where-Object {
    ($_.C_HelpfulNames_Modified -match '^(?i:x|true|1|yes)$') -and
    -not [string]::IsNullOrWhiteSpace($_.C_NewName) -and
    -not [string]::IsNullOrWhiteSpace($_.DLCPackage) -and
    $_.DLCPackage -ne 'None'
}

# Build OOL item lookup for craftability hints.
$oolItemMap = @{}
foreach ($row in $oolItems) {
    if ([string]::IsNullOrWhiteSpace($row.'---')) { continue }
    $id = 0
    if ([int]::TryParse($row.'---', [ref]$id) -and -not $oolItemMap.ContainsKey($id)) {
        $oolItemMap[$id] = $row
    }
}

$report = New-Object System.Collections.Generic.List[object]
$resultCols = @('Result1ID', 'Result2ID', 'Result3ID', 'Result4ID')

foreach ($item in $selectedDlc) {
    $itemId = 0
    if (-not [int]::TryParse($item.'---', [ref]$itemId)) { continue }

    $agfHits = @($agfRecipes | Where-Object {
        ($_.Result1ID -eq "$itemId") -or
        ($_.Result2ID -eq "$itemId") -or
        ($_.Result3ID -eq "$itemId") -or
        ($_.Result4ID -eq "$itemId")
    })

    $exportHits = @($exportRecipes | Where-Object {
        ($_.Result1ID -eq "$itemId") -or
        ($_.Result2ID -eq "$itemId") -or
        ($_.Result3ID -eq "$itemId") -or
        ($_.Result4ID -eq "$itemId")
    })

    $oolHits = @($oolRecipes | Where-Object {
        $_.Result1ID -eq "$itemId"
    })

    $oolItem = $null
    if ($oolItemMap.ContainsKey($itemId)) {
        $oolItem = $oolItemMap[$itemId]
    }

    [void]$report.Add([pscustomobject]@{
        ItemID = $itemId
        NewName = $item.C_NewName
        DLCPackage = $item.DLCPackage
        AGFRecipeHitCount = $agfHits.Count
        ExportRecipeHitCount = $exportHits.Count
        OOLRecipeHitCount = $oolHits.Count
        AGFRecipeIDs = (@($agfHits | ForEach-Object { $_.'---' } | Select-Object -Unique) -join ';')
        ExportRecipeIDs = (@($exportHits | ForEach-Object { $_.'---' } | Select-Object -Unique) -join ';')
        OOLRecipeIDs = (@($oolHits | ForEach-Object { $_.'---' } | Select-Object -Unique) -join ';')
        OOLHasCraftingRecipe = if ($null -ne $oolItem) { $oolItem.HasCraftingRecipe } else { '' }
        OOLItemName = if ($null -ne $oolItem) { $oolItem.Name } else { '' }
        OOLItemDLC = if ($null -ne $oolItem) { $oolItem.DLC } else { '' }
        NeedsSourceDiscovery = ($agfHits.Count -eq 0 -and $exportHits.Count -eq 0 -and $oolHits.Count -eq 0)
    })
}

$report | Export-Csv -Path $outPath -NoTypeInformation

$total = $report.Count
$withAnyLink = @($report | Where-Object { $_.AGFRecipeHitCount -gt 0 -or $_.ExportRecipeHitCount -gt 0 -or $_.OOLRecipeHitCount -gt 0 }).Count
$noLink = @($report | Where-Object { $_.NeedsSourceDiscovery }).Count
$withOolCraftFlag = @($report | Where-Object { -not [string]::IsNullOrWhiteSpace($_.OOLHasCraftingRecipe) }).Count
$withOolCraftYes = @($report | Where-Object { $_.OOLHasCraftingRecipe -match '^(?i:x|true|1|yes)$' }).Count

"selected_dlc_items=$total"
"items_with_any_recipe_link=$withAnyLink"
"items_with_no_recipe_link=$noLink"
"items_with_ool_craft_flag_present=$withOolCraftFlag"
"items_with_ool_craft_flag_yes=$withOolCraftYes"
"report_path=$outPath"
