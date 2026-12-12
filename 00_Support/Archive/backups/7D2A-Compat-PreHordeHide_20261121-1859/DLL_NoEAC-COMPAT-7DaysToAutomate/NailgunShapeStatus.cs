using System.Reflection;
using HarmonyLib;

namespace AGF.Compat.SevenDaysToAutomate
{
	public static class NailgunShapeStatus
	{
		const string Nailgun = "meleeToolRepairT3Nailgun";

		const int ClusterTop = 87;
		const int RowPitch = 40;
		const int PickupGap = 6;

		static string lastSignature;
		static MethodInfo ammoCountMethod;

		public static void RefreshIfNeeded(EntityPlayerLocal player)
		{
			if (player == null)
			{
				return;
			}

			bool nailgun = IsNailgun(player);
			string held = player.inventory?.holdingItem == null ? "" : player.inventory.holdingItem.Name;
			string signature = held + "|" + (int)ShapeBulkService.ClientScope + "|" + (nailgun ? "1" : "0");
			XUiController window = player.playerUI?.xui?.GetWindow("HUDRightStatBars")?.Controller;
			if (window == null)
			{
				return;
			}

			if (signature != lastSignature)
			{
				lastSignature = signature;
				window.GetChildById("repairShapeAGF")?.RefreshBindingsSelfAndChildren();
				window.GetChildById("repairDepthAGF")?.RefreshBindingsSelfAndChildren();
				window.GetChildById("repairCapAGF")?.RefreshBindingsSelfAndChildren();
				window.GetChildById("repairViewAGF")?.RefreshBindingsSelfAndChildren();
			}

			int bottom = 127 + AmmoRows(player) * 54;
			int lift = nailgun ? RowPitch : 0;
			Place(window, "repairShapeAGF", bottom);
			Place(window, "repairDepthAGF", bottom + lift);
			Place(window, "repairCapAGF", bottom + RowPitch + lift);
			Place(window, "repairViewAGF", bottom + RowPitch * 2 + lift);
		}

		public static void LiftPickups(EntityPlayer player)
		{
			EntityPlayerLocal local = player as EntityPlayerLocal;
			if (local == null || !IsNailgun(local) || local.AttachedToEntity is EntityVehicle)
			{
				return;
			}

			XUiC_CollectedItemList list = LocalPlayerUI.GetUIForPlayer(local)?.xui?.CollectedItemList;
			if (list == null)
			{
				return;
			}

			list.SetYOffset(ClusterTop + PickupGap + AmmoRows(local) * 54 + 4 * RowPitch);
		}

		static void Place(XUiController window, string id, int y)
		{
			XUiView view = window.GetChildById(id)?.ViewComponent;
			if (view == null)
			{
				return;
			}

			view.Position = new Vector2i(-181, y);
		}

		static int AmmoRows(EntityPlayer player)
		{
			if (ammoCountMethod == null)
			{
				ammoCountMethod = AccessTools.Method(AccessTools.TypeByName("HeldItemClusterUtil"), "AmmoTypeCount");
			}

			if (ammoCountMethod == null)
			{
				return 0;
			}

			int count = (int)ammoCountMethod.Invoke(null, new object[] { player });
			if (count <= 0)
			{
				return 0;
			}

			int rows = (count + 2) / 3;
			return rows > 3 ? 3 : rows;
		}

		static bool IsNailgun(EntityPlayer player)
		{
			return player?.inventory?.holdingItem != null && player.inventory.holdingItem.Name == Nailgun;
		}

		public static bool Try(EntityPlayerLocal player, string bindingName, out string value)
		{
			value = null;
			bool text = string.Equals(bindingName, "repairShapeText", System.StringComparison.OrdinalIgnoreCase);
			bool icon = string.Equals(bindingName, "repairShapeIcon", System.StringComparison.OrdinalIgnoreCase);
			bool visible = string.Equals(bindingName, "repairShapeVisible", System.StringComparison.OrdinalIgnoreCase);
			if (!text && !icon && !visible)
			{
				return false;
			}

			bool nailgun = IsNailgun(player);
			if (visible)
			{
				value = nailgun ? "true" : "false";
				return true;
			}

			if (!nailgun)
			{
				value = icon ? "ui_game_symbol_paint_bucket" : "";
				return true;
			}

			bool block = ShapeBulkService.ClientScope == ShapeBulkService.UpgradeScope.Block;
			if (icon)
			{
				value = block ? "ui_game_symbol_brick" : "ui_game_symbol_paint_bucket";
			}
			else
			{
				value = block
					? Loc("shapeBulkModeBlock", "Block Upgrade")
					: Loc("shapeBulkModeFace", "Face Upgrade");
			}

			return true;
		}

		static string Loc(string key, string fallback)
		{
			string text = Localization.Get(key);
			if (string.IsNullOrEmpty(text) || text == key)
			{
				return fallback;
			}

			return text;
		}
	}

	[HarmonyPatch(typeof(RepairToolsPlus.RepairHudStatus), nameof(RepairToolsPlus.RepairHudStatus.RefreshIfNeeded))]
	public static class Patch_NailgunShapeRefresh
	{
		static void Postfix(EntityPlayerLocal player)
		{
			NailgunShapeStatus.RefreshIfNeeded(player);
		}
	}

	[HarmonyPatch]
	public static class Patch_NailgunPickupOffset
	{
		static MethodBase TargetMethod()
		{
			return AccessTools.Method(AccessTools.TypeByName("HeldItemPickupOffset"), "Apply");
		}

		static void Postfix(EntityPlayer player)
		{
			NailgunShapeStatus.LiftPickups(player);
		}
	}

	[HarmonyPatch(typeof(XUiC_HUDStatBar), "GetBindingValueInternal")]
	public static class Patch_NailgunShapeHud
	{
		static bool Prefix(XUiC_HUDStatBar __instance, ref string _value, string _bindingName, ref bool __result)
		{
			EntityPlayerLocal player = __instance?.localPlayer ?? __instance?.xui?.playerUI?.entityPlayer;
			if (!NailgunShapeStatus.Try(player, _bindingName, out string hudValue))
			{
				return true;
			}

			_value = hudValue;
			__result = true;
			return false;
		}
	}

	[HarmonyPatch(typeof(XUiController), "GetBindingValueInternal")]
	public static class Patch_NailgunShapeController
	{
		static bool Prefix(XUiController __instance, ref string _value, string _bindingName, ref bool __result)
		{
			EntityPlayerLocal player = (__instance as XUiC_HUDStatBar)?.localPlayer ?? __instance?.xui?.playerUI?.entityPlayer;
			if (!NailgunShapeStatus.Try(player, _bindingName, out string hudValue))
			{
				return true;
			}

			_value = hudValue;
			__result = true;
			return false;
		}
	}
}
