using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

// Shovels Plus link to Repair Tools Plus: puts the repair options on the leveler wheel when both mods are loaded.
// Soft link by reflection, so Shovels Plus still works alone.
namespace ShovelsPlus
{
    public static class RepairToolsBridge
    {
        // Repair Tools Plus wheel commands start here, above the modes (0-3) and auger ammo (4+).
        public const int CommandBase = 100;
        private const string RepairToolsModName = "AGF-RepairToolsPlus";
        private const string RepairToolsApiType = "RepairToolsPlus.RepairToolsApi";

        private static bool resolved;
        private static MethodInfo addEntries;
        private static MethodInfo handleCommand;

        private static void Resolve()
        {
            if (resolved) return;
            resolved = true;
            if (ModManager.GetMod(RepairToolsModName) == null) return;

            Type api = AccessTools.TypeByName(RepairToolsApiType);
            if (api == null) return;
            addEntries = AccessTools.Method(api, "AddMergedEntries", new[] { typeof(XUiC_Radial), typeof(int) });
            handleCommand = AccessTools.Method(api, "HandleMergedCommand", new[] { typeof(EntityPlayerLocal), typeof(int) });
        }

        public static bool Available
        {
            get
            {
                Resolve();
                return addEntries != null && handleCommand != null;
            }
        }

        public static bool ShouldMerge(ItemClass item)
        {
            if (item?.Actions == null || !Available) return false;
            for (int i = 0; i < item.Actions.Length; i++)
            {
                if (item.Actions[i] is ItemActionRepair) return true;
            }
            return false;
        }

        public static void AddEntries(XUiC_Radial radial)
        {
            if (radial == null || !Available) return;
            try
            {
                addEntries.Invoke(null, new object[] { radial, CommandBase });
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[ShovelsPlus] Could not add Repair Tools Plus options to the wheel: " + ex.Message);
            }
        }

        public static bool TryHandle(EntityPlayerLocal player, int commandIndex)
        {
            if (player == null || commandIndex < CommandBase || !Available) return false;
            try
            {
                return (bool)handleCommand.Invoke(null, new object[] { player, commandIndex - CommandBase });
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[ShovelsPlus] Could not apply the Repair Tools Plus wheel pick: " + ex.Message);
                return false;
            }
        }
    }
}
