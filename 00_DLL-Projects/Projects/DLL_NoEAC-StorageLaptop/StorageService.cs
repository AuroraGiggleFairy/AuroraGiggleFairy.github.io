using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

// Storage Laptop server service: finds storage in reach and claims or releases it safely.
namespace StorageLaptop
{
	public sealed class StorageRow
	{
		public string ItemName;
		public int Quality;
		public int Count;
		public bool Locked;
		public bool HasDurability;
		public float DurabilityFill;
		public Vector3i ChestPos;
		public string ChestBlock;
		public int Distance;
		public int Slot = -1;
		public ItemValue Display;
	}

	public static class StorageService
	{
		public const byte StatusOk = 0;
		public const byte StatusBagFull = 1;
		public const byte StatusNoPower = 2;
		public const byte StatusInUse = 3;
		public const byte StatusTooFar = 4;
		public const byte StatusWait = 5;

		// Far enough for a player standing at the laptop, including a lagging dedicated-server position.
		public const float MaxUseDistance = 16f;

		private static readonly Dictionary<Vector3i, int> occupants = new Dictionary<Vector3i, int>();
		private static readonly Dictionary<int, List<Delivery>> deliveries = new Dictionary<int, List<Delivery>>();
		private static readonly FastTags<TagGroup.Global> LandClaimTag = FastTags<TagGroup.Global>.Parse("landclaim");

		private const int MaxPendingDeliveries = 3;

		private struct SlotRef
		{
			public TileEntity Tile;
			public TEFeatureStorage Storage;
			public int Slot;
			public Vector3i Pos;
			public int Distance;
			public ItemStack Stack;
		}

		private struct ContainerRef
		{
			public TileEntity Tile;
			public TEFeatureStorage Storage;
			public Vector3i Pos;
			public int Distance;
			public bool InUse;
		}

		private sealed class Delivery
		{
			public int RequestId;
			public Vector3i Origin;
			public List<ItemStack> Items;
		}

		public static bool IsServer()
		{
			ConnectionManager manager = SingletonMonoBehaviour<ConnectionManager>.Instance;
			return manager != null && manager.IsServer;
		}

		public static bool WithinReach(EntityPlayer player, Vector3i origin)
		{
			if (player == null)
			{
				return false;
			}

			Vector3 center = origin.ToVector3() + new Vector3(0.5f, 0.5f, 0.5f);
			return (player.position - center).sqrMagnitude <= MaxUseDistance * MaxUseDistance;
		}

		public static bool TryClaim(World world, Vector3i pos, int entityId)
		{
			if (entityId < 0)
			{
				return false;
			}

			if (occupants.TryGetValue(pos, out int current) && current != entityId && IsOnline(world, current))
			{
				return false;
			}

			occupants[pos] = entityId;
			SetBusy(world, pos, true);
			return true;
		}

		public static bool IsOccupant(World world, Vector3i pos, int entityId)
		{
			if (!occupants.TryGetValue(pos, out int current))
			{
				return false;
			}

			if (!IsOnline(world, current))
			{
				occupants.Remove(pos);
				SetBusy(world, pos, false);
				return false;
			}

			return current == entityId;
		}

		public static void Release(World world, Vector3i pos, int entityId)
		{
			if (!occupants.TryGetValue(pos, out int current) || current != entityId)
			{
				return;
			}

			occupants.Remove(pos);
			SetBusy(world, pos, false);
		}

		public static void ReleasePlayer(int entityId)
		{
			if (entityId < 0)
			{
				return;
			}

			World world = GameManager.Instance?.World;
			List<Vector3i> drop = new List<Vector3i>();
			foreach (KeyValuePair<Vector3i, int> pair in occupants)
			{
				if (pair.Value == entityId)
				{
					drop.Add(pair.Key);
				}
			}

			for (int i = 0; i < drop.Count; i++)
			{
				occupants.Remove(drop[i]);
				SetBusy(world, drop[i], false);
			}

			// The client is gone, so a delivery it never confirmed goes back into storage.
			if (deliveries.TryGetValue(entityId, out List<Delivery> pending))
			{
				deliveries.Remove(entityId);
				EntityPlayer player = world != null ? world.GetEntity(entityId) as EntityPlayer : null;
				for (int i = 0; i < pending.Count; i++)
				{
					PutBack(world, pending[i].Origin, player, pending[i].Items);
				}
			}
		}

