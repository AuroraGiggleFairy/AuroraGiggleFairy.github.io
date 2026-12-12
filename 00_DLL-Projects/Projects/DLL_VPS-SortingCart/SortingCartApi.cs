using System.Collections.Generic;
using UnityEngine;

// Public Sorting Cart calls other AGF mods can use.
namespace SortingCart
{
	public static class SortingCartApi
	{
		private static float busyUntil;

		public static bool IsSortBusy()
		{
			return Time.unscaledTime < busyUntil;
		}

		public static void MarkSortBusy()
		{
			busyUntil = Time.unscaledTime + 12f;
		}

		public static void MarkSortFinished()
		{
			busyUntil = 0f;
		}
		public static bool CanSortFromBag(EntityPlayer player, Vector3i origin)
		{
			if (player == null || !QuartermasterLink.Present)
			{
				return false;
			}

			World world = GameManager.Instance?.World;
			if (world == null)
			{
				return false;
			}

			QuartermasterLink.Ensure(player, origin);
			var tiles = new List<TileEntity>();
			if (!QuartermasterLink.TryCopy(player, origin, tiles))
			{
				return false;
			}

			PlatformUserIdentifierAbs playerId = StorageUtil.GetPlayerId(player);
			for (int i = 0; i < tiles.Count; i++)
			{
				TileEntity tile = tiles[i];
				if (tile == null || !StorageUtil.IsSortingCart(tile.blockValue.Block))
				{
					continue;
				}

				if (!StorageUtil.TryAsLock(tile, out ILockable lockable) || StorageUtil.CanPlayerOpenLock(lockable, playerId))
				{
					return true;
				}
			}

			return false;
		}

		public static int SortPlayerBag(EntityPlayer player)
		{
			if (player == null || player.bag == null)
			{
				return 0;
			}

			return SortOperations.SortFromBag(player.bag, new Vector3i(player.position), player, null);
		}

		public static int SortEntityBag(Entity sourceEntity, Bag sourceBag, EntityPlayer player)
		{
			if (sourceEntity == null || sourceBag == null || player == null)
			{
				return 0;
			}

			return SortOperations.SortFromBag(sourceBag, new Vector3i(sourceEntity.position), player, sourceEntity);
		}

		public static int SortBackpackSnapshot(EntityPlayer player, ItemStack[] slots, int token = 0)
		{
			return SortOperations.SortBackpackSnapshot(player, slots, token);
		}

		public static void RequestSortBackpack(EntityPlayer player)
		{
			if (player?.bag == null || IsSortBusy())
			{
				return;
			}

			if (StorageUtil.IsServer())
			{
				SortPlayerBag(player);
				return;
			}

			NetPackageSortingCartSortRequest package = PackageEmit.Take<NetPackageSortingCartSortRequest>();
			if (package == null)
			{
				return;
			}

			MarkSortBusy();
			ItemStack[] slots = BagSync.CloneSlots(BagAccess.GetSlots(player.bag));
			int token = BagLedger.Remember(0, slots);
			SingletonMonoBehaviour<ConnectionManager>.Instance.SendToServer(package.Setup(0, 0, slots, token));
		}

		public static void RequestSortEntity(Entity sourceEntity, EntityPlayer player)
		{
			if (sourceEntity?.bag == null || player == null || IsSortBusy())
			{
				return;
			}

			if (StorageUtil.IsServer())
			{
				SortEntityBag(sourceEntity, sourceEntity.bag, player);
				return;
			}

			NetPackageSortingCartSortRequest package = PackageEmit.Take<NetPackageSortingCartSortRequest>();
			if (package == null)
			{
				return;
			}

			MarkSortBusy();
			ItemStack[] slots = BagSync.CloneSlots(BagAccess.GetSlots(sourceEntity.bag));
			int token = BagLedger.Remember(sourceEntity.entityId, slots);
			SingletonMonoBehaviour<ConnectionManager>.Instance.SendToServer(package.Setup(1, sourceEntity.entityId, slots, token));
		}

		public static int ApplyClientBagSort(EntityPlayer player)
		{
			_ = player;
			return 0;
		}
	}
}
