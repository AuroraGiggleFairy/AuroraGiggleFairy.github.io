param(
    [string]$InputCsv = 'c:/GitHub/Conan/_EnhancedData/DLC/DLC Basic Item ID and Names List.csv',
    [string]$OutputCsv = 'c:/GitHub/Conan/_EnhancedData/DLC/DLC_Only_WikiEnriched.csv'
)

$ErrorActionPreference = 'Stop'

function Get-Slug([string]$name){
    if([string]::IsNullOrWhiteSpace($name)){ return $null }
    $clean = $name.Trim() -replace '\s+', ' '
    return ($clean -replace ' ', '_')
}

function Get-WikitextField([string]$wt, [string]$field){
    if([string]::IsNullOrWhiteSpace($wt)){ return $null }
    $pat = '(?m)^\|\s*' + [regex]::Escape($field) + '\s*=\s*(.*)$'
    $m = [regex]::Match($wt, $pat)
    if($m.Success){ return $m.Groups[1].Value.Trim() }
    return $null
}

function Strip-Html([string]$v){
    if($null -eq $v){ return $null }
    return (($v -replace '<.*?>','') -replace '&nbsp;',' ' -replace '&#160;',' ').Trim()
}

function Invoke-ParseApi([string]$slug){
    $maxAttempts = 6
    for($i=1; $i -le $maxAttempts; $i++){
        try {
            $encoded = [uri]::EscapeDataString($slug)
            $url = "https://conanexiles.fandom.com/api.php?action=parse&page=$encoded&prop=wikitext|text&formatversion=2&format=json"
            $resp = Invoke-RestMethod -Uri $url -Method Get

            if($resp.error){
                $code = [string]$resp.error.code
                if($code -eq 'ratelimited'){
                    Start-Sleep -Seconds ([Math]::Min(30, [Math]::Pow(2,$i)))
                    continue
                }
                return [pscustomobject]@{ Found=$false; ErrorCode=$code; ErrorInfo=[string]$resp.error.info; Parse=$null }
            }

            return [pscustomobject]@{ Found=$true; ErrorCode=''; ErrorInfo=''; Parse=$resp.parse }
        } catch {
            $msg = [string]$_.Exception.Message
            if($msg -match '429|rate limit|ratelimited'){
                Start-Sleep -Seconds ([Math]::Min(30, [Math]::Pow(2,$i)))
                continue
            }
            Start-Sleep -Seconds ([Math]::Min(15, $i*2))
        }
    }

    return [pscustomobject]@{ Found=$false; ErrorCode='request_failed'; ErrorInfo='Max retry attempts reached'; Parse=$null }
}

function Parse-NoThrall([string]$html){
    $o = [ordered]@{
        DamageLight = $null
        DamageHeavy = $null
        ArmorPenetration = $null
        Durability = $null
        Weight = $null
        Effects = $null
        Armor = $null
        HeatResist = $null
        ColdResist = $null
        Bonus = $null
    }

    if([string]::IsNullOrWhiteSpace($html)){ return $o }

    $start = $html.IndexOf('<div class="wds-tab__content wds-is-current">')
    if($start -lt 0){ return $o }

    $next = $html.IndexOf('<div class="wds-tab__content">', $start+10)
    if($next -lt 0){ $next = $html.Length }
    $block = $html.Substring($start, $next-$start)

    $pairs = [regex]::Matches(
        $block,
        '<h3 class="pi-data-label pi-secondary-font">(?<k>.*?)</h3>\s*<div class="pi-data-value pi-font">(?<v>.*?)</div>',
        'Singleline'
    )

    foreach($m in $pairs){
        $k = Strip-Html $m.Groups['k'].Value
        $v = Strip-Html $m.Groups['v'].Value

        switch -Regex ($k){
            '^Damage \(light/heavy\)$' {
                if($v -match '^\s*([0-9\.]+)\s*/\s*([0-9\.]+)\s*$'){
                    $o.DamageLight = $Matches[1]
                    $o.DamageHeavy = $Matches[2]
                }
            }
            '^Armor Penetration$' { $o.ArmorPenetration = $v }
            '^Durability$' { $o.Durability = $v }
            '^Weight$' { $o.Weight = $v }
            '^Effects$' { $o.Effects = $v }
            '^Armor$' { $o.Armor = $v }
            '^Heat Resist$' { $o.HeatResist = $v }
            '^Cold Resist$' { $o.ColdResist = $v }
            '^Bonus$' { $o.Bonus = $v }
        }
    }

    return $o
}