		public static int PendingCount(int entityId)
		{
			return deliveries.TryGetValue(entityId, out List<Delivery> pending) ? pending.Count : 0;
		}

		public static bool DeliveryBusy(int entityId)
		{
			return PendingCount(entityId) >= MaxPendingDeliveries;
		}

		public static void HoldDelivery(int entityId, int requestId, Vector3i origin, List<ItemStack> items)
		{
			if (entityId < 0 || items == null || items.Count == 0)
			{
				return;
			}

			if (!deliveries.TryGetValue(entityId, out List<Delivery> pending))
			{
				pending = new List<Delivery>();
				deliveries[entityId] = pending;
			}

			var copy = new List<ItemStack>(items.Count);
			for (int i = 0; i < items.Count; i++)
			{
				if (items[i] != null && !items[i].IsEmpty())
				{
					copy.Add(items[i].Clone());
				}
			}

			if (copy.Count == 0)
			{
				return;
			}

			pending.Add(new Delivery
			{
				RequestId = requestId,
				Origin = origin,
				Items = copy
			});
		}

		public static void AckDelivery(World world, EntityPlayer player, int requestId, ItemStack[] leftovers)
		{
			if (player == null || !deliveries.TryGetValue(player.entityId, out List<Delivery> pending))
			{
				return;
			}

			Delivery held = null;
			for (int i = 0; i < pending.Count; i++)
			{
				if (pending[i].RequestId == requestId)
				{
					held = pending[i];
					pending.RemoveAt(i);
					break;
				}
			}

			if (pending.Count == 0)
			{
				deliveries.Remove(player.entityId);
			}

			if (held == null)
			{
				return;
			}

			PutBack(world, held.Origin, player, TakeMatching(held.Items, leftovers));
		}

		public static List<StorageRow> Scan(World world, Vector3i origin, EntityPlayer player, out int accessible, out int owned)
		{
			accessible = 0;
			owned = 0;
			var rows = new List<StorageRow>();
			if (world == null || player == null || !TryGetBounds(origin, out Vector3i min, out Vector3i max, out List<Vector3i> claims))
			{
				return rows;
			}

			List<ContainerRef> containers = FindContainers(world, origin, min, max, claims, player);
			var groups = new Dictionary<string, StorageRow>();
			for (int c = 0; c < containers.Count; c++)
			{
				ContainerRef container = containers[c];
				owned++;
				if (container.InUse)
				{
					continue;
				}

				accessible++;
				ItemStack[] items = StorageAccess.Items(container.Storage);
				if (items == null)
				{
					continue;
				}

				for (int i = 0; i < items.Length; i++)
				{
					if (!TryRead(items[i], out ItemValue value, out int count))
					{
						continue;
					}

					AddRow(rows, groups, container, i, value, count);
				}
			}

			return rows;
		}

		public static byte Pull(World world, Vector3i origin, EntityPlayer player, string itemName, int quality, Vector3i chestPos, int slot, int amount, out List<ItemStack> grants)
		{
			grants = new List<ItemStack>();
			if (world == null || player == null || string.IsNullOrEmpty(itemName))
			{
				return StatusOk;
			}

			if (!BlockStorageLaptop.IsPoweredAt(world, origin))
			{
				return StatusNoPower;
			}

			if (!TryGetBounds(origin, out Vector3i min, out Vector3i max, out List<Vector3i> claims))
			{
				return StatusOk;
			}

			int want = Math.Max(1, Math.Min(amount, 100000));
			List<SlotRef> slots = Collect(world, origin, min, max, claims, player);
			slots.Sort((a, b) =>
			{
				int byDistance = a.Distance.CompareTo(b.Distance);
				return byDistance != 0 ? byDistance : a.Slot.CompareTo(b.Slot);
			});

			for (int i = 0; i < slots.Count && want > 0; i++)
			{
				SlotRef found = slots[i];
				if (!TryRead(found.Stack, out ItemValue value, out int count))
				{
					continue;
				}

				if (!string.Equals(value.ItemClass.GetItemName(), itemName, StringComparison.Ordinal) || value.Quality != quality)
				{
					continue;
				}

				if (slot >= 0)
				{
					if (found.Slot != slot || found.Pos != chestPos)
					{
						continue;
					}
				}
				else if (!IsPlainStack(value))
				{
					continue;
				}

				int take = Math.Min(want, count);
				grants.Add(new ItemStack(value.Clone(), take));
				ApplyCount(found, count - take);
				want -= take;
				if (slot >= 0)
				{
					break;
				}
			}

			return StatusOk;
		}

