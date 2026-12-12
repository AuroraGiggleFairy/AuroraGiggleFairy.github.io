using System;
using HarmonyLib;

// Sorting Cart entry point: applies the patches and registers its network messages.
namespace SortingCart
{
	public class ModAPI : IModApi
	{
		public void InitMod(Mod _modInstance)
		{
			try
			{
				GameVersion.Initialize();
				_ = MultiLookCompat.Active;
				PackageEmit.Prepare(typeof(NetPackageSortingCartBag), typeof(NetPackageSortingCartSortRequest));
				Harmony harmony = new Harmony("com.agfprojects.sortingcart");
				harmony.PatchAll();
				BagLedger.Install(harmony);
				ModEvents.GameUpdate.RegisterHandler((ref ModEvents.SGameUpdateData _) =>
				{
					CartVisual.Tick();
					SortOperations.Tick();
				});
				Log.Info("Loaded. Based on Kanaverum / Asylum Robotic Inbox. Maintained by AGF.");
			}
			catch (Exception ex)
			{
				Log.Error("Init failed", ex);
			}
		}
	}
}
