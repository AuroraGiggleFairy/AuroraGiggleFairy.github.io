using System;

// Sorting Cart storage checks, such as which chests can be sorted into.
namespace SortingCart
{
	internal static class StorageUtil
	{
		private static readonly FastTags<TagGroup.Global> CartTag = FastTags<TagGroup.Global>.Parse("sortingcart");
		private static readonly FastTags<TagGroup.Global> WorkstationTag = FastTags<TagGroup.Global>.Parse("workstation");

		public static bool IsServer()
		{
			ConnectionManager manager = SingletonMonoBehaviour<ConnectionManager>.Instance;
			return manager != null && manager.IsServer;
		}

		public static bool IsSortingCart(Block block)
		{
			return block != null && block.Tags.Test_AnySet(CartTag);
		}

		public static bool TryAsContainer(TileEntity entity, out StorageBox storage)
		{
			storage = null;
			if (entity == null)
			{
				return false;
			}

			if (entity is TileEntityComposite composite)
			{
				storage = StorageBox.FromFeature(composite.GetFeature<TEFeatureStorage>());
				if (storage != null)
				{
					return true;
				}
			}

			if (GameVersion.UseV33)
			{
				return false;
			}

			storage = StorageBox.TryLegacy(entity);
			return storage != null;
		}

		public static bool TryAsLock(TileEntity entity, out ILockable lockable)
		{
			lockable = null;
			if (entity == null)
			{
				return false;
			}

			if (entity is TileEntityComposite composite)
			{
				lockable = composite.GetFeature<TEFeatureLockable>();
				return lockable != null;
			}

			lockable = entity as ILockable;
			return lockable != null;
		}

		public static bool IsBagSlotLocked(Bag bag, int index)
		{
			PackedBoolArray locks = BagAccess.LockedSlots(bag);
			if (locks == null)
			{
				return false;
			}

			return index >= 0 && index < locks.Length && locks[index];
		}

		public static bool IsSortablePlayerChest(TileEntity tileEntity, StorageBox storage)
		{
			if (!IsPlayerChestBlock(tileEntity))
			{
				return false;
			}

			if (storage != null && storage.IsPlayerStorage)
			{
				return true;
			}

			return tileEntity is TileEntityComposite composite && (composite.PlayerPlaced || composite.Owner != null);
		}

		public static bool CanWriteNow(World world, TileEntity tileEntity)
		{
			if (!IsServer() || world == null || tileEntity == null)
			{
				return false;
			}

			Vector3i pos = tileEntity.ToWorldPos();
			TileEntity live = world.GetTileEntity(pos);
			if (live == null || !ReferenceEquals(live, tileEntity))
			{
				return false;
			}

			if (IsInUse(live) || !TryAsContainer(live, out StorageBox storage))
			{
				return false;
			}

			return IsSortablePlayerChest(live, storage);
		}

		private static bool IsPlayerChestBlock(TileEntity tileEntity)
		{
			if (tileEntity == null || tileEntity is TileEntityWorkstation)
			{
				return false;
			}

			Block block = tileEntity.blockValue.Block;
			if (block == null || IsSortingCart(block))
			{
				return false;
			}

			if (block is BlockWorkstation || block is BlockForge || block is BlockCollector
				|| block is BlockPowerSource || block is BlockLauncher || block is BlockRanged)
			{
				return false;
			}

			return !block.Tags.Test_AnySet(WorkstationTag);
		}

		public static bool IsInUse(TileEntity tileEntity)
		{
			if (tileEntity == null || LockManager.Instance == null || !IsServer())
			{
				return false;
			}

			// An open container keeps its own copy. Writing into it is discarded
			// while it is open, and the close packet puts the old copy back.
			if (tileEntity is ILockTarget tileLock && LockManager.Instance.IsLockedServer(tileLock))
			{
				return true;
			}

			return TryAsContainer(tileEntity, out StorageBox storage)
				&& storage.AsLockTarget() is ILockTarget lockTarget
				&& LockManager.Instance.IsLockedServer(lockTarget);
		}

