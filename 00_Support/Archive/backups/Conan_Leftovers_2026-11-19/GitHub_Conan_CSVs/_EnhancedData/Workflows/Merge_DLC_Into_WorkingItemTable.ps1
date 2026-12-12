param(
    [string]$WorkingCsv = 'c:/GitHub/Conan/_WorkingData/Working_Export-ItemTable.csv',
    [string]$DlcCsv = 'c:/GitHub/Conan/_EnhancedData/DLC/DLC_Only_WikiEnriched.csv',
    [string]$VanillaCsv = 'c:/GitHub/Conan/_EnhancedData/Export-ItemTable.csv',
    [string]$OutCsv = 'c:/GitHub/Conan/_WorkingData/Working_Export-ItemTable.csv'
)

$ErrorActionPreference = 'Stop'

function Read-CsvRaw([string]$path){
    if(-not (Test-Path -LiteralPath $path)){ throw "File not found: $path" }

    Add-Type -AssemblyName Microsoft.VisualBasic
    $parser = New-Object Microsoft.VisualBasic.FileIO.TextFieldParser($path)
    $parser.TextFieldType = [Microsoft.VisualBasic.FileIO.FieldType]::Delimited
    $parser.SetDelimiters(',')
    $parser.HasFieldsEnclosedInQuotes = $true

    if($parser.EndOfData){
        $parser.Close()
        throw "CSV is empty: $path"
    }

    $headers = $parser.ReadFields()
    $rows = New-Object System.Collections.Generic.List[object]

    while(-not $parser.EndOfData){
        $fields = $parser.ReadFields()
        if($null -eq $fields){ continue }

        if($fields.Length -lt $headers.Length){
            $pad = New-Object string[] $headers.Length
            [Array]::Copy($fields, $pad, $fields.Length)
            for($i=$fields.Length; $i -lt $headers.Length; $i++){ $pad[$i] = '' }
            $fields = $pad
        } elseif($fields.Length -gt $headers.Length){
            $trim = New-Object string[] $headers.Length
            [Array]::Copy($fields, $trim, $headers.Length)
            $fields = $trim
        }

        $rows.Add($fields)
    }

    $parser.Close()

    return [pscustomobject]@{
        Headers = $headers
        Rows = $rows
    }
}

function ConvertTo-CsvField([string]$value){
    if($null -eq $value){ $value = '' }
    $needsQuote = $value.Contains(',') -or $value.Contains('"') -or $value.Contains("`r") -or $value.Contains("`n")
    if($needsQuote){
        return '"' + ($value -replace '"','""') + '"'
    }
    return $value
}

function Write-CsvRaw([string]$path, [string[]]$headers, [System.Collections.Generic.List[object]]$rows){
    $enc = New-Object System.Text.UTF8Encoding($false)
    $sw = New-Object System.IO.StreamWriter($path, $false, $enc)
    try {
        $sw.WriteLine((($headers | ForEach-Object { ConvertTo-CsvField $_ }) -join ','))
        foreach($r in $rows){
            $sw.WriteLine((($r | ForEach-Object { ConvertTo-CsvField ([string]$_) }) -join ','))
        }
    } finally {
        $sw.Close()
    }
}

function Set-IfPresent([string[]]$row, [hashtable]$idx, [string]$col, [string]$value){
    if([string]::IsNullOrWhiteSpace($value)){ return }
    if($idx.ContainsKey($col)){
        $row[$idx[$col]] = $value.Trim()
    }
}

function Set-IfBlank([string[]]$row, [hashtable]$idx, [string]$col, [string]$value){
    if([string]::IsNullOrWhiteSpace($value)){ return }
    if($idx.ContainsKey($col)){
        if([string]::IsNullOrWhiteSpace([string]$row[$idx[$col]])){
            $row[$idx[$col]] = $value.Trim()
        }
    }
}

$working = Read-CsvRaw $WorkingCsv
$headers = $working.Headers
$rows = $working.Rows

$idx = @{}
for($i=0; $i -lt $headers.Length; $i++){
    $h = [string]$headers[$i]
    $h = $h.TrimStart([char]0xFEFF).Trim()
    if(-not $idx.ContainsKey($h)){ $idx[$h] = $i }
}

$idCol = ''
if($idx.ContainsKey('ID')){ $idCol = 'ID' }
elseif($idx.ContainsKey('---')){ $idCol = '---' }
else { throw 'Target working CSV is missing ID/--- key column.' }

$idIdx = $idx[$idCol]
$existingIds = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::OrdinalIgnoreCase)
$existingRowById = @{}
foreach($r in $rows){
    if($null -eq $r){ continue }
    $id = ([string]$r[$idIdx]).Trim()
    if($id){
        [void]$existingIds.Add($id)
        if(-not $existingRowById.ContainsKey($id)){
            $existingRowById[$id] = $r
        }
    }
}

