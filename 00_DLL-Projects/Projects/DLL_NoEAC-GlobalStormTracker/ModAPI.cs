using HarmonyLib;
using System;

// Global Storm Tracker entry point: applies the Harmony patches when the game starts.
namespace StormTracker
{
    public class ModAPI : IModApi
    {


        public void InitMod(Mod modInstance)
        {
            var harmony = new Harmony("com.agfprojects.stormtracker");
            harmony.PatchAll();
        }
    }
}
