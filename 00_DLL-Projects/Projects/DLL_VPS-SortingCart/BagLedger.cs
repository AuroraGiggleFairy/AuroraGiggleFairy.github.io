using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;

namespace SortingCart
{
	// Backpack saves on a dedicated server live in PlayerDataFile.bagData, not on
	// the player entity. The entity bag stays at the login copy. Vehicle and drone
	// storage are the opposite while the window is open: the client window is the
	// editor, and a late sync writes that window back over the server.
	//
	// The button sort deposits only the overlap of those two copies, then keeps
	// the saved copy on the post-sort bag until the client confirms. A stale
	// inventory or vehicle sync that still has the pre-sort bag is put back.
	// If the client never confirms, the deposits are pulled back out of the chests.
	internal static class BagLedger
	{
		private const float ConfirmSeconds = 8f;
		private const float StaleSeconds = 2f;

		internal struct Deposit
		{
			public Vector3i Pos;
			public int Slot;
			public int Type;
			public int Added;
		}

		private sealed class Guard
		{
			public int PlayerId;
			public int SourceEntityId;
			public int SnapshotHash;
			public ItemStack[] Snapshot;
			public ItemStack[] Post;
			public List<Deposit> Deposits;
			public int Moved;
			public int Token;
			public bool SourceEmpty;
			public float Deadline;
			public bool Done;
			public float StaleUntil;
		}

		private static readonly Dictionary<int, Guard> Open = new Dictionary<int, Guard>();
		private static bool restoring;

		internal static bool IsOpen(int playerId)
		{
			return Open.TryGetValue(playerId, out Guard guard) && guard != null && !guard.Done;
		}

		internal static void Tick()
		{
			if (!StorageUtil.IsServer() || Open.Count == 0)
			{
				return;
			}

			float now = UnityEngine.Time.unscaledTime;
			List<int> due = null;
			foreach (KeyValuePair<int, Guard> pair in Open)
			{
				Guard guard = pair.Value;
				if (guard == null || guard.Done || now < guard.Deadline)
				{
					continue;
				}

				if (due == null)
				{
					due = new List<int>();
				}

				due.Add(pair.Key);
			}

			if (due == null)
			{
				return;
			}

			for (int i = 0; i < due.Count; i++)
			{
				if (Open.TryGetValue(due[i], out Guard guard))
				{
					Cancel(guard, "timeout");
				}
			}
		}

		internal static bool TryMakeMover(Bag serverBag, ItemStack[] snapshot, out Bag mover, out bool[] skip)
		{
			mover = null;
			skip = null;
			ItemStack[] serverSlots = BagAccess.GetSlots(serverBag);
			if (serverBag == null || serverSlots == null || snapshot == null || serverSlots.Length != snapshot.Length || serverSlots.Length < 1)
			{
				return false;
			}

			mover = new Bag(new Vector2i(serverSlots.Length, 1), serverBag.StackLocation, null);
			BagAccess.SetSlots(mover, BagSync.CloneSlots(serverSlots));
			PackedBoolArray locks = BagAccess.LockedSlots(serverBag);
			if (locks != null)
			{
				mover.ItemGrid?.SetSlotLocks(locks.Clone());
			}

			skip = new bool[serverSlots.Length];
			for (int i = 0; i < serverSlots.Length; i++)
			{
				if (StorageUtil.IsBagSlotLocked(serverBag, i))
				{
					skip[i] = true;
					continue;
				}

				int serverType = TypeOf(serverSlots[i]);
				int clientType = TypeOf(snapshot[i]);
				if (serverType != clientType)
				{
					skip[i] = true;
					continue;
				}

				int agreed = Math.Min(CountOf(serverSlots[i]), CountOf(snapshot[i]));
				int have = CountOf(serverSlots[i]);
				if (agreed < have)
				{
					BagAccess.SetSlot(mover, i, agreed <= 0 ? ItemStack.Empty : new ItemStack(StackAccess.Value(serverSlots[i]).Clone(), agreed));
				}
			}

			return true;
		}

