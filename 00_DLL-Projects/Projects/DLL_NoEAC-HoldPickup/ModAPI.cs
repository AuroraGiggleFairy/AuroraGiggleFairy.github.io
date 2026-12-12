using HarmonyLib;

// Hold Pickup entry point: applies the Harmony patches when the game starts.
namespace AGFProjects.HoldPickup
{
	public class ModAPI : IModApi
	{
		public void InitMod(Mod modInstance)
		{
			Harmony harmony = new Harmony("com.agfprojects.holdpickup");
			harmony.PatchAll(typeof(ModAPI).Assembly);
			Log.Out("[HoldPickup] Loaded.");
		}
	}
}
