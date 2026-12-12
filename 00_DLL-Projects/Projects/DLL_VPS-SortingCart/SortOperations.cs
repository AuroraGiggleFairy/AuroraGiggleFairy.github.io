using System.Collections.Generic;
using UnityEngine;

// Sorting Cart sort steps for boxes and bags, spread over frames.
namespace SortingCart
{
	internal static class SortOperations
	{
		private struct RecentSort
		{
			public int Hash;
			public float Time;
		}

		private static readonly Dictionary<int, RecentSort> RecentBackpacks = new Dictionary<int, RecentSort>();
		private static readonly Queue<PendingSort> PendingSorts = new Queue<PendingSort>();
		private static readonly List<NearbyScanner.ChestTarget> FoundChests = new List<NearbyScanner.ChestTarget>();

		private struct PendingSort
		{
			public bool IsBox;
			public bool Started;
			public Vector3i Pos;
			public int PlayerId;
			public int EntityId;
			public int Token;
			public ItemStack[] Slots;
		}

		private static bool hasActive;
		private static PendingSort active;

		public static void EnqueueBoxSort(Vector3i boxPos, int playerId)
		{
			PendingSorts.Enqueue(new PendingSort
			{
				IsBox = true,
				Pos = boxPos,
				PlayerId = playerId
			});
		}

		public static void Tick()
		{
			if (!StorageUtil.IsServer())
			{
				if (hasActive || PendingSorts.Count > 0)
				{
					PendingSorts.Clear();
					hasActive = false;
				}

				return;
			}

			BagLedger.Tick();
			if (!hasActive)
			{
				if (PendingSorts.Count == 0)
				{
					return;
				}

				active = PendingSorts.Dequeue();
				hasActive = true;
			}

			World world = GameManager.Instance?.World;
			EntityPlayer player = world?.GetEntity(active.PlayerId) as EntityPlayer;
			if (!active.Started)
			{
				active.Started = true;
				ContainerFeed.Begin(player, active.Pos);
				return;
			}

			if (!ContainerFeed.Tick(FoundChests, out bool sawCart))
			{
				return;
			}

			if (active.IsBox)
			{
				CompleteBox(active.Pos, active.PlayerId, FoundChests);
			}
			else
			{
				CompleteBag(player, active, FoundChests, sawCart);
			}

			hasActive = false;
		}

		public static int SortFromBox(Vector3i boxPos, int playerId = -1)
		{
			EnqueueBoxSort(boxPos, playerId);
			return 0;
		}

		private static int CompleteBox(Vector3i boxPos, int playerId, List<NearbyScanner.ChestTarget> chests)
		{
			World world = GameManager.Instance.World;
			TileEntity sourceTe = world.GetTileEntity(boxPos);
			if (sourceTe == null
				|| !StorageUtil.IsSortingCart(sourceTe.blockValue.Block)
				|| !StorageUtil.TryAsContainer(sourceTe, out StorageBox source))
			{
				return 0;
			}

			EntityPlayer player = world.GetEntity(playerId) as EntityPlayer;
			PlatformUserIdentifierAbs playerKey = StorageUtil.GetPlayerId(player);
			int moved = 0;
			foreach (NearbyScanner.ChestTarget chest in chests)
			{
				if (chest.TileEntity == null)
				{
					continue;
				}

				if (!StorageUtil.CanWriteNow(world, chest.TileEntity))
				{
					continue;
				}

				bool playerCanOpen = !StorageUtil.TryAsLock(chest.TileEntity, out ILockable lockable)
					|| StorageUtil.CanPlayerOpenLock(lockable, playerKey);
				if (!playerCanOpen && !StorageUtil.BoxCanAccessTarget(sourceTe, chest.TileEntity))
				{
					continue;
				}

				int count = ItemMover.MoveLikeItems(source, chest.Storage, true);
				if (count > 0)
				{
					moved += count;
					StorageUtil.MarkModified(chest.TileEntity, chest.Storage);
				}
			}

			if (moved > 0)
			{
				StorageUtil.MarkModified(sourceTe, source);
			}

			bool boxEmpty = source.IsEmpty();
			NotifyCloseSort(world, boxPos, playerId, moved, boxEmpty);
			AppearanceSwap.Sync(world, boxPos, boxEmpty);
			Log.Info("SortingCart box: moved=" + moved + " chests=" + (chests == null ? 0 : chests.Count));
			return moved;
		}

