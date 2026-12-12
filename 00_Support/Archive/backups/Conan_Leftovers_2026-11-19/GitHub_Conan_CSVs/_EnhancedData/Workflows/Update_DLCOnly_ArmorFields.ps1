param(
    [string]$DlcOnlyCsv = 'c:/GitHub/Conan/_WorkingData/Working_Export-ItemTable_DLCOnly.csv',
    [string]$WikiCsv = 'c:/GitHub/Conan/_EnhancedData/DLC/DLC_Only_WikiEnriched.csv'
)

$ErrorActionPreference = 'Stop'

$rows = Import-Csv -LiteralPath $DlcOnlyCsv
$wiki = Import-Csv -LiteralPath $WikiCsv

$wikiById = @{}
foreach($w in $wiki){
    $id = ([string]$w.ID).Trim()
    if($id -and -not $wikiById.ContainsKey($id)){
        $wikiById[$id] = $w
    }
}

function Get-DisplayName([string]$name, [string]$fallback){
    if($name -match 'NSLOCTEXT\(""\s*,\s*"[^"]*"\s*,\s*"([^"]*)"\)'){
        return $Matches[1].Trim()
    }
    if(-not [string]::IsNullOrWhiteSpace($fallback)){
        return $fallback.Trim()
    }
    if($null -eq $name){ return '' }
    return $name.Trim()
}

function Get-ArmorTypeFromWiki([string]$slug){
    if([string]::IsNullOrWhiteSpace($slug)){ return '' }
    try {
        $enc = [uri]::EscapeDataString($slug)
        $url = "https://conanexiles.fandom.com/api.php?action=parse&page=$enc&prop=text&formatversion=2&format=json"
        $resp = Invoke-RestMethod -Uri $url -Method Get
        if($resp.error){ return '' }

        $html = [string]$resp.parse.text
        $pairs = [regex]::Matches(
            $html,
            '<h3 class="pi-data-label pi-secondary-font">(?<k>.*?)</h3>\s*<div class="pi-data-value pi-font">(?<v>.*?)</div>',
            'Singleline'
        )

        foreach($m in $pairs){
            $k = ((($m.Groups['k'].Value -replace '<.*?>','') -replace '&nbsp;',' ') -replace '&#160;',' ').Trim()
            $v = ((($m.Groups['v'].Value -replace '<.*?>','') -replace '&nbsp;',' ') -replace '&#160;',' ').Trim()

            if($k -match '^(Armor Type|Armour Type)$'){
                $n = $v.ToLowerInvariant()
                if($n -match '^light'){ return '10' }
                if($n -match '^medium'){ return '75' }
                if($n -match '^heavy'){ return '1000' }
            }
        }
    } catch {
        return ''
    }

    return ''
}

$rankSet = 0
$armorTypeSet = 0
$equipAssigned = 0
$equipNeedsReview = New-Object System.Collections.Generic.List[object]
$armorTypeWikiMiss = New-Object System.Collections.Generic.List[object]
$slugCache = @{}

foreach($r in $rows){
    if($r.GUICategory -ne 'Armor'){ continue }

    if([string]::IsNullOrWhiteSpace([string]$r.Rank)){
        $r.Rank = 'Common'
        $rankSet++
    }

    $id = ([string]$r.'---').Trim()
    $w = $null
    if($id -and $wikiById.ContainsKey($id)){ $w = $wikiById[$id] }

    $display = Get-DisplayName ([string]$r.Name) ''
    if($w -and -not [string]::IsNullOrWhiteSpace([string]$w.DisplayName)){
        $display = [string]$w.DisplayName
    }
    $nameLower = $display.ToLowerInvariant()

    if([string]::IsNullOrWhiteSpace([string]$r.ArmorType)){
        $slug = ''
        if($w){ $slug = [string]$w.PageSlug }

        if(-not [string]::IsNullOrWhiteSpace($slug)){
            if(-not $slugCache.ContainsKey($slug)){
                $slugCache[$slug] = Get-ArmorTypeFromWiki $slug
            }
            $at = [string]$slugCache[$slug]
            if(-not [string]::IsNullOrWhiteSpace($at)){
                $r.ArmorType = $at
                $armorTypeSet++
            } else {
                $armorTypeWikiMiss.Add([pscustomobject]@{ ID=$id; DisplayName=$display; PageSlug=$slug })
            }
        } else {
            $armorTypeWikiMiss.Add([pscustomobject]@{ ID=$id; DisplayName=$display; PageSlug='' })
        }
    }

    if([string]::IsNullOrWhiteSpace([string]$r.EquipLocation)){
        $slot = ''

        if($nameLower -match '\b(helm|helmet|hood|cowl|mask|hat|headdress|circlet|crown|turban)\b'){ $slot = '3' }
        elseif($nameLower -match '\b(chest|cuirass|breastplate|mail|armor|armour|vest|tunic|shirt|robe|jerkin|harness)\b'){ $slot = '4' }
        elseif($nameLower -match '\b(glove|gloves|gauntlet|gauntlets|bracer|bracers|vambrace|vambraces|mitt|mitts)\b'){ $slot = '5' }
        elseif($nameLower -match '\b(legging|leggings|pants|trousers|kilt|skirt|greave|greaves|chausse|loincloth)\b'){ $slot = '6' }
        elseif($nameLower -match '\b(boot|boots|shoe|shoes|sandal|sandals|sabaton|sabatons)\b'){ $slot = '7' }

        if($slot){
            $r.EquipLocation = $slot
            $equipAssigned++
        } else {
            $equipNeedsReview.Add([pscustomobject]@{
                ID = $id
                DisplayName = $display
                CurrentEquipLocation = [string]$r.EquipLocation
                ArmorType = [string]$r.ArmorType
            })
        }
    }
}

$rows | Export-Csv -LiteralPath $DlcOnlyCsv -NoTypeInformation -Encoding UTF8

$reviewPath = 'c:/GitHub/Conan/_WorkingData/Working_Export-ItemTable_DLCOnly_EquipLocation_NeedsReview.csv'
$equipNeedsReview |
    Sort-Object {[int](([string]$_.ID) -as [int])}, {[string]$_.ID} |
    Export-Csv -LiteralPath $reviewPath -NoTypeInformation -Encoding UTF8

$armorMissPath = 'c:/GitHub/Conan/_WorkingData/Working_Export-ItemTable_DLCOnly_ArmorType_WikiMissing.csv'
$armorTypeWikiMiss |
    Sort-Object {[int](([string]$_.ID) -as [int])}, {[string]$_.ID} |
    Export-Csv -LiteralPath $armorMissPath -NoTypeInformation -Encoding UTF8

Write-Output "UPDATED=$DlcOnlyCsv"
Write-Output "RANK_SET_COMMON=$rankSet"
Write-Output "ARMORTYPE_SET_FROM_WIKI=$armorTypeSet"
Write-Output "EQUIPLOCATION_ASSIGNED_OBVIOUS=$equipAssigned"
Write-Output "EQUIPLOCATION_NEEDS_REVIEW=$($equipNeedsReview.Count)"
Write-Output "ARMORTYPE_WIKI_MISSING=$($armorTypeWikiMiss.Count)"
Write-Output "REVIEW_FILE=$reviewPath"
Write-Output "ARMORTYPE_MISSING_FILE=$armorMissPath"