		public static byte Consume(World world, Vector3i origin, EntityPlayer player, string itemName, int quality, Vector3i chestPos, int slot, int amount)
		{
			if (world == null || player == null || string.IsNullOrEmpty(itemName))
			{
				return StatusOk;
			}

			if (!BlockStorageLaptop.IsPoweredAt(world, origin))
			{
				return StatusNoPower;
			}

			if (!TryGetBounds(origin, out Vector3i min, out Vector3i max, out List<Vector3i> claims))
			{
				return StatusOk;
			}

			int want = Math.Max(1, Math.Min(amount, 100000));
			List<SlotRef> slots = Collect(world, origin, min, max, claims, player);
			slots.Sort((a, b) =>
			{
				int byDistance = a.Distance.CompareTo(b.Distance);
				return byDistance != 0 ? byDistance : a.Slot.CompareTo(b.Slot);
			});

			for (int i = 0; i < slots.Count && want > 0; i++)
			{
				SlotRef found = slots[i];
				if (!TryRead(found.Stack, out ItemValue value, out int count))
				{
					continue;
				}

				if (!string.Equals(value.ItemClass.GetItemName(), itemName, StringComparison.Ordinal) || value.Quality != quality)
				{
					continue;
				}

				if (slot >= 0)
				{
					if (found.Slot != slot || found.Pos != chestPos)
					{
						continue;
					}
				}
				else if (!IsPlainStack(value))
				{
					continue;
				}

				int take = Math.Min(want, count);
				ApplyCount(found, count - take);
				want -= take;
				if (slot >= 0)
				{
					break;
				}
			}

			return StatusOk;
		}

		private static void AddRow(List<StorageRow> rows, Dictionary<string, StorageRow> groups, ContainerRef container, int slot, ItemValue value, int count)
		{
			ItemClass itemClass = value.ItemClass;
			string name = itemClass.GetItemName();
			bool plain = IsPlainStack(value);
			string key = plain
				? name + "|" + value.Quality
				: name + "|" + value.Quality + "|" + container.Pos.x + "," + container.Pos.y + "," + container.Pos.z + "|" + slot;

			bool showBar = itemClass.ShowQualityBar;
			float durability = 1f;
			if (showBar && value.MaxUseTimesUI > 0f)
			{
				durability = Mathf.Clamp01((value.MaxUseTimes - value.UseTimes) / value.MaxUseTimesUI);
			}

			if (!groups.TryGetValue(key, out StorageRow row))
			{
				row = new StorageRow
				{
					ItemName = name,
					Quality = value.Quality,
					HasDurability = showBar,
					DurabilityFill = durability,
					ChestPos = plain ? Vector3i.zero : container.Pos,
					ChestBlock = string.Empty,
					Distance = container.Distance,
					Slot = plain ? -1 : slot,
					Display = plain ? null : value.Clone()
				};
				groups[key] = row;
				rows.Add(row);
			}

			row.Count += count;
			if (container.Distance < row.Distance)
			{
				row.Distance = container.Distance;
			}
		}

		private static bool TryRead(ItemStack stack, out ItemValue value, out int count)
		{
			value = stack?.itemValue;
			count = stack == null ? 0 : stack.count;
			return value?.ItemClass != null && count > 0 && !stack.IsEmpty();
		}

		private static void ApplyCount(SlotRef slot, int remaining)
		{
			ItemStack[] items = StorageAccess.Items(slot.Storage);
			if (items == null || slot.Slot < 0 || slot.Slot >= items.Length)
			{
				return;
			}

			if (remaining <= 0)
			{
				items[slot.Slot] = ItemStack.Empty.Clone();
			}
			else
			{
				items[slot.Slot].count = remaining;
			}

			slot.Storage.UpdateSlot(slot.Slot, items[slot.Slot]);
			Mark(slot.Tile, slot.Storage);
		}

		private static List<ItemStack> TakeMatching(List<ItemStack> held, ItemStack[] claimed)
		{
			var returning = new List<ItemStack>();
			if (held == null || claimed == null || claimed.Length == 0)
			{
				return returning;
			}

			var pool = new List<ItemStack>(held.Count);
			for (int i = 0; i < held.Count; i++)
			{
				if (held[i] != null && !held[i].IsEmpty())
				{
					pool.Add(held[i].Clone());
				}
			}

			for (int c = 0; c < claimed.Length; c++)
			{
				ItemStack claim = claimed[c];
				if (claim == null || claim.IsEmpty() || claim.itemValue == null)
				{
					continue;
				}

				int need = claim.count;
				for (int i = 0; i < pool.Count && need > 0; i++)
				{
					ItemStack have = pool[i];
					if (have == null || have.IsEmpty() || have.itemValue == null)
					{
						continue;
					}

					if (have.itemValue.type != claim.itemValue.type || have.itemValue.Quality != claim.itemValue.Quality)
					{
						continue;
					}

					int take = Math.Min(need, have.count);
					returning.Add(new ItemStack(have.itemValue.Clone(), take));
					have.count -= take;
					need -= take;
				}
			}

			return returning;
		}

		private static void PutBack(World world, Vector3i origin, EntityPlayer player, List<ItemStack> stacks)
		{
			if (stacks == null || stacks.Count == 0)
			{
				return;
			}

			List<ContainerRef> containers = null;
			if (world != null && TryGetBounds(origin, out Vector3i min, out Vector3i max, out List<Vector3i> claims))
			{
				containers = FindContainers(world, origin, min, max, claims, player);
			}

			for (int i = 0; i < stacks.Count; i++)
			{
				ItemStack stack = stacks[i] == null ? ItemStack.Empty.Clone() : stacks[i].Clone();
				if (stack.IsEmpty())
				{
					continue;
				}

				if (containers != null)
				{
					Deposit(containers, stack);
				}

				if (!stack.IsEmpty())
				{
					Drop(player, origin, stack);
				}
			}
		}

		private static void Deposit(List<ContainerRef> containers, ItemStack stack)
		{
			ItemClass itemClass = stack.itemValue?.ItemClass;
			int max = itemClass != null ? itemClass.Stacknumber.Value : 1;
			if (max < 1)
			{
				max = 1;
			}

			if (IsPlainStack(stack.itemValue))
			{
				for (int c = 0; c < containers.Count && stack.count > 0; c++)
				{
					MergeInto(containers[c], stack, max);
				}
			}

			for (int c = 0; c < containers.Count && stack.count > 0; c++)
			{
				PlaceIntoEmpty(containers[c], stack, max);
			}
		}

		private static void MergeInto(ContainerRef container, ItemStack stack, int max)
		{
			if (container.InUse)
			{
				return;
			}

			ItemStack[] items = StorageAccess.Items(container.Storage);
			if (items == null)
			{
				return;
			}

			bool changed = false;
			for (int i = 0; i < items.Length && stack.count > 0; i++)
			{
				if (StorageAccess.SlotLocked(container.Storage, i) || items[i] == null || items[i].IsEmpty() || items[i].itemValue == null)
				{
					continue;
				}

				if (items[i].itemValue.type != stack.itemValue.type || items[i].itemValue.Quality != stack.itemValue.Quality || !IsPlainStack(items[i].itemValue))
				{
					continue;
				}

				int space = max - items[i].count;
				if (space <= 0)
				{
					continue;
				}

				int add = Math.Min(space, stack.count);
				items[i].count += add;
				stack.count -= add;
				container.Storage.UpdateSlot(i, items[i]);
				changed = true;
			}

			if (changed)
			{
				Mark(container.Tile, container.Storage);
			}
		}

		private static void PlaceIntoEmpty(ContainerRef container, ItemStack stack, int max)
		{
			if (container.InUse)
			{
				return;
			}

			ItemStack[] items = StorageAccess.Items(container.Storage);
			if (items == null)
			{
				return;
			}

			bool changed = false;
			for (int i = 0; i < items.Length && stack.count > 0; i++)
			{
				if (StorageAccess.SlotLocked(container.Storage, i) || (items[i] != null && !items[i].IsEmpty()))
				{
					continue;
				}

				int add = Math.Min(max, stack.count);
				items[i] = new ItemStack(stack.itemValue.Clone(), add);
				stack.count -= add;
				container.Storage.UpdateSlot(i, items[i]);
				changed = true;
			}

			if (changed)
			{
				Mark(container.Tile, container.Storage);
			}
		}