function Parse-LabelValueMap([string]$html){
    $map = @{}
    if([string]::IsNullOrWhiteSpace($html)){ return $map }

    $pairs = [regex]::Matches(
        $html,
        '<h3 class="pi-data-label pi-secondary-font">(?<k>.*?)</h3>\s*<div class="pi-data-value pi-font">(?<v>.*?)</div>',
        'Singleline'
    )

    foreach($m in $pairs){
        $k = Strip-Html $m.Groups['k'].Value
        $v = Strip-Html $m.Groups['v'].Value
        if([string]::IsNullOrWhiteSpace($k)){ continue }
        if(-not $map.ContainsKey($k)){ $map[$k] = $v }
    }

    return $map
}

function Parse-ContainerSize([hashtable]$labelMap){
    if($labelMap.ContainsKey('Container Size')){ return [string]$labelMap['Container Size'] }
    return $null
}

function Normalize-WeaponArcheType([string]$v){
    if([string]::IsNullOrWhiteSpace($v)){ return $null }
    $k = ($v.Trim() -replace '\s+','').ToLowerInvariant()
    switch ($k){
        'onehanded' { return 'OneHanded' }
        'twohanded' { return 'TwoHanded' }
        'twohandedranged' { return 'TwoHanded_Ranged' }
        'ammunition' { return 'Ammunition' }
        'shield' { return 'Shield' }
        'comboattack' { return 'ComboAttack' }
        'poison' { return 'Poison' }
        'none' { return 'None' }
        default { return $v.Trim() }
    }
}

function Normalize-WeaponType([string]$v, [string]$archetype){
    if([string]::IsNullOrWhiteSpace($v)){ return $null }
    $k = ($v.Trim() -replace '[\s_-]+','').ToLowerInvariant()
    switch ($k){
        'none' { return 'None' }
        'sword' { return 'Sword' }
        'axe' { return 'Axe' }
        'dagger' { return 'Dagger' }
        'mace' {
            if($archetype -eq 'TwoHanded'){ return 'Mace2H' }
            return 'Mace'
        }
        'mace2h' { return 'Mace2H' }
        'spear' {
            if($archetype -eq 'TwoHanded'){ return 'Spear2H' }
            return 'Spear'
        }
        'spear2h' { return 'Spear2H' }
        'bow' { return 'Bow' }
        'crossbow' { return 'Crossbow' }
        'shield' { return 'Shield' }
        'throwing' { return 'Throwing' }
        'orb' { return 'Orb' }
        'pickaxe' { return 'Pickaxe' }
        'sickle' { return 'Sickle' }
        'skinningknife' { return 'Skinningknife' }
        'cleaver' { return 'Cleaver' }
        'hatchet' { return 'Hatchet' }
        'multitool' { return 'Multitool' }
        'bindings' { return 'Bindings' }
        'repairtool' { return 'RepairTool' }
        'constructiontool' { return 'ConstructionTool' }
        'fistweapon' { return 'FistWeapon' }
        'focus' { return 'Focus' }
        'yogtool' { return 'YogTool' }
        'derketotool' { return 'DerketoTool' }
        'mitratool' { return 'MitraTool' }
        'zathtool' { return 'ZathTool' }
        'settool' { return 'SetTool' }
        'ymirtool' { return 'YmirTool' }
        'jhebbaltool' { return 'JhebbalTool' }
        'sorcerycull' { return 'SorceryCull' }
        default { return $v.Trim() }
    }
}