		public static int SortBackpackSnapshot(EntityPlayer player, ItemStack[] slots, int token = 0)
		{
			if (player?.bag == null || slots == null)
			{
				return 0;
			}

			World world = GameManager.Instance?.World;
			if (Patch_UnlockRequestServer.BackpackSortBlocked(player.entityId))
			{
				return RejectTracked(world, new Vector3i(player.position), player, player.bag, "screenOpen", slots, 0, token);
			}

			if (IsRepeatSnapshot(player.entityId, slots) || BagLedger.IsOpen(player.entityId))
			{
				return RejectTracked(world, new Vector3i(player.position), player, player.bag, "busy", slots, 0, token);
			}

			PendingSorts.Enqueue(new PendingSort
			{
				Pos = new Vector3i(player.position),
				PlayerId = player.entityId,
				Slots = slots,
				Token = token
			});
			RememberSnapshot(player.entityId, slots);
			return 0;
		}

		public static int SortFromBag(Bag sourceBag, Vector3i origin, EntityPlayer player, Entity sourceEntity = null, ItemStack[] snapshot = null, int token = 0)
		{
			if (sourceBag == null || player == null)
			{
				return 0;
			}

			World world = GameManager.Instance?.World;
			if (world == null)
			{
				return 0;
			}

			int entityId = sourceEntity == null ? 0 : sourceEntity.entityId;
			if (sourceEntity == null && Patch_UnlockRequestServer.BackpackSortBlocked(player.entityId))
			{
				return RejectTracked(world, origin, player, sourceBag, "screenOpen", snapshot, entityId, token);
			}

			if (sourceEntity != null)
			{
				if (!StorageUtil.CanAccessEntityBag(sourceEntity, player) || !StorageUtil.WithinStorageRange(player, sourceEntity))
				{
					return RejectTracked(world, origin, player, sourceBag, "noAccess", snapshot, entityId, token);
				}

				if (StorageUtil.IsEntityStorageBlocked(sourceEntity, player.entityId))
				{
					return RejectTracked(world, origin, player, sourceBag, "storageOpen", snapshot, entityId, token);
				}
			}

			if (snapshot != null && snapshot.Length > 0 && BagLedger.IsOpen(player.entityId))
			{
				return RejectTracked(world, origin, player, sourceBag, "busy", snapshot, entityId, token);
			}

			PendingSorts.Enqueue(new PendingSort
			{
				Pos = origin,
				PlayerId = player.entityId,
				EntityId = entityId,
				Token = token,
				Slots = snapshot
			});
			return 0;
		}

