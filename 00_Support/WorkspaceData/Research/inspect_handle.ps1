$path = "C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die\7DaysToDie_Data\Managed\Assembly-CSharp.dll"
$asm = [System.Reflection.Assembly]::LoadFrom($path)
$t = $asm.GetType("XUiC_Radial")
$m = $t.GetMethod("handleActivatableItemCommand", [System.Reflection.BindingFlags]"Public,NonPublic,Instance")
Write-Output ("Found: " + ($m -ne $null))
Write-Output ("DeclaringType: " + $m.DeclaringType.FullName)
Write-Output ("IsAbstract: " + $m.IsAbstract)
Write-Output ("Attributes: " + $m.Attributes)
try {
    $body = $m.GetMethodBody()
    Write-Output ("Body null: " + ($body -eq $null))
    if ($body) {
        $il = $body.GetILAsByteArray()
        $module = $m.Module
        Write-Output ("IL " + $il.Length)
        for ($i = 0; $i -lt $il.Length - 4; $i++) {
            if ($il[$i] -eq 0x72) {
                $token = [System.BitConverter]::ToInt32($il, $i + 1)
                try { Write-Output ("ldstr " + $module.ResolveString($token)) } catch {}
                $i += 4
            } elseif ($il[$i] -in @(0x28, 0x6F, 0x7B, 0x7E)) {
                $token = [System.BitConverter]::ToInt32($il, $i + 1)
                try {
                    $member = $module.ResolveMember($token)
                    Write-Output ("call " + $member.DeclaringType.Name + "." + $member.Name)
                } catch {}
                $i += 4
            }
        }
    }
} catch {
    Write-Output $_.Exception.ToString()
}