function Parse-WeaponClass([string]$wtWeaponType, [string]$wtWeaponArcheType, [hashtable]$labelMap){
    $weaponClass = $null
    if($labelMap.ContainsKey('Weapon Class')){ $weaponClass = [string]$labelMap['Weapon Class'] }

    $weaponType = $wtWeaponType
    $weaponArcheType = $wtWeaponArcheType

    if([string]::IsNullOrWhiteSpace($weaponType) -or [string]::IsNullOrWhiteSpace($weaponArcheType)){
        if(-not [string]::IsNullOrWhiteSpace($weaponClass)){
            $wc = ($weaponClass.Trim() -replace '\s+',' ')

            # Handles both "OneHanded Axe" and "One Handed Axe" forms.
            if($wc -match '^(One\s*Handed|Two\s*Handed)\s+(.+)$'){
                if([string]::IsNullOrWhiteSpace($weaponArcheType)){
                    $rawArch = ($Matches[1] -replace '\s+','')
                    $weaponArcheType = Normalize-WeaponArcheType $rawArch
                }
                if([string]::IsNullOrWhiteSpace($weaponType)){
                    $weaponType = $Matches[2]
                }
            } elseif($wc -match '^Shield$'){
                if([string]::IsNullOrWhiteSpace($weaponArcheType)){ $weaponArcheType = 'Shield' }
                if([string]::IsNullOrWhiteSpace($weaponType)){ $weaponType = 'Shield' }
            }
        }
    }

    $weaponArcheType = Normalize-WeaponArcheType $weaponArcheType
    $weaponType = Normalize-WeaponType $weaponType $weaponArcheType

    return [pscustomobject]@{
        WeaponClass = $weaponClass
        WeaponType = $weaponType
        WeaponArcheType = $weaponArcheType
    }
}

function Parse-Numeric([string]$v){
    if([string]::IsNullOrWhiteSpace($v)){ return $null }
    $t = $v.Trim()
    $t = $t -replace '[^0-9\.-]', ''
    if([string]::IsNullOrWhiteSpace($t)){ return $null }
    return $t
}

function Normalize-ArmorPen([string]$v){
    if([string]::IsNullOrWhiteSpace($v)){ return $null }
    $t = $v.Trim()
    if($t -match '^([0-9]+(?:\.[0-9]+)?)%$'){
        $n = [double]$Matches[1]
        $d = $n / 100.0
        return $d.ToString('0.####', [System.Globalization.CultureInfo]::InvariantCulture)
    }
    return Parse-Numeric $t
}

function Split-Effects([string]$effects){
    if([string]::IsNullOrWhiteSpace($effects)){ return [string[]]@() }
    $parts = [regex]::Split($effects.Trim(), '\s*(?:,|;|/|\+|\band\b)\s*')
    $list = New-Object System.Collections.Generic.List[string]

    foreach($p in $parts){
        $x = [string]$p
        if([string]::IsNullOrWhiteSpace($x)){ continue }
        $t = $x.Trim()
        $k = $t.ToLowerInvariant()
        switch ($k){
            'c' { $t = 'Cripple'; break }
            'b' { $t = 'Bleed'; break }
            's' { $t = 'Shieldsmash'; break }
            'r' { $t = 'Sunder'; break }
            'ss' { $t = 'Shieldsmash'; break }
        }
        if([string]::IsNullOrWhiteSpace($t)){ continue }
        $list.Add($t)
    }
    return [string[]]($list | Select-Object -Unique)
}

function Normalize-Grade([string]$v){
    if([string]::IsNullOrWhiteSpace($v)){ return $null }
    $t = $v.Trim()
    switch -Regex ($t){
        '^(?i)common$' { return 'Common' }
        '^(?i)uncommon$' { return 'Uncommon' }
        '^(?i)rare$' { return 'Rare' }
        '^(?i)epic$' { return 'Epic' }
        '^(?i)legendary$' { return 'Legendary' }
        '^(?i)unique$' { return 'Unique' }
        default { return $t }
    }
}

function Normalize-ArmorType([string]$v){
    if([string]::IsNullOrWhiteSpace($v)){ return $null }
    $t = $v.Trim().ToLowerInvariant()
    if($t -match '^light'){ return '10' }
    if($t -match '^medium'){ return '75' }
    if($t -match '^heavy'){ return '1000' }
    return $null
}