		private static int CompleteBag(EntityPlayer player, PendingSort job, List<NearbyScanner.ChestTarget> chests, bool sawCart)
		{
			World world = GameManager.Instance?.World;
			if (world == null || player == null)
			{
				return 0;
			}

			Entity sourceEntity = job.EntityId == 0 ? null : world.GetEntity(job.EntityId);
			Bag sourceBag = sourceEntity == null ? player.bag : sourceEntity.bag;
			Vector3i origin = job.Pos;
			if (sourceBag == null)
			{
				return 0;
			}

			bool tracked = job.Slots != null && job.Slots.Length > 0;
			Bag serverBag = sourceBag;
			if (tracked && sourceEntity == null)
			{
				serverBag = BagLedger.LoadSaved(player);
				if (serverBag == null)
				{
					return RejectTracked(world, origin, player, sourceBag, "noSave", job.Slots, job.EntityId, job.Token);
				}
			}

			Bag movingBag = sourceBag;
			bool[] skip = null;
			if (tracked && !BagLedger.TryMakeMover(serverBag, job.Slots, out movingBag, out skip))
			{
				return RejectTracked(world, origin, player, sourceBag, "bagSize", job.Slots, job.EntityId, job.Token);
			}

			if (!sawCart)
			{
				return RejectTracked(world, origin, player, sourceBag, "noCart", tracked ? job.Slots : null, job.EntityId, job.Token);
			}

			PlatformUserIdentifierAbs playerId = StorageUtil.GetPlayerId(player);
			var validChests = new List<NearbyScanner.ChestTarget>();
			if (chests != null)
			{
				foreach (var chest in chests)
				{
					if (chest.TileEntity == null)
					{
						continue;
					}

					if (StorageUtil.IsInUse(chest.TileEntity))
					{
						continue;
					}

					if (StorageUtil.TryAsLock(chest.TileEntity, out ILockable lockable) && !StorageUtil.CanPlayerOpenLock(lockable, playerId))
					{
						continue;
					}

					validChests.Add(chest);
				}
			}

			if (validChests.Count == 0)
			{
				return RejectTracked(world, origin, player, sourceBag, "noChests", tracked ? job.Slots : null, job.EntityId, job.Token);
			}

			ItemStack[] beforeMove = tracked ? BagSync.CloneSlots(BagAccess.GetSlots(movingBag)) : null;
			BagLedger.TrackedMove deposits = tracked ? new BagLedger.TrackedMove() : null;
			int moved = 0;

			foreach (var chest in validChests)
			{
				if (!StorageUtil.CanWriteNow(world, chest.TileEntity))
				{
					continue;
				}

				ItemStack[] beforeChest = BagSync.CloneSlots(chest.Storage.Items);
				int count = ItemMover.MoveLikeItemsFromBag(movingBag, chest.Storage, true, skip);
				if (count < 1)
				{
					continue;
				}

				moved += count;
				if (tracked)
				{
					BagLedger.NoteChest(deposits, chest.Pos, beforeChest, chest.Storage.Items);
				}

				StorageUtil.MarkModified(chest.TileEntity, chest.Storage);
			}

			if (tracked)
			{
				ItemStack[] result = BagLedger.BuildResult(job.Slots, beforeMove, BagAccess.GetSlots(movingBag));
				if (moved > 0)
				{
					BagLedger.Commit(player, sourceEntity, job.Slots, result, deposits, moved, IsEmptyUnlocked(result, serverBag), job.Token);
					BagSync.SendSlots(player, result, sourceEntity == null ? 0 : sourceEntity.entityId, false, job.Token);
				}
				else
				{
					BagSync.SendSlots(player, job.Slots, sourceEntity == null ? 0 : sourceEntity.entityId, true, job.Token);
					NotifyCloseSort(world, origin, player.entityId, 0, false);
				}

				Log.Info("SortingCart bag: moved=" + moved + " chests=" + validChests.Count + " tracked=1");
				return moved;
			}

			if (moved > 0 && sourceEntity == null)
			{
				BagAccess.OnBackpackChanged(sourceBag);
				if (player is EntityPlayerLocal localPlayer)
				{
					localPlayer.bPlayerStatsChanged = true;
				}
			}

			// Vehicle and drone vanilla sync replaces the bag object. The open
			// storage window keeps the old object, so the items stay on screen.
			// The slot package writes into the window's bag instead.
			BagSync.SendToOwner(player, sourceBag, sourceEntity == null ? 0 : sourceEntity.entityId);

			bool bagEmptyOfUnlocked = IsBagEmptyOfUnlocked(sourceBag);
			NotifyCloseSort(world, origin, player.entityId, moved, bagEmptyOfUnlocked);
			Log.Info("SortingCart bag: moved=" + moved + " chests=" + validChests.Count + " bag=" + CountUnlocked(sourceBag));
			return moved;
		}

		private static bool IsRepeatSnapshot(int playerId, ItemStack[] slots)
		{
			int hash = HashSlots(slots);
			float now = Time.unscaledTime;
			return RecentBackpacks.TryGetValue(playerId, out RecentSort prev)
				&& prev.Hash == hash
				&& now - prev.Time < 2f;
		}

		private static void RememberSnapshot(int playerId, ItemStack[] slots)
		{
			RecentBackpacks[playerId] = new RecentSort
			{
				Hash = HashSlots(slots),
				Time = Time.unscaledTime
			};
		}

