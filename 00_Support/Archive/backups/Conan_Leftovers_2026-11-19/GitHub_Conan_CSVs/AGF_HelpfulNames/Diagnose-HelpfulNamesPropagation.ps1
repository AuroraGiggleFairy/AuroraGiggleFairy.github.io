$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$src = Import-Csv (Join-Path $root '_WorkingData\Working_Export-ItemTable.csv')
$items = Import-Csv (Join-Path $PSScriptRoot 'AGF_ItemTable_HelpfulNames.csv')
$recipes = Import-Csv (Join-Path $PSScriptRoot 'AGF_RecipeTable_HelpfulNames.csv')
$feats = Import-Csv (Join-Path $PSScriptRoot 'AGF_FeatTreeTable_HelpfulNames.csv')

$selected = $src | Where-Object {
    ($_.C_HelpfulNames_Modified -match '^(?i:x|true|1|yes)$') -and
    -not [string]::IsNullOrWhiteSpace($_.C_NewName)
}
$selectedIds = @($selected.'---' | Where-Object { $_ } | Select-Object -Unique)

$itemMap = @{}
foreach ($i in $items) {
    if ($i.'---') {
        $itemMap[$i.'---'] = $i.Name
    }
}

$recipesForSelected = @($recipes | Where-Object { $_.Result1ID -and ($selectedIds -contains $_.Result1ID) })
$recipesWouldChange = @()
foreach ($r in $recipesForSelected) {
    $rid = $r.Result1ID
    if ($itemMap.ContainsKey($rid) -and ($r.RecipeName -ne $itemMap[$rid])) {
        $recipesWouldChange += $r
    }
}

$singleRecipeFeats = 0
$featsWouldChange = 0
foreach ($f in $feats) {
    $m = [regex]::Matches($f.RewardRecipe, '\d+')
    if ($m.Count -eq 1) {
        $singleRecipeFeats++
        $recipeId = $m[0].Value
        $r = $recipes | Where-Object { $_.'---' -eq $recipeId } | Select-Object -First 1
        if ($null -ne $r -and -not [string]::IsNullOrWhiteSpace($r.RecipeName)) {
            if ($f.FeatName -ne $r.RecipeName) {
                $featsWouldChange++
            }
        }
    }
}

"selected_ids=$($selectedIds.Count)"
"recipes_with_selected_result1id=$($recipesForSelected.Count)"
"recipes_would_change_now=$($recipesWouldChange.Count)"
"single_recipe_feats=$singleRecipeFeats"
"feats_would_change_now=$featsWouldChange"