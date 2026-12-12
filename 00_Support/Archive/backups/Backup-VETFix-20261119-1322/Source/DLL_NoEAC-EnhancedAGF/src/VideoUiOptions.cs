using System;
using ExpandedInteractionPrompts;
using HarmonyLib;
using UnityEngine;

/// <summary>
/// Video, UI tab rows for the settings that already live on the AGF Mods UI Options page.
/// Apply writes them. Back puts the rows back. Defaults marks them for Apply.
/// </summary>
public static class VideoUiOptions
{
    public const string OpacityName = "Opacity";
    public const string ColorName = "Color";
    public const string BackpackName = "BackpackWidth";
    public const string EipName = "Prompts";
    public const string PlayerKillsName = "PlayerKills";
    public const string ZombieKillsName = "ZombieKills";
    public const string DeathsName = "Deaths";
    public const string ScreamerName = "Screamer";
    public const string TrackerName = "Tracker";

    public const string OffKey = "Off";
    public const string OnKey = "On";
    public const string CountKey = "Count";

    public static readonly string[] OpacityKeys =
    {
        "Default",
        "Medium",
        "High",
        "Full"
    };

    public static readonly string[] ColorKeys =
    {
        "None",
        "Brick",
        "Moss",
        "Pine",
        "Dusk",
        "Plum",
        "Charcoal",
        "Rose",
        "Copper",
        "Slate"
    };

    static readonly string[] Names =
    {
        OpacityName,
        ColorName,
        BackpackName,
        EipName,
        PlayerKillsName,
        ZombieKillsName,
        DeathsName,
        ScreamerName,
        TrackerName
    };

    const string ColumnPref = "AGF.EnhancedAGF.InventoryColumns";
    static bool loggedMissing;

    public static void Bind(XUiController window)
    {
        if (!IsVideo(window))
        {
            return;
        }

        for (int i = 0; i < Names.Length; i++)
        {
            BindOne(window, Names[i]);
        }
    }

    public static void LoadSaved(XUiController window)
    {
        if (!IsVideo(window))
        {
            return;
        }

        for (int i = 0; i < Names.Length; i++)
        {
            SetCombo(window, Names[i], Saved(Names[i]));
        }
    }

    public static void LoadDefaults(XUiController window)
    {
        if (!IsVideo(window))
        {
            return;
        }

        for (int i = 0; i < Names.Length; i++)
        {
            SetCombo(window, Names[i], DefaultKey(Names[i]));
        }
    }

    public static void Save(XUiController window)
    {
        if (!IsVideo(window))
        {
            return;
        }

        for (int i = 0; i < Names.Length; i++)
        {
            ApplyOne(window, Names[i]);
        }
    }

    public static bool AnyChanged(XUiController window)
    {
        for (int i = 0; i < Names.Length; i++)
        {
            if (IsChanged(window, Names[i]))
            {
                return true;
            }
        }

        return false;
    }

    public static void Select(XUiController origin, string name, string value)
    {
        if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(value))
        {
            return;
        }

        XUiC_OptionsDialogBase dialog = FindDialog(origin);
        if (dialog == null)
        {
            return;
        }

