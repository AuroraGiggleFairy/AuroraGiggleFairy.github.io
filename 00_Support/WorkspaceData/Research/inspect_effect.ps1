$path = "C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die\7DaysToDie_Data\Managed\Assembly-CSharp.dll"
$asm = [System.Reflection.Assembly]::LoadFrom($path)
$t = $asm.GetType("ItemActionRepair")
foreach ($m in $t.GetMethods([System.Reflection.BindingFlags]"Public,NonPublic,Instance")) {
    try {
        $body = $m.GetMethodBody()
        if ($body) {
            $bytes = $body.GetILAsByteArray()
            $module = $m.Module
            for ($i = 0; $i -lt $bytes.Length - 4; $i++) {
                if ($bytes[$i] -in @(0x28, 0x6F, 0x7B, 0x7E)) {
                    $token = [System.BitConverter]::ToInt32($bytes, $i + 1)
                    try {
                        $member = $module.ResolveMember($token)
                        if ($member.Name -like "*EffectManager*" -or $member.Name -eq "GetValue") {
                            Write-Output "In $($m.Name): calls $($member.DeclaringType.Name).$($member.Name)"
                        }
                    } catch {}
                }
            }
        }
    } catch {}
}
