using System.Collections.Generic;
using UnityEngine;

// Visual Entity Tracker Addon service: applies tracker modes and buffs, with cooldowns.
namespace VisualEntityTrackerAddon
{
    public static class VisualEntityTrackerAddonService
    {
        public const string TrackerBuffName = "buffZAlert";
        public const string ChoiceCVarName = "%agfVetChoice";
        private const string TrackerCVarName = "agfVet";

        // After the tracker buff is removed, VET needs this long before a re-added buff is picked up again.
        private const float ToggleOnCooldownSeconds = 1.5f;

        private static readonly Dictionary<int, bool> wantedState = new Dictionary<int, bool>();
        private static readonly Dictionary<int, float> lastRemovedAt = new Dictionary<int, float>();

        public static void ApplySavedMode(int entityId)
        {
            if (VisualEntityTrackerModeSettings.TryGetModeForEntityId(entityId, out VisualEntityTrackerMode mode))
            {
                ApplyServerSideMode(entityId, mode == VisualEntityTrackerMode.On);
                return;
            }

            ApplyTrackerBuff(entityId, VisualEntityTrackerModeSettings.GetServerDefaultMode() == VisualEntityTrackerMode.On);
        }

        public static void ApplyServerSideMode(int entityId, bool enabled)
        {
            SyncChoiceCVar(entityId, enabled);
            ApplyTrackerBuff(entityId, enabled);
        }

        // Adds or removes VET's tracker buff on the server. Never changes the saved choice.
        // The last choice always wins: a quick on after an off is held until the cooldown ends, then applied.
        public static void ApplyTrackerBuff(int entityId, bool enabled)
        {
            wantedState[entityId] = enabled;

            if (enabled && GetRemainingCooldown(entityId) > 0f && VisualEntityTrackerAddonManager.ScheduleDelayedApply(entityId))
            {
                return;
            }

            SetTrackerBuff(entityId, enabled);
        }

        // Seconds left before a toggle-on can be applied after the last removal.
        public static float GetRemainingCooldown(int entityId)
        {
            return lastRemovedAt.TryGetValue(entityId, out float removedAt)
                ? removedAt + ToggleOnCooldownSeconds - Time.realtimeSinceStartup
                : 0f;
        }

        // Applies the player's latest choice, used when a held toggle-on comes due.
        public static void ApplyWantedTrackerBuff(int entityId)
        {
            if (wantedState.TryGetValue(entityId, out bool enabled))
            {
                SetTrackerBuff(entityId, enabled);
            }
        }

        private static void SetTrackerBuff(int entityId, bool enabled)
        {
            EntityPlayer player = GetServerPlayer(entityId);
            if (player == null)
            {
                return;
            }

            if (!VisualEntityTrackerPresence.IsPresent())
            {
                return;
            }

            try
            {
                bool hasBuff = player.Buffs.HasBuff(TrackerBuffName);
                if (enabled && !hasBuff)
                {
                    player.Buffs.AddBuff(TrackerBuffName, -1, true, false, -1f);
                }
                else if (!enabled)
                {
                    if (hasBuff)
                    {
                        player.Buffs.RemoveBuff(TrackerBuffName, -1, true);
                        lastRemovedAt[entityId] = Time.realtimeSinceStartup;
                    }

                    if (player.Buffs.HasCustomVar(TrackerCVarName))
                    {
                        player.Buffs.RemoveCustomVar(TrackerCVarName);
                    }
                }
            }
            catch
            {
            }
        }

        // Keeps the player's %agfVetChoice matched to a real choice, so EnhancedAGF shows and resends the right value.
        private static void SyncChoiceCVar(int entityId, bool enabled)
        {
            EntityPlayer player = GetServerPlayer(entityId);
            if (player == null)
            {
                return;
            }

            try
            {
                player.Buffs.SetCustomVar(ChoiceCVarName, enabled ? 1f : 0f, true);
            }
            catch
            {
            }
        }

        // Finds the player only when this game is the host or server.
        private static EntityPlayer GetServerPlayer(int entityId)
        {
            if (entityId < 0)
            {
                return null;
            }

            ConnectionManager manager = SingletonMonoBehaviour<ConnectionManager>.Instance;
            if (manager == null || !manager.IsServer)
            {
                return null;
            }

            World world = GameManager.Instance?.World;
            if (world == null)
            {
                return null;
            }

            EntityPlayer player = world.GetEntity(entityId) as EntityPlayer;
            return player?.Buffs == null ? null : player;
        }
    }
}
