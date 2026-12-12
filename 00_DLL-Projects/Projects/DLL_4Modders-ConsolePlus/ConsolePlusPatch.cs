using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using System.IO;
using System.Xml.Linq;

// Console Plus settings: reads and saves the console opacity and other options, and applies them when the console opens.
public static class ConsolePlusConfig
{
    public static float Opacity = 0.8f;

    const string ConfigFileName = "ConsolePlus.xml";
    const string OldConfigFileName = "ConsoleOpacity.xml";

    static string ConfigDir()
    {
        // Directory of the currently executing assembly (the mod DLL)
        string modDir = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location);
        return Path.Combine(modDir, "Config");
    }

    static bool TryReadOpacity(string configPath, out float val)
    {
        val = 0f;
        if (!File.Exists(configPath)) return false;
        try
        {
            var xml = XDocument.Load(configPath);
            var opacityElem = xml.Root?.Element("Opacity");
            return opacityElem != null && float.TryParse(opacityElem.Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out val);
        }
        catch (System.Exception) { }
        return false;
    }

    public static void LoadConfig()
    {
        string dir = ConfigDir();
        string configPath = Path.Combine(dir, ConfigFileName);
        string oldPath = Path.Combine(dir, OldConfigFileName);

        bool hasNew = TryReadOpacity(configPath, out float newVal);
        float oldVal = 0f;
        // Migration from ConsoleOpacity.xml (old name). Use the old value when the new file has no
        // saved value, or when the old file was saved more recently (player's setting vs shipped default).
        bool useOld = File.Exists(oldPath)
            && (!hasNew || File.GetLastWriteTimeUtc(oldPath) > File.GetLastWriteTimeUtc(configPath))
            && TryReadOpacity(oldPath, out oldVal);

        if (useOld)
        {
            Opacity = Mathf.Clamp(oldVal, 0f, 1f);
            Save();
        }
        else if (hasNew)
        {
            Opacity = Mathf.Clamp(newVal, 0f, 1f);
        }
    }

    public static void Save()
    {
        try
        {
            string configPath = Path.Combine(ConfigDir(), ConfigFileName);
            Directory.CreateDirectory(Path.GetDirectoryName(configPath));
            string val = Opacity.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
            File.WriteAllText(configPath, "<ConsoleOpacityConfig>\n  <Opacity>" + val + "</Opacity>\n</ConsoleOpacityConfig>\n");
        }
        catch
        {
        }
    }

    public static void ApplyLive(GUIWindowConsole window)
    {
        if (window == null)
        {
            return;
        }

        GUIWindowConsoleComponents components = ConsoleReflect.Components(window);
        if (components == null)
        {
            return;
        }

        Image[] images = components.GetComponentsInChildren<Image>(true);
        for (int i = 0; i < images.Length; i++)
        {
            Image img = images[i];
            if (img.name == "Scroll View")
            {
                Color c = img.color;
                c.a = Opacity;
                img.color = c;
            }
            else if (img.name == "CommandField")
            {
                Color c = img.color;
                c.a = 1f;
                img.color = c;
            }
        }
    }
}

// Patch OnOpen to set the background opacity
[HarmonyPatch(typeof(GUIWindowConsole), "OnOpen")]
public class ConsolePlusPatch_OnOpen
{
    static void Postfix(GUIWindowConsole __instance)
    {
        try
        {
            // Find all Image components and set the opacity of the log background, the command field, and the close button
            var images = __instance.components.GetComponentsInChildren<Image>(true);
            foreach (var img in images)
            {
                if (img.name == "Scroll View")
                {
                    var c = img.color;
                    c.a = ConsolePlusConfig.Opacity;
                    img.color = c;
                }
                else if (img.name == "CommandField")
                {
                    var c = img.color;
                    c.a = 1f;
                    img.color = c;
                }
                else if (img.name == "CloseButton")
                {
                    var c = img.color;
                    c.a = 1.0f;
                    img.color = c;
                }
            }
        }
        catch (System.Exception ex)
        {
            Log.Warning("[ConsolePlus] Error setting console opacity: " + ex.Message);
        }
    }
}