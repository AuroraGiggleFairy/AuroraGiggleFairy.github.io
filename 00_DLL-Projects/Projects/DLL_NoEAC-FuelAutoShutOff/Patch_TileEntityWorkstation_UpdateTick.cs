using HarmonyLib;

namespace FuelAutoShutOff
{
	/// <summary>
	/// Server/host only: extinguish when productive work ends, or when smelt slots
	/// still hold items that cannot proceed. Heat-only burns (empty craft + empty
	/// primary smelt slots) keep burning until fuel is gone. A station that has done
	/// productive work since it was lit still extinguishes when that work runs out.
	/// </summary>
	[HarmonyPatch(typeof(TileEntityWorkstation), nameof(TileEntityWorkstation.UpdateTick))]
	public static class Patch_TileEntityWorkstation_UpdateTick
	{
		public static void Prefix(
			TileEntityWorkstation __instance,
			RecipeQueueItem[] ___queue,
			ItemStack[] ___input,
			bool[] ___isModuleUsed,
			float[] ___currentMeltTimesLeft,
			out bool __state)
		{
			__state = false;

			if (!FuelAutoShutOffLogic.IsServerContext())
			{
				return;
			}

			if (__instance == null)
			{
				return;
			}

			if (!__instance.IsBurning)
			{
				// Lit again later starts with no remembered work.
				FuelAutoShutOffLogic.ClearWorkedSinceLit(__instance);
				return;
			}

			if (!FuelAutoShutOffLogic.UsesFuel(___isModuleUsed))
			{
				return;
			}

			__state = FuelAutoShutOffLogic.HasProductiveWork(
				__instance,
				___queue,
				___input,
				___isModuleUsed,
				___currentMeltTimesLeft);

			if (__state)
			{
				FuelAutoShutOffLogic.MarkWorkedSinceLit(__instance);
			}
		}

		public static void Postfix(
			TileEntityWorkstation __instance,
			RecipeQueueItem[] ___queue,
			ItemStack[] ___input,
			bool[] ___isModuleUsed,
			float[] ___currentMeltTimesLeft,
			bool __state)
		{
			if (__instance == null)
			{
				return;
			}

			if (!FuelAutoShutOffLogic.IsServerContext())
			{
				return;
			}

			if (!__instance.IsBurning)
			{
				// Went out on its own (fuel ran out or turned off): forget remembered work.
				FuelAutoShutOffLogic.ClearWorkedSinceLit(__instance);
				return;
			}

			bool hadProductiveWork = __state || FuelAutoShutOffLogic.HasWorkedSinceLit(__instance);
			if (!FuelAutoShutOffLogic.ShouldExtinguish(
				__instance,
				___queue,
				___input,
				___isModuleUsed,
				___currentMeltTimesLeft,
				hadProductiveWork))
			{
				return;
			}

			FuelAutoShutOffLogic.ClearWorkedSinceLit(__instance);
			__instance.IsBurning = false;
		}
	}
}
