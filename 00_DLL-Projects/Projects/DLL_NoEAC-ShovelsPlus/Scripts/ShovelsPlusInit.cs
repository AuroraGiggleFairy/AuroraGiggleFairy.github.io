using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

// Shovels Plus entry point: applies the Harmony patches when the game starts.
namespace ShovelsPlus
{
    public class ShovelsPlusInit : IModApi
    {
        public void InitMod(Mod _modInstance)
        {
            Debug.Log("[ShovelsPlus] Initializing AGF Shovels Plus...");

            var harmony = new Harmony("com.agf.shovelsplus");
            try
            {
                harmony.PatchAll(Assembly.GetExecutingAssembly());
            }
            catch (Exception ex)
            {
                Debug.LogError("[ShovelsPlus] Harmony patch failed (mod still loading): " + ex);
            }

            try
            {
                new AGFLevelerAction();
                new ItemActionShovelsPlus();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[ShovelsPlus] Pre-instance note: " + ex.Message);
            }

            LevelerRadiusRing.Ensure();
            Debug.Log("[ShovelsPlus] Initialization complete.");
        }
    }
}
