$path = "C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die\7DaysToDie_Data\Managed\Assembly-CSharp.dll"
$asm = [System.Reflection.Assembly]::LoadFrom($path)
$pe = $asm.GetType("PassiveEffects")
[Enum]::GetNames($pe) | Where-Object { $_ -like "*Repair*" }
