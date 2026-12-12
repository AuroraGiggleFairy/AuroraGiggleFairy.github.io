using System.Collections.Generic;
using System.Reflection;
using GUI_2;
using HarmonyLib;
using UnityEngine;

// Repair Tools Plus radial menu: damage vision and upgrade cap options.
namespace RepairToolsPlus
{
    public static class RepairToolsRadialManager
    {
        public const int CommandCapWood = 0;
        public const int CommandCapCobble = 1;
        public const int CommandCapConcrete = 2;
        public const int CommandCapSteel = 3;
        public const int CommandDamageVision = 100;

        public static bool IsHoldingRepairTool(EntityPlayerLocal player)
        {
            if (player?.inventory?.holdingItem == null) return false;
            ItemClass item = player.inventory.holdingItem;
            if (item.Actions == null) return false;

            for (int i = 0; i < item.Actions.Length; i++)
            {
                if (item.Actions[i] is ItemActionRepair) return true;
            }
            return false;
        }

        public static bool LocalPlayerHoldingRepairTool()
        {
            EntityPlayerLocal player = GameManager.Instance?.World?.GetPrimaryPlayer();
            return player != null && IsHoldingRepairTool(player);
        }

        public static bool TrySetupCapRadial(XUiC_Radial radial, EntityPlayerLocal player)
        {
            player = player ?? GameManager.Instance?.World?.GetPrimaryPlayer();
            if (radial == null || player == null || !IsHoldingRepairTool(player)) return false;
            // Shovels Plus builds one merged wheel for a tool that is both a leveler and a repair tool.
            if (RepairToolsApi.ShovelsPlusOwnsRadial(player.inventory.holdingItem)) return false;
            SetupRadial(radial, player);
            return true;
        }

        public static string GetDamageVisionDisplayName()
        {
            return RepairHudStatus.ViewLabel();
        }

        public static void ToggleDamageVision(EntityPlayerLocal player)
        {
            if (player == null) return;
            RepairToolsSettings.IsDamageVisionActive = !RepairToolsSettings.IsDamageVisionActive;
            player.PlayOneShot("ui_tab");
            GameManager.ShowTooltip(player, GetDamageVisionDisplayName());
        }

        static readonly MethodInfo VanillaActivatableCommand = AccessTools.Method(typeof(XUiC_Radial), "handleActivatableItemCommand");

        public static void SetupActivatableRadial(XUiC_Radial radial, EntityPlayerLocal player)
        {
            if (radial == null || player == null) return;

            radial.ResetRadialEntries();

            bool on = RepairToolsSettings.IsDamageVisionActive;
            radial.CreateRadialEntry(
                CommandDamageVision,
                "ui_game_symbol_search",
                Color.white,
                "UIAtlas",
                "",
                GetDamageVisionDisplayName(),
                on
            );

            List<ItemValue> pool = new List<ItemValue>();
            player.CollectActivatableItems(pool);
            for (int i = 0; i < pool.Count; i++)
            {
                ItemValue item = pool[i];
                if (item?.ItemClass == null) continue;
                radial.CreateRadialEntry(
                    i,
                    item.ItemClass.GetIconName(),
                    item.Activated ? "ItemIconAtlas" : "ItemIconAtlasGreyscale",
                    "",
                    item.ItemClass.GetLocalizedItemName(),
                    false
                );
            }

            // A tap runs the special action, which is Damage View only.
            // Holding F shows this radial, and a picked wedge is the only way another F item turns on.
            radial.SetCommonData(
                UIUtils.GetButtonIconForAction(player.playerInput.Activate),
                HandleActivatableWithVision,
                new XUiC_Radial.RadialContextHoldingSlotIndex(player.inventory.holdingItemIdx),
                -1,
                _hasSpecialActionPriorToRadialVisibility: true,
                null
            );
        }