		private static void Drop(EntityPlayer player, Vector3i origin, ItemStack stack)
		{
			if (stack == null || stack.IsEmpty() || GameManager.Instance == null)
			{
				return;
			}

			Vector3 pos = player != null ? player.GetPosition() : origin.ToVector3() + new Vector3(0.5f, 1f, 0.5f);
			int entityId = player != null ? player.entityId : -1;
			GameManager.Instance.ItemDropServer(stack, pos, Vector3.zero, entityId, 120f, false);
		}

		private static bool IsPlainStack(ItemValue value)
		{
			ItemClass itemClass = value?.ItemClass;
			if (itemClass == null || itemClass.ShowQualityBar || itemClass.Stacknumber.Value <= 1 || value.UseTimes > 0.001f)
			{
				return false;
			}

			if (HasAnyMod(value))
			{
				return false;
			}

			return true;
		}

		private static bool HasAnyMod(ItemValue value)
		{
			GameVersion.Initialize();
			return GameVersion.UseV33 ? HasAnyModV33(value) : HasAnyModV32(value);
		}

		[MethodImpl(MethodImplOptions.NoInlining)]
		private static bool HasAnyModV33(ItemValue value)
		{
			int count = value.ModificationCount;
			for (int i = 0; i < count; i++)
			{
				ItemValue mod = value.GetModification(i);
				if (mod != null && !mod.IsEmpty())
				{
					return true;
				}
			}

			int cosmetics = value.CosmeticModCount;
			for (int i = 0; i < cosmetics; i++)
			{
				ItemValue mod = value.GetCosmeticMod(i);
				if (mod != null && !mod.IsEmpty())
				{
					return true;
				}
			}

			return false;
		}

		private static bool HasAnyModV32(ItemValue value)
		{
			return HasModArray(value, "Modifications") || HasModArray(value, "CosmeticMods");
		}

		private static bool HasModArray(ItemValue value, string fieldName)
		{
			return GameVersion.Member(typeof(ItemValue), value, fieldName) is ItemValue[] mods && HasMods(mods);
		}

		private static bool HasMods(ItemValue[] mods)
		{
			if (mods == null)
			{
				return false;
			}

			for (int i = 0; i < mods.Length; i++)
			{
				if (mods[i] != null && !mods[i].IsEmpty())
				{
					return true;
				}
			}

			return false;
		}

		private static bool IsOnline(World world, int entityId)
		{
			return world != null && entityId >= 0 && world.GetEntity(entityId) != null;
		}

		private static void SetBusy(World world, Vector3i pos, bool busy)
		{
			if (world?.GetTileEntity(pos) is TileEntity tile)
			{
				tile.SetUserAccessing(busy);
			}
		}

		private static List<SlotRef> Collect(World world, Vector3i origin, Vector3i min, Vector3i max, List<Vector3i> claims, EntityPlayer player)
		{
			var results = new List<SlotRef>();
			List<ContainerRef> containers = FindContainers(world, origin, min, max, claims, player);
			for (int c = 0; c < containers.Count; c++)
			{
				ContainerRef container = containers[c];
				if (container.InUse)
				{
					continue;
				}

				ItemStack[] items = StorageAccess.Items(container.Storage);
				if (items == null)
				{
					continue;
				}

				for (int i = 0; i < items.Length; i++)
				{
					ItemStack stack = items[i];
					if (stack == null || stack.IsEmpty())
					{
						continue;
					}

					results.Add(new SlotRef
					{
						Tile = container.Tile,
						Storage = container.Storage,
						Slot = i,
						Pos = container.Pos,
						Distance = container.Distance,
						Stack = stack
					});
				}
			}

			return results;
		}