        SetCombo(dialog, name, value);
        dialog.SetChanged();
    }

    public static string Selected(XUiController origin, string name)
    {
        XUiC_OptionsDialogBase dialog = FindDialog(origin);
        return dialog == null ? null : ComboValue(dialog, name);
    }

    public static void SelectColor(XUiController origin, int index)
    {
        if (index < 0 || index >= ColorKeys.Length)
        {
            return;
        }

        Select(origin, ColorName, ColorKeys[index]);
    }

    public static int SelectedColor(XUiController origin)
    {
        XUiC_OptionsDialogBase dialog = FindDialog(origin);
        string value = dialog == null ? null : ComboValue(dialog, ColorName);
        int index = IndexOf(ColorKeys, value);
        return index < 0 ? MenuBackgroundColor.Current : index;
    }

    static void BindOne(XUiController window, string name)
    {
        XUiC_OptionEntryCustom option = FindOption(window, name);
        if (option == null)
        {
            if (!loggedMissing && name == OpacityName)
            {
                loggedMissing = true;
                Logging.Inform("Video UI options were not found on this options window.");
            }

            return;
        }

        string captured = name;
        option.GetSettingValue = () => LoadSaved(window);
        option.DiscardChanges = () => LoadSaved(window);
        option.ApplyChanges = _ => Save(window);
        option.ResetDefaults = () => LoadDefaults(window);
        option.IsChangedDelegate = () => IsChanged(window, captured);
        option.IsDefaultDelegate = () => IsDefault(window, captured);
    }

    static void ApplyOne(XUiController window, string name)
    {
        string value = ComboValue(window, name);
        if (string.IsNullOrEmpty(value))
        {
            return;
        }

        switch (name)
        {
            case OpacityName:
                MenuBackgroundColor.SetOpacity(IndexOr(OpacityKeys, value, 0));
                break;
            case ColorName:
                MenuBackgroundColor.Set(IndexOr(ColorKeys, value, MenuBackgroundColor.DefaultIndex));
                break;
            case BackpackName:
                InventoryZoom.SetStandard(ColumnsFor(value));
                break;
            case EipName:
                PromptHudMode.Set(EipMode(value));
                break;
            case PlayerKillsName:
                KillHud.SetPlayer(value == OnKey);
                break;
            case ZombieKillsName:
                KillHud.SetZombie(value == OnKey);
                break;
            case DeathsName:
                KillHud.SetDeath(value == OnKey);
                break;
            case ScreamerName:
                if (InWorld())
                {
                    XUiC_EnhancedScreamerAlertOptions.ApplyFromVideoMenu(ScreamerMode(value));
                }
                break;
            case TrackerName:
                if (InWorld())
                {
                    TrackerMode.Set(value == OnKey);
                }
                break;
        }
    }

    static bool IsChanged(XUiController window, string name)
    {
        string value = ComboValue(window, name);
        if (string.IsNullOrEmpty(value))
        {
            return false;
        }

        return !string.Equals(value, Saved(name), StringComparison.Ordinal);
    }

    static bool IsDefault(XUiController window, string name)
    {
        string value = ComboValue(window, name);
        if (string.IsNullOrEmpty(value))
        {
            return true;
        }

        return string.Equals(value, DefaultKey(name), StringComparison.Ordinal);
    }

    static string Saved(string name)
    {
        switch (name)
        {
            case OpacityName:
                return OpacityKeys[MenuBackgroundColor.Opacity];
            case ColorName:
                return ColorKeys[MenuBackgroundColor.Current];
            case BackpackName:
                return ColumnText(PlayerPrefs.GetInt(ColumnPref, 6));
            case EipName:
                return EipKey(PromptHudMode.Current);
            case PlayerKillsName:
                return KillHud.PlayerOn ? OnKey : OffKey;
            case ZombieKillsName:
                return KillHud.ZombieOn ? OnKey : OffKey;
            case DeathsName:
                return KillHud.DeathOn ? OnKey : OffKey;
            case ScreamerName:
                return ScreamerKey(ScreamerAlertModeSettings.GetModeForLocalPlayer(ScreamerAlertMode.OnWithNumbers));
            case TrackerName:
                return TrackerMode.SavedOn() ? OnKey : OffKey;
            default:
                return string.Empty;
        }
    }

    static string DefaultKey(string name)
    {
        switch (name)
        {
            case OpacityName:
                return OpacityKeys[0];
            case ColorName:
                return ColorKeys[MenuBackgroundColor.DefaultIndex];
            case BackpackName:
                return "Default";
            case EipName:
                return EipKey(PromptHudMode.Full);
            case ScreamerName:
                return CountKey;
            default:
                return OnKey;
        }
    }

    static string ColumnText(int cols)
    {
        if (cols == 8)
        {
            return "Wide";
        }

        if (cols == 10)
        {
            return "Wider";
        }

        if (cols == 12)
        {
            return "Widest";
        }

        return "Default";
    }

    static int ColumnsFor(string key)
    {
        if (key == "Wide")
        {
            return 8;
        }

        if (key == "Wider")
        {
            return 10;
        }

        if (key == "Widest")
        {
            return 12;
        }

        return 6;
    }

    static string EipKey(int mode)
    {
        if (mode == PromptHudMode.Partial)
        {
            return "Background";
        }

        if (mode == PromptHudMode.Off)
        {
            return "Vanilla";
        }

        return "Details";
    }

    static int EipMode(string key)
    {
        if (key == "Background")
        {
            return PromptHudMode.Partial;
        }

        if (key == "Vanilla")
        {
            return PromptHudMode.Off;
        }

        return PromptHudMode.Full;
    }

    static string ScreamerKey(ScreamerAlertMode mode)
    {
        if (mode == ScreamerAlertMode.Off)
        {
            return OffKey;
        }

        if (mode == ScreamerAlertMode.On)
        {
            return OnKey;
        }

        return CountKey;
    }

    static ScreamerAlertMode ScreamerMode(string key)
    {
        if (key == OffKey)
        {
            return ScreamerAlertMode.Off;
        }

        if (key == OnKey)
        {
            return ScreamerAlertMode.On;
        }

        return ScreamerAlertMode.OnWithNumbers;
    }

    static bool InWorld()
    {
        return GameManager.Instance != null
            && GameManager.Instance.World != null
            && GameManager.Instance.World.GetPrimaryPlayer() != null;
    }

    public static bool IsOurs(XUiC_OptionEntryCustom option)
    {
        string name = OptionName(option);
        for (int i = 0; i < Names.Length; i++)
        {
            if (string.Equals(Names[i], name, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    static string OptionName(XUiC_OptionEntryCustom option)
    {
        string id = option?.ViewComponent?.ID ?? string.Empty;
        if (id.StartsWith("Option", StringComparison.Ordinal))
        {
            return id.Substring("Option".Length);
        }

        return id;
    }

    static void SetCombo(XUiController window, string name, string value)
    {
        XUiC_ComboBoxList<string> combo = FindCombo(window, name);
        if (combo == null || string.IsNullOrEmpty(value))
        {
            return;
        }

        if (!string.Equals(combo.Value, value, StringComparison.Ordinal))
        {
            combo.Value = value;
        }
    }

    static string ComboValue(XUiController window, string name)
    {
        XUiC_ComboBoxList<string> combo = FindCombo(window, name);
        return combo == null ? null : combo.Value;
    }

    static XUiC_ComboBoxList<string> FindCombo(XUiController window, string name)
    {
        XUiC_OptionEntryCustom option = FindOption(window, name);
        return option == null ? null : option.GetChildByType<XUiC_ComboBoxList<string>>();
    }

    static XUiC_OptionEntryCustom FindOption(XUiController window, string name)
    {
        if (window == null)
        {
            return null;
        }

        string id = "Option" + name;
        XUiController node = window.GetChildById(id);
        if (node == null && window.windowGroup != null && window.windowGroup.Controller != null)
        {
            node = window.windowGroup.Controller.GetChildById(id);
        }

        return (node as XUiC_OptionEntryCustom) ?? node?.GetChildByType<XUiC_OptionEntryCustom>();
    }

    public static XUiC_OptionsDialogBase FindDialog(XUiController origin)
    {
        XUiController node = origin;
        while (node != null)
        {
            XUiC_OptionsDialogBase dialog = node as XUiC_OptionsDialogBase;
            if (dialog != null)
            {
                return dialog;
            }

            node = node.Parent;
        }

        return null;
    }

    static bool IsVideo(XUiController window)
    {
        return window is XUiC_OptionsVideo || window is XUiC_OptionsVideoSimplified;
    }

    static int IndexOf(string[] keys, string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return -1;
        }

        for (int i = 0; i < keys.Length; i++)
        {
            if (string.Equals(keys[i], value, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    static int IndexOr(string[] keys, string value, int fallback)
    {
        int index = IndexOf(keys, value);
        return index < 0 ? fallback : index;
    }
}

[HarmonyPatch(typeof(XUiC_OptionsVideo), "Init")]
public static class Patch_OptionsVideo_Init_VideoUiOptions
{
    static void Postfix(XUiC_OptionsVideo __instance)
    {
        VideoUiOptions.Bind(__instance);
    }
}

[HarmonyPatch(typeof(XUiC_OptionsVideoSimplified), "Init")]
public static class Patch_OptionsVideoSimplified_Init_VideoUiOptions
{
    static void Postfix(XUiC_OptionsVideoSimplified __instance)
    {
        VideoUiOptions.Bind(__instance);
    }
}

[HarmonyPatch(typeof(XUiC_OptionsDialogBase), "OnOpen")]
public static class Patch_OptionsDialog_OnOpen_VideoUiOptions
{
    static void Postfix(XUiC_OptionsDialogBase __instance)
    {
        VideoUiOptions.Bind(__instance);
    }
}

[HarmonyPatch(typeof(XUiC_OptionsDialogBase), "saveChanges")]
public static class Patch_OptionsDialog_Save_VideoUiOptions
{
    static void Postfix(XUiC_OptionsDialogBase __instance)
    {
        VideoUiOptions.Save(__instance);
    }
}

[HarmonyPatch(typeof(XUiC_OptionsDialogBase), "discardChanges")]
public static class Patch_OptionsDialog_Discard_VideoUiOptions
{
    static void Postfix(XUiC_OptionsDialogBase __instance)
    {
        VideoUiOptions.LoadSaved(__instance);
    }
}

[HarmonyPatch(typeof(XUiC_OptionsDialogBase), "resetToDefaults")]
public static class Patch_OptionsDialog_Defaults_VideoUiOptions
{
    static void Postfix(XUiC_OptionsDialogBase __instance)
    {
        if (!(__instance is XUiC_OptionsVideo) && !(__instance is XUiC_OptionsVideoSimplified))
        {
            return;
        }

        VideoUiOptions.LoadDefaults(__instance);
        __instance.SetChanged();
    }
}

[HarmonyPatch(typeof(XUiC_OptionsDialogBase), "Update")]
public static class Patch_OptionsDialog_Update_VideoUiOptions
{
    static int lastFrame = -1;

    static void Postfix(XUiC_OptionsDialogBase __instance)
    {
        if (!(__instance is XUiC_OptionsVideo) && !(__instance is XUiC_OptionsVideoSimplified))
        {
            return;
        }

        if (__instance.UnsavedChanges)
        {
            return;
        }

        int frame = Time.frameCount;
        if (lastFrame == frame)
        {
            return;
        }

        lastFrame = frame;
        if (VideoUiOptions.AnyChanged(__instance))
        {
            __instance.SetChanged();
        }
    }
}

[HarmonyPatch(typeof(XUiC_OptionEntryCustom), "SelectionChanged")]
public static class Patch_OptionEntry_Selection_VideoUiOptions
{
    static void Postfix(XUiC_OptionEntryCustom __instance)
    {
        if (__instance == null || __instance.parentOptionsDialog == null || !VideoUiOptions.IsOurs(__instance))
        {
            return;
        }

        __instance.parentOptionsDialog.SetChanged();
    }
}
