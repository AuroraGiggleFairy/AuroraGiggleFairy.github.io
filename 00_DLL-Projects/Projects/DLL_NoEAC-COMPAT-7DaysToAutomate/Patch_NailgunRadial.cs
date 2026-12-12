using System;
using System.Reflection;
using GUI_2;
using HarmonyLib;
using RepairToolsPlus;
using UnityEngine;

namespace AGF.Compat.SevenDaysToAutomate
{
	// Runs after Repair Tools Plus fills the caps and after 7 Days to Automate adds Face / Block.
	// If either side is missing, the menu is rebuilt as the four caps plus those two upgrades.
	[HarmonyPatch]
	[HarmonyPriority(-200)]
	public static class Patch_NailgunRadial
	{
		const int CommandFace = 7101;
		const int CommandBlock = 7102;

		static readonly FieldInfo MenuItemsField = AccessTools.Field(typeof(XUiC_Radial), "menuItem");
		static readonly FieldInfo MenuStateField = AccessTools.Field(typeof(XUiC_Radial), "menuItemState");

		[HarmonyTargetMethod]
		static MethodBase TargetAttack()
		{
			return AccessTools.Method(typeof(ItemActionAttack), "SetupRadial", new[] { typeof(XUiC_Radial), typeof(EntityPlayerLocal) });
		}

		[HarmonyPostfix]
		static void Postfix(XUiC_Radial _xuiRadialWindow, EntityPlayerLocal _epl)
		{
			Ensure(_xuiRadialWindow, _epl);
		}

		[HarmonyPatch(typeof(ItemAction), "SetupRadial")]
		[HarmonyPriority(-200)]
		public static class OnBaseRadial
		{
			static void Postfix(XUiC_Radial _xuiRadialWindow, EntityPlayerLocal _epl)
			{
				Ensure(_xuiRadialWindow, _epl);
			}
		}

		static void Ensure(XUiC_Radial radial, EntityPlayerLocal player)
		{
			if (GameManager.IsDedicatedServer || radial == null || player == null)
			{
				return;
			}

			ItemClass item = player.inventory?.holdingItem;
			if (item == null || item.Name != "meleeToolRepairT3Nailgun")
			{
				return;
			}

			if (HasCommand(radial, RepairToolsRadialManager.CommandCapWood)
				&& HasCommand(radial, RepairToolsRadialManager.CommandCapCobble)
				&& HasCommand(radial, RepairToolsRadialManager.CommandCapConcrete)
				&& HasCommand(radial, RepairToolsRadialManager.CommandCapSteel)
				&& HasCommand(radial, CommandFace)
				&& HasCommand(radial, CommandBlock))
			{
				return;
			}

			bool face = ShapeBulkService.ClientScope != ShapeBulkService.UpgradeScope.Block;
			radial.ResetRadialEntries();
			AddCaps(radial);
			AddShapes(radial, face);
			int selected = face ? CommandFace : CommandBlock;
			radial.SetCommonData(
				UIUtils.GetButtonIconForAction(player.playerInput.Reload),
				OnCommand,
				new XUiC_Radial.RadialContextHoldingSlotIndex(player.inventory.holdingItemIdx),
				selected,
				false,
				XUiC_Radial.RadialValidSameHoldingSlotIndex);
		}

		static void AddCaps(XUiC_Radial radial)
		{
			radial.CreateRadialEntry(
				RepairToolsRadialManager.CommandCapWood,
				"resourceWood",
				Color.white,
				"ItemIconAtlas",
				"",
				RepairHudStatus.CapLabel(UpgradeCapTier.Wood),
				RepairToolsSettings.CurrentCap == UpgradeCapTier.Wood);
			radial.CreateRadialEntry(
				RepairToolsRadialManager.CommandCapCobble,
				"resourceCobblestones",
				Color.white,
				"ItemIconAtlas",
				"",
				RepairHudStatus.CapLabel(UpgradeCapTier.Cobblestone),
				RepairToolsSettings.CurrentCap == UpgradeCapTier.Cobblestone);
			radial.CreateRadialEntry(
				RepairToolsRadialManager.CommandCapConcrete,
				"resourceConcreteMix",
				Color.white,
				"ItemIconAtlas",
				"",
				RepairHudStatus.CapLabel(UpgradeCapTier.Concrete),
				RepairToolsSettings.CurrentCap == UpgradeCapTier.Concrete);
			radial.CreateRadialEntry(
				RepairToolsRadialManager.CommandCapSteel,
				"resourceForgedSteel",
				Color.white,
				"ItemIconAtlas",
				"",
				RepairHudStatus.CapLabel(UpgradeCapTier.Steel),
				RepairToolsSettings.CurrentCap == UpgradeCapTier.Steel);
		}

		static void AddShapes(XUiC_Radial radial, bool face)
		{
			radial.CreateRadialEntry(CommandFace, "ui_game_symbol_paint_bucket", "UIAtlas", "", Loc("shapeBulkModeFace", "Face Upgrade"), face);
			radial.CreateRadialEntry(CommandBlock, "ui_game_symbol_brick", "UIAtlas", "", Loc("shapeBulkModeBlock", "Block Upgrade"), !face);
		}

		static void OnCommand(XUiC_Radial radial, int index, XUiC_Radial.RadialContextAbs context)
		{
			if (index == CommandFace || index == CommandBlock)
			{
				ShapeBulkService.UpgradeScope scope = index == CommandBlock
					? ShapeBulkService.UpgradeScope.Block
					: ShapeBulkService.UpgradeScope.Face;
				ShapeBulkService.SetClientScope(scope);
				EntityPlayerLocal player = radial?.xui?.playerUI?.entityPlayer;
				if (player != null)
				{
					string mode = scope == ShapeBulkService.UpgradeScope.Block
						? Loc("shapeBulkModeBlock", "Block Upgrade")
						: Loc("shapeBulkModeFace", "Face Upgrade");
					GameManager.ShowTooltip(player, string.Format(Loc("shapeBulkModeSet", "Mass upgrade: {0}"), mode));
				}
				return;
			}

			RepairToolsRadialManager.HandleRadialCommand(radial, index, context);
		}

		static bool HasCommand(XUiC_Radial radial, int command)
		{
			XUiC_RadialEntry[] items = MenuItemsField?.GetValue(radial) as XUiC_RadialEntry[];
			bool[] state = MenuStateField?.GetValue(radial) as bool[];
			if (items == null || state == null)
			{
				return false;
			}

			int count = Math.Min(items.Length, state.Length);
			for (int i = 0; i < count; i++)
			{
				if (state[i] && items[i] != null && items[i].CommandIndex == command)
				{
					return true;
				}
			}

			return false;
		}

		static string Loc(string key, string english)
		{
			string text = Localization.Get(key);
			if (string.IsNullOrEmpty(text) || text == key)
			{
				return english;
			}

			return text;
		}
	}
}
