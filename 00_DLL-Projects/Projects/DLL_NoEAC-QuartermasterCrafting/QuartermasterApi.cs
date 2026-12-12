using System.Collections.Generic;

// Public Quartermaster calls other AGF mods can use to scan and copy nearby storage.
namespace QuartermasterCrafting
{
	public static class QuartermasterApi
	{
		public static void EnsureScan(EntityPlayer player, Vector3i origin)
		{
			Storage.EnsureScan(player, origin);
		}

		public static bool TryCopyStorageTiles(EntityPlayer player, Vector3i origin, List<TileEntity> dest)
		{
			return Storage.TryCopyStorageTiles(player, origin, dest);
		}
	}
}
