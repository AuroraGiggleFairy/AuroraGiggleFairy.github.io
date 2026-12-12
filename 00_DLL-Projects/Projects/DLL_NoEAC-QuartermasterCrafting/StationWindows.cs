using System.Collections.Generic;

// Tracks which player has which crafting station open.
namespace QuartermasterCrafting
{
	internal static class StationWindows
	{
		private static readonly Dictionary<Vector3i, int> OpenBy = new Dictionary<Vector3i, int>();
		private static readonly Dictionary<int, Vector3i> ByPlayer = new Dictionary<int, Vector3i>();

		public static void Set(int entityId, Vector3i pos, bool open)
		{
			if (entityId < 0)
			{
				return;
			}

			if (ByPlayer.TryGetValue(entityId, out Vector3i previous))
			{
				if (OpenBy.TryGetValue(previous, out int holder) && holder == entityId)
				{
					OpenBy.Remove(previous);
				}

				ByPlayer.Remove(entityId);
			}

			if (!open)
			{
				return;
			}

			if (OpenBy.TryGetValue(pos, out int other) && other != entityId)
			{
				ByPlayer.Remove(other);
			}

			OpenBy[pos] = entityId;
			ByPlayer[entityId] = pos;
		}

		public static void Forget(int entityId)
		{
			Set(entityId, default, false);
		}

		public static bool TryHolder(Vector3i pos, out int opener)
		{
			if (OpenBy.TryGetValue(pos, out opener))
			{
				return true;
			}

			World world = GameManager.Instance?.World;
			TileEntity tile = world?.GetTileEntity(pos);
			if (tile != null && tile.IsUserAccessing())
			{
				opener = world.GetPrimaryPlayer()?.entityId ?? -2;
				return true;
			}

			opener = -1;
			return false;
		}
	}
}
