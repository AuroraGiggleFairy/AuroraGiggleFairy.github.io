using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Visual Entity Tracker Addon manager: applies the saved tracker mode after spawn, with a short delay.
namespace VisualEntityTrackerAddon
{
    public class VisualEntityTrackerAddonManager : MonoBehaviour
    {
        public static VisualEntityTrackerAddonManager Instance { get; private set; }

        private readonly HashSet<int> pendingApply = new HashSet<int>();

        private void Awake()
        {
            Instance = this;
        }

        public static void ScheduleApply(int entityId)
        {
            if (entityId < 0)
            {
                return;
            }

            if (!VisualEntityTrackerPresence.IsPresent())
            {
                return;
            }

            if (Instance != null)
            {
                Instance.StartCoroutine(Instance.ApplyRoutine(entityId));
                return;
            }

            VisualEntityTrackerAddonService.ApplySavedMode(entityId);
        }

        // Holds a toggle-on until the removal cooldown ends, then applies the player's latest choice. Returns false if it can't be held.
        public static bool ScheduleDelayedApply(int entityId)
        {
            if (Instance == null)
            {
                return false;
            }

            if (Instance.pendingApply.Add(entityId))
            {
                Instance.StartCoroutine(Instance.DelayedApplyRoutine(entityId));
            }

            return true;
        }

        private IEnumerator DelayedApplyRoutine(int entityId)
        {
            float remaining;
            while ((remaining = VisualEntityTrackerAddonService.GetRemainingCooldown(entityId)) > 0f)
            {
                yield return new WaitForSeconds(remaining);
            }

            pendingApply.Remove(entityId);
            VisualEntityTrackerAddonService.ApplyWantedTrackerBuff(entityId);
        }

        private IEnumerator ApplyRoutine(int entityId)
        {
            VisualEntityTrackerAddonService.ApplySavedMode(entityId);
            yield return new WaitForSeconds(0.25f);
            VisualEntityTrackerAddonService.ApplySavedMode(entityId);
            yield return new WaitForSeconds(1f);
            VisualEntityTrackerAddonService.ApplySavedMode(entityId);
        }
    }
}
