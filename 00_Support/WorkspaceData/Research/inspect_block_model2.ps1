$path = "C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die\7DaysToDie_Data\Managed\Assembly-CSharp.dll"
$asm = [System.Reflection.Assembly]::LoadFrom($path)
$t = $asm.GetType("BlockShapeModelEntity")
$methods = $t.GetMethods([System.Reflection.BindingFlags]"Public,NonPublic,Instance,Static")
foreach ($m in $methods) {
    if ($m.Name -in @("Init", "getPrefab", "CloneModel", "PoolLoadCallback")) {
        Write-Output "--- $($m.Name) ---"
        Write-Output "Return: $($m.ReturnType.FullName)"
        $body = $m.GetMethodBody()
        if ($body) {
            Write-Output "IL byte count: $($body.GetILAsByteArray().Length)"
        }
    }
}