$vanilla = Import-Csv -LiteralPath $VanillaCsv
$vanillaIds = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::OrdinalIgnoreCase)
foreach($v in $vanilla){
    $vid = ([string]$v.ID).Trim()
    if($vid){ [void]$vanillaIds.Add($vid) }
}

$dlcRows = Import-Csv -LiteralPath $DlcCsv

# Consolidate duplicate DLC IDs: keep the row with the most non-empty mapped fields.
$mappedCols = @(
    'Map_GUICategory','Map_Rank','Map_MaxStackSize','Map_EncumbranceWeight','Map_BuildingMaxHealth',
    'Map_ItemContainerSize','Map_WeaponType','Map_WeaponArcheType','Map_DamageHealthLight_OnHit',
    'Map_DamageHealthHeavy_OnHit','Map_ArmorPen','Map_MaxDurability','Map_ArmourValue',
    'Map_DrinkAmount','Map_FoodAmount','Map_PerishRate','Map_FirstModifier','Map_SecondModifier',
    'Map_ThirdModifier','Map_FourthModifier','Map_FifthModifier','Map_SixthModifier'
)

$byId = @{}
foreach($d in $dlcRows){
    $id = ([string]$d.ID).Trim()
    if(-not $id){ continue }
    if(-not $byId.ContainsKey($id)){
        $byId[$id] = New-Object System.Collections.Generic.List[object]
    }
    $byId[$id].Add($d)
}

$appendCount = 0
$updatedExisting = 0
$skippedVanilla = 0

