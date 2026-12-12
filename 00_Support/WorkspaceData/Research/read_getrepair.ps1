$path = "C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die\7DaysToDie_Data\Managed\Assembly-CSharp.dll"
$asm = [System.Reflection.Assembly]::LoadFrom($path)
$t = $asm.GetType("ItemActionRepair")
$m = $t.GetMethod("GetRepairAmount", [System.Reflection.BindingFlags]"Public,NonPublic,Instance")
Write-Output "GetRepairAmount IL byte length: $($m.GetMethodBody().GetILAsByteArray().Length)"
Write-Output "Calls/Tokens:"
$bytes = $m.GetMethodBody().GetILAsByteArray()
$module = $m.Module
for ($i = 0; $i -lt $bytes.Length; $i++) {
    if ($bytes[$i] -in @(0x28, 0x6F, 0x7B, 0x7E)) {
        $token = [System.BitConverter]::ToInt32($bytes, $i + 1)
        try {
            $member = $module.ResolveMember($token)
            Write-Output "[$i] $($member.DeclaringType.Name).$($member.Name)"
        } catch {}
        $i += 4
    }
}
