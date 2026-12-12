$path = "C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die\7DaysToDie_Data\Managed\Assembly-CSharp.dll"
$asm = [System.Reflection.Assembly]::LoadFrom($path)
$t = $asm.GetType("ItemActionRepair")
$t.GetMethods([System.Reflection.BindingFlags]"Public,NonPublic,Instance") | Where-Object { $_.Name -like "*init*" -or $_.Name -like "*load*" -or $_.Name -like "*prop*" } | ForEach-Object { "$($_.ReturnType.Name) $($_.Name)" }
