param(
    [string]$DlcOnlyCsv = 'c:/GitHub/Conan/_WorkingData/Working_Export-ItemTable_DLCOnly.csv',
    [string]$EnrichedCsv = 'c:/GitHub/Conan/_EnhancedData/DLC/DLC_Only_WikiEnriched.csv'
)

$ErrorActionPreference = 'Stop'

$rows = Import-Csv -LiteralPath $DlcOnlyCsv
$en = Import-Csv -LiteralPath $EnrichedCsv

$enById = @{}
foreach($e in $en){
    $id = ([string]$e.ID).Trim()
    if($id -and -not $enById.ContainsKey($id)){
        $enById[$id] = $e
    }
}

function Get-Display([string]$name, [string]$fallback){
    if($name -match 'NSLOCTEXT\(""\s*,\s*"[^"]*"\s*,\s*"([^"]*)"\)'){
        return $Matches[1]
    }
    if(-not [string]::IsNullOrWhiteSpace($fallback)){
        return $fallback
    }
    if($null -eq $name){ return '' }
    return $name
}

$rankSet = 0
$armorTypeSet = 0
$equipSet = 0
$needs = New-Object System.Collections.Generic.List[object]

foreach($r in $rows){
    $id = ([string]$r.'---').Trim()
    if(-not $id -or -not $enById.ContainsKey($id)){ continue }

    $e = $enById[$id]

    if([string]::IsNullOrWhiteSpace([string]$r.Rank) -and [string]$e.Map_GUICategory -eq 'Armor'){
        $r.Rank = 'Common'
        $rankSet++
    }

    if([string]::IsNullOrWhiteSpace([string]$r.Rank) -and -not [string]::IsNullOrWhiteSpace([string]$e.Map_Rank)){
        $r.Rank = [string]$e.Map_Rank
        $rankSet++
    }

    if([string]::IsNullOrWhiteSpace([string]$r.ArmorType) -and -not [string]::IsNullOrWhiteSpace([string]$e.Map_ArmorType)){
        $r.ArmorType = [string]$e.Map_ArmorType
        $armorTypeSet++
    }

    if([string]$e.Map_GUICategory -eq 'Armor' -and [string]::IsNullOrWhiteSpace([string]$r.EquipLocation)){
        $disp = Get-Display ([string]$r.Name) ([string]$e.DisplayName)
        $n = $disp.ToLowerInvariant()
        $slot = ''

        if($n -match '\b(helm|helmet|hood|cowl|mask|hat|headdress|circlet|crown|turban)\b'){ $slot = '3' }
        elseif($n -match '\b(chest|cuirass|breastplate|mail|armor|armour|vest|tunic|shirt|robe|jerkin|harness)\b'){ $slot = '4' }
        elseif($n -match '\b(glove|gloves|gauntlet|gauntlets|bracer|bracers|vambrace|vambraces|mitt|mitts)\b'){ $slot = '5' }
        elseif($n -match '\b(legging|leggings|pants|trousers|kilt|skirt|greave|greaves|chausse|loincloth)\b'){ $slot = '6' }
        elseif($n -match '\b(boot|boots|shoe|shoes|sandal|sandals|sabaton|sabatons)\b'){ $slot = '7' }

        if($slot){
            $r.EquipLocation = $slot
            $equipSet++
        } else {
            $needs.Add([pscustomobject]@{
                ID = $id
                DisplayName = $disp
                ArmorType = [string]$r.ArmorType
            })
        }
    }
}

$rows | Export-Csv -LiteralPath $DlcOnlyCsv -NoTypeInformation -Encoding UTF8

$needsPath = 'c:/GitHub/Conan/_WorkingData/Working_Export-ItemTable_DLCOnly_EquipLocation_NeedsReview.csv'
$needs |
    Sort-Object {[int](([string]$_.ID) -as [int])}, {[string]$_.ID} |
    Export-Csv -LiteralPath $needsPath -NoTypeInformation -Encoding UTF8

Write-Output "UPDATED=$DlcOnlyCsv"
Write-Output "RANK_SET=$rankSet"
Write-Output "ARMORTYPE_SET=$armorTypeSet"
Write-Output "EQUIPLOCATION_SET_OBVIOUS=$equipSet"
Write-Output "EQUIPLOCATION_NEEDS_REVIEW=$($needs.Count)"
Write-Output "REVIEW_FILE=$needsPath"
