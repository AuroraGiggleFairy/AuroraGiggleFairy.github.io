$path = "C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die\7DaysToDie_Data\Managed\Assembly-CSharp.dll"
$asm = [System.Reflection.Assembly]::LoadFrom($path)
$t = $asm.GetType("ItemActionRepair")
$field = $t.GetField("repairAmount", [System.Reflection.BindingFlags]"Public,NonPublic,Instance")
Write-Output "repairAmount Field: $($field.FieldType.FullName)"
$prop = $t.GetProperty("RepairAmount", [System.Reflection.BindingFlags]"Public,NonPublic,Instance")
Write-Output "RepairAmount Prop: $($prop.PropertyType.FullName)"
