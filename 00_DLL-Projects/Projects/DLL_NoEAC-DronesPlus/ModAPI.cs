using System.Reflection;
using HarmonyLib;

// Drones Plus entry point: applies the Harmony patches when the game starts.
namespace DronesPlus
{
	public class ModAPI : IModApi
	{
		public const string LogPrefix = "[DronesPlus]";

		public void InitMod(Mod _modInstance)
		{
			Harmony harmony = new Harmony(GetType().ToString());
			harmony.PatchAll(Assembly.GetExecutingAssembly());
			Log.Out($"{LogPrefix} Initialized.");
		}
	}
}