		private static List<ContainerRef> FindContainers(World world, Vector3i origin, Vector3i min, Vector3i max, List<Vector3i> claims, EntityPlayer player)
		{
			var results = new List<ContainerRef>();
			int radius = GetLandClaimRadius();
			int minCx = min.x >> 4;
			int maxCx = max.x >> 4;
			int minCz = min.z >> 4;
			int maxCz = max.z >> 4;
			for (int cx = minCx; cx <= maxCx; cx++)
			{
				for (int cz = minCz; cz <= maxCz; cz++)
				{
					if (!(world.GetChunkSync(cx, cz) is Chunk chunk))
					{
						continue;
					}

					DictionaryList<Vector3i, TileEntity> tes = chunk.GetTileEntities();
					if (tes?.dict == null)
					{
						continue;
					}

					foreach (KeyValuePair<Vector3i, TileEntity> kvp in tes.dict)
					{
						TileEntity te = kvp.Value;
						if (te == null)
						{
							continue;
						}

						Vector3i pos = te.ToWorldPos();
						if (!InBounds(pos, min, max))
						{
							continue;
						}

						if (claims != null && claims.Count > 0 && !InAnyClaim(pos, claims, radius))
						{
							continue;
						}

						if (!TryAsContainer(te, out TEFeatureStorage storage) || StorageAccess.Items(storage) == null || !IsPlayerContainer(storage))
						{
							continue;
						}

						if (IsHiddenContainer(te) || !CanOpen(te, player))
						{
							continue;
						}

						results.Add(new ContainerRef
						{
							Tile = te,
							Storage = storage,
							Pos = pos,
							Distance = Chebyshev(origin, pos),
							InUse = IsInUse(te)
						});
					}
				}
			}

			return results;
		}

		private static bool TryGetBounds(Vector3i origin, out Vector3i min, out Vector3i max, out List<Vector3i> containingClaims)
		{
			min = max = default;
			containingClaims = new List<Vector3i>();
			World world = GameManager.Instance?.World;
			if (world == null || !world.GetWorldExtent(out Vector3i worldMin, out Vector3i worldMax))
			{
				return false;
			}

			int radius = GetLandClaimRadius();
			CollectContainingClaims(origin, radius, containingClaims);
			if (containingClaims.Count == 0)
			{
				min.x = origin.x - radius;
				max.x = origin.x + radius;
				min.z = origin.z - radius;
				max.z = origin.z + radius;
			}
			else
			{
				min.x = int.MaxValue;
				max.x = int.MinValue;
				min.z = int.MaxValue;
				max.z = int.MinValue;
				foreach (Vector3i lcb in containingClaims)
				{
					min.x = Mathf.Min(min.x, lcb.x - radius);
					max.x = Mathf.Max(max.x, lcb.x + radius);
					min.z = Mathf.Min(min.z, lcb.z - radius);
					max.z = Mathf.Max(max.z, lcb.z + radius);
				}
			}

			min.x = Mathf.Max(min.x, worldMin.x);
			max.x = Mathf.Min(max.x, worldMax.x);
			min.y = worldMin.y;
			max.y = worldMax.y;
			min.z = Mathf.Max(min.z, worldMin.z);
			max.z = Mathf.Min(max.z, worldMax.z);
			return min.x <= max.x && min.y <= max.y && min.z <= max.z;
		}

		private static void Mark(TileEntity tileEntity, TEFeatureStorage storage)
		{
			storage?.SetModified();
			if (tileEntity is TileEntityComposite composite)
			{
				composite.SetModified();
			}
		}

