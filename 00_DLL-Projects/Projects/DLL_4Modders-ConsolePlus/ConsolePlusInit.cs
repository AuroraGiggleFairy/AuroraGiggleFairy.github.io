
using HarmonyLib;
using System;

// Console Plus entry point: loads the mod and applies its Harmony patches when the game starts.
namespace ConsolePlus
{
    public class ModAPI : IModApi
    {
        public void InitMod(Mod modInstance)
        {
            try
            {
                ConsolePlusConfig.LoadConfig();
                var harmony = new Harmony("com.agfprojects.consoleplus");
                harmony.PatchAll();
            }
            catch (Exception ex)
            {
                Log.Warning("[ConsolePlus] init error: " + ex.Message);
            }
        }
    }
}