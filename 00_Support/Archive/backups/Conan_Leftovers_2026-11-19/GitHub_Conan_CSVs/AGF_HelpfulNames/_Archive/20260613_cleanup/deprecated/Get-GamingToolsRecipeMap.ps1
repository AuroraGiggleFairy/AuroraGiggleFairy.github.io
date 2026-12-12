param(
    [string]$WorkingItemTablePath = '.\_WorkingData\Working_Export-ItemTable.csv',
    [string]$OutputPath = '.\AGF_HelpfulNames\GamingTools_RecipeItem_Map.csv',
    [switch]$DlcOnly = $true,
    [switch]$MarkedOnly = $true,
    [int[]]$ItemIds,
    [int]$MaxItems = 0,
    [int]$TimeoutSec = 20,
    [string]$DataVersion = '1781037867159'
)

$ErrorActionPreference = 'Stop'

function Resolve-PackedValue {
    param(
        [Parameter(Mandatory = $true)] [object[]]$Packed,
        [Parameter(Mandatory = $true)] $Token
    )

    if ($null -eq $Token) { return $null }

    if ($Token -is [int] -or $Token -is [long]) {
        $idx = [int]$Token
        if ($idx -ge 0 -and $idx -lt $Packed.Count) {
            return $Packed[$idx]
        }
        return $null
    }

    return $Token
}

function Get-RecipeMappingsForItem {
    param(
        [Parameter(Mandatory = $true)] [int]$ItemId,
        [Parameter(Mandatory = $true)] [int]$TimeoutSec
    )

    $url = "https://cdn-hosted.gaming.tools/conanexiles/data/en/items/$ItemId.d.json?version=$DataVersion"

    try {
        $headers = @{
            'User-Agent' = 'Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/137.0.0.0 Safari/537.36'
            'Accept' = 'application/json,text/plain,*/*'
            'Referer' = "https://conanexiles.gaming.tools/items/$ItemId"
            'Origin' = 'https://conanexiles.gaming.tools'
        }
        $response = Invoke-WebRequest -Uri $url -Headers $headers -TimeoutSec $TimeoutSec -UseBasicParsing
        if ($response.StatusCode -ne 200 -or [string]::IsNullOrWhiteSpace($response.Content)) {
            return @()
        }

        $packed = $response.Content | ConvertFrom-Json
        if ($null -eq $packed -or $packed.Count -lt 2) {
            return @()
        }

        $root = $packed[0]
        if ($null -eq $root) { return @() }

        $itemName = Resolve-PackedValue -Packed $packed -Token $root.name
        $craftedByRefs = Resolve-PackedValue -Packed $packed -Token $root.craftedBy
        if ($null -eq $craftedByRefs) { return @() }

        $craftedByIndices = @()
        if ($craftedByRefs -is [System.Collections.IEnumerable] -and -not ($craftedByRefs -is [string])) {
            foreach ($x in $craftedByRefs) { $craftedByIndices += $x }
        }
        else {
            $craftedByIndices += $craftedByRefs
        }

        $rows = New-Object System.Collections.Generic.List[object]

        foreach ($recipeRef in $craftedByIndices) {
            $recipeNode = Resolve-PackedValue -Packed $packed -Token $recipeRef
            if ($null -eq $recipeNode) { continue }

            $entityType = Resolve-PackedValue -Packed $packed -Token $recipeNode.entityType
            if ($entityType -ne 'recipe') { continue }

            $recipeId = Resolve-PackedValue -Packed $packed -Token $recipeNode.id
            $recipeName = Resolve-PackedValue -Packed $packed -Token $recipeNode.name
            $timeToCraft = Resolve-PackedValue -Packed $packed -Token $recipeNode.timeToCraft
            $craftXP = Resolve-PackedValue -Packed $packed -Token $recipeNode.craftXP

            $knowledgeRefs = Resolve-PackedValue -Packed $packed -Token $recipeNode.unlockedByKnowledge
            $knowledgePairs = New-Object System.Collections.Generic.List[string]

            if ($knowledgeRefs) {
                $knowledgeIndices = @()
                if ($knowledgeRefs -is [System.Collections.IEnumerable] -and -not ($knowledgeRefs -is [string])) {
                    foreach ($k in $knowledgeRefs) { $knowledgeIndices += $k }
                }
                else {
                    $knowledgeIndices += $knowledgeRefs
                }

                foreach ($kRef in $knowledgeIndices) {
                    $kNode = Resolve-PackedValue -Packed $packed -Token $kRef
                    if ($null -eq $kNode) { continue }
                    $kType = Resolve-PackedValue -Packed $packed -Token $kNode.mainCategoryId
                    # mainCategoryId resolves to 'knowledge' for these entries.
                    $kId = Resolve-PackedValue -Packed $packed -Token $kNode.id
                    $kName = Resolve-PackedValue -Packed $packed -Token $kNode.name
                    if ($kId) {
                        [void]$knowledgePairs.Add("${kId}:$kName")
                    }
                }
            }

            [void]$rows.Add([pscustomobject]@{
                ItemID = $ItemId
                ItemName = $itemName
                RecipeID = $recipeId
                RecipeName = $recipeName
                TimeToCraft = $timeToCraft
                CraftXP = $craftXP
                Knowledge = (@($knowledgePairs | Select-Object -Unique) -join ';')
                SourceUrl = $url
            })
        }

        return @($rows)
    }
    catch {
        return @([pscustomobject]@{
            ItemID = $ItemId
            ItemName = ''
            RecipeID = ''
            RecipeName = ''
            TimeToCraft = ''
            CraftXP = ''
            Knowledge = ''
            SourceUrl = $url
            Error = $_.Exception.Message
        })
    }
}

