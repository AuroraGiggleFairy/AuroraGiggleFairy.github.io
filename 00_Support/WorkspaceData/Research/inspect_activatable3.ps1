$path = "C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die\7DaysToDie_Data\Managed\Assembly-CSharp.dll"
$asm = [System.Reflection.Assembly]::LoadFrom($path)
$t = $asm.GetType("XUiC_Radial")
foreach ($m in $t.GetMethods([System.Reflection.BindingFlags]"Public,NonPublic,Instance,DeclaredOnly")) {
    if ($m.Name -like "*Activatable*" -or $m.Name -like "*handleActivatable*") {
        Write-Output $m.Name
        try {
            $il = $m.GetMethodBody().GetILAsByteArray()
            $module = $m.Module
            Write-Output ("  IL " + $il.Length)
            for ($i = 0; $i -lt $il.Length - 4; $i++) {
                if ($il[$i] -eq 0x72) {
                    $token = [System.BitConverter]::ToInt32($il, $i + 1)
                    try { Write-Output ("  ldstr " + $module.ResolveString($token)) } catch {}
                    $i += 4
                }
            }
        } catch {
            Write-Output ("  body fail: " + $_.Exception.Message)
        }
    }
}
Write-Output "--- all methods ---"
$t.GetMethods([System.Reflection.BindingFlags]"Public,NonPublic,Instance,DeclaredOnly") | ForEach-Object { $_.Name }