		internal static Bag LoadSaved(EntityPlayer player)
		{
			PlayerDataFile file = FileOf(player);
			if (file?.bagData == null || file.bagData.Length < 2)
			{
				return null;
			}

			Bag bag = new Bag(new Vector2i(1, 1), XUiC_ItemStack.StackLocationTypes.Backpack, null);
			try
			{
				byte[] bytes = file.bagData.ToArray();
				using (MemoryStream copy = new MemoryStream(bytes, false))
				{
					StreamUtils.FromBlob(copy, reader =>
					{
						bag.ReadInto(reader, StreamModeRead.Persistency);
					});
				}
			}
			catch (Exception ex)
			{
				Log.Error("saved bag read", ex);
				return null;
			}

			return BagAccess.GetSlots(bag) == null ? null : bag;
		}

		internal sealed class TrackedMove
		{
			internal readonly List<Deposit> deposits = new List<Deposit>();
		}

		internal static void NoteChest(TrackedMove tracked, Vector3i pos, ItemStack[] before, ItemStack[] after)
		{
			List<Deposit> deposits = tracked?.deposits;
			if (deposits == null || before == null || after == null)
			{
				return;
			}

			int count = before.Length < after.Length ? before.Length : after.Length;
			for (int i = 0; i < count; i++)
			{
				int beforeType = TypeOf(before[i]);
				int afterType = TypeOf(after[i]);
				int beforeCount = CountOf(before[i]);
				int afterCount = CountOf(after[i]);
				if (afterType < 1 || afterCount <= beforeCount)
				{
					continue;
				}

				if (beforeType != 0 && beforeType != afterType)
				{
					continue;
				}

				deposits.Add(new Deposit
				{
					Pos = pos,
					Slot = i,
					Type = afterType,
					Added = afterCount - beforeCount
				});
			}
		}

		internal static ItemStack[] BuildResult(ItemStack[] snapshot, ItemStack[] before, ItemStack[] after)
		{
			ItemStack[] result = new ItemStack[snapshot.Length];
			for (int i = 0; i < snapshot.Length; i++)
			{
				ItemStack source = snapshot[i] == null || snapshot[i].IsEmpty() ? ItemStack.Empty : snapshot[i].Clone();
				int removed = 0;
				if (before != null && after != null && i < before.Length && i < after.Length && TypeOf(before[i]) == TypeOf(after[i]))
				{
					removed = CountOf(before[i]) - CountOf(after[i]);
					if (removed < 0)
					{
						removed = 0;
					}
				}

				int have = CountOf(source);
				int next = have - removed;
				if (next <= 0 || TypeOf(source) < 1)
				{
					result[i] = ItemStack.Empty;
				}
				else
				{
					StackAccess.SetCount(source, next);
					result[i] = source;
				}
			}

			return result;
		}

		internal static void Commit(EntityPlayer player, Entity source, ItemStack[] snapshot, ItemStack[] result, TrackedMove tracked, int moved, bool sourceEmpty, int token)
		{
			if (player == null || snapshot == null || result == null)
			{
				return;
			}

			if (Open.TryGetValue(player.entityId, out Guard previous))
			{
				Cancel(previous, "replaced");
			}

			ApplySaved(player, source, result);
			Open[player.entityId] = new Guard
			{
				PlayerId = player.entityId,
				SourceEntityId = source == null ? 0 : source.entityId,
				SnapshotHash = HashSlots(snapshot),
				Snapshot = BagSync.CloneSlots(snapshot),
				Post = BagSync.CloneSlots(result),
				Deposits = tracked?.deposits ?? new List<Deposit>(),
				Moved = moved,
				Token = token,
				SourceEmpty = sourceEmpty,
				Deadline = UnityEngine.Time.unscaledTime + ConfirmSeconds
			};
			Log.Info("SortingCart hold player=" + player.entityId + " moved=" + moved + " deposits=" + (tracked == null ? 0 : tracked.deposits.Count));
		}

		internal static void Ack(EntityPlayer player, ItemStack[] leftovers)
		{
			if (player == null || !Open.TryGetValue(player.entityId, out Guard guard) || guard.Done)
			{
				return;
			}

			int pulled = Pull(guard.Deposits, leftovers);
			guard.Done = true;
			guard.StaleUntil = UnityEngine.Time.unscaledTime + StaleSeconds;
			int left = guard.Moved - pulled;
			if (left < 0)
			{
				left = 0;
			}

			SortOperations.NotifySort(player, left, left > 0 && guard.SourceEmpty && pulled == 0);
			Log.Info("SortingCart confirm player=" + player.entityId + " left=" + left + " pulled=" + pulled);
		}

