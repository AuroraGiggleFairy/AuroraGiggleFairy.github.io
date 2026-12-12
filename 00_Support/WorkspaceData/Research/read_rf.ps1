$path = "C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die\7DaysToDie_Data\Managed\Assembly-CSharp.dll"
$asm = [System.Reflection.Assembly]::LoadFrom($path)
$t = $asm.GetType("ItemActionRepair")
$m = $t.GetMethod("ReadFrom", [System.Reflection.BindingFlags]"Public,NonPublic,Instance")
if ($m) { Write-Output "ReadFrom found in $($m.DeclaringType.Name)" }
$t.GetMethods([System.Reflection.BindingFlags]"Public,NonPublic,Instance") | Where-Object { $_.Name -like "*Read*" } | ForEach-Object { "$($_.DeclaringType.Name).$($_.Name)" }
