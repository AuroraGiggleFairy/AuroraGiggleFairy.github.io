using HarmonyLib;

// Fix 4 Perk Page Reset entry point: applies the patches that stop the perk page from resetting.
namespace AGFProjects.Fix4PerkPageReset
{
	public class ModAPI : IModApi
	{
		public void InitMod(Mod modInstance)
		{
			if (GameManager.IsDedicatedServer)
			{
				return;
			}

			new Harmony("com.agfprojects.fix4perkpagereset").PatchAll();
		}
	}
}
