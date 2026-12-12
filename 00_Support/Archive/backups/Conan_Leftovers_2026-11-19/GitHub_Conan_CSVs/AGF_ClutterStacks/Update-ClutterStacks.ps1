[CmdletBinding()]
param(
    [string]$WorkingItemTablePath = '_WorkingData/Working_Export-ItemTable.csv',
    [string]$OutputPath = 'AGF_ClutterStacks/AGF_ItemTable_IncreasedClutterStacks.csv',
    [switch]$CreateBackup
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

if (-not (Test-Path -LiteralPath $WorkingItemTablePath)) {
    throw "Working table not found: $WorkingItemTablePath"
}

$rows = Import-Csv -LiteralPath $WorkingItemTablePath
if (-not $rows -or $rows.Count -eq 0) {
    throw "No rows found in working table: $WorkingItemTablePath"
}

$requiredColumns = @('---', 'MaxStackSize', 'C_ClutterStacks_Modified', 'C_ClutterStacks_Stack_NewSize')
$headers = @($rows[0].PSObject.Properties.Name)
$missing = @($requiredColumns | Where-Object { $_ -notin $headers })
if ($missing.Count -gt 0) {
    throw "Missing required columns in working table: $($missing -join ', ')"
}

$dividerIndex = [Array]::IndexOf($headers, '---')
if ($dividerIndex -lt 0) {
    throw "Cannot locate ItemTable start column '---'"
}

$itemColumns = @($headers[$dividerIndex..($headers.Count - 1)])

$selected = @(
    $rows | Where-Object {
        $flag = [string]$_.C_ClutterStacks_Modified
        -not [string]::IsNullOrWhiteSpace($flag)
    }
)

$selectedWithNewSize = @(
    $selected | Where-Object {
        -not [string]::IsNullOrWhiteSpace([string]$_.C_ClutterStacks_Stack_NewSize)
    }
)

if ($CreateBackup -and (Test-Path -LiteralPath $OutputPath)) {
    $timestamp = Get-Date -Format 'yyyyMMdd_HHmmss'
    $outputFileName = Split-Path -Path $OutputPath -Leaf
    $backupDir = Join-Path -Path (Split-Path -Path $OutputPath -Parent) -ChildPath '_Backup'
    if (-not (Test-Path -LiteralPath $backupDir)) {
        New-Item -ItemType Directory -Path $backupDir -Force | Out-Null
    }
    $backupPath = Join-Path -Path $backupDir -ChildPath "$outputFileName.backup_$timestamp.csv"
    Copy-Item -LiteralPath $OutputPath -Destination $backupPath -Force
    Write-Host "Backup created: $backupPath"
}

$outputRows = foreach ($row in $selectedWithNewSize) {
    $stackValue = [string]$row.C_ClutterStacks_Stack_NewSize

    $out = [ordered]@{}
    foreach ($col in $itemColumns) {
        $value = [string]$row.$col
        if ($col -eq 'MaxStackSize') {
            $value = $stackValue
        }
        $out[$col] = $value
    }

    [pscustomobject]$out
}

$outputDir = Split-Path -Path $OutputPath -Parent
if ($outputDir -and -not (Test-Path -LiteralPath $outputDir)) {
    New-Item -ItemType Directory -Path $outputDir -Force | Out-Null
}

$outputRows | Export-Csv -LiteralPath $OutputPath -NoTypeInformation -Encoding UTF8

$explicitEdits = $selectedWithNewSize.Count
$skippedBlankNewSize = $selected.Count - $selectedWithNewSize.Count
$dlcMarked = 0
if ('C_DLC_NonVanilla_Flag' -in $headers) {
    $dlcMarked = @($selectedWithNewSize | Where-Object { -not [string]::IsNullOrWhiteSpace([string]$_.C_DLC_NonVanilla_Flag) }).Count
}

Write-Host "Marked rows: $($selected.Count)"
Write-Host "Rows written: $($outputRows.Count)"
Write-Host "Rows with explicit C_ClutterStacks_Stack_NewSize: $explicitEdits"
Write-Host "Marked rows skipped due to blank C_ClutterStacks_Stack_NewSize: $skippedBlankNewSize"
Write-Host "Marked DLC rows: $dlcMarked"
Write-Host "Output: $OutputPath"
