using HarmonyLib;

// Destroy Biome Badge Fix entry point: applies the patches that keep clothing slots safe when a biome badge is destroyed.
namespace AGFProjects.DestroyBiomeBadgeFix
{
	public class ModAPI : IModApi
	{
		public void InitMod(Mod modInstance)
		{
			GameVersion.Initialize();
			var harmony = new Harmony("com.agfprojects.destroybiomebadgefix");
			harmony.PatchAll();
			UnityEngine.Debug.Log("[AGF] DestroyBiomeBadgeFix loaded (clothing slots protected).");
		}
	}
}