        public static void HandleActivatableWithVision(XUiC_Radial sender, int commandIndex, XUiC_Radial.RadialContextAbs context)
        {
            EntityPlayerLocal player = sender?.xui?.playerUI?.entityPlayer;
            if (commandIndex < 0 || commandIndex == CommandDamageVision)
            {
                if (player != null && IsHoldingRepairTool(player))
                {
                    ToggleDamageVision(player);
                }
                return;
            }

            if (player == null) return;
            List<ItemValue> pool = new List<ItemValue>();
            player.CollectActivatableItems(pool);
            if (commandIndex >= pool.Count || pool[commandIndex]?.ItemClass == null) return;

            VanillaActivatableCommand?.Invoke(sender, new object[] { sender, commandIndex, context });
        }

        public static void SetupRadial(XUiC_Radial radial, EntityPlayerLocal player)
        {
            if (radial == null || player == null) return;

            radial.ResetRadialEntries();

            // The material icon stays its own color. The radial highlight marks the current cap.
            radial.CreateRadialEntry(
                CommandCapWood,
                "resourceWood",
                Color.white,
                "ItemIconAtlas",
                "",
                RepairHudStatus.CapLabel(UpgradeCapTier.Wood),
                RepairToolsSettings.CurrentCap == UpgradeCapTier.Wood
            );

            radial.CreateRadialEntry(
                CommandCapCobble,
                "resourceCobblestones",
                Color.white,
                "ItemIconAtlas",
                "",
                RepairHudStatus.CapLabel(UpgradeCapTier.Cobblestone),
                RepairToolsSettings.CurrentCap == UpgradeCapTier.Cobblestone
            );

            radial.CreateRadialEntry(
                CommandCapConcrete,
                "resourceConcreteMix",
                Color.white,
                "ItemIconAtlas",
                "",
                RepairHudStatus.CapLabel(UpgradeCapTier.Concrete),
                RepairToolsSettings.CurrentCap == UpgradeCapTier.Concrete
            );

            radial.CreateRadialEntry(
                CommandCapSteel,
                "resourceForgedSteel",
                Color.white,
                "ItemIconAtlas",
                "",
                RepairHudStatus.CapLabel(UpgradeCapTier.Steel),
                RepairToolsSettings.CurrentCap == UpgradeCapTier.Steel
            );

            int preSelectedIndex = (int)RepairToolsSettings.CurrentCap - 1;

            radial.SetCommonData(
                UIUtils.GetButtonIconForAction(player.playerInput.Reload),
                HandleRadialCommand,
                new XUiC_Radial.RadialContextHoldingSlotIndex(player.inventory.holdingItemIdx),
                preSelectedIndex,
                _hasSpecialActionPriorToRadialVisibility: false,
                XUiC_Radial.RadialValidSameHoldingSlotIndex
            );
        }

        public static void HandleRadialCommand(XUiC_Radial sender, int commandIndex, XUiC_Radial.RadialContextAbs context)
        {
            EntityPlayerLocal player = sender?.xui?.playerUI?.entityPlayer;
            if (player == null) return;

            switch (commandIndex)
            {
                case CommandCapWood:
                    RepairToolsSettings.CurrentCap = UpgradeCapTier.Wood;
                    break;
                case CommandCapCobble:
                    RepairToolsSettings.CurrentCap = UpgradeCapTier.Cobblestone;
                    break;
                case CommandCapConcrete:
                    RepairToolsSettings.CurrentCap = UpgradeCapTier.Concrete;
                    break;
                case CommandCapSteel:
                    RepairToolsSettings.CurrentCap = UpgradeCapTier.Steel;
                    break;
                case -1:
                    // Quick tap reload on tools with ranged component (Nailgun)
                    if (player.inventory.holdingItem.Actions != null &&
                        player.inventory.holdingItem.Actions.Length > 0 &&
                        player.inventory.holdingItem.Actions[0] is ItemActionRanged rangedAction)
                    {
                        rangedAction.ExecuteAction(player.inventory.holdingItemData.actionData[0], false);
                    }
                    break;
            }
        }
    }
}
