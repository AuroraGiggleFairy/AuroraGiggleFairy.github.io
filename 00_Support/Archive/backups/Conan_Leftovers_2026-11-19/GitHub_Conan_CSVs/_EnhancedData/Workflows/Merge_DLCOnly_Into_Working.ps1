param(
    [string]$WorkingCsv = 'c:/GitHub/Conan/_WorkingData/Working_Export-ItemTable.csv',
    [string]$DlcOnlyCsv = 'c:/GitHub/Conan/_WorkingData/Working_Export-ItemTable_DLCOnly.csv',
    [string]$VanillaCsv = 'c:/GitHub/Conan/_EnhancedData/Export-ItemTable.csv',
    [string]$OutCsv = 'c:/GitHub/Conan/_WorkingData/Working_Export-ItemTable.csv'
)

$ErrorActionPreference = 'Stop'

$working = Import-Csv -LiteralPath $WorkingCsv
$dlcOnly = Import-Csv -LiteralPath $DlcOnlyCsv
$vanilla = Import-Csv -LiteralPath $VanillaCsv

if($working.Count -eq 0){ throw "Working CSV is empty: $WorkingCsv" }
if($dlcOnly.Count -eq 0){ throw "DLC-only CSV is empty: $DlcOnlyCsv" }
if($vanilla.Count -eq 0){ throw "Vanilla CSV is empty: $VanillaCsv" }

$vanillaCols = @($vanilla[0].PSObject.Properties.Name)

# Key column in working table is --- (item ID)
$key = '---'
if(-not ($working[0].PSObject.Properties.Name -contains $key)){
    throw "Working CSV missing key column: $key"
}
if(-not ($dlcOnly[0].PSObject.Properties.Name -contains $key)){
    throw "DLC-only CSV missing key column: $key"
}

$workingById = @{}
foreach($r in $working){
    $id = ([string]$r.$key).Trim()
    if($id -and -not $workingById.ContainsKey($id)){
        $workingById[$id] = $r
    }
}

$vanillaIds = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::OrdinalIgnoreCase)
foreach($v in $vanilla){
    $id = ([string]$v.ID).Trim()
    if($id){ [void]$vanillaIds.Add($id) }
}

function Get-DisplayName([string]$name){
    if([string]::IsNullOrWhiteSpace($name)){ return '' }
    if($name -match 'NSLOCTEXT\(""\s*,\s*"[^"]*"\s*,\s*"([^"]*)"\)'){
        return $Matches[1].Trim()
    }
    return $name.Trim()
}

$updatedRows = 0
$skippedVanilla = 0
$missingInWorking = 0
$vanillaColWriteCounts = @{}
foreach($c in $vanillaCols){ $vanillaColWriteCounts[$c] = 0 }

$leftFillCounts = @{
    C_DLC_NonVanilla_Flag = 0
    C_Display_Name = 0
    C_HelpfulNames_GUICategory_VanillaCopy = 0
}

foreach($src in $dlcOnly){
    $id = ([string]$src.$key).Trim()
    if(-not $id){ continue }

    if($vanillaIds.Contains($id)){
        $skippedVanilla++
        continue
    }

    if(-not $workingById.ContainsKey($id)){
        $missingInWorking++
        continue
    }

    $dst = $workingById[$id]

    # Update vanilla columns from DLC-only row when source has value.
    foreach($c in $vanillaCols){
        $sv = [string]$src.$c
        if(-not [string]::IsNullOrWhiteSpace($sv)){
            $dst.$c = $sv
            $vanillaColWriteCounts[$c]++
        }
    }

    # Fill custom columns left of --- as appropriate.
    if($dst.PSObject.Properties.Name -contains 'C_DLC_NonVanilla_Flag'){
        if([string]::IsNullOrWhiteSpace([string]$dst.C_DLC_NonVanilla_Flag)){
            $dst.C_DLC_NonVanilla_Flag = 'x'
            $leftFillCounts['C_DLC_NonVanilla_Flag']++
        }
    }

    if($dst.PSObject.Properties.Name -contains 'C_Display Name'){
        if([string]::IsNullOrWhiteSpace([string]$dst.'C_Display Name')){
            $display = Get-DisplayName ([string]$src.Name)
            if(-not [string]::IsNullOrWhiteSpace($display)){
                $dst.'C_Display Name' = $display
                $leftFillCounts['C_Display_Name']++
            }
        }
    }

    if($dst.PSObject.Properties.Name -contains 'C_HelpfulNames_GUICategory_VanillaCopy'){
        if([string]::IsNullOrWhiteSpace([string]$dst.C_HelpfulNames_GUICategory_VanillaCopy)){
            $gc = [string]$src.GUICategory
            if(-not [string]::IsNullOrWhiteSpace($gc)){
                $dst.C_HelpfulNames_GUICategory_VanillaCopy = $gc
                $leftFillCounts['C_HelpfulNames_GUICategory_VanillaCopy']++
            }
        }
    }

    $updatedRows++
}

$working | Export-Csv -LiteralPath $OutCsv -NoTypeInformation -Encoding UTF8

Write-Output "WROTE=$OutCsv"
Write-Output "DLC_ROWS_PROCESSED=$($dlcOnly.Count)"
Write-Output "UPDATED_NONVANILLA_ROWS=$updatedRows"
Write-Output "SKIPPED_VANILLA_IDS=$skippedVanilla"
Write-Output "MISSING_IDS_IN_WORKING=$missingInWorking"
Write-Output "LEFT_FILL_C_DLC_NONVANILLA_FLAG=$($leftFillCounts['C_DLC_NonVanilla_Flag'])"
Write-Output "LEFT_FILL_C_DISPLAY_NAME=$($leftFillCounts['C_Display_Name'])"
Write-Output "LEFT_FILL_C_HELPFULNAMES_GUICATEGORY=$($leftFillCounts['C_HelpfulNames_GUICategory_VanillaCopy'])"

Write-Output "TOP_VANILLA_COLUMN_WRITES:"
$vanillaColWriteCounts.GetEnumerator() |
    Where-Object { $_.Value -gt 0 } |
    Sort-Object Value -Descending |
    Select-Object -First 20 |
    ForEach-Object { Write-Output ("  {0}={1}" -f $_.Name, $_.Value) }
