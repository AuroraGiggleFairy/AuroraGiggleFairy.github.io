using System;
using HarmonyLib;
using UnityEngine;

[HarmonyPatch(typeof(ItemActionAttack), "SetupRadial")]
[HarmonyPriority(0)]
public static class Patch_ItemActionAttack_SetupRadial_ShapeBulk
{
	public const int CommandFace = 7101;

	public const int CommandBlock = 7102;

	private static bool Prepare()
	{
		return AccessTools.Method(typeof(ItemActionAttack), "SetupRadial", new Type[2]
		{
			typeof(XUiC_Radial),
			typeof(EntityPlayerLocal)
		}, (Type[])null) != null;
	}

	private static void Postfix(ItemActionAttack __instance, XUiC_Radial _xuiRadialWindow, EntityPlayerLocal _epl)
	{
		if (GameManager.IsDedicatedServer || _xuiRadialWindow == null || _epl == null)
		{
			return;
		}
		ItemClass itemClass = _epl.inventory?.holdingItem;
		if (!PipeBulkService.IsBulkTool(itemClass) || itemClass.Actions == null || itemClass.Actions.Length == 0 || itemClass.Actions[0] != __instance || AlreadyAdded(_xuiRadialWindow))
		{
			return;
		}
		bool flag = ShapeBulkService.ClientScope == ShapeBulkService.UpgradeScope.Face;
		string selectionText = Loc("shapeBulkModeFace", "Face Upgrade");
		string selectionText2 = Loc("shapeBulkModeBlock", "Block Upgrade");
		_xuiRadialWindow.CreateRadialEntry(7101, "ui_game_symbol_paint_bucket", "UIAtlas", "", selectionText, flag);
		_xuiRadialWindow.CreateRadialEntry(7102, "ui_game_symbol_brick", "UIAtlas", "", selectionText2, !flag);
		XUiC_Radial.CommandHandlerDelegate previous = _xuiRadialWindow.commandHandler;
		XUiC_Radial.CommandHandlerDelegate commandHandlerFunc = delegate(XUiC_Radial radial, int index, XUiC_Radial.RadialContextAbs context)
		{
			if (index == 7101 || index == 7102)
			{
				ShapeBulkService.UpgradeScope upgradeScope = ((index == 7102) ? ShapeBulkService.UpgradeScope.Block : ShapeBulkService.UpgradeScope.Face);
				ShapeBulkService.SetClientScope(upgradeScope);
				EntityPlayerLocal entityPlayerLocal = radial?.xui?.playerUI?.entityPlayer;
				if (entityPlayerLocal != null)
				{
					string arg = Loc((upgradeScope == ShapeBulkService.UpgradeScope.Block) ? "shapeBulkModeBlock" : "shapeBulkModeFace", (upgradeScope == ShapeBulkService.UpgradeScope.Block) ? "Block Upgrade" : "Face Upgrade");
					GameManager.ShowTooltip(entityPlayerLocal, string.Format(Loc("shapeBulkModeSet", "Mass upgrade: {0}"), arg));
				}
			}
			else
			{
				previous?.Invoke(radial, index, context);
			}
		};
		if (!_xuiRadialWindow.isOpenRequested)
		{
			_xuiRadialWindow.Open();
		}
		_xuiRadialWindow.SetCommonData(_xuiRadialWindow.selectionControllerButton, commandHandlerFunc, _xuiRadialWindow.context, flag ? 7101 : 7102, _xuiRadialWindow.hasSpecialActionPriorToRadialVisibility, _xuiRadialWindow.validCheckDelegate);
	}

	private static string Loc(string key, string english)
	{
		string text = Localization.Get(key);
		if (string.IsNullOrEmpty(text) || text == key)
		{
			return english;
		}
		return text;
	}

	private static bool AlreadyAdded(XUiC_Radial radial)
	{
		if (radial?.menuItem == null || radial.menuItemState == null)
		{
			return false;
		}
		int num = Mathf.Min(radial.menuItem.Length, radial.menuItemState.Length);
		for (int i = 0; i < num; i++)
		{
			if (radial.menuItemState[i] && (radial.menuItem[i].CommandIndex == 7101 || radial.menuItem[i].CommandIndex == 7102))
			{
				return true;
			}
		}
		return false;
	}
}
