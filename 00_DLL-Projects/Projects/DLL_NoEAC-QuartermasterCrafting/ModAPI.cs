using System;
using HarmonyLib;

// Quartermaster Crafting entry point: applies the Harmony patches when the game starts.
namespace QuartermasterCrafting
{
	public class ModAPI : IModApi
	{
		public void InitMod(Mod _modInstance)
		{
			try
			{
				GameVersion.Initialize();
				PackageEmit.Prepare(typeof(NetPackageQuartermasterRequest), typeof(NetPackageQuartermasterReply), typeof(NetPackageQuartermasterStation));
				new Harmony("com.agfprojects.quartermastercrafting").PatchAll();
				ModEvents.GameUpdate.RegisterHandler((ref ModEvents.SGameUpdateData _) =>
				{
					Storage.TickScan();
				});
				ModEvents.PlayerDisconnected.RegisterHandler((ref ModEvents.SPlayerDisconnectedData data) =>
				{
					int entityId = data.ClientInfo?.entityId ?? -1;
					if (entityId >= 0)
					{
						ServerPay.RefundAny(entityId);
						Storage.ForgetPlayer(entityId);
					}
				});
				Log.Info("Loaded.");
			}
			catch (Exception ex)
			{
				Log.Error("Init failed", ex);
			}
		}
	}
}
