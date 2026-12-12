// Syncs the Sorting Cart look when it changes.
namespace SortingCart
{
	internal static class AppearanceSwap
	{
		public static void Sync(World world, Vector3i boxPos, bool boxEmpty)
		{
			if (world == null)
			{
				return;
			}

			// The mesh follows the contents. The block stays the block that was placed.
			TileEntity tile = world.GetTileEntity(boxPos);
			if (tile == null || !StorageUtil.IsSortingCart(tile.blockValue.Block))
			{
				return;
			}

			CartVisual.Refresh(tile);
		}
	}
}