		private static int HashSlots(ItemStack[] slots)
		{
			int hash = 17;
			if (slots == null)
			{
				return hash;
			}

			for (int i = 0; i < slots.Length; i++)
			{
				ItemStack slot = slots[i];
				int type = 0;
				int count = 0;
				if (slot != null && !slot.IsEmpty())
				{
					ItemValue value = StackAccess.Value(slot);
					type = value == null ? 0 : value.type;
					count = StackAccess.Count(slot);
				}

				hash = unchecked(hash * 31 + type);
				hash = unchecked(hash * 31 + count);
			}

			return hash;
		}

		private static int RejectTracked(World world, Vector3i origin, EntityPlayer player, Bag bag, string reason, ItemStack[] snapshot, int entityId, int token)
		{
			if (snapshot != null && snapshot.Length > 0)
			{
				BagSync.SendSlots(player, snapshot, entityId, true, token);
			}

			return NothingSorted(world, origin, player, bag, reason);
		}

		private static bool IsEmptyUnlocked(ItemStack[] slots, Bag locks)
		{
			if (slots == null)
			{
				return true;
			}

			for (int i = 0; i < slots.Length; i++)
			{
				if (locks != null && StorageUtil.IsBagSlotLocked(locks, i))
				{
					continue;
				}

				if (slots[i] != null && !slots[i].IsEmpty())
				{
					return false;
				}
			}

			return true;
		}

		internal static void NotifySort(EntityPlayer player, int moved, bool sourceEmpty)
		{
			if (player == null)
			{
				return;
			}

			NotifyCloseSort(GameManager.Instance?.World, new Vector3i(player.position), player.entityId, moved, sourceEmpty);
		}

		private static int NothingSorted(World world, Vector3i origin, EntityPlayer player, Bag sourceBag, string reason)
		{
			Log.Info("SortingCart bag: moved=0 " + reason + " bag=" + CountUnlocked(sourceBag));
			NotifyCloseSort(world, origin, player.entityId, 0, false);
			return 0;
		}

		private static int CountUnlocked(Bag bag)
		{
			ItemStack[] slots = BagAccess.GetSlots(bag);
			if (slots == null)
			{
				return 0;
			}

			int count = 0;
			for (int i = 0; i < slots.Length; i++)
			{
				if (StorageUtil.IsBagSlotLocked(bag, i))
				{
					continue;
				}

				if (slots[i] != null && !slots[i].IsEmpty())
				{
					count++;
				}
			}

			return count;
		}

		private static bool IsBagEmptyOfUnlocked(Bag bag)
		{
			if (bag == null)
			{
				return true;
			}

			ItemStack[] slots = BagAccess.GetSlots(bag);
			if (slots == null)
			{
				return true;
			}

			for (int i = 0; i < slots.Length; i++)
			{
				if (StorageUtil.IsBagSlotLocked(bag, i))
				{
					continue;
				}

				if (slots[i] != null && !slots[i].IsEmpty())
				{
					return false;
				}
			}

			return true;
		}

		private static void NotifyCloseSort(World world, Vector3i boxPos, int playerId, int moved, bool boxEmpty)
		{
			if (world == null)
			{
				return;
			}

			string key = moved <= 0
				? "agfSortingCartNothingSorted"
				: boxEmpty
					? "agfSortingCartAllSorted"
					: "agfSortingCartSomeSorted";
			string text = Localization.Get(key);
			if (string.IsNullOrEmpty(text) || text == key)
			{
				text = moved <= 0 ? "Nothing sorted" : boxEmpty ? "All sorted" : "Some sorted";
			}

			if (world.GetEntity(playerId) is EntityPlayer player)
			{
				GameManager.ShowTooltipMP(player, text);
			}

			if (moved > 0)
			{
				GameManager.Instance.PlaySoundAtPositionServer(
					boxPos.ToVector3() + Vector3.one * 0.5f,
					"vehicle_storage_close",
					AudioRolloffMode.Logarithmic,
					5);
			}
		}
	}
}
