$ErrorActionPreference='Stop'
function Compare-CsvById {
  param([string]$oldPath,[string]$newPath,[string]$idCol)
  $old = Import-Csv $oldPath
  $new = Import-Csv $newPath
  $oldHeaders = $old[0].PSObject.Properties.Name
  $newHeaders = $new[0].PSObject.Properties.Name
  $commonHeaders = $oldHeaders | Where-Object { $_ -in $newHeaders }

  $oldMap = @{}
  foreach($r in $old){ $oldMap[[string]$r.$idCol] = $r }
  $newMap = @{}
  foreach($r in $new){ $newMap[[string]$r.$idCol] = $r }

  $added = @($newMap.Keys | Where-Object { $_ -notin $oldMap.Keys })
  $removed = @($oldMap.Keys | Where-Object { $_ -notin $newMap.Keys })
  $shared = @($oldMap.Keys | Where-Object { $_ -in $newMap.Keys })

  $changed = New-Object System.Collections.Generic.List[string]
  $colCounts = @{}
  foreach($id in $shared){
    $o = $oldMap[$id]
    $n = $newMap[$id]
    $isChanged = $false
    foreach($h in $commonHeaders){
      if([string]$o.$h -ne [string]$n.$h){
        $isChanged = $true
        if(-not $colCounts.ContainsKey($h)){ $colCounts[$h] = 0 }
        $colCounts[$h]++
      }
    }
    if($isChanged){ [void]$changed.Add($id) }
  }

  [PSCustomObject]@{
    OldRows = $old.Count
    NewRows = $new.Count
    AddedIDs = $added.Count
    RemovedIDs = $removed.Count
    ChangedSharedIDs = $changed.Count
    SampleChangedIDs = (($changed | Select-Object -First 12) -join ',')
    TopChangedColumns = (($colCounts.GetEnumerator() | Sort-Object Value -Descending | Select-Object -First 10 | ForEach-Object { "{0}:{1}" -f $_.Key,$_.Value }) -join '; ')
  }
}

Write-Output '=== ItemTable Export vs v2 ==='
Compare-CsvById '_EnhancedData/Export-ItemTable.csv' '_EnhancedData/Export-ItemTable-v2.csv' '---' | Format-List
Write-Output '=== RecipesTable Export vs v2 ==='
Compare-CsvById '_EnhancedData/Export-RecipesTable.csv' '_EnhancedData/Export-RecipesTable-v2.csv' '---' | Format-List