$targetIds = @()

if ($ItemIds -and $ItemIds.Count -gt 0) {
    $targetIds = @($ItemIds | Select-Object -Unique)
}
else {
    $working = Import-Csv -Path $WorkingItemTablePath

    $rows = $working
    if ($MarkedOnly) {
        $rows = $rows | Where-Object {
            $_.C_HelpfulNames_Modified -match '^(?i:x|true|1|yes)$' -and
            -not [string]::IsNullOrWhiteSpace($_.C_NewName)
        }
    }

    if ($DlcOnly) {
        $rows = $rows | Where-Object {
            -not [string]::IsNullOrWhiteSpace($_.DLCPackage) -and $_.DLCPackage -ne 'None'
        }
    }

    $targetIds = @($rows.'---' | Where-Object { $_ -match '^\d+$' } | ForEach-Object { [int]$_ } | Select-Object -Unique)
}

if ($MaxItems -gt 0) {
    $targetIds = @($targetIds | Select-Object -First $MaxItems)
}

$results = New-Object System.Collections.Generic.List[object]
$processed = 0

foreach ($itemId in $targetIds) {
    $processed++
    if (($processed % 25) -eq 0) {
        Write-Host "processed_items=$processed"
    }

    $rows = Get-RecipeMappingsForItem -ItemId $itemId -TimeoutSec $TimeoutSec
    foreach ($r in $rows) {
        [void]$results.Add($r)
    }
}

$final = $results.ToArray()
$final | Export-Csv -Path $OutputPath -NoTypeInformation

$withRecipe = @($final | Where-Object { -not [string]::IsNullOrWhiteSpace($_.RecipeID) }).Count
$withError = @($final | Where-Object { $_.PSObject.Properties.Name -contains 'Error' -and -not [string]::IsNullOrWhiteSpace($_.Error) }).Count

"target_item_ids=$($targetIds.Count)"
"rows_written=$($final.Count)"
"rows_with_recipe_id=$withRecipe"
"rows_with_errors=$withError"
"output_path=$OutputPath"
