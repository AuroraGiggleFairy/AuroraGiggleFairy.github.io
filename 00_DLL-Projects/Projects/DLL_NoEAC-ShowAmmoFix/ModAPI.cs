using HarmonyLib;

namespace AGFProjects.ShowAmmoFix
{
	public class ModAPI : IModApi
	{
		public void InitMod(Mod modInstance)
		{
			new Harmony("com.agfprojects.showammofix").PatchAll(typeof(ModAPI).Assembly);
			Log.Out("[ShowAmmoFix] Loaded.");
		}
	}
}
