using HarmonyLib;

namespace VisualEntityTrackerAddon
{
    [HarmonyPatch(typeof(NetPackageAddRemoveBuff), "ProcessPackage")]
    public static class Patch_VetBuffChoice
    {
        private const string TrackerBuffName = "buffZAlert";

        public static void Prefix(int ___entityId, string ___buffName, bool ___adding)
        {
            if (string.IsNullOrEmpty(___buffName) || !string.Equals(___buffName, TrackerBuffName, System.StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            ConnectionManager manager = SingletonMonoBehaviour<ConnectionManager>.Instance;
            if (manager == null || !manager.IsServer)
            {
                return;
            }

            VisualEntityTrackerModeSettings.SetModeForEntityId(
                ___entityId,
                ___adding ? VisualEntityTrackerMode.On : VisualEntityTrackerMode.Off);
        }
    }
}
