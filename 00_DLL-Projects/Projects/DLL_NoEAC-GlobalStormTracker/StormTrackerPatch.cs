using HarmonyLib;
using UnityEngine;

// Global Storm Tracker setup patch: starts the tracker once the game manager wakes up.
namespace StormTracker
{
    // Starts the storm tracker after the game manager is created.
    [HarmonyPatch(typeof(GameManager), "Awake")]
    public class StormTrackerPatch
    {
        static void Postfix()
        {
            Debug.Log("[StormTracker] GameManager.Awake patched.");
            // XUiController.Register does not exist in vanilla; controller will be resolved by class name if not registered.
        }
    }
}
