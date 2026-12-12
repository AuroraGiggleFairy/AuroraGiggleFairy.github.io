$path = "C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die\7DaysToDie_Data\Managed\Assembly-CSharp.dll"
$asm = [System.Reflection.Assembly]::LoadFrom($path)
$t = $asm.GetType("ItemActionRepair")
$m = $t.GetMethod("ExecuteAction", [System.Reflection.BindingFlags]"Public,NonPublic,Instance")
Write-Output "Calls in ExecuteAction:"
$bytes = $m.GetMethodBody().GetILAsByteArray()
$module = $m.Module
for ($i = 0; $i -lt $bytes.Length - 4; $i++) {
    if ($bytes[$i] -in @(0x28, 0x6F, 0x7B, 0x7D, 0x7E, 0x80)) {
        $token = [System.BitConverter]::ToInt32($bytes, $i + 1)
        try {
            $member = $module.ResolveMember($token)
            if ($member.Name -like "*Repair*" -or $member.Name -like "*Damage*" -or $member.Name -like "*Effect*") {
                Write-Output "[$i] $($member.DeclaringType.Name).$($member.Name)"
            }
        } catch {}
    }
}
