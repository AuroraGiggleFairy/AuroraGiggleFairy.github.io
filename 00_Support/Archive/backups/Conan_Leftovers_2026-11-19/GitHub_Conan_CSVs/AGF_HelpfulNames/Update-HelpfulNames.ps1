$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$srcPath = Join-Path $root '_WorkingData\Working_Export-ItemTable.csv'
$itemPath = Join-Path $PSScriptRoot 'AGF_ItemTable_HelpfulNames.csv'
$recipePath = Join-Path $PSScriptRoot 'AGF_RecipeTable_HelpfulNames.csv'
$featPath = Join-Path $PSScriptRoot 'AGF_FeatTreeTable_HelpfulNames.csv'

$src = Import-Csv -Path $srcPath
$items = Import-Csv -Path $itemPath
$recipes = Import-Csv -Path $recipePath
$feats = @()
$featFileExists = Test-Path -Path $featPath
if ($featFileExists) {
    $feats = Import-Csv -Path $featPath
}

$selected = $src | Where-Object {
    ($_.C_HelpfulNames_Modified -match '^(?i:x|true|1|yes)$') -and
    -not [string]::IsNullOrWhiteSpace($_.C_NewName)
}

$srcDupGroups = $selected | Group-Object '---' | Where-Object { $_.Count -gt 1 }
$srcDupIds = @($srcDupGroups | ForEach-Object { $_.Name })
$selectedNoDup = $selected | Where-Object { $_.'---' -and ($srcDupIds -notcontains $_.'---') }

$srcMap = @{}
$srcRowMap = @{}
foreach ($r in $selectedNoDup) {
    $srcMap[$r.'---'] = $r.C_NewName
    $srcRowMap[$r.'---'] = $r
}

$itemUpdated = 0
$itemInserted = 0
$itemMissingInTarget = New-Object System.Collections.Generic.List[string]
$itemIdSet = @{}
foreach ($i in $items) {
    if (-not [string]::IsNullOrWhiteSpace($i.'---')) {
        $itemIdSet[$i.'---'] = $true
    }
}
foreach ($kv in $srcMap.GetEnumerator()) {
    if (-not $itemIdSet.ContainsKey($kv.Key)) {
        [void]$itemMissingInTarget.Add($kv.Key)
    }
}

# Insert selected rows missing from item target by projecting source fields into target schema.
$itemColumnNames = @($items[0].PSObject.Properties.Name)
foreach ($missingId in @($itemMissingInTarget | Select-Object -Unique)) {
    if (-not $srcRowMap.ContainsKey($missingId)) {
        continue
    }

    $srcRow = $srcRowMap[$missingId]
    $newRow = [ordered]@{}
    foreach ($col in $itemColumnNames) {
        $newRow[$col] = $srcRow.$col
    }

    # Enforce helpful display name on insert.
    $newRow['---'] = $missingId
    $newRow['Name'] = $srcMap[$missingId]

    $items += [pscustomobject]$newRow
    $itemIdSet[$missingId] = $true
    $itemInserted++
}

# Clear missing list after inserts; we only report true unresolved misses.
$itemMissingInTarget = New-Object System.Collections.Generic.List[string]
foreach ($kv in $srcMap.GetEnumerator()) {
    if (-not $itemIdSet.ContainsKey($kv.Key)) {
        [void]$itemMissingInTarget.Add($kv.Key)
    }
}

foreach ($i in $items) {
    $id = $i.'---'
    if ($id -and $srcMap.ContainsKey($id)) {
        $newName = $srcMap[$id]
        if ($i.Name -ne $newName) {
            $i.Name = $newName
            $itemUpdated++
        }
    }
}

$itemDupGroups = $items | Where-Object { -not [string]::IsNullOrWhiteSpace($_.'---') } | Group-Object '---' | Where-Object { $_.Count -gt 1 }
$itemDupIds = @($itemDupGroups | ForEach-Object { $_.Name })
$itemNameMap = @{}
foreach ($i in $items) {
    $id = $i.'---'
    if ($id -and ($itemDupIds -notcontains $id)) {
        $itemNameMap[$id] = $i.Name
    }
}