		private static bool IsHiddenContainer(TileEntity te)
		{
			Block block = te?.blockValue.Block;
			if (block == null)
			{
				return false;
			}

			string blockName = block.GetBlockName();
			if (!string.IsNullOrEmpty(blockName) && blockName.IndexOf("backpack", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				return true;
			}

			return block.Tags.Test_AnySet(LandClaimTag);
		}

		private static bool IsPlayerContainer(TEFeatureStorage storage)
		{
			if (storage == null)
			{
				return false;
			}

			if (StorageAccess.IsPlayerOwned(storage))
			{
				return true;
			}

			string lootList = storage.lootListName;
			return !string.IsNullOrEmpty(lootList) && lootList.StartsWith("player", StringComparison.OrdinalIgnoreCase);
		}

		private static bool TryAsContainer(TileEntity entity, out TEFeatureStorage storage)
		{
			storage = null;
			if (entity == null)
			{
				return false;
			}

			if (entity is TileEntityComposite composite)
			{
				storage = composite.GetFeature<TEFeatureStorage>();
				return storage != null;
			}

			if (typeof(TEFeatureStorage).IsInstanceOfType(entity))
			{
				storage = (TEFeatureStorage)(object)entity;
				return true;
			}

			return false;
		}

		private static bool CanOpen(TileEntity entity, EntityPlayer player)
		{
			if (!TryAsLock(entity, out ILockable lockable) || lockable == null || !lockable.IsLocked())
			{
				return true;
			}

			ResolvePlayerIds(player, out PlatformUserIdentifierAbs primary, out PlatformUserIdentifierAbs internalId);
			return IsAllowed(lockable, primary) || IsAllowed(lockable, internalId);
		}

		private static bool IsAllowed(ILockable lockable, PlatformUserIdentifierAbs playerId)
		{
			return playerId != null && (lockable.IsUserAllowed(playerId) || lockable.IsOwner(playerId));
		}

		private static void ResolvePlayerIds(EntityPlayer player, out PlatformUserIdentifierAbs primary, out PlatformUserIdentifierAbs internalId)
		{
			primary = null;
			internalId = null;
			if (player == null)
			{
				return;
			}

			ConnectionManager manager = SingletonMonoBehaviour<ConnectionManager>.Instance;
			if (manager != null && manager.IsServer && manager.Clients != null)
			{
				ClientInfo info = manager.Clients.ForEntityId(player.entityId);
				if (info != null)
				{
					internalId = info.InternalId;
				}
			}

			primary = GameManager.Instance?.persistentPlayers?.GetPlayerDataFromEntityID(player.entityId)?.PrimaryId;
		}

		private static bool TryAsLock(TileEntity entity, out ILockable lockable)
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

		private static bool IsInUse(TileEntity tileEntity)
		{
			if (tileEntity == null || LockManager.Instance == null)
			{
				return false;
			}

			if (LockManager.Instance.IsLockedServer(tileEntity))
			{
				return true;
			}

			return TryAsContainer(tileEntity, out TEFeatureStorage storage)
				&& storage is ILockTarget lockTarget
				&& LockManager.Instance.IsLockedServer(lockTarget);
		}

		private static int GetLandClaimRadius()
		{
			int size = GameStats.GetInt(EnumGameStats.LandClaimSize);
			if (size < 1)
			{
				size = GamePrefs.GetInt(EnumGamePrefs.LandClaimSize);
			}

			if (size < 1)
			{
				size = 1;
			}

			int radius = (size % 2 == 1 ? size - 1 : size) / 2;
			return radius < 1 ? 1 : radius;
		}

		private static void CollectContainingClaims(Vector3i sourcePos, int radius, List<Vector3i> claims)
		{
			PersistentPlayerList players = GameManager.Instance?.persistentPlayers;
			World world = GameManager.Instance?.World;
			if (players?.Players == null || world == null)
			{
				return;
			}

			foreach (KeyValuePair<PlatformUserIdentifierAbs, PersistentPlayerData> kvp in players.Players)
			{
				if (kvp.Value == null || !world.IsLandProtectionValidForPlayer(kvp.Value))
				{
					continue;
				}

				var blocks = kvp.Value.GetLandProtectionBlocks();
				if (blocks == null)
				{
					continue;
				}

				foreach (Vector3i pos in blocks)
				{
					if (InClaim(sourcePos, pos, radius))
					{
						claims.Add(pos);
					}
				}
			}
		}

		private static bool InAnyClaim(Vector3i pos, List<Vector3i> claims, int radius)
		{
			foreach (Vector3i lcb in claims)
			{
				if (InClaim(pos, lcb, radius))
				{
					return true;
				}
			}

			return false;
		}

		private static bool InClaim(Vector3i pos, Vector3i lcb, int radius)
		{
			return pos.x >= lcb.x - radius && pos.x <= lcb.x + radius && pos.z >= lcb.z - radius && pos.z <= lcb.z + radius;
		}

		private static bool InBounds(Vector3i pos, Vector3i min, Vector3i max)
		{
			return pos.x >= min.x && pos.x <= max.x && pos.y >= min.y && pos.y <= max.y && pos.z >= min.z && pos.z <= max.z;
		}

		private static int Chebyshev(Vector3i a, Vector3i b)
		{
			int dx = a.x > b.x ? a.x - b.x : b.x - a.x;
			int dy = a.y > b.y ? a.y - b.y : b.y - a.y;
			int dz = a.z > b.z ? a.z - b.z : b.z - a.z;
			int m = dx > dy ? dx : dy;
			return m > dz ? m : dz;
		}
	}
}