function Parse-Bonus([string]$bonus){
    $name = $null
    $value = $null
    if([string]::IsNullOrWhiteSpace($bonus)){ return [pscustomobject]@{ Name=$name; Value=$value } }

    if($bonus -match '^\s*([A-Za-z ]+?)\s*([+-]?\d+(?:\.\d+)?)\s*$'){
        $name = $Matches[1].Trim()
        $value = $Matches[2].Trim()
    } else {
        $name = $bonus.Trim()
    }

    return [pscustomobject]@{ Name=$name; Value=$value }
}

if(-not (Test-Path -LiteralPath $InputCsv)){
    throw "Input file not found: $InputCsv"
}

$inRows = Import-Csv -LiteralPath $InputCsv
$outRows = New-Object System.Collections.Generic.List[object]

$cache = @{}
$uniqueSlugs = @($inRows | ForEach-Object { Get-Slug ([string]$_._pageName) } | Where-Object { -not [string]::IsNullOrWhiteSpace($_) } | Select-Object -Unique)

Write-Output ("INPUT_ROWS={0}" -f $inRows.Count)
Write-Output ("UNIQUE_SLUGS={0}" -f $uniqueSlugs.Count)

$idx = 0
foreach($slug in $uniqueSlugs){
    $idx++
    if(($idx % 50) -eq 0){ Write-Output ("FETCH_PROGRESS {0}/{1}" -f $idx, $uniqueSlugs.Count) }

    $api = Invoke-ParseApi $slug
    if(-not $api.Found -or $null -eq $api.Parse){
        $cache[$slug] = [pscustomobject]@{ Found=$false; ErrorCode=$api.ErrorCode; ErrorInfo=$api.ErrorInfo }
        continue
    }

    $wt = [string]$api.Parse.wikitext
    $ht = [string]$api.Parse.text
    $labelMap = Parse-LabelValueMap $ht
    $nt = Parse-NoThrall $ht

    $wtWeaponType = Get-WikitextField $wt 'weapontype'
    $wtWeaponArcheType = Get-WikitextField $wt 'weaponarchetype'
    $wc = Parse-WeaponClass $wtWeaponType $wtWeaponArcheType $labelMap

    $cache[$slug] = [pscustomobject]@{
        Found = $true
        ErrorCode = ''
        ErrorInfo = ''
        Title = [string]$api.Parse.title
        WikiName = Get-WikitextField $wt 'name'
        WikiUniqueName = Get-WikitextField $wt 'uniqueName'
        WikiID = Get-WikitextField $wt 'id'
        WikiType = Get-WikitextField $wt 'type'
        WikiDlcPackage = Get-WikitextField $wt 'dlcPackage'
        WikiGrade = if($labelMap.ContainsKey('Grade')){ Normalize-Grade ([string]$labelMap['Grade'] ) } else { $null }
        WikiArmorType = if($labelMap.ContainsKey('Armor Type')){ [string]$labelMap['Armor Type'] } elseif($labelMap.ContainsKey('Armour Type')){ [string]$labelMap['Armour Type'] } else { $null }
        WikiDesc = Get-WikitextField $wt 'desc'
        WikiStack = Get-WikitextField $wt 'stack'
        WikiWeight = Get-WikitextField $wt 'weight'
        WikiBuildingHealth = Get-WikitextField $wt 'building health'

        WikiWeaponClass = $wc.WeaponClass
        WikiWeaponType = $wc.WeaponType
        WikiWeaponArcheType = $wc.WeaponArcheType

        WikiContainerSize = Parse-ContainerSize $labelMap

        WikiDamageLight_NoThrall = $nt.DamageLight
        WikiDamageHeavy_NoThrall = $nt.DamageHeavy
        WikiArmorPenetration_NoThrall = $nt.ArmorPenetration
        WikiDurability_NoThrall = $nt.Durability
        WikiWeight_NoThrall = $nt.Weight
        WikiEffects_NoThrall = $nt.Effects

        WikiArmor_NoThrall = $nt.Armor
        WikiHeatResist_NoThrall = $nt.HeatResist
        WikiColdResist_NoThrall = $nt.ColdResist
        WikiBonus_NoThrall = $nt.Bonus

        WikiThirstQuenched = if($labelMap.ContainsKey('Thirst quenched')){ [string]$labelMap['Thirst quenched'] } else { $null }
        WikiFoodGain = if($labelMap.ContainsKey('Hunger sated')){ [string]$labelMap['Hunger sated'] } elseif($labelMap.ContainsKey('Food')){ [string]$labelMap['Food'] } else { $null }
        WikiExpiration = if($labelMap.ContainsKey('Expiration')){ [string]$labelMap['Expiration'] } elseif($labelMap.ContainsKey('Expires in')){ [string]$labelMap['Expires in'] } else { $null }
    }

    Start-Sleep -Milliseconds 200
}

