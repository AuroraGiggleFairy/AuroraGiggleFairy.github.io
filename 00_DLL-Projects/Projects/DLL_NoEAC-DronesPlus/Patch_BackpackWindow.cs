using HarmonyLib;

// Drones Plus backpack window: adds the drone button and its bindings to the backpack.
namespace DronesPlus
{
	// Backpack window patches for the Drones Plus button.
	[HarmonyPatch]
	public static class Patch_BackpackWindow
	{
		// Hooks up the drone button when the backpack window is built.
		[HarmonyPatch(typeof(XUiC_BackpackWindow), nameof(XUiC_BackpackWindow.Init))]
		[HarmonyPostfix]
		public static void Postfix_Init(XUiC_BackpackWindow __instance)
		{
			XUiController btn = __instance.GetChildById("btnAGFDroneDialog");
			if (btn == null)
			{
				return;
			}

			btn.OnPress += (sender, mouseButton) =>
			{
				DroneDock.OpenOwnedDroneDialog(__instance.xui?.playerUI?.entityPlayer);
			};
		}

		// Refreshes the drone button when the backpack opens, so it matches the current drone.
		[HarmonyPatch(typeof(XUiC_BackpackWindow), nameof(XUiC_BackpackWindow.OnOpen))]
		[HarmonyPostfix]
		public static void Postfix_OnOpen(XUiC_BackpackWindow __instance)
		{
			__instance.RefreshBindingsSelfAndChildren();
		}

		// Answers the backpack window's drone bindings, so the button shows the right state.
		[HarmonyPatch(typeof(XUiC_BackpackWindow), "GetBindingValueInternal")]
		[HarmonyPrefix]
		public static bool Prefix_BackpackBinding(XUiC_BackpackWindow __instance, ref bool __result, ref string value, string bindingName)
		{
			return TryBindDroneOwned(__instance, ref __result, ref value, bindingName);
		}

		// Answers drone bindings on any window controller, so child elements can use them too.
		[HarmonyPatch(typeof(XUiController), "GetBindingValueInternal")]
		[HarmonyPrefix]
		public static bool Prefix_GetBindingValueInternal(XUiController __instance, ref bool __result, ref string _value, string _bindingName)
		{
			return TryBindDroneOwned(__instance, ref __result, ref _value, _bindingName);
		}

		static bool TryBindDroneOwned(XUiController controller, ref bool result, ref string value, string bindingName)
		{
			if (bindingName != "agfdroneowned"
				&& bindingName != "agfdronetooltip"
				&& bindingName != "agfdronecolor"
				&& bindingName != "agfdronehover")
			{
				return true;
			}

			EntityPlayerLocal player = controller.xui?.playerUI?.entityPlayer;
			if (bindingName == "agfdroneowned")
			{
				value = DroneDock.HasOwnedDrone(player) ? "true" : "false";
				result = true;
				return false;
			}

			if (bindingName == "agfdronetooltip")
			{
				string key = DroneDock.ShowsMapLocation(player) ? "xuiAGFDroneMapTooltip" : "xuiAGFDroneDialogTooltip";
				value = Localization.Get(key);
				result = true;
				return false;
			}

			bool showMap = DroneDock.ShowsMapLocation(player);
			if (bindingName == "agfdronehover")
			{
				value = showMap ? "255,230,130" : "140,255,160";
			}
			else
			{
				value = showMap ? "230,190,40" : "0,190,70";
			}

			result = true;
			return false;
		}
	}
}
