// Drones Plus rename window: lets the player type a new name for their drone.
namespace DronesPlus
{
	public class XUiC_DroneRenameWindow : XUiController
	{
		public const string WindowGroupId = "agfDroneRename";

		static EntityDrone pendingDrone;

		XUiC_TextInput nameInput;

		public static void Open(EntityPlayerLocal player, EntityDrone drone)
		{
			if (player == null || drone == null)
			{
				return;
			}

			LocalPlayerUI ui = LocalPlayerUI.GetUIForPlayer(player);
			if (ui?.windowManager == null)
			{
				return;
			}

			pendingDrone = drone;
			ui.windowManager.CloseAllOpenModalWindows();
			ui.windowManager.Open(WindowGroupId, _bModal: true);
		}

		public override void Init()
		{
			base.Init();
			nameInput = GetChildById("txtDroneName") as XUiC_TextInput;
			if (nameInput != null)
			{
				nameInput.OnSubmitHandler += (_, __) => Submit();
			}

			XUiC_SimpleButton ok = GetChildById("btnOk") as XUiC_SimpleButton;
			if (ok != null)
			{
				ok.OnPressed += (_, __) => Submit();
			}

			XUiC_SimpleButton cancel = GetChildById("btnCancel") as XUiC_SimpleButton;
			if (cancel != null)
			{
				cancel.OnPressed += (_, __) => Close();
			}
		}

		public override void OnOpen()
		{
			base.OnOpen();
			if (nameInput == null)
			{
				return;
			}

			EntityDrone drone = pendingDrone ?? DroneDock.FindOwnedDrone(xui?.playerUI?.entityPlayer);
			nameInput.Text = drone != null ? drone.LocalizedEntityName : string.Empty;
		}

		void Submit()
		{
			EntityDrone drone = pendingDrone ?? DroneDock.FindOwnedDrone(xui?.playerUI?.entityPlayer);
			if (drone != null)
			{
				ApplyName(drone, nameInput?.Text);
			}

			Close();
		}

		void Close()
		{
			pendingDrone = null;
			xui?.playerUI?.windowManager?.Close(WindowGroupId);
		}

		public static void ApplyName(EntityDrone drone, string raw)
		{
			if (drone == null)
			{
				return;
			}

			string name = DroneItemName.Clean(raw);
			if (string.IsNullOrEmpty(name))
			{
				drone.SetEntityName(DroneItemName.GetClassName(drone));
			}
			else
			{
				drone.SetEntityName(name);
			}

			DroneItemName.WriteToItem(drone);
			drone.HandleNavObject();
			drone.SendSyncData(0);
		}
	}
}