foreach($r in $inRows){
    $id = (([string]$r.id) -replace ',','').Trim()
    $dn = [string]$r._pageName
    $slug = Get-Slug $dn
    $d = [string]$r.DLC

    $c = $null
    if($slug -and $cache.ContainsKey($slug)){ $c = $cache[$slug] }

    $effects = [string[]]@()
    if($c){ $effects = @((Split-Effects ([string]$c.WikiEffects_NoThrall))) }

    $bonusText = ''
    if($c){ $bonusText = [string]$c.WikiBonus_NoThrall }
    $bonus = Parse-Bonus $bonusText

    $m1 = if($effects.Count -ge 1){ $effects[0] } else { '' }
    $m2 = if($effects.Count -ge 2){ $effects[1] } else { '' }
    $m3 = if($effects.Count -ge 3){ $effects[2] } else { '' }
    $m4 = if($effects.Count -ge 4){ $effects[3] } else { '' }
    $m5 = if($effects.Count -ge 5){ $effects[4] } else { '' }
    $m6 = if($effects.Count -ge 6){ $effects[5] } else { '' }

    $outRows.Add([pscustomobject]@{
        DLC = $d
        ID = $id
        DisplayName = $dn
        PageSlug = $slug

        WikiFound = if($c){ [string]$c.Found } else { 'False' }
        WikiErrorCode = if($c){ [string]$c.ErrorCode } else { 'no_slug' }
        WikiTitle = if($c){ [string]$c.Title } else { '' }

        WikiName = if($c){ [string]$c.WikiName } else { '' }
        WikiUniqueName = if($c){ [string]$c.WikiUniqueName } else { '' }
        WikiID = if($c){ [string]$c.WikiID } else { '' }
        WikiType = if($c){ [string]$c.WikiType } else { '' }
        WikiDlcPackage = if($c){ [string]$c.WikiDlcPackage } else { '' }
        WikiGrade = if($c){ [string]$c.WikiGrade } else { '' }
        WikiArmorType = if($c){ [string]$c.WikiArmorType } else { '' }
        WikiDesc = if($c){ [string]$c.WikiDesc } else { '' }
        WikiStack = if($c){ [string]$c.WikiStack } else { '' }
        WikiWeight = if($c){ [string]$c.WikiWeight } else { '' }
        WikiBuildingHealth = if($c){ [string]$c.WikiBuildingHealth } else { '' }

        WikiWeaponClass = if($c){ [string]$c.WikiWeaponClass } else { '' }
        WikiWeaponType = if($c){ [string]$c.WikiWeaponType } else { '' }
        WikiWeaponArcheType = if($c){ [string]$c.WikiWeaponArcheType } else { '' }

        WikiContainerSize = if($c){ [string]$c.WikiContainerSize } else { '' }

        WikiDamageLight_NoThrall = if($c){ [string]$c.WikiDamageLight_NoThrall } else { '' }
        WikiDamageHeavy_NoThrall = if($c){ [string]$c.WikiDamageHeavy_NoThrall } else { '' }
        WikiArmorPenetration_NoThrall = if($c){ [string]$c.WikiArmorPenetration_NoThrall } else { '' }
        WikiDurability_NoThrall = if($c){ [string]$c.WikiDurability_NoThrall } else { '' }
        WikiWeight_NoThrall = if($c){ [string]$c.WikiWeight_NoThrall } else { '' }
        WikiEffects_NoThrall = if($c){ [string]$c.WikiEffects_NoThrall } else { '' }

        WikiArmor_NoThrall = if($c){ [string]$c.WikiArmor_NoThrall } else { '' }
        WikiHeatResist_NoThrall = if($c){ [string]$c.WikiHeatResist_NoThrall } else { '' }
        WikiColdResist_NoThrall = if($c){ [string]$c.WikiColdResist_NoThrall } else { '' }
        WikiBonus_NoThrall = if($c){ [string]$c.WikiBonus_NoThrall } else { '' }

        WikiThirstQuenched = if($c){ [string]$c.WikiThirstQuenched } else { '' }
        WikiFoodGain = if($c){ [string]$c.WikiFoodGain } else { '' }
        WikiExpiration = if($c){ [string]$c.WikiExpiration } else { '' }

        Map_GUICategory = if($c){ [string]$c.WikiType } else { '' }
        Map_Rank = if($c){
            $g = [string]$c.WikiGrade
            if([string]::IsNullOrWhiteSpace($g) -and [string]$c.WikiType -eq 'Armor'){ 'Common' }
            elseif([string]::IsNullOrWhiteSpace($g) -and $dn -match '\(Epic\)'){ 'Epic' }
            else { $g }
        } else { '' }
        Map_MaxStackSize = if($c){ [string]$c.WikiStack } else { '' }
        Map_EncumbranceWeight = if($c){ [string]$c.WikiWeight } else { '' }
        Map_BuildingMaxHealth = if($c){ [string]$c.WikiBuildingHealth } else { '' }
        Map_ItemContainerSize = if($c){ [string]$c.WikiContainerSize } else { '' }
        Map_WeaponType = if($c){ [string]$c.WikiWeaponType } else { '' }
        Map_WeaponArcheType = if($c){ [string]$c.WikiWeaponArcheType } else { '' }

        Map_DamageHealthLight_OnHit = if($c){ [string]$c.WikiDamageLight_NoThrall } else { '' }
        Map_DamageHealthHeavy_OnHit = if($c){ [string]$c.WikiDamageHeavy_NoThrall } else { '' }
        Map_ArmorPen = if($c){ Normalize-ArmorPen ([string]$c.WikiArmorPenetration_NoThrall) } else { '' }
        Map_MaxDurability = if($c){ [string]$c.WikiDurability_NoThrall } else { '' }

        Map_ArmourValue = if($c){ Parse-Numeric ([string]$c.WikiArmor_NoThrall) } else { '' }
        Map_ArmorType = if($c){ Normalize-ArmorType ([string]$c.WikiArmorType) } else { '' }
        Map_DrinkAmount = if($c){ Parse-Numeric ([string]$c.WikiThirstQuenched) } else { '' }
        Map_FoodAmount = if($c){ Parse-Numeric ([string]$c.WikiFoodGain) } else { '' }
        Map_PerishRate = if($c){ [string]$c.WikiExpiration } else { '' }

        Map_FirstModifier = $m1
        Map_SecondModifier = $m2
        Map_ThirdModifier = $m3
        Map_FourthModifier = $m4
        Map_FifthModifier = $m5
        Map_SixthModifier = $m6

        Map_BonusModifier = [string]$bonus.Name
        Map_BonusValue = [string]$bonus.Value
    })
}

$outRows | Export-Csv -LiteralPath $OutputCsv -NoTypeInformation -Encoding UTF8

Write-Output ("WROTE={0}" -f $OutputCsv)
Write-Output ("ROWS={0}" -f $outRows.Count)
Write-Output ("WIKI_FOUND={0}" -f (@($outRows | Where-Object { $_.WikiFound -eq 'True' }).Count))
Write-Output ("WITH_ARMOR_NOTHRALL={0}" -f (@($outRows | Where-Object { -not [string]::IsNullOrWhiteSpace($_.WikiArmor_NoThrall) }).Count))
Write-Output ("WITH_THIRST={0}" -f (@($outRows | Where-Object { -not [string]::IsNullOrWhiteSpace($_.WikiThirstQuenched) }).Count))
Write-Output ("WITH_WEAPON_CLASS={0}" -f (@($outRows | Where-Object { -not [string]::IsNullOrWhiteSpace($_.WikiWeaponClass) }).Count))
