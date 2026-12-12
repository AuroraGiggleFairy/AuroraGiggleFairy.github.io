$path = "C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die\7DaysToDie_Data\Managed\Assembly-CSharp.dll"
$asm = [System.Reflection.Assembly]::LoadFrom($path)
$t = $asm.GetType("XUiC_Radial")
$methods = @("SetActivatableItemData", "handleActivatableItemCommand")
foreach ($name in $methods) {
    $m = $t.GetMethod($name, [System.Reflection.BindingFlags]"Public,NonPublic,Instance")
    Write-Output "=== $name ==="
    if (-not $m) { Write-Output "NOT FOUND"; continue }
    $bytes = $m.GetMethodBody().GetILAsByteArray()
    $module = $m.Module
    for ($i = 0; $i -lt $bytes.Length - 4; $i++) {
        if ($bytes[$i] -eq 0x72) {
            $token = [System.BitConverter]::ToInt32($bytes, $i + 1)
            try { Write-Output ("ldstr: " + $module.ResolveString($token)) } catch {}
        }
        if ($bytes[$i] -in @(0x28, 0x6F, 0x7B, 0x7E, 0x7D)) {
            $token = [System.BitConverter]::ToInt32($bytes, $i + 1)
            try {
                $member = $module.ResolveMember($token)
                if ($member.Name -match "CreateRadial|SetCommon|Collect|Activated|Command|Toggle|Camera|Drop|Flash") {
                    Write-Output ("[$i] $($member.DeclaringType.Name).$($member.Name)")
                }
            } catch {}
        }
    }
}
