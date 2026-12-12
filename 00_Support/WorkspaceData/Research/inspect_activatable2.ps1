$path = "C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die\7DaysToDie_Data\Managed\Assembly-CSharp.dll"
$asm = [System.Reflection.Assembly]::LoadFrom($path)
$t = $asm.GetType("XUiC_Radial")
$m = $t.GetMethod("SetActivatableItemData", [System.Reflection.BindingFlags]"Public,NonPublic,Instance")
$il = $m.GetMethodBody().GetILAsByteArray()
$module = $m.Module
Write-Output ("IL length: " + $il.Length)
Write-Output "ldstr / members:"
for ($i = 0; $i -lt $il.Length - 4; $i++) {
    $op = $il[$i]
    if ($op -eq 0x72) {
        $token = [System.BitConverter]::ToInt32($il, $i + 1)
        try { Write-Output ("[$i] ldstr $($module.ResolveString($token))") } catch {}
        $i += 4
        continue
    }
    if ($op -in @(0x28, 0x6F, 0x7B, 0x7E, 0x7D, 0x80, 0x6F)) {
        $token = [System.BitConverter]::ToInt32($il, $i + 1)
        try {
            $member = $module.ResolveMember($token)
            Write-Output ("[$i] $($member.DeclaringType.Name).$($member.Name)")
        } catch {}
        $i += 4
    }
}
