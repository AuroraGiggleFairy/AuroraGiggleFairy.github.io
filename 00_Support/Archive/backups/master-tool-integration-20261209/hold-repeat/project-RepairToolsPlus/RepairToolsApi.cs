using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

// Repair Tools Plus public API: lets another AGF mod show the repair options on its own wheel.
// Shovels Plus uses it by reflection for the Master Tool, so each mod still works alone.
namespace RepairToolsPlus
{
    public static class RepairToolsApi
    {
        // Commands relative to the commandBase passed to AddMergedEntries.
        public const int MergedCommandCapWood = 0;
        public const int MergedCommandCapCobble = 1;
        public const int MergedCommandCapConcrete = 2;
        public const int MergedCommandCapSteel = 3;
        public const int MergedCommandDamageView = 4;
        public const int MergedCommandCount = 5;

        const string ShovelsPlusModName = "AGF-ShovelsPlus";
        const string ShovelsPlusLevelerType = "ShovelsPlus.AGFLevelerAction";

        static bool shovelsResolved;
        static Func<ItemClass, bool> shovelsIsLeveler;

        public static bool IsRepairTool(ItemClass item)
        {
            if (item?.Actions == null) return false;
            for (int i = 0; i < item.Actions.Length; i++)
            {
                if (item.Actions[i] is ItemActionRepair) return true;
            }
            return false;
        }

        // Adds the four upgrade caps and the Damage View toggle to another mod's wheel.
        public static void AddMergedEntries(XUiC_Radial radial, int commandBase)
        {
            if (radial == null) return;
            AddCap(radial, commandBase + MergedCommandCapWood, "resourceWood", UpgradeCapTier.Wood);
            AddCap(radial, commandBase + MergedCommandCapCobble, "resourceCobblestones", UpgradeCapTier.Cobblestone);
            AddCap(radial, commandBase + MergedCommandCapConcrete, "resourceConcreteMix", UpgradeCapTier.Concrete);
            AddCap(radial, commandBase + MergedCommandCapSteel, "resourceForgedSteel", UpgradeCapTier.Steel);
            radial.CreateRadialEntry(
                commandBase + MergedCommandDamageView,
                "ui_game_symbol_search",
                Color.white,
                "UIAtlas",
                "",
                RepairHudStatus.ViewLabel(),
                RepairToolsSettings.IsDamageVisionActive
            );
        }

        static void AddCap(XUiC_Radial radial, int command, string icon, UpgradeCapTier cap)
        {
            radial.CreateRadialEntry(command, icon, Color.white, "ItemIconAtlas", "", RepairHudStatus.CapLabel(cap), RepairToolsSettings.CurrentCap == cap);
        }

        // Applies a pick from AddMergedEntries. The calling mod plays its own wheel sound.
        public static bool HandleMergedCommand(EntityPlayerLocal player, int command)
        {
            switch (command)
            {
                case MergedCommandCapWood:
                    SetCap(player, UpgradeCapTier.Wood);
                    return true;
                case MergedCommandCapCobble:
                    SetCap(player, UpgradeCapTier.Cobblestone);
                    return true;
                case MergedCommandCapConcrete:
                    SetCap(player, UpgradeCapTier.Concrete);
                    return true;
                case MergedCommandCapSteel:
                    SetCap(player, UpgradeCapTier.Steel);
                    return true;
                case MergedCommandDamageView:
                    RepairToolsSettings.IsDamageVisionActive = !RepairToolsSettings.IsDamageVisionActive;
                    if (player != null) GameManager.ShowTooltip(player, RepairHudStatus.ViewLabel());
                    return true;
                default:
                    return false;
            }
        }

        static void SetCap(EntityPlayerLocal player, UpgradeCapTier cap)
        {
            RepairToolsSettings.CurrentCap = cap;
            if (player != null) GameManager.ShowTooltip(player, RepairHudStatus.CapLabel(cap));
        }

        // True when Shovels Plus is loaded and treats this item as a leveler, so Shovels Plus owns its wheel.
        public static bool ShovelsPlusOwnsRadial(ItemClass item)
        {
            if (item == null) return false;
            if (!shovelsResolved)
            {
                shovelsResolved = true;
                if (ModManager.GetMod(ShovelsPlusModName) != null)
                {
                    Type leveler = AccessTools.TypeByName(ShovelsPlusLevelerType);
                    MethodInfo check = leveler == null ? null : AccessTools.Method(leveler, "IsLevelerTool", new[] { typeof(ItemClass) });
                    if (check != null)
                    {
                        shovelsIsLeveler = (Func<ItemClass, bool>)Delegate.CreateDelegate(typeof(Func<ItemClass, bool>), check);
                    }
                }
            }
            return shovelsIsLeveler != null && shovelsIsLeveler(item);
        }
    }
}