		internal static void KeepSaved(ClientInfo sender)
		{
			if (restoring || sender?.latestPlayerData == null || !StorageUtil.IsServer())
			{
				return;
			}

			if (!Open.TryGetValue(sender.entityId, out Guard guard) || guard.SourceEntityId != 0)
			{
				return;
			}

			if (guard.Done && UnityEngine.Time.unscaledTime > guard.StaleUntil)
			{
				Open.Remove(sender.entityId);
				return;
			}

			int hash = HashSaved(sender.latestPlayerData);
			if (hash != guard.SnapshotHash)
			{
				return;
			}

			WriteSaved(sender, guard.Post);
		}

		internal static void RestoreVehicles()
		{
			if (restoring || !StorageUtil.IsServer() || Open.Count == 0)
			{
				return;
			}

			World world = GameManager.Instance?.World;
			if (world == null)
			{
				return;
			}

			foreach (KeyValuePair<int, Guard> pair in Open)
			{
				Guard guard = pair.Value;
				if (guard == null || guard.SourceEntityId == 0)
				{
					continue;
				}

				if (guard.Done && UnityEngine.Time.unscaledTime > guard.StaleUntil)
				{
					continue;
				}

				Entity entity = world.GetEntity(guard.SourceEntityId);
				ItemStack[] slots = BagAccess.GetSlots(entity?.bag);
				if (slots == null || HashSlots(slots) != guard.SnapshotHash)
				{
					continue;
				}

				restoring = true;
				try
				{
					BagAccess.SetSlots(entity.bag, BagSync.CloneSlots(guard.Post));
				}
				finally
				{
					restoring = false;
				}
			}
		}

		internal static int Remember(int sourceEntityId, ItemStack[] slots)
		{
			PendingEntity = sourceEntityId;
			PendingSlots = BagSync.CloneSlots(slots);
			pendingToken = ++nextToken;
			return pendingToken;
		}

		internal static ItemStack[] ClientAccept(EntityPlayerLocal player, int sourceEntityId, ItemStack[] incoming, bool replaceAll, int token, Bag currentBag, out ItemStack[] leftovers)
		{
			leftovers = new ItemStack[0];
			bool stale = token != 0 && pendingToken != 0 && token != pendingToken;
			if (stale && !(replaceAll && PendingSlots == null))
			{
				leftovers = null;
				return null;
			}

			ItemStack[] result = BagSync.CloneSlots(incoming) ?? new ItemStack[0];
			if (replaceAll || PendingSlots == null || currentBag == null)
			{
				PendingSlots = null;
				return result;
			}

			ItemStack[] current = BagAccess.GetSlots(currentBag);
			if (current == null || PendingSlots.Length != result.Length || current.Length != result.Length)
			{
				PendingSlots = null;
				return result;
			}

			if (HashSlots(current) == HashSlots(result))
			{
				PendingSlots = null;
				PendingEntity = 0;
				return BagSync.CloneSlots(current);
			}

			int[] need = new int[result.Length];
			var byType = new Dictionary<int, int>();
			for (int i = 0; i < result.Length; i++)
			{
				if (TypeOf(PendingSlots[i]) != TypeOf(result[i]))
				{
					continue;
				}

				int removed = CountOf(PendingSlots[i]) - CountOf(result[i]);
				if (removed > 0)
				{
					need[i] = removed;
					int type = TypeOf(PendingSlots[i]);
					byType.TryGetValue(type, out int have);
					byType[type] = have + removed;
				}
			}

			ItemStack[] applied = BagSync.CloneSlots(current);
			for (int i = 0; i < applied.Length; i++)
			{
				int type = TypeOf(PendingSlots[i]);
				if (need[i] < 1 || TypeOf(applied[i]) != type)
				{
					continue;
				}

				int take = Math.Min(need[i], CountOf(applied[i]));
				applied[i] = take >= CountOf(applied[i]) ? ItemStack.Empty : new ItemStack(StackAccess.Value(applied[i]).Clone(), CountOf(applied[i]) - take);
				need[i] -= take;
				byType[type] = byType[type] - take;
			}

			for (int i = 0; i < applied.Length; i++)
			{
				int type = TypeOf(applied[i]);
				if (type < 1 || !byType.TryGetValue(type, out int left) || left < 1)
				{
					continue;
				}

				int take = Math.Min(left, CountOf(applied[i]));
				applied[i] = take >= CountOf(applied[i]) ? ItemStack.Empty : new ItemStack(StackAccess.Value(applied[i]).Clone(), CountOf(applied[i]) - take);
				byType[type] = left - take;
			}

			if (sourceEntityId == 0 && player != null)
			{
				TakeFromToolbelt(player, byType);
				TakeFromDrag(player, byType);
			}

			leftovers = Pack(byType);
			PendingSlots = null;
			PendingEntity = 0;
			return applied;
		}

