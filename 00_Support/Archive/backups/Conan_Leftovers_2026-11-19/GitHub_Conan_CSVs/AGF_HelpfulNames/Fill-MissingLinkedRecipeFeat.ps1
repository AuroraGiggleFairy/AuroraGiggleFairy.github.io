$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$ts = Get-Date -Format 'yyyyMMdd_HHmmss'

$wPath = Join-Path $root '_WorkingData\Working_Export-ItemTable.csv'
$hnRPath = Join-Path $PSScriptRoot 'AGF_RecipeTable_HelpfulNames.csv'
$hnFPath = Join-Path $PSScriptRoot 'AGF_FeatTreeTable_HelpfulNames.csv'
$expRPath = Join-Path $root '_EnhancedData\Export-RecipesTable.csv'
$expFPath = Join-Path $root '_EnhancedData\Export-FeatTreeTable.csv'

$w = Import-Csv $wPath
$hnR = Import-Csv $hnRPath
$hnF = Import-Csv $hnFPath
$expR = Import-Csv $expRPath
$expF = Import-Csv $expFPath

$selected = @($w | Where-Object {
    ($_.C_HelpfulNames_Modified -match '^(?i:x|true|1|yes)$') -and
    -not [string]::IsNullOrWhiteSpace($_.C_NewName) -and
    -not [string]::IsNullOrWhiteSpace($_.'---')
})

$selectedIds = @($selected.'---' | Select-Object -Unique)
$selectedSet = @{}
foreach ($id in $selectedIds) {
    $selectedSet[$id] = $true
}

# Recipe candidates linked to selected marked item IDs.
$recipeCandidates = @($expR | Where-Object {
    $_.Result1ID -and
    $selectedSet.ContainsKey($_.Result1ID) -and
    -not [string]::IsNullOrWhiteSpace($_.'---')
})

$recipeCandById = @{}
foreach ($r in $recipeCandidates) {
    if (-not $recipeCandById.ContainsKey($r.'---')) {
        $recipeCandById[$r.'---'] = $r
    }
}

$hnRIdSet = @{}
foreach ($r in $hnR) {
    if (-not [string]::IsNullOrWhiteSpace($r.'---')) {
        $hnRIdSet[$r.'---'] = $true
    }
}

$missingRecipeIds = @($recipeCandById.Keys | Where-Object { -not $hnRIdSet.ContainsKey($_) } | Sort-Object {[int]$_})
$recipeCols = @($hnR[0].PSObject.Properties.Name)
$recipeRowsToAdd = New-Object System.Collections.Generic.List[object]

foreach ($rid in $missingRecipeIds) {
    $src = $recipeCandById[$rid]
    $row = [ordered]@{}
    foreach ($col in $recipeCols) {
        if ($src.PSObject.Properties.Name -contains $col) {
            $row[$col] = $src.$col
        }
        else {
            $row[$col] = ''
        }
    }
    [void]$recipeRowsToAdd.Add([pscustomobject]$row)
}

# Feat candidates linked to recipe candidates through RewardRecipe IDs.
$recipeCandidateIdSet = @{}
foreach ($rid in $recipeCandById.Keys) {
    $recipeCandidateIdSet[$rid] = $true
}

$featCandById = @{}
foreach ($f in $expF) {
    if ([string]::IsNullOrWhiteSpace($f.'---')) {
        continue
    }

    $reward = $f.RewardRecipe
    if ([string]::IsNullOrWhiteSpace($reward)) {
        continue
    }

    $ids = @([regex]::Matches($reward, '\d+') | ForEach-Object { $_.Value } | Select-Object -Unique)
    if ($ids.Count -eq 0) {
        continue
    }

    $linked = $false
    foreach ($rid in $ids) {
        if ($recipeCandidateIdSet.ContainsKey($rid)) {
            $linked = $true
            break
        }
    }

    if ($linked -and -not $featCandById.ContainsKey($f.'---')) {
        $featCandById[$f.'---'] = $f
    }
}

$hnFIdSet = @{}
foreach ($f in $hnF) {
    if (-not [string]::IsNullOrWhiteSpace($f.'---')) {
        $hnFIdSet[$f.'---'] = $true
    }
}

$missingFeatIds = @($featCandById.Keys | Where-Object { -not $hnFIdSet.ContainsKey($_) } | Sort-Object {[int]$_})
$featCols = @($hnF[0].PSObject.Properties.Name)
$featRowsToAdd = New-Object System.Collections.Generic.List[object]

foreach ($fid in $missingFeatIds) {
    $src = $featCandById[$fid]
    $row = [ordered]@{}
    foreach ($col in $featCols) {
        if ($src.PSObject.Properties.Name -contains $col) {
            $row[$col] = $src.$col
        }
        else {
            $row[$col] = ''
        }
    }
    [void]$featRowsToAdd.Add([pscustomobject]$row)
}

$hnRBackup = Join-Path $PSScriptRoot "AGF_RecipeTable_HelpfulNames.backup_$ts.csv"
$hnFBackup = Join-Path $PSScriptRoot "AGF_FeatTreeTable_HelpfulNames.backup_$ts.csv"
Copy-Item $hnRPath $hnRBackup -Force
Copy-Item $hnFPath $hnFBackup -Force

$hnRUpdated = @($hnR) + @($recipeRowsToAdd.ToArray())
$hnFUpdated = @($hnF) + @($featRowsToAdd.ToArray())
$hnRUpdated | Export-Csv -Path $hnRPath -NoTypeInformation
$hnFUpdated | Export-Csv -Path $hnFPath -NoTypeInformation

"selected_marked_items_total=$($selectedIds.Count)"
"recipe_candidates_linked_to_selected_items=$($recipeCandById.Count)"
"recipe_rows_appended=$($recipeRowsToAdd.Count)"
"feat_candidates_linked_via_rewardrecipe=$($featCandById.Count)"
"feat_rows_appended=$($featRowsToAdd.Count)"
"recipe_backup=$hnRBackup"
"feat_backup=$hnFBackup"
"sample_recipe_appended_ids=$((@($missingRecipeIds | Select-Object -First 15) -join ', '))"
"sample_feat_appended_ids=$((@($missingFeatIds | Select-Object -First 15) -join ', '))"
