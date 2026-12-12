$unityEngine = "C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die\7DaysToDie_Data\Managed\UnityEngine.AssetBundleModule.dll"
[System.Reflection.Assembly]::LoadFrom($unityEngine) | Out-Null
$core = "C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die\7DaysToDie_Data\Managed\UnityEngine.CoreModule.dll"
[System.Reflection.Assembly]::LoadFrom($core) | Out-Null

$bundlePath = "C:\GitHub\7D2D-Mods\01_Draft\AGF-V3-BOTH-TerrainBlocks-v0.0.1\Resources\Atlas_001.unity3d"
$abType = [System.Type]::GetType("UnityEngine.AssetBundle, UnityEngine.AssetBundleModule")
$loadMethod = $abType.GetMethod("LoadFromFile", [System.Type[]]@([string]))
$bundle = $loadMethod.Invoke($null, @($bundlePath))

if ($bundle -ne $null) {
    Write-Output "Successfully loaded AssetBundle!"
    $getAllAssetNames = $abType.GetMethod("GetAllAssetNames")
    $names = $getAllAssetNames.Invoke($bundle, $null)
    foreach ($n in $names) {
        Write-Output "  Asset: $n"
    }
    $unloadMethod = $abType.GetMethod("Unload", @([bool]))
    $unloadMethod.Invoke($bundle, @($true))
} else {
    Write-Output "Failed to load AssetBundle."
}