		public static bool CanAccessEntityBag(Entity entity, EntityPlayer player)
		{
			PlatformUserIdentifierAbs playerId = GetPlayerId(player);
			if (entity is EntityVehicle vehicle)
			{
				if (vehicle.IsDead() || vehicle.bag == null)
				{
					return false;
				}

				if (!vehicle.IsLocked())
				{
					return true;
				}

				return playerId != null && (vehicle.IsOwner(playerId) || vehicle.IsUserAllowed(playerId));
			}

			if (entity is EntityDrone drone)
			{
				if (drone.IsDead() || drone.bag == null)
				{
					return false;
				}

				if (!drone.IsLocked())
				{
					return true;
				}

				return playerId != null && (drone.IsOwner(playerId) || drone.IsUserAllowed(playerId));
			}

			return false;
		}

		public static bool IsEntityStorageBlocked(Entity entity, int playerId)
		{
			if (!(entity is ILockTarget target) || LockManager.Instance == null || !IsServer())
			{
				return false;
			}

			if (!LockManager.Instance.IsLockedServer(target))
			{
				return false;
			}

			LockManager.LockEntry entry = new LockManager.LockEntry(target, 0);
			if (LockManager.Instance.singleLocks.TryGetByValue(entry, out int holder))
			{
				return holder != playerId;
			}

			return true;
		}

		public static bool WithinStorageRange(EntityPlayer player, Entity entity)
		{
			if (player == null || entity == null)
			{
				return false;
			}

			float max = Constants.cPlayerInteractDistance;
			if (max < 1f)
			{
				max = 4f;
			}

			// Entity origin sits in the middle of a large vehicle. The open window
			// already enforces interact range; this only rejects a remote request.
			max += 3f;
			return (player.position - entity.position).sqrMagnitude <= max * max;
		}

		public static PlatformUserIdentifierAbs GetPlayerId(EntityPlayer player)
		{
			if (player == null)
			{
				return null;
			}

			return GameManager.Instance?.persistentPlayers?.GetPlayerDataFromEntityID(player.entityId)?.PrimaryId;
		}

		public static bool CanPlayerOpenLock(ILockable lockable, PlatformUserIdentifierAbs playerId)
		{
			if (lockable == null || !lockable.IsLocked())
			{
				return true;
			}

			if (playerId == null)
			{
				return false;
			}

			if (lockable.IsUserAllowed(playerId) || lockable.IsOwner(playerId))
			{
				return true;
			}

			PlatformUserIdentifierAbs owner = lockable.GetOwner();
			return owner != null && owner.Equals(playerId);
		}

		public static bool BoxCanAccessTarget(TileEntity source, TileEntity target)
		{
			if (!TryAsLock(target, out ILockable targetLock) || !targetLock.IsLocked())
			{
				return true;
			}

			if (!targetLock.HasPassword())
			{
				return false;
			}

			if (!TryAsLock(source, out ILockable sourceLock) || !sourceLock.IsLocked())
			{
				return false;
			}

			string sourceHash = sourceLock.GetPasswordHash();
			string targetHash = targetLock.GetPasswordHash();
			return !string.IsNullOrEmpty(sourceHash) && sourceHash.Equals(targetHash);
		}

		public static void MarkModified(TileEntity tileEntity, StorageBox storage)
		{
			// A client SetModified sets the "waiting for server" flag. Workstations,
			// forges, and collectors then ignore incoming item data until a matching
			// handle comes back. Sorting never writes from a client.
			if (!IsServer())
			{
				return;
			}

			KeepOwned(tileEntity);
			// Feature.SetModified already calls the parent. A second call sends
			// the whole container to nearby players again.
			if (tileEntity is TileEntityComposite composite)
			{
				composite.SetModified();
				return;
			}

			storage?.SetModified();
		}

		public static void KeepOwned(TileEntity tileEntity)
		{
			if (!(tileEntity is TileEntityComposite composite))
			{
				return;
			}

			TEFeatureStorage feature = composite.GetFeature<TEFeatureStorage>();
			ItemStackGrid grid = feature?.ItemGrid;
			if (grid == null)
			{
				return;
			}

			if (!grid.PlayerOwned && composite.Owner == null)
			{
				return;
			}

			grid.PlayerOwned = true;
			grid.Touch();
		}

		public static bool CanRunSortCommands(EntityPlayer player)
		{
			return player is EntityPlayerLocal && player.bag != null;
		}

		public static Bag GetPlayerBag(EntityPlayer player)
		{
			return CanRunSortCommands(player) ? player.bag : null;
		}
	}
}
