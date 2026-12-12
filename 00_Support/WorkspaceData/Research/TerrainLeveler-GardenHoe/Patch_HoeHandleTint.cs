using HarmonyLib;
using UnityEngine;

namespace TerrainLeveler
{
    /// <summary>
    /// Dyes tint Handle only. Blade (rust/metal) keeps the original albedo.
    /// </summary>
    [HarmonyPatch(typeof(UpdateLightOnAllMaterials), nameof(UpdateLightOnAllMaterials.SetTintColorForItem))]
    public static class Patch_HoeHandleTint
    {
        static void Prefix(UpdateLightOnAllMaterials __instance)
        {
            if (__instance == null)
                return;
            Transform blade = __instance.transform.Find("Pivot/Axis/MeshOffset/Blade");
            if (blade == null)
                return;
            __instance.AddRendererNameToIgnore("Blade");
        }
    }
}
