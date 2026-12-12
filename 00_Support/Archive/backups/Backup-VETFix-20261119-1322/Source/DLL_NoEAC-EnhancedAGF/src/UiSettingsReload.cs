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
    private static MethodInfo readMode;
    private static MethodInfo setMode;
    private static MethodInfo serverDefault;
    private static MethodInfo applySaved;
    private static MethodInfo applyChoice;
    private static bool searched;

    public static bool SavedOn()
    {
        Ensure();
        EntityPlayerLocal player = GameManager.Instance != null && GameManager.Instance.World != null
            ? GameManager.Instance.World.GetPrimaryPlayer()
            : null;
        if (player == null || readMode == null)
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
        Ensure();
        EntityPlayerLocal player = GameManager.Instance != null && GameManager.Instance.World != null
            ? GameManager.Instance.World.GetPrimaryPlayer()
            : null;
        if (player == null || setMode == null)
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
        Ensure();
        EntityPlayerLocal player = GameManager.Instance != null && GameManager.Instance.World != null
            ? GameManager.Instance.World.GetPrimaryPlayer()
            : null;
        if (player == null || applySaved == null)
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