		internal static void SendAck(ItemStack[] leftovers)
		{
			if (StorageUtil.IsServer())
			{
				return;
			}

			ConnectionManager manager = SingletonMonoBehaviour<ConnectionManager>.Instance;
			if (manager == null)
			{
				return;
			}

			NetPackageSortingCartSortRequest package = PackageEmit.Take<NetPackageSortingCartSortRequest>();
			if (package == null)
			{
				return;
			}

			manager.SendToServer(package.Setup(2, 0, leftovers ?? new ItemStack[0]));
		}

		internal static void Install(Harmony harmony)
		{
			Type dronePackage = AccessTools.Inner(typeof(EntityDrone), "NetPackageDroneDataSync")
				?? AccessTools.TypeByName("NetPackageDroneDataSync");
			System.Reflection.MethodInfo process = dronePackage?.GetMethod("ProcessPackage", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
			if (process == null)
			{
				return;
			}

			harmony.Patch(process, postfix: new HarmonyMethod(typeof(BagLedger), nameof(RestoreVehicles)));
		}

		private static int PendingEntity;
		private static int pendingToken;
		private static int nextToken;
		private static ItemStack[] PendingSlots;

		private static void Cancel(Guard guard, string reason)
		{
			if (guard == null)
			{
				return;
			}

			Pull(guard.Deposits, null);
			ItemStack[] finalSlots = RemainingBag(guard);
			EntityPlayer player = GameManager.Instance?.World?.GetEntity(guard.PlayerId) as EntityPlayer;
			Entity source = guard.SourceEntityId == 0 ? null : GameManager.Instance?.World?.GetEntity(guard.SourceEntityId);
			if (player != null)
			{
				ApplySaved(player, source, finalSlots);
				BagSync.SendSlots(player, finalSlots, guard.SourceEntityId, true, guard.Token);
				SortOperations.NotifySort(player, 0, false);
			}

			guard.Post = BagSync.CloneSlots(finalSlots);
			guard.Done = true;
			guard.StaleUntil = UnityEngine.Time.unscaledTime + StaleSeconds;
			Log.Info("SortingCart undo player=" + guard.PlayerId + " " + reason);
		}

		private static ItemStack[] RemainingBag(Guard guard)
		{
			ItemStack[] finalSlots = BagSync.CloneSlots(guard.Snapshot) ?? new ItemStack[0];
			if (guard.Deposits == null)
			{
				return finalSlots;
			}

			for (int i = 0; i < guard.Deposits.Count; i++)
			{
				Deposit deposit = guard.Deposits[i];
				if (deposit.Added < 1)
				{
					continue;
				}

				RemoveType(finalSlots, deposit.Type, deposit.Added);
			}

			return finalSlots;
		}

		private static int Pull(List<Deposit> deposits, ItemStack[] onlyThese)
		{
			if (deposits == null)
			{
				return 0;
			}

			Dictionary<int, int> limits = null;
			if (onlyThese != null)
			{
				limits = new Dictionary<int, int>();
				for (int i = 0; i < onlyThese.Length; i++)
				{
					int type = TypeOf(onlyThese[i]);
					if (type < 1)
					{
						continue;
					}

					limits.TryGetValue(type, out int have);
					limits[type] = have + CountOf(onlyThese[i]);
				}
			}

			int pulled = 0;
			for (int i = deposits.Count - 1; i >= 0; i--)
			{
				Deposit deposit = deposits[i];
				if (deposit.Added < 1)
				{
					continue;
				}

				int want = deposit.Added;
				if (limits != null)
				{
					if (!limits.TryGetValue(deposit.Type, out int left) || left < 1)
					{
						continue;
					}

					want = left < want ? left : want;
				}

				int got = PullOne(deposit, want);
				if (got < 1)
				{
					continue;
				}

				deposit.Added -= got;
				deposits[i] = deposit;
				pulled += got;
				if (limits != null)
				{
					limits[deposit.Type] = limits[deposit.Type] - got;
				}
			}

			return pulled;
		}

		private static int PullOne(Deposit deposit, int want)
		{
			World world = GameManager.Instance?.World;
			TileEntity tile = world?.GetTileEntity(deposit.Pos);
			if (!StorageUtil.CanWriteNow(world, tile) || !StorageUtil.TryAsContainer(tile, out StorageBox storage) || storage.Items == null)
			{
				return 0;
			}

			int left = want;
			if (deposit.Slot >= 0 && deposit.Slot < storage.Items.Length)
			{
				left -= TakeSlot(storage, deposit.Slot, deposit.Type, left);
			}

			for (int i = 0; i < storage.Items.Length && left > 0; i++)
			{
				left -= TakeSlot(storage, i, deposit.Type, left);
			}

			int got = want - left;
			if (got > 0)
			{
				StorageUtil.MarkModified(tile, storage);
			}

			return got;
		}

		private static int TakeSlot(StorageBox storage, int index, int type, int want)
		{
			if (want < 1 || storage.IsSlotLocked(index))
			{
				return 0;
			}

			ItemStack slot = storage.Items[index];
			if (TypeOf(slot) != type)
			{
				return 0;
			}

			int have = CountOf(slot);
			int take = have < want ? have : want;
			if (take < 1)
			{
				return 0;
			}

			storage.SetItemSilent(index, take >= have ? ItemStack.Empty : new ItemStack(StackAccess.Value(slot).Clone(), have - take));
			return take;
		}

		private static void ApplySaved(EntityPlayer player, Entity source, ItemStack[] slots)
		{
			if (source?.bag != null)
			{
				ItemStack[] current = BagAccess.GetSlots(source.bag);
				if (current != null && slots != null && current.Length == slots.Length)
				{
					restoring = true;
					try
					{
						BagAccess.SetSlots(source.bag, BagSync.CloneSlots(slots));
					}
					finally
					{
						restoring = false;
					}
				}

				return;
			}

			ClientInfo info = InfoOf(player);
			if (info == null)
			{
				if (player?.bag != null)
				{
					ItemStack[] current = BagAccess.GetSlots(player.bag);
					if (current != null && slots != null && current.Length == slots.Length)
					{
						BagAccess.SetSlots(player.bag, BagSync.CloneSlots(slots));
					}
				}

				return;
			}

			WriteSaved(info, slots);
			ItemStack[] entitySlots = BagAccess.GetSlots(player.bag);
			if (entitySlots != null && slots != null && entitySlots.Length == slots.Length)
			{
				BagAccess.SetSlots(player.bag, BagSync.CloneSlots(slots));
			}
		}

		private static void WriteSaved(ClientInfo info, ItemStack[] slots)
		{
			if (info?.latestPlayerData == null || slots == null)
			{
				return;
			}

			Bag bag = new Bag(new Vector2i(slots.Length < 1 ? 1 : slots.Length, 1), XUiC_ItemStack.StackLocationTypes.Backpack, null);
			BagAccess.SetSlots(bag, BagSync.CloneSlots(slots));
			try
			{
				info.latestPlayerData.bagData = StreamUtils.ToBlob(writer => bag.Write(writer, StreamModeWrite.Persistency));
				info.latestPlayerData.bModifiedSinceLastSave = true;
				if (info.InternalId != null)
				{
					info.latestPlayerData.Save(GameIO.GetPlayerDataDir(), info.InternalId.CombinedString);
				}
			}
			catch (Exception ex)
			{
				Log.Error("saved bag write", ex);
			}
		}

		private static int HashSaved(PlayerDataFile file)
		{
			if (file?.bagData == null || file.bagData.Length < 2)
			{
				return 0;
			}

			Bag bag = new Bag(new Vector2i(1, 1), XUiC_ItemStack.StackLocationTypes.Backpack, null);
			try
			{
				byte[] bytes = file.bagData.ToArray();
				using (MemoryStream copy = new MemoryStream(bytes, false))
				{
					StreamUtils.FromBlob(copy, reader =>
					{
						bag.ReadInto(reader, StreamModeRead.Persistency);
					});
				}
			}
			catch (Exception)
			{
				return 0;
			}

			return HashSlots(BagAccess.GetSlots(bag));
		}

		private static void TakeFromToolbelt(EntityPlayer player, Dictionary<int, int> byType)
		{
			if (player?.inventory == null || byType == null)
			{
				return;
			}

			List<int> types = new List<int>(byType.Keys);
			for (int i = 0; i < types.Count; i++)
			{
				int type = types[i];
				if (type < 1 || !byType.TryGetValue(type, out int need) || need < 1)
				{
					continue;
				}

				int removed = player.inventory.DecItem(new ItemValue(type), need, false, null);
				byType[type] = need - removed;
			}
		}

		private static void TakeFromDrag(EntityPlayer player, Dictionary<int, int> byType)
		{
			if (!(player is EntityPlayerLocal local) || local.DragAndDropItem == null || local.DragAndDropItem.IsEmpty())
			{
				return;
			}

			int type = TypeOf(local.DragAndDropItem);
			if (type < 1 || !byType.TryGetValue(type, out int need) || need < 1)
			{
				return;
			}

			int have = CountOf(local.DragAndDropItem);
			int take = have < need ? have : need;
			local.DragAndDropItem = take >= have
				? ItemStack.Empty
				: new ItemStack(StackAccess.Value(local.DragAndDropItem).Clone(), have - take);
			byType[type] = need - take;
		}

		private static ItemStack[] Pack(Dictionary<int, int> byType)
		{
			if (byType == null || byType.Count == 0)
			{
				return new ItemStack[0];
			}

			var stacks = new List<ItemStack>();
			foreach (KeyValuePair<int, int> pair in byType)
			{
				if (pair.Key > 0 && pair.Value > 0)
				{
					stacks.Add(new ItemStack(new ItemValue(pair.Key), pair.Value));
				}
			}

			return stacks.ToArray();
		}

		private static void RemoveType(ItemStack[] slots, int type, int count)
		{
			int left = count;
			for (int i = 0; i < slots.Length && left > 0; i++)
			{
				if (TypeOf(slots[i]) != type)
				{
					continue;
				}

				int have = CountOf(slots[i]);
				int take = have < left ? have : left;
				slots[i] = take >= have ? ItemStack.Empty : new ItemStack(StackAccess.Value(slots[i]).Clone(), have - take);
				left -= take;
			}
		}

		private static ClientInfo InfoOf(EntityPlayer player)
		{
			if (player == null || player is EntityPlayerLocal)
			{
				return null;
			}

			return SingletonMonoBehaviour<ConnectionManager>.Instance?.Clients?.ForEntityId(player.entityId);
		}

		private static PlayerDataFile FileOf(EntityPlayer player)
		{
			return InfoOf(player)?.latestPlayerData;
		}

		private static int TypeOf(ItemStack slot)
		{
			if (slot == null || slot.IsEmpty())
			{
				return 0;
			}

			ItemValue value = StackAccess.Value(slot);
			return value == null || value.type < 1 ? 0 : value.type;
		}

		private static int CountOf(ItemStack slot)
		{
			return TypeOf(slot) < 1 ? 0 : StackAccess.Count(slot);
		}

		internal static int HashSlots(ItemStack[] slots)
		{
			int hash = 17;
			if (slots == null)
			{
				return hash;
			}

			for (int i = 0; i < slots.Length; i++)
			{
				hash = unchecked(hash * 31 + TypeOf(slots[i]));
				hash = unchecked(hash * 31 + CountOf(slots[i]));
			}

			return hash;
		}
	}

	// Keeps the Sorting Cart bag record when player inventory is saved.
	[HarmonyPatch(typeof(NetPackagePlayerInventory), nameof(NetPackagePlayerInventory.ProcessPackage))]
	internal static class Patch_PlayerInventorySave
	{
		public static void Postfix(NetPackagePlayerInventory __instance)
		{
			BagLedger.KeepSaved(__instance?.Sender);
		}
	}

	// Keeps the Sorting Cart bag record when player data is saved.
	[HarmonyPatch(typeof(NetPackagePlayerData), nameof(NetPackagePlayerData.ProcessPackage))]
	internal static class Patch_PlayerDataSave
	{
		public static void Postfix(NetPackagePlayerData __instance)
		{
			BagLedger.KeepSaved(__instance?.Sender);
		}
	}

	// Restores vehicle bags after a vehicle sync.
	[HarmonyPatch(typeof(NetPackageVehicleDataSync), nameof(NetPackageVehicleDataSync.ProcessPackage))]
	internal static class Patch_VehicleBagSync
	{
		public static void Postfix()
		{
			BagLedger.RestoreVehicles();
		}
	}
}
