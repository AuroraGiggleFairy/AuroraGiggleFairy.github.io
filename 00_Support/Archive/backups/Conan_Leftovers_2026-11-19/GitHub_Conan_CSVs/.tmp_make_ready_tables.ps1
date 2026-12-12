$ErrorActionPreference='Stop'
$root = 'C:/GitHub/Conan'
$itemPath = Join-Path $root 'AGF_HelpfulNames/AGF_ItemTable_HelpfulNames.csv'
$recipePath = Join-Path $root 'AGF_HelpfulNames/AGF_RecipeTable_HelpfulNames.csv'
$workPath = Join-Path $root '_WorkingData/Working_Export-ItemTable.csv'
$mapPath = Join-Path $root 'AGF_HelpfulNames/GamingTools_RecipeItem_Map_MarkedDLC_HelpfulNames.csv'
$baseRecipePath = Join-Path $root '_EnhancedData/Export-RecipesTable.csv'

$stamp = Get-Date -Format 'yyyyMMdd_HHmmss'
$itemBackup = Join-Path $root ("AGF_HelpfulNames/AGF_ItemTable_HelpfulNames.backup_before_ready_$stamp.csv")
$recipeBackup = Join-Path $root ("AGF_HelpfulNames/AGF_RecipeTable_HelpfulNames.backup_before_ready_$stamp.csv")
Copy-Item $itemPath $itemBackup -Force
Copy-Item $recipePath $recipeBackup -Force

$work = Import-Csv $workPath
$item = Import-Csv $itemPath
$recipe = Import-Csv $recipePath
$map = Import-Csv $mapPath
$baseRecipe = Import-Csv $baseRecipePath

$selected = $work | Where-Object {
  $_.C_HelpfulNames_Modified -match '^(?i:x|true|1|yes)$' -and -not [string]::IsNullOrWhiteSpace($_.C_NewName)
}
$selectedMap = @{}
foreach($r in $selected){ $selectedMap[[string]$r.'---'] = [string]$r.C_NewName }

# Item table: set Name for all selected IDs, insert missing rows from working export schema projection.
$itemById = @{}
foreach($r in $item){ $itemById[[string]$r.'---'] = $r }
$itemCols = @($item[0].PSObject.Properties.Name)
$itemUpdated = 0
$itemInserted = 0
foreach($sid in $selectedMap.Keys){
  $newName = $selectedMap[$sid]
  if($itemById.ContainsKey($sid)){
    if([string]$itemById[$sid].Name -ne $newName){
      $itemById[$sid].Name = $newName
      $itemUpdated++
    }
  } else {
    $srcRow = $work | Where-Object { [string]$_.'---' -eq $sid } | Select-Object -First 1
    if($null -ne $srcRow){
      $newObj = [ordered]@{}
      foreach($c in $itemCols){ $newObj[$c] = $srcRow.$c }
      $newObj['---'] = $sid
      $newObj['Name'] = $newName
      $obj = [pscustomobject]$newObj
      $item += $obj
      $itemById[$sid] = $obj
      $itemInserted++
    }
  }
}

# Recipe table: use DLC map rows with Status=ok and ItemID in selected set.
$baseRecipeById = @{}
foreach($r in $baseRecipe){ $baseRecipeById[[string]$r.'---'] = $r }
$recipeById = @{}
foreach($r in $recipe){ if(-not $recipeById.ContainsKey([string]$r.'---')){ $recipeById[[string]$r.'---'] = $r } }
$recipeCols = @($recipe[0].PSObject.Properties.Name)
$recipeUpdated = 0
$recipeInserted = 0
$mappedRows = $map | Where-Object { $_.Status -eq 'ok' -and $_.RecipeID -match '^\d+$' -and $_.ItemID -match '^\d+$' }
foreach($m in $mappedRows){
  $itemId = [string]$m.ItemID
  $recipeId = [string]$m.RecipeID
  if(-not $selectedMap.ContainsKey($itemId)){ continue }
  $newName = $selectedMap[$itemId]
  if($recipeById.ContainsKey($recipeId)){
    if([string]$recipeById[$recipeId].RecipeName -ne $newName){
      $recipeById[$recipeId].RecipeName = $newName
      $recipeUpdated++
    }
  } else {
    if($baseRecipeById.ContainsKey($recipeId)){
      $base = $baseRecipeById[$recipeId]
      $newObj = [ordered]@{}
      foreach($c in $recipeCols){ $newObj[$c] = $base.$c }
      $newObj['---'] = $recipeId
      $newObj['RecipeName'] = $newName
      $obj = [pscustomobject]$newObj
      $recipe += $obj
      $recipeById[$recipeId] = $obj
      $recipeInserted++
    }
  }
}

$item | Export-Csv -Path $itemPath -NoTypeInformation
$recipe | Export-Csv -Path $recipePath -NoTypeInformation

"ItemBackup=$itemBackup"
"RecipeBackup=$recipeBackup"
"SelectedMarkedItems=$($selectedMap.Keys.Count)"
"ItemUpdated=$itemUpdated"
"ItemInserted=$itemInserted"
"RecipeUpdatedFromMap=$recipeUpdated"
"RecipeInsertedFromMap=$recipeInserted"
"FinalItemRows=$((Import-Csv $itemPath).Count)"
"FinalRecipeRows=$((Import-Csv $recipePath).Count)"
