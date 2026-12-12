$path = "C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die\7DaysToDie_Data\Managed\Assembly-CSharp.dll"
$asm = [System.Reflection.Assembly]::LoadFrom($path)
$t = $asm.GetType("BlockShapeModelEntity")
Write-Output "=== BaseType ==="
Write-Output $t.BaseType.FullName
Write-Output "=== Fields ==="
$t.GetFields([System.Reflection.BindingFlags]"Public,NonPublic,Instance,Static") | ForEach-Object { "$($_.FieldType.Name) $($_.Name)" }
Write-Output "=== Methods ==="
$t.GetMethods([System.Reflection.BindingFlags]"Public,NonPublic,Instance,Static,DeclaredOnly") | ForEach-Object { "$($_.ReturnType.Name) $($_.Name)($([string]::Join(', ', ($_.GetParameters() | ForEach-Object { $_.ParameterType.Name })))" }
