using System;
using HarmonyLib;

namespace VisualEntityTrackerAddon
{
    [HarmonyPatch(typeof(NetPackageModifyCVar), "ProcessPackage")]
    public static class Patch_VetBuffChoice
    {
        // Server only: a player's own %agfVetChoice from EnhancedAGF becomes their saved mode, with no chat.
        public static void Postfix(NetPackageModifyCVar __instance, int ___m_entityId, string ___cvarName, float ___value)
        {
            if (!string.Equals(___cvarName, VisualEntityTrackerAddonService.ChoiceCVarName, StringComparison.Ordinal))
            {
                return;
            }

            ConnectionManager manager = SingletonMonoBehaviour<ConnectionManager>.Instance;
            if (manager == null || !manager.IsServer)
            {
                return;
            }

            ClientInfo sender = __instance.Sender;
            if (sender == null || sender.entityId != ___m_entityId)
            {
                return;
            }

            VisualEntityTrackerMode mode = ___value >= 0.5f ? VisualEntityTrackerMode.On : VisualEntityTrackerMode.Off;
            if (!VisualEntityTrackerModeSettings.TryGetModeForEntityId(___m_entityId, out VisualEntityTrackerMode saved) || saved != mode)
            {
                VisualEntityTrackerModeSettings.SetModeForEntityId(___m_entityId, mode);
            }

            VisualEntityTrackerAddonService.ApplyServerSideMode(___m_entityId, mode == VisualEntityTrackerMode.On);
        }
    }

    [HarmonyPatch(typeof(NetPackageAddRemoveBuff), "ProcessPackage")]
    public static class Patch_VetBuffSpawnReAdd
    {
        // Server only: VET re-adds the tracker buff on join and respawn, so take it back off when the mode is Off.
        public static void Postfix(int ___entityId, string ___buffName, bool ___adding)
        {
            if (!___adding || !string.Equals(___buffName, VisualEntityTrackerAddonService.TrackerBuffName, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            ConnectionManager manager = SingletonMonoBehaviour<ConnectionManager>.Instance;
            if (manager == null || !manager.IsServer)
            {
                return;
            }

            VisualEntityTrackerMode mode = VisualEntityTrackerModeSettings.GetModeForEntityId(
                ___entityId,
                VisualEntityTrackerModeSettings.GetServerDefaultMode());
            if (mode == VisualEntityTrackerMode.Off)
            {
                VisualEntityTrackerAddonService.ApplyTrackerBuff(___entityId, false);
            }
        }
    }
}
