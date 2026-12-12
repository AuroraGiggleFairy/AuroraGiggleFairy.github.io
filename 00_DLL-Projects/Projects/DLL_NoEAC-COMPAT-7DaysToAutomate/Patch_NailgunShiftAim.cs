using HarmonyLib;
using RepairToolsPlus;
using UnityEngine;

namespace AGF.Compat.SevenDaysToAutomate
{
	// Repair Tools Plus moves a normal click to the best damaged block.
	// Shift-click is 7 Days to Automate's mass repair, so that click stays on the aimed block.
	[HarmonyPatch(typeof(Patch_ItemActionRepair_ExecuteAction), "Prefix")]
	public static class Patch_NailgunShiftAim
	{
		static void Postfix(ItemActionData _actionData, bool _bReleased, HitInfoDetails? __state)
		{
			if (_bReleased || __state == null || !__state.HasValue)
			{
				return;
			}

			if (!InputUtils.ShiftKeyPressed)
			{
				return;
			}

			EntityPlayerLocal player = _actionData?.invData?.holdingEntity as EntityPlayerLocal;
			if (player?.HitInfo == null || player.inventory?.holdingItem == null)
			{
				return;
			}

			if (player.inventory.holdingItem.Name != "meleeToolRepairT3Nailgun")
			{
				return;
			}

			player.HitInfo.hit.CopyFrom(__state.Value);
		}
	}
}
