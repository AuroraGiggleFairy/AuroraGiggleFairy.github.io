using HarmonyLib;

// Sorting Cart player setup patch.
namespace SortingCart
{
	// Restores a player's Sorting Cart data when they spawn on the server.
	[HarmonyPatch(typeof(EntityAlive), nameof(EntityAlive.PostInit))]
	internal static class Patch_EntityPlayer_PostInit
	{
		public static void Postfix(EntityAlive __instance)
		{
			if (StorageUtil.IsServer() && __instance is EntityPlayer player && player.Buffs != null)
			{
				player.Buffs.SetCustomVar(".agfSortingCartProtocol", 1f, true, CVarOperation.set, false);
			}
		}
	}
}
