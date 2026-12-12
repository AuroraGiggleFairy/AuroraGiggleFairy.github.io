using UnityEngine;

// Drones Plus drone talk: opens the owned drone dialog and shows the drone on the map.
namespace DronesPlus
{
	public static partial class DroneDock
	{
		public const int RadialCommandTalk = 20;

		public static void OpenOwnedDroneDialog(EntityPlayerLocal player)
		{
			if (player == null)
			{
				return;
			}

			OwnedEntityData deployed = FindSingleDeployed(player);
			if (deployed == null)
			{
				return;
			}

			EntityDrone drone = GameManager.Instance?.World?.GetEntity(deployed.Id) as EntityDrone;
			if (drone == null)
			{
				if (deployed.hasLastKnownPosition)
				{
					OpenMapAt(player, deployed.LastKnownPosition);
				}

				return;
			}

			if (drone.OrderState == EntityDrone.Orders.Stay && !IsDocked(player))
			{
				OpenDroneOnMap(player, drone);
				return;
			}

			LocalPlayerUI ui = LocalPlayerUI.GetUIForPlayer(player);
			if (ui?.xui == null)
			{
				return;
			}

			ui.xui.Dialog.Respondent = drone;
			ui.windowManager.CloseAllOpenModalWindows();
			XUiC_DialogWindowGroup.Open(ui.xui, drone.StopUIInteraction);
			drone.playVO("drone_greeting");
		}

		static void OpenDroneOnMap(EntityPlayerLocal player, EntityDrone drone)
		{
			if (drone == null)
			{
				return;
			}

			OpenMapAt(player, drone.GetPosition());
		}

		static void OpenMapAt(EntityPlayerLocal player, Vector3 worldPos)
		{
			LocalPlayerUI ui = LocalPlayerUI.GetUIForPlayer(player);
			if (ui?.xui == null)
			{
				return;
			}

			ui.windowManager.CloseAllOpenModalWindows();
			XUiC_WindowSelector.OpenSelectorAndWindow(player, "map");
			if (ui.xui.GetWindow("mapArea")?.Controller is XUiC_MapArea mapArea)
			{
				mapArea.PositionMapAt(worldPos);
			}
		}
	}
}
