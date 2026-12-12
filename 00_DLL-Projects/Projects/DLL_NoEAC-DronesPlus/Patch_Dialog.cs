using System.Reflection;
using HarmonyLib;

// Drones Plus dialogs: adds drone options to trader and drone dialogs.
namespace DronesPlus
{
	// Dialog patches for Drones Plus.
	[HarmonyPatch]
	public static class Patch_Dialog
	{
		static readonly MethodInfo Pickup = AccessTools.Method(typeof(EntityDrone), "pickup");

		// Runs the Drones Plus dialog actions after vanilla, such as renaming or finding the drone.
		[HarmonyPatch(typeof(DialogActionTrader), nameof(DialogActionTrader.PerformAction))]
		[HarmonyPostfix]
		public static void Postfix_PerformAction(DialogActionTrader __instance, EntityPlayer player)
		{
			if (player == null || string.IsNullOrEmpty(__instance.ID))
			{
				return;
			}

			EntityDrone drone = null;
			if (player is EntityPlayerLocal local)
			{
				drone = LocalPlayerUI.GetUIForPlayer(local)?.xui?.Dialog?.Respondent as EntityDrone;
			}

			if (__instance.ID.EqualsCaseInsensitive("drone_command_dock"))
			{
				DroneDock.Dock(player, drone);
			}
			else if (__instance.ID.EqualsCaseInsensitive("drone_command_undock"))
			{
				DroneDock.Undock(player);
			}
			else if (__instance.ID.EqualsCaseInsensitive("drone_silent_on") || __instance.ID.EqualsCaseInsensitive("drone_silent_off"))
			{
				drone = drone ?? DroneDock.FindOwnedDrone(player);
				drone?.ToggleQuietMode();
			}
			else if (__instance.ID.EqualsCaseInsensitive("drone_command_rename") && player is EntityPlayerLocal localPlayer)
			{
				drone = drone ?? DroneDock.FindOwnedDrone(player);
				XUiC_DroneRenameWindow.Open(localPlayer, drone);
			}
			else if (__instance.ID.EqualsCaseInsensitive("drone_command_take") && player is EntityPlayerLocal takePlayer)
			{
				drone = drone ?? DroneDock.FindOwnedDrone(player);
				if (drone != null)
				{
					Pickup?.Invoke(drone, new object[] { takePlayer });
				}
			}
		}

		// Checks the Drones Plus dialog requirements, so drone options only show when they make sense.
		[HarmonyPatch(typeof(DialogRequirementDroneState), nameof(DialogRequirementDroneState.CheckRequirement))]
		[HarmonyPrefix]
		public static bool Prefix_CheckRequirement(DialogRequirementDroneState __instance, EntityPlayer player, EntityNPC talkingTo, ref bool __result)
		{
			string value = __instance.Value;
			if (string.IsNullOrEmpty(value))
			{
				return true;
			}

			if (value.EqualsCaseInsensitive("Docked"))
			{
				__result = player != null && DroneDock.IsDocked(player);
				return false;
			}

			if (value.EqualsCaseInsensitive("NotDocked"))
			{
				__result = player == null || !DroneDock.IsDocked(player);
				return false;
			}

			if (talkingTo is EntityDrone drone)
			{
				if (value.EqualsCaseInsensitive("QuietOn"))
				{
					__result = drone.isQuietMode;
					return false;
				}

				if (value.EqualsCaseInsensitive("QuietOff"))
				{
					__result = !drone.isQuietMode;
					return false;
				}

				if (value.EqualsCaseInsensitive("CanTake"))
				{
					__result = !drone.IsDead() && player != null && drone.belongsToPlayerId(player.entityId);
					return false;
				}
			}

			return true;
		}
	}
}