using HarmonyLib;

namespace AGFProjects.ArcheryPlus
{
	public class ModAPI : IModApi
	{
		public void InitMod(Mod modInstance)
		{
			Harmony harmony = new Harmony("com.agfprojects.archeryplus");
			harmony.PatchAll(typeof(ModAPI).Assembly);
			Patch_BowHoldDraw.PatchSubclasses(harmony);
			Log.Out("[ArcheryPlus] Loaded.");
		}
	}
}
