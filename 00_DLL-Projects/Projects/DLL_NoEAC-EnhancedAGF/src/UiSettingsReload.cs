using System;
using System.Reflection;
using HarmonyLib;

/// <summary>
/// xui reload builds new windows. Saved choices stay, then get painted onto the new windows.
/// </summary>
[HarmonyPatch(typeof(XUi), "Reload", new Type[] { typeof(LocalPlayerUI) })]
public static class Patch_XUi_Reload_ReapplySettings
{
    public static void Prefix()
    {
        InventoryZoom.ForgetUi();
    }

    public static void Postfix()
    {
        MenuBackgroundColor.ApplyToLoadedUi();
        TrackerMode.ReapplySaved();
    }
}

[HarmonyPatch(typeof(XUi), "ReloadWindow", new Type[] { typeof(LocalPlayerUI), typeof(string) })]
public static class Patch_XUi_ReloadWindow_ReapplySettings
{
    public static void Prefix(string _windowGroupName)
    {
        if (HitsInventory(_windowGroupName))
        {
            InventoryZoom.ForgetUi();
        }
    }

    public static void Postfix()
    {
        MenuBackgroundColor.ApplyToLoadedUi();
        TrackerMode.ReapplySaved();
    }

    private static bool HitsInventory(string windowGroupName)
    {
        if (string.IsNullOrEmpty(windowGroupName))
        {
            return true;
        }

        return windowGroupName.IndexOf("backpack", StringComparison.OrdinalIgnoreCase) >= 0
            || windowGroupName.IndexOf("character", StringComparison.OrdinalIgnoreCase) >= 0;
    }
}

public static class TrackerMode
{
    private const string ChoiceCVarName = "%agfVetChoice";
    private const string TrackerBuffName = "buffZAlert";
    private static MethodInfo readMode;
    private static MethodInfo setMode;
    private static MethodInfo serverDefault;
    private static MethodInfo applySaved;
    private static MethodInfo applyChoice;
    private static bool searched;

    // True when the Tracker row can do something: joined to a remote server, or the addon is on this PC.
    public static bool Available()
    {
        if (IsRemoteClient())
        {
            return true;
        }

        Ensure();
        return setMode != null;
    }

    public static bool SavedOn()
    {
        EntityPlayerLocal player = LocalPlayer();
        if (player == null)
        {
            return true;
        }

        if (IsRemoteClient())
        {
            if (player.Buffs == null)
            {
                return true;
            }

            return player.Buffs.HasCustomVar(ChoiceCVarName)
                ? player.Buffs.GetCustomVar(ChoiceCVarName) >= 0.5f
                : player.Buffs.HasBuff(TrackerBuffName);
        }

        Ensure();
        if (readMode == null)
        {
            return true;
        }

        try
        {
            object fallback = serverDefault != null ? serverDefault.Invoke(null, null) : null;
            if (fallback == null)
            {
                fallback = Enum.ToObject(readMode.GetParameters()[1].ParameterType, 1);
            }

            object mode = readMode.Invoke(null, new object[] { player.entityId, fallback });
            return Convert.ToInt32(mode) != 0;
        }
        catch (Exception ex)
        {
            Logging.Error("Entity tracker mode could not be read: " + ex.Message);
            return true;
        }
    }

    public static void Set(bool on)
    {
        EntityPlayerLocal player = LocalPlayer();
        if (player == null)
        {
            return;
        }

        if (IsRemoteClient())
        {
            SendChoice(player, on ? 1f : 0f);
            return;
        }

        Ensure();
        if (setMode == null)
        {
            return;
        }

        try
        {
            object mode = Enum.ToObject(setMode.GetParameters()[1].ParameterType, on ? 1 : 0);
            setMode.Invoke(null, new object[] { player.entityId, mode });
            if (applyChoice != null)
            {
                applyChoice.Invoke(null, new object[] { player.entityId, on });
            }
        }
        catch (Exception ex)
        {
            Logging.Error("Entity tracker mode could not be set: " + ex.Message);
        }
    }

    public static void ReapplySaved()
    {
        EntityPlayerLocal player = LocalPlayer();
        if (player == null)
        {
            return;
        }

        if (IsRemoteClient())
        {
            if (player.Buffs != null && player.Buffs.HasCustomVar(ChoiceCVarName))
            {
                SendChoice(player, player.Buffs.GetCustomVar(ChoiceCVarName) >= 0.5f ? 1f : 0f);
            }

            return;
        }

        Ensure();
        if (applySaved == null)
        {
            return;
        }

        try
        {
            applySaved.Invoke(null, new object[] { player.entityId });
        }
        catch (Exception ex)
        {
            Logging.Error("Entity tracker mode could not be reapplied: " + ex.Message);
        }
    }

    // Sends the choice to the server as a synced player cvar. No chat message is involved.
    private static void SendChoice(EntityPlayerLocal player, float value)
    {
        if (player.Buffs == null)
        {
            return;
        }

        try
        {
            player.Buffs.SetCustomVar(ChoiceCVarName, value, false);
            player.Buffs.SetCustomVarNetwork(ChoiceCVarName, value);
        }
        catch (Exception ex)
        {
            Logging.Error("Entity tracker mode could not be sent: " + ex.Message);
        }
    }

    // True when this PC joined someone else's game or a dedicated server.
    private static bool IsRemoteClient()
    {
        ConnectionManager manager = SingletonMonoBehaviour<ConnectionManager>.Instance;
        return manager != null && !manager.IsServer && LocalPlayer() != null;
    }

    // The player on this PC, or null outside a world.
    private static EntityPlayerLocal LocalPlayer()
    {
        return GameManager.Instance != null && GameManager.Instance.World != null
            ? GameManager.Instance.World.GetPrimaryPlayer()
            : null;
    }

    private static void Ensure()
    {
        if (searched)
        {
            return;
        }

        searched = true;
        Assembly[] assemblies;
        try
        {
            assemblies = AppDomain.CurrentDomain.GetAssemblies();
        }
        catch (Exception ex)
        {
            Logging.Error("Entity tracker lookup failed: " + ex.Message);
            return;
        }

        for (int i = 0; i < assemblies.Length; i++)
        {
            Assembly assembly = assemblies[i];
            if (assembly == null)
            {
                continue;
            }

            Type settings = assembly.GetType("VisualEntityTrackerAddon.VisualEntityTrackerModeSettings");
            if (settings != null)
            {
                readMode = settings.GetMethod("GetModeForEntityId");
                setMode = settings.GetMethod("SetModeForEntityId");
                serverDefault = settings.GetMethod("GetServerDefaultMode");
            }

            Type service = assembly.GetType("VisualEntityTrackerAddon.VisualEntityTrackerAddonService");
            if (service != null)
            {
                applySaved = service.GetMethod("ApplySavedMode");
                applyChoice = service.GetMethod("ApplyServerSideMode");
            }
        }
    }
}
