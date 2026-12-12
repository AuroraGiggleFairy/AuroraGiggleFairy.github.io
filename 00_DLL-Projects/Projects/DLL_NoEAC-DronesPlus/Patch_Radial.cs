using GUI_2;
using HarmonyLib;

// Drones Plus radial menu: adds the drone options to the radial menu.
namespace DronesPlus
{
	// Radial menu patches for Drones Plus.
	[HarmonyPatch]
	public static class Patch_Radial
	{
		// Adds the drone entries when the radial menu is built.
		[HarmonyPatch(typeof(XUiC_Radial), nameof(XUiC_Radial.SetupMenuData))]
		[HarmonyPostfix]
		public static void Postfix_SetupMenuData(XUiC_Radial __instance)
		{
			EntityPlayerLocal player = __instance.xui?.playerUI?.entityPlayer;
			if (!DroneDock.HasOwnedDrone(player))
			{
				return;
			}

			string labelKey = DroneDock.ShowsMapLocation(player) ? "xuiAGFDroneMapTooltip" : "xuiAGFDroneRadial";
			__instance.CreateRadialEntry(
				DroneDock.RadialCommandTalk,
				"ui_game_symbol_drone",
				"UIAtlas",
				"",
				Localization.Get(labelKey),
				false);
			__instance.SetCommonData(
				UIUtils.GetButtonIconForAction(__instance.xui.playerUI.playerInput.Inventory),
				__instance.handleMenuCommand);
		}

		// Runs the drone radial entries when picked, before vanilla tries to handle them.
		[HarmonyPatch(typeof(XUiC_Radial), "handleMenuCommand")]
		[HarmonyPrefix]
		public static bool Prefix_handleMenuCommand(XUiC_Radial _sender, int _commandIndex, XUiC_Radial.RadialContextAbs _context)
		{
			if (_commandIndex != DroneDock.RadialCommandTalk)
			{
				return true;
			}

			DroneDock.OpenOwnedDroneDialog(_sender.xui?.playerUI?.entityPlayer);
			return false;
		}
	}
}
