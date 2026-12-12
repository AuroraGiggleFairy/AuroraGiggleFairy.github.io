using System.IO;
using HarmonyLib;

public class SendLog2AdminInit : IModApi
{
    public void InitMod(Mod _modInstance)
    {
        SendLog2Admin.ModPath = _modInstance != null ? _modInstance.Path : "";
        new Harmony("agf.sendlog2admin").PatchAll();
        if (GameManager.IsDedicatedServer)
        {
            SendLogServerRelay.Start();
            Log.Out("[SendLog2Admin] Loaded on dedicated server.");
        }
        else
        {
            Log.Out("[SendLog2Admin] Loaded. F1 console > Send to AGF.");
        }
    }
}

public static class SendLog2Admin
{
    public static string ModPath = "";

    public static string RelayUrlPath()
    {
        if (string.IsNullOrEmpty(ModPath))
        {
            return "";
        }

        return Path.Combine(ModPath, "RELAY-URL.txt");
    }
}
