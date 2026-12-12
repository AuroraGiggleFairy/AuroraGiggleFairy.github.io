using HarmonyLib;

namespace EnhancedAGF.SortingCart
{
    [HarmonyPatch]
    public static class Patch_ContainerStandardControls
    {
        [HarmonyPatch(typeof(XUiC_ContainerStandardControls), nameof(XUiC_ContainerStandardControls.Init))]
        [HarmonyPostfix]
        public static void Postfix_Init(XUiC_ContainerStandardControls __instance)
        {
            XUiController btn = __instance.GetChildById("btnSortingCartSort");
            if (btn == null)
                return;

            SortingCartClient.RegisterControls(__instance);
            btn.OnPress += (s, m) =>
            {
                SortingCartClient.OnSortButtonPressed(__instance);
            };
        }
    }
}
