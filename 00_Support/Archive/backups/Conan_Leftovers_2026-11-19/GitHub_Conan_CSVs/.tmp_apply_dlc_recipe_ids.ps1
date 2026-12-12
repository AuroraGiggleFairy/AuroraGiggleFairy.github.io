$ErrorActionPreference='Stop'
$root='C:/GitHub/Conan'
$recipePath = Join-Path $root 'AGF_HelpfulNames/AGF_RecipeTable_HelpfulNames.csv'
$itemPath = Join-Path $root 'AGF_HelpfulNames/AGF_ItemTable_HelpfulNames.csv'
$workPath = Join-Path $root '_WorkingData/Working_Export-ItemTable.csv'
$mapPath = Join-Path $root 'AGF_HelpfulNames/GamingTools_RecipeItem_Map_MarkedDLC_HelpfulNames.csv'

$stamp=Get-Date -Format 'yyyyMMdd_HHmmss'
$backup=Join-Path $root ("AGF_HelpfulNames/AGF_RecipeTable_HelpfulNames.backup_before_dlc_map_direct_$stamp.csv")
Copy-Item $recipePath $backup -Force

$recipe = Import-Csv $recipePath
$item = Import-Csv $itemPath
$work = Import-Csv $workPath
$map = Import-Csv $mapPath

$selected=@{}
foreach($r in ($work|Where-Object{ $_.C_HelpfulNames_Modified -match '^(?i:x|true|1|yes)$' -and -not [string]::IsNullOrWhiteSpace($_.C_NewName)})){
  $selected[[string]$r.'---'] = [string]$r.C_NewName
}
# fallback to itemtable helpful names for selected IDs
$itemById=@{}
foreach($r in $item){ $itemById[[string]$r.'---']=[string]$r.Name }

$recipeById=@{}
foreach($r in $recipe){ if(-not $recipeById.ContainsKey([string]$r.'---')){ $recipeById[[string]$r.'---']=$r } }
$cols=@($recipe[0].PSObject.Properties.Name)

$targets = $map | Where-Object { $_.Status -eq 'ok' -and $_.RecipeID -match '^\d+$' -and $_.ItemID -match '^\d+$' }
$updated=0; $inserted=0; $skippedNoName=0
foreach($t in $targets){
  $iid=[string]$t.ItemID; $rid=[string]$t.RecipeID
  $newName=$null
  if($selected.ContainsKey($iid)){ $newName = $selected[$iid] }
  elseif($itemById.ContainsKey($iid) -and -not [string]::IsNullOrWhiteSpace($itemById[$iid])){ $newName=$itemById[$iid] }
  if([string]::IsNullOrWhiteSpace($newName)){ $skippedNoName++; continue }

  if($recipeById.ContainsKey($rid)){
    if([string]$recipeById[$rid].RecipeName -ne $newName){
      $recipeById[$rid].RecipeName = $newName
      $updated++
    }
  } else {
    $o=[ordered]@{}
    foreach($c in $cols){ $o[$c] = '' }
    $o['---']=$rid
    $o['RecipeName']=$newName
    if($o.Contains('ShortDesc')){ $o['ShortDesc']='Imported from gaming.tools DLC map' }
    if($o.Contains('Rank')){ $o['Rank']='Common' }
    if($o.Contains('RecipeType')){ $o['RecipeType']='None' }
    if($o.Contains('TimeToCraft')){ $o['TimeToCraft']='0.000000' }
    if($o.Contains('Tier')){ $o['Tier']='0' }
    if($o.Contains('CraftXP')){ $o['CraftXP']='0' }
    if($o.Contains('CraftingStations')){ $o['CraftingStations']='0' }
    if($o.Contains('RequiredFuel')){ $o['RequiredFuel']='0' }
    if($o.Contains('DestroyStationOnComplete')){ $o['DestroyStationOnComplete']='False' }
    if($o.Contains('RecipeItemFlags')){ $o['RecipeItemFlags']='0' }
    if($o.Contains('Result1ID')){ $o['Result1ID']=$iid }
    if($o.Contains('Result1Quantity')){ $o['Result1Quantity']='1' }
    if($o.Contains('IsThrallMachineRecipe')){ $o['IsThrallMachineRecipe']='False' }
    if($o.Contains('IsRecipeEnabled')){ $o['IsRecipeEnabled']='False' }
    if($o.Contains('IsCraftingTimeUnaffectedByServerSettings')){ $o['IsCraftingTimeUnaffectedByServerSettings']='False' }
    $obj=[pscustomobject]$o
    $recipe += $obj
    $recipeById[$rid]=$obj
    $inserted++
  }
}

$recipe | Export-Csv $recipePath -NoTypeInformation

"Backup=$backup"
"TargetsInMap=$($targets.Count)"
"Updated=$updated"
"Inserted=$inserted"
"SkippedNoName=$skippedNoName"
"FinalRecipeRows=$((Import-Csv $recipePath).Count)"
