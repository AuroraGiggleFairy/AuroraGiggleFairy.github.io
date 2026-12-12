using HarmonyLib;

// Archery Plus entry point: applies the patches for stuck arrows and bow handling.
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
