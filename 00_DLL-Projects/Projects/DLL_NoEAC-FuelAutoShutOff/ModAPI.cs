using System;
using HarmonyLib;

// Fuel Auto Shut Off entry point: applies the Harmony patches when the game starts.
namespace FuelAutoShutOff
{
	public class ModAPI : IModApi
	{
		public void InitMod(Mod modInstance)
		{
			try
			{
				GameVersion.Initialize();
				new Harmony("com.agfprojects.fuelautoshutoff").PatchAll();
				Console.WriteLine("FuelAutoShutOff: Harmony patches registered.");
			}
			catch (Exception ex)
			{
				Console.WriteLine("FuelAutoShutOff: Patch registration error: " + ex);
			}
		}
	}
}
