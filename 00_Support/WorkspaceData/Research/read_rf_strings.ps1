$path = "C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die\7DaysToDie_Data\Managed\Assembly-CSharp.dll"
$asm = [System.Reflection.Assembly]::LoadFrom($path)
$t = $asm.GetType("ItemActionRepair")
$m = $t.GetMethod("ReadFrom", [System.Reflection.BindingFlags]"Public,NonPublic,Instance")
$bytes = $m.GetMethodBody().GetILAsByteArray()
$module = $m.Module
for ($i = 0; $i -lt $bytes.Length - 4; $i++) {
    if ($bytes[$i] -eq 0x72) { # ldstr
        $token = [System.BitConverter]::ToInt32($bytes, $i + 1)
        try {
            $str = $module.ResolveString($token)
            Write-Output "ldstr: $str"
        } catch {}
    }
}
