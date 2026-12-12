using System.Collections.Generic;

// Feeds items into containers a few at a time, so big sorts don't lag.
namespace SortingCart
{
	internal static class ContainerFeed
	{
		private static readonly List<TileEntity> Tiles = new List<TileEntity>();
		private static readonly List<NearbyScanner.ChestTarget> LocalChests = new List<NearbyScanner.ChestTarget>();

		private static bool useQuartermaster;
		private static bool ensured;
		private static bool localActive;
		private static bool localReady;
		private static bool localSawCart;
		private static Vector3i origin;
		private static Vector3i min;
		private static Vector3i max;
		private static List<Vector3i> claims;
		private static EntityPlayer player;
		private static int cx;
		private static int cz;
		private static int minCx;
		private static int maxCx;
		private static int minCz;
		private static int maxCz;

		public static void Begin(EntityPlayer sortPlayer, Vector3i sortOrigin)
		{
			player = sortPlayer;
			origin = sortOrigin;
			ensured = false;
			localActive = false;
			localReady = false;
			localSawCart = false;
			LocalChests.Clear();
			useQuartermaster = QuartermasterLink.Present && sortPlayer != null;
			if (useQuartermaster)
			{
				QuartermasterLink.Ensure(sortPlayer, sortOrigin);
				ensured = true;
			}
		}

		public static bool Tick(List<NearbyScanner.ChestTarget> dest, out bool sawCart)
		{
			dest.Clear();
			sawCart = false;
			if (useQuartermaster)
			{
				if (!ensured)
				{
					QuartermasterLink.Ensure(player, origin);
					ensured = true;
					return false;
				}

				Tiles.Clear();
				if (!QuartermasterLink.TryCopy(player, origin, Tiles))
				{
					return false;
				}

				Fill(Tiles, dest, out sawCart);
				return true;
			}

			if (!localActive)
			{
				StartLocal();
			}

			if (!localReady)
			{
				StepLocal();
				return false;
			}

			dest.AddRange(LocalChests);
			sawCart = localSawCart;
			return true;
		}

		private static void StartLocal()
		{
			localActive = true;
			LocalChests.Clear();
			bool haveBounds = player != null && NearbyScanner.TryGetPlayerClaimBounds(origin, player, out min, out max, out claims);
			if (!haveBounds && !NearbyScanner.TryGetBounds(origin, out min, out max, out claims))
			{
				localReady = true;
				return;
			}

			minCx = min.x >> 4;
			maxCx = max.x >> 4;
			minCz = min.z >> 4;
			maxCz = max.z >> 4;
			cx = minCx;
			cz = minCz;
		}

		private static void StepLocal()
		{
			World world = GameManager.Instance?.World;
			if (world == null)
			{
				localReady = true;
				return;
			}

			if (NearbyScanner.CollectChunk(world, cx, cz, origin, min, max, claims, player, LocalChests, out bool sawCart) && sawCart)
			{
				localSawCart = true;
			}

			cz++;
			if (cz > maxCz)
			{
				cz = minCz;
				cx++;
			}

			if (cx > maxCx)
			{
				LocalChests.Sort((a, b) => a.Distance.CompareTo(b.Distance));
				localReady = true;
			}
		}

		private static void Fill(List<TileEntity> tiles, List<NearbyScanner.ChestTarget> dest, out bool sawCart)
		{
			sawCart = false;
			PlatformUserIdentifierAbs playerId = StorageUtil.GetPlayerId(player);
			for (int i = 0; i < tiles.Count; i++)
			{
				TileEntity tile = tiles[i];
				if (tile == null)
				{
					continue;
				}

				if (StorageUtil.IsSortingCart(tile.blockValue.Block))
				{
					if (!StorageUtil.TryAsLock(tile, out ILockable lockable) || StorageUtil.CanPlayerOpenLock(lockable, playerId))
					{
						sawCart = true;
					}

					continue;
				}

				if (!StorageUtil.TryAsContainer(tile, out StorageBox storage)
					|| !StorageUtil.IsSortablePlayerChest(tile, storage)
					|| StorageUtil.IsInUse(tile))
				{
					continue;
				}

				Vector3i pos = tile.ToWorldPos();
				dest.Add(new NearbyScanner.ChestTarget
				{
					TileEntity = tile,
					Storage = storage,
					Pos = pos,
					Distance = NearbyScanner.Distance(origin, pos)
				});
			}

			dest.Sort((a, b) => a.Distance.CompareTo(b.Distance));
		}
	}
}