$recipeUpdated = 0
$recipeSkippedTransformation = 0
$recipeUnmappedResult1 = New-Object System.Collections.Generic.List[string]
foreach ($r in $recipes) {
    if ([string]$r.RecipeType -eq 'Transformation') {
        $recipeSkippedTransformation++
        continue
    }

    $rid = $r.Result1ID
    if ([string]::IsNullOrWhiteSpace($rid)) {
        continue
    }

    if ($itemNameMap.ContainsKey($rid)) {
        $newRecipeName = $itemNameMap[$rid]
        if ($r.RecipeName -ne $newRecipeName) {
            $r.RecipeName = $newRecipeName
            $recipeUpdated++
        }
    }
    else {
        [void]$recipeUnmappedResult1.Add($rid)
    }
}

$recipeDupGroups = $recipes | Where-Object { -not [string]::IsNullOrWhiteSpace($_.'---') } | Group-Object '---' | Where-Object { $_.Count -gt 1 }
$recipeDupIds = @($recipeDupGroups | ForEach-Object { $_.Name })
$recipeMap = @{}
foreach ($r in $recipes) {
    $id = $r.'---'
    if ($id -and ($recipeDupIds -notcontains $id)) {
        $recipeMap[$id] = $r.RecipeName
    }
}

$featUpdated = 0
$featAmbiguousMultiRecipe = New-Object System.Collections.Generic.List[string]
$featUnresolved = New-Object System.Collections.Generic.List[string]
if ($featFileExists) {
    foreach ($f in $feats) {
        $reward = $f.RewardRecipe
        if ([string]::IsNullOrWhiteSpace($reward)) {
            continue
        }

        $matches = [regex]::Matches($reward, '\d+')
        if ($matches.Count -eq 0) {
            continue
        }

        $recipeIdsDistinct = @($matches | ForEach-Object { $_.Value } | Select-Object -Unique)
        if ($recipeIdsDistinct.Count -ne 1) {
            [void]$featAmbiguousMultiRecipe.Add($f.'---')
            continue
        }

        $onlyId = $recipeIdsDistinct[0]
        if ($recipeMap.ContainsKey($onlyId) -and -not [string]::IsNullOrWhiteSpace($recipeMap[$onlyId])) {
            $newFeatName = $recipeMap[$onlyId]
            if ($f.FeatName -ne $newFeatName) {
                $f.FeatName = $newFeatName
                $featUpdated++
            }
        }
        else {
            [void]$featUnresolved.Add($f.'---')
        }
    }
}

$items | Export-Csv -Path $itemPath -NoTypeInformation
$recipes | Export-Csv -Path $recipePath -NoTypeInformation
if ($featFileExists) {
    $feats | Export-Csv -Path $featPath -NoTypeInformation
}

function Sample([System.Collections.Generic.List[string]]$list, [int]$take = 10) {
    return (@($list | Where-Object { -not [string]::IsNullOrWhiteSpace($_) } | Select-Object -Unique | Select-Object -First $take) -join ', ')
}

"selected_source_items=$($selected.Count)"
"selected_source_items_duplicate_ids_excluded=$($srcDupIds.Count)"
"item_rows_updated=$itemUpdated"
"item_rows_inserted=$itemInserted"
"item_selected_missing_in_target=$((@($itemMissingInTarget | Select-Object -Unique)).Count)"
"recipe_rows_updated=$recipeUpdated"
"recipe_rows_skipped_transformation=$recipeSkippedTransformation"
"recipe_unmapped_result1_ids=$((@($recipeUnmappedResult1 | Select-Object -Unique)).Count)"
"feat_file_found=$featFileExists"
"feat_rows_updated=$featUpdated"
"feat_ambiguous_multi_recipe=$((@($featAmbiguousMultiRecipe | Select-Object -Unique)).Count)"
"feat_unresolved_recipe_links=$((@($featUnresolved | Select-Object -Unique)).Count)"
"item_duplicate_ids_in_target=$($itemDupIds.Count)"
"recipe_duplicate_ids_in_target=$($recipeDupIds.Count)"
"sample_source_duplicate_ids=$((@($srcDupIds | Select-Object -First 10) -join ', '))"
"sample_missing_item_ids=$(Sample -list $itemMissingInTarget -take 10)"
"sample_unmapped_result1=$(Sample -list $recipeUnmappedResult1 -take 10)"
"sample_feat_ambiguous=$(Sample -list $featAmbiguousMultiRecipe -take 10)"
"sample_feat_unresolved=$(Sample -list $featUnresolved -take 10)"