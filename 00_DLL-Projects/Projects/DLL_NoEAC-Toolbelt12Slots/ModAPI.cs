using System;
using HarmonyLib;

// Toolbelt 12 Slots entry point: applies the Harmony patches when the game starts.
namespace Toolbelt12Slots
{
	public class ModAPI : IModApi
	{
		public void InitMod(Mod modInstance)
		{
			try
			{
				V3GameVersion.Initialize();
				if (V3GameVersion.UseV33Toolbelt)
				{
					ToolbeltV33.ApplyPlayModeSlots();
				}
				new Harmony("com.agfprojects.toolbelt12slots").PatchAll();
				Console.WriteLine("Toolbelt12Slots: Harmony patches registered for " + V3GameVersion.DisplayString + ".");
			}
			catch (Exception ex)
			{
				Console.WriteLine("Toolbelt12Slots: Patch registration error: " + ex);
			}
		}
	}
}