foreach($id in ($byId.Keys | Sort-Object {[int]($_ -as [int])}, {[string]$_})){
    $group = $byId[$id]

    if($vanillaIds.Contains($id)){
        $skippedVanilla++
        continue
    }

    $best = $group[0]
    $bestScore = -1
    foreach($g in $group){
        $score = 0
        foreach($mc in $mappedCols){
            if(-not [string]::IsNullOrWhiteSpace([string]$g.$mc)){ $score++ }
        }
        if($score -gt $bestScore){
            $best = $g
            $bestScore = $score
        }
    }

    $dlcJoined = @($group | ForEach-Object { ([string]$_.DLC).Trim() } | Where-Object {$_} | Select-Object -Unique) -join ' | '

    if($existingRowById.ContainsKey($id)){
        $row = $existingRowById[$id]

        Set-IfBlank $row $idx 'C_DLC_NonVanilla_Flag' 'x'
        Set-IfBlank $row $idx 'C_Display Name' ([string]$best.DisplayName)
        Set-IfBlank $row $idx 'C_HelpfulNames_GUICategory_VanillaCopy' ([string]$best.Map_GUICategory)

        Set-IfBlank $row $idx 'Rank' ([string]$best.Map_Rank)
        Set-IfBlank $row $idx 'MaxStackSize' ([string]$best.Map_MaxStackSize)
        Set-IfBlank $row $idx 'GUICategory' ([string]$best.Map_GUICategory)
        Set-IfBlank $row $idx 'ArmourValue' ([string]$best.Map_ArmourValue)
        Set-IfBlank $row $idx 'WeaponType' ([string]$best.Map_WeaponType)
        Set-IfBlank $row $idx 'WeaponArcheType' ([string]$best.Map_WeaponArcheType)
        Set-IfBlank $row $idx 'EncumbranceWeight' ([string]$best.Map_EncumbranceWeight)
        Set-IfBlank $row $idx 'DamageHealthLight_OnHit' ([string]$best.Map_DamageHealthLight_OnHit)
        Set-IfBlank $row $idx 'DamageHealthHeavy_OnHit' ([string]$best.Map_DamageHealthHeavy_OnHit)
        Set-IfBlank $row $idx 'ArmorPen' ([string]$best.Map_ArmorPen)
        Set-IfBlank $row $idx 'PerishRate' ([string]$best.Map_PerishRate)
        Set-IfBlank $row $idx 'MaxDurability' ([string]$best.Map_MaxDurability)
        Set-IfBlank $row $idx 'BuildingMaxHealth' ([string]$best.Map_BuildingMaxHealth)
        Set-IfBlank $row $idx 'FirstModifier' ([string]$best.Map_FirstModifier)
        Set-IfBlank $row $idx 'SecondModifier' ([string]$best.Map_SecondModifier)
        Set-IfBlank $row $idx 'ThirdModifier' ([string]$best.Map_ThirdModifier)
        Set-IfBlank $row $idx 'FourthModifier' ([string]$best.Map_FourthModifier)
        Set-IfBlank $row $idx 'FifthModifier' ([string]$best.Map_FifthModifier)
        Set-IfBlank $row $idx 'SixthModifier' ([string]$best.Map_SixthModifier)
        Set-IfBlank $row $idx 'FoodAmount' ([string]$best.Map_FoodAmount)
        Set-IfBlank $row $idx 'DrinkAmount' ([string]$best.Map_DrinkAmount)
        Set-IfBlank $row $idx 'ItemContainerSize' ([string]$best.Map_ItemContainerSize)
        Set-IfBlank $row $idx 'DLCPackage' ([string]$best.WikiDlcPackage)

        if($idx.ContainsKey('DLCPackage') -and [string]::IsNullOrWhiteSpace([string]$row[$idx['DLCPackage']])){
            Set-IfBlank $row $idx 'DLCPackage' $dlcJoined
        }

        $updatedExisting++
    } else {
        $newRow = New-Object string[] $headers.Length
        for($i=0; $i -lt $headers.Length; $i++){ $newRow[$i] = '' }

        Set-IfPresent $newRow $idx $idCol $id
        Set-IfPresent $newRow $idx 'C_DLC_NonVanilla_Flag' 'x'
        Set-IfPresent $newRow $idx 'C_Display Name' ([string]$best.DisplayName)
        Set-IfPresent $newRow $idx 'C_HelpfulNames_GUICategory_VanillaCopy' ([string]$best.Map_GUICategory)

        Set-IfPresent $newRow $idx 'Rank' ([string]$best.Map_Rank)
        Set-IfPresent $newRow $idx 'MaxStackSize' ([string]$best.Map_MaxStackSize)
        Set-IfPresent $newRow $idx 'GUICategory' ([string]$best.Map_GUICategory)
        Set-IfPresent $newRow $idx 'ArmourValue' ([string]$best.Map_ArmourValue)
        Set-IfPresent $newRow $idx 'WeaponType' ([string]$best.Map_WeaponType)
        Set-IfPresent $newRow $idx 'WeaponArcheType' ([string]$best.Map_WeaponArcheType)
        Set-IfPresent $newRow $idx 'EncumbranceWeight' ([string]$best.Map_EncumbranceWeight)
        Set-IfPresent $newRow $idx 'DamageHealthLight_OnHit' ([string]$best.Map_DamageHealthLight_OnHit)
        Set-IfPresent $newRow $idx 'DamageHealthHeavy_OnHit' ([string]$best.Map_DamageHealthHeavy_OnHit)
        Set-IfPresent $newRow $idx 'ArmorPen' ([string]$best.Map_ArmorPen)
        Set-IfPresent $newRow $idx 'PerishRate' ([string]$best.Map_PerishRate)
        Set-IfPresent $newRow $idx 'MaxDurability' ([string]$best.Map_MaxDurability)
        Set-IfPresent $newRow $idx 'BuildingMaxHealth' ([string]$best.Map_BuildingMaxHealth)
        Set-IfPresent $newRow $idx 'FirstModifier' ([string]$best.Map_FirstModifier)
        Set-IfPresent $newRow $idx 'SecondModifier' ([string]$best.Map_SecondModifier)
        Set-IfPresent $newRow $idx 'ThirdModifier' ([string]$best.Map_ThirdModifier)
        Set-IfPresent $newRow $idx 'FourthModifier' ([string]$best.Map_FourthModifier)
        Set-IfPresent $newRow $idx 'FifthModifier' ([string]$best.Map_FifthModifier)
        Set-IfPresent $newRow $idx 'SixthModifier' ([string]$best.Map_SixthModifier)
        Set-IfPresent $newRow $idx 'FoodAmount' ([string]$best.Map_FoodAmount)
        Set-IfPresent $newRow $idx 'DrinkAmount' ([string]$best.Map_DrinkAmount)
        Set-IfPresent $newRow $idx 'ItemContainerSize' ([string]$best.Map_ItemContainerSize)
        Set-IfPresent $newRow $idx 'DLCPackage' ([string]$best.WikiDlcPackage)

        if($idx.ContainsKey('DLCPackage') -and [string]::IsNullOrWhiteSpace($newRow[$idx['DLCPackage']])){
            Set-IfPresent $newRow $idx 'DLCPackage' $dlcJoined
        }

        $rows.Add($newRow)
        [void]$existingIds.Add($id)
        $existingRowById[$id] = $newRow
        $appendCount++
    }
}

Write-CsvRaw -path $OutCsv -headers $headers -rows $rows

Write-Output "WORKING_ROWS_FINAL=$($rows.Count)"
Write-Output "DLC_IDS_APPENDED=$appendCount"
Write-Output "DLC_IDS_UPDATED_EXISTING_NONVANILLA=$updatedExisting"
Write-Output "DLC_IDS_SKIPPED_VANILLA=$skippedVanilla"
Write-Output "WROTE=$OutCsv"
