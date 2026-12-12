using System.Reflection;
using HarmonyLib;

namespace AGF.Compat.SevenDaysToAutomate
{
	public class ModAPI : IModApi
	{
		public void InitMod(Mod modInstance)
		{
			Harmony harmony = new Harmony("com.agfprojects.compat.7daystoautomate");
			MethodBase unlocked = AccessTools.Method(typeof(Recipe), "IsUnlocked", new[] { typeof(EntityPlayer) });
			if (unlocked != null)
				harmony.Patch(unlocked, postfix: new HarmonyMethod(typeof(Patch_TractorUnlock), nameof(Patch_TractorUnlock.Postfix)));

			MethodBase unlockList = AccessTools.Method(typeof(XUiC_UnlockByList), "Update");
			if (unlockList != null)
				harmony.Patch(unlockList, postfix: new HarmonyMethod(typeof(Patch_TractorUnlock), nameof(Patch_TractorUnlock.UnlockList)));

			MethodBase unlockTab = AccessTools.Method(typeof(XUiC_CraftingInfoWindow), "GetBindingValueInternal");
			if (unlockTab != null)
				harmony.Patch(unlockTab, postfix: new HarmonyMethod(typeof(Patch_TractorUnlock), nameof(Patch_TractorUnlock.UnlockTab)));

			MethodBase compass = AccessTools.Method(typeof(XUiC_CompassWindow), "updateNavObjects");
			if (compass != null)
			{
				harmony.Patch(
					compass,
					prefix: new HarmonyMethod(typeof(Patch_HordeCompass), nameof(Patch_HordeCompass.Before)),
					postfix: new HarmonyMethod(typeof(Patch_HordeCompass), nameof(Patch_HordeCompass.After)));
			}

			if (AccessTools.TypeByName("RepairToolsPlus.RepairToolsRadialManager") == null
				|| AccessTools.TypeByName("ShapeBulkService") == null)
			{
				Log.Out("[AGF-7DaysToAutomate] Nail gun menu compat is idle. Repair Tools Plus or 7 Days to Automate is not loaded.");
				return;
			}

			harmony.PatchAll(Assembly.GetExecutingAssembly());
			Log.Out("[AGF-7DaysToAutomate] Nail gun menu compat ready.");
		}
	}
}
