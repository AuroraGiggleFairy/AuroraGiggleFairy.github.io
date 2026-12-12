$path = "C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die\7DaysToDie_Data\Managed\Assembly-CSharp.dll"
$asm = [System.Reflection.Assembly]::LoadFrom($path)
$t = $asm.GetType("ItemActionRepair")
$m = $t.GetMethod("GetRepairAmount", [System.Reflection.BindingFlags]"Public,NonPublic,Instance")
Write-Output "GetRepairAmount parameters:"
$m.GetParameters() | ForEach-Object { "$($_.ParameterType.FullName) $($_.Name)" }
