using System;
using HarmonyLib;

public class ModAPI : IModApi
{
    public void InitMod(Mod modInstance)
    {
        try
        {
            DoomHudGate.Resolve();
            ExpandedInteractionPrompts.LockableStationsGate.Resolve();
            Harmony harmony = new Harmony("com.agfprojects.enhancedagf");
            harmony.PatchAll();
            MenuBackgroundColor.Install(harmony);
            InventoryZoom.TryInstall(harmony);
            if (DoomHudGate.IsLoaded)
            {
                StatControllers.Bindings.RegisterDoomHudBindings();
            }

            Patch_DoomToolbeltWindow_Update.TryInstall(harmony);
            ScreamerAlertEnhancedBindingsPatch.TryInstall(harmony);
            ModEvents.PlayerSpawnedInWorld.RegisterHandler((ref ModEvents.SPlayerSpawnedInWorldData data) =>
            {
                ExpandedInteractionPrompts.GrowthStagePrompt.OnPlayerSpawned(data.EntityId);
                if (!data.IsLocalPlayer)
                {
                    return;
                }

                ScreamerAlertEnhancedCapabilityHello.TrySendForLocalPlayerSpawn(data.EntityId);
                EnhancedAGF.SortingCart.SortingCartChat.Reset();
                MenuBackgroundColor.ApplyToLoadedUi();
                TrackerMode.ReapplySaved();
            });
            ModEvents.GameUpdate.RegisterHandler((ref ModEvents.SGameUpdateData _) =>
            {
                EnhancedAGF.SortingCart.SortingCartClient.TickCartScan();
                ExpandedInteractionPrompts.GrowthStagePrompt.ServerTick();
                ScreamerAlertEnhancedCapabilityHello.TickRetry();
                if (ScreamerAlertEnhancedGate.IsScreamerInPlay())
                {
                    ScreamerAlertEnhancedState.Tick();
                }
                PlayerBindingInjectorPatches.Tick();
            });
            Logging.Inform("EnhancedAGF Harmony patches registered.");
            LogConnections();
        }
        catch (Exception ex)
        {
            Logging.Error("EnhancedAGF failed to register Harmony patches: " + ex);
        }
    }

    private static void LogConnections()
    {
        bool lockable = ExpandedInteractionPrompts.LockableStationsClient.IsAvailable;
        bool lockableInstalled = ExpandedInteractionPrompts.LockableStationsGate.IsLoaded;
        bool screamer = ScreamerAlertEnhancedGate.IsScreamerPresentLocally();
        string lockableText = lockable
            ? "linked on this PC"
            : lockableInstalled
                ? "will follow the server when Lockable Stations answers"
                : "not loaded";
        string screamerText = screamer ? "linked" : "not on this PC";

        if (GameManager.IsDedicatedServer)
        {
            Logging.Inform(
                "Connections (dedicated server): client HUD is off. Lockable Stations " + lockableText
                + ". Screamer Alert " + screamerText + ".");
            return;
        }

        Logging.Inform(
            "Connections (this PC): Lockable Stations " + lockableText
            + ". Screamer Alert " + screamerText
            + ". A joining client still follows Screamer Alert when the server has it.");
    }
}
