using System.Collections.Generic;
using UnityEngine;

// Quartermaster storage: counts and takes items from the player and nearby storage, with undo.
namespace QuartermasterCrafting
{
	internal struct Undo
	{
		public Vector3i Pos;
		public int Slot;
		public int Count;
		public ItemValue Item;
		public byte Kind;
		public int EntityId;
	}

	internal static class Storage
	{
		private const int YMin = 0;
		private const int YMax = 253;
		private const int StationReach = 8;

		public static bool IsServer()
		{
			ConnectionManager manager = SingletonMonoBehaviour<ConnectionManager>.Instance;
			return manager != null && manager.IsServer;
		}

		public static int CountInv(EntityPlayer player, ItemValue item)
		{
			if (player == null || item == null)
			{
				return 0;
			}

			int type = StackAccess.TypeId(item);
			if (type == 0)
			{
				return 0;
			}

			int count = CountSlots(StorageAccess.BagSlots(player.bag), type);
			count += CountSlots(StorageAccess.ToolbeltSlots(player.inventory), type);
			return count;
		}

		public static void CollectHeld(EntityPlayer player, Recipe recipe, Dictionary<int, int> dest)
		{
			dest?.Clear();
			if (dest == null || player == null || recipe?.ingredients == null)
			{
				return;
			}

			for (int i = 0; i < recipe.ingredients.Count; i++)
			{
				ItemValue item = StackAccess.Value(recipe.ingredients[i]);
				int type = StackAccess.TypeId(item);
				if (type == 0)
				{
					continue;
				}

				dest[type] = CountInv(player, item);
			}
		}

		private static int CountSlots(ItemStack[] slots, int type)
		{
			if (slots == null)
			{
				return 0;
			}

			int count = 0;
			for (int i = 0; i < slots.Length; i++)
			{
				ItemStack stack = slots[i];
				if (stack == null || stack.IsEmpty())
				{
					continue;
				}

				ItemValue value = StackAccess.Value(stack);
				if (value == null || StackAccess.TypeId(value) != type || (value.HasModSlots && value.HasMods()))
				{
					continue;
				}

				count += StackAccess.Count(stack);
			}

			return count;
		}

		public static int CountGrid(TileEntityWorkstation station, ItemValue item)
		{
			if (station?.Input == null || item == null)
			{
				return 0;
			}

			int count = 0;
			ItemStack[] slots = station.Input;
			for (int i = 0; i < slots.Length; i++)
			{
				if (slots[i] != null && !slots[i].IsEmpty() && StackAccess.TypeId(StackAccess.Value(slots[i])) == StackAccess.TypeId(item))
				{
					ItemValue iv = StackAccess.Value(slots[i]);
					if (iv == null || (iv.HasModSlots && iv.HasMods()))
					{
						continue;
					}

					count += StackAccess.Count(slots[i]);
				}
			}

			return count;
		}

		private static int CountOutput(TileEntityWorkstation station, ItemValue item)
		{
			if (station?.Output == null || item == null)
			{
				return 0;
			}

			int type = StackAccess.TypeId(item);
			int count = 0;
			ItemStack[] slots = station.Output;
			for (int i = 0; i < slots.Length; i++)
			{
				ItemStack stack = slots[i];
				ItemValue value = StackAccess.Value(stack);
				if (stack == null || stack.IsEmpty() || value == null || StackAccess.TypeId(value) != type)
				{
					continue;
				}

				if (value.HasModSlots && value.HasMods())
				{
					continue;
				}

				count += StackAccess.Count(stack);
			}

			return count;
		}

		public static bool OriginAllowed(EntityPlayer player, Vector3i origin, bool station)
		{
			if (player == null)
			{
				return false;
			}

			Vector3i playerPos = new Vector3i(player.position);
			if (!station)
			{
				return true;
			}

			return Chebyshev(playerPos, origin) <= StationReach;
		}

		public static Vector3i PlayerOrigin(EntityPlayer player)
		{
			return new Vector3i(player.position);
		}

		public static void Fill(EntityPlayer player, Vector3i origin, bool station, Recipe recipe, int craftCount, List<Line> lines, bool countOpen, int tier, Dictionary<int, int> heldOverride = null, Dictionary<int, int> shownPer = null)
		{
			List<Chest> closed = Fresh(player, origin, false);
			FillFrom(player, origin, station, recipe, craftCount, lines, closed, tier, heldOverride, shownPer);
			if (countOpen && !RecipeLines.Covers(lines))
			{
				NoteOpen(player, origin, lines);
			}
		}

		internal static List<Chest> Fresh(EntityPlayer player, Vector3i origin, bool openOnly)
		{
			World world = GameManager.Instance?.World;
			var results = new List<Chest>();
			if (world == null || player == null)
			{
				return results;
			}

			List<Chest> known = Remember(world, player, origin);
			for (int i = 0; i < known.Count; i++)
			{
				Chest chest = known[i];
				if (!Covers(player, origin, chest.Pos) || !BindLive(world, ref chest))
				{
					continue;
				}

				bool other = OpenedByOther(chest, player);
				bool self = OpenedBySelf(chest, player);
				bool keepOwnStation = self && chest.Kind == SourceKind.StationOutput && chest.Pos == origin;
				if (chest.Kind == SourceKind.StationOutput && StationAccess.Denied(player, chest.Pos))
				{
					continue;
				}

				if (openOnly)
				{
					if (other)
					{
						results.Add(chest);
					}

					continue;
				}

				if (other || (self && !keepOwnStation) || !Usable(chest))
				{
					continue;
				}

				results.Add(chest);
			}

			results.Sort((a, b) => a.Distance.CompareTo(b.Distance));
			return results;
		}

		internal enum CandidateSource
		{
			Grid,
			Inv,
			Chest
		}

		internal struct QualityCandidate
		{
			public CandidateSource Source;
			public int ChestIndex;
			public int SlotIndex;
			public ItemValue Value;
			public int Count;
		}

		private static int CompareCandidates(QualityCandidate left, QualityCandidate right)
		{
			return RecipeLines.CompareQualityAndWear(left.Value, right.Value);
		}

		private static void CollectAndAllocateQuality(TileEntityWorkstation bench, EntityPlayer player, List<Chest> closed, int type, int need, out int takeGrid, out int takeInv, out int bestQuality, out float bestWear)
		{
			takeGrid = 0;
			takeInv = 0;
			bestQuality = 0;
			bestWear = 0f;
			if (need <= 0)
			{
				return;
			}

			var candidates = new List<QualityCandidate>();

			if (bench?.Output != null)
			{
				ItemStack[] gridSlots = bench.Output;
				for (int s = 0; s < gridSlots.Length; s++)
				{
					ItemStack stack = gridSlots[s];
					if (stack != null && !stack.IsEmpty())
					{
						ItemValue iv = StackAccess.Value(stack);
						if (iv != null && StackAccess.TypeId(iv) == type && (!iv.HasModSlots || !iv.HasMods()))
						{
							candidates.Add(new QualityCandidate
							{
								Source = CandidateSource.Grid,
								ChestIndex = -1,
								SlotIndex = s,
								Value = iv,
								Count = StackAccess.Count(stack)
							});
						}
					}
				}
			}

			if (player?.bag != null)
			{
				ItemStack[] bagSlots = StorageAccess.BagSlots(player.bag);
				if (bagSlots != null)
				{
					for (int s = 0; s < bagSlots.Length; s++)
					{
						ItemStack stack = bagSlots[s];
						if (stack != null && !stack.IsEmpty())
						{
							ItemValue iv = StackAccess.Value(stack);
							if (iv != null && StackAccess.TypeId(iv) == type && (!iv.HasModSlots || !iv.HasMods()))
							{
								candidates.Add(new QualityCandidate
								{
									Source = CandidateSource.Inv,
									ChestIndex = -1,
									SlotIndex = s,
									Value = iv,
									Count = StackAccess.Count(stack)
								});
							}
						}
					}
				}
			}

			if (player?.inventory != null)
			{
				ItemStack[] toolSlots = StorageAccess.ToolbeltSlots(player.inventory);
				if (toolSlots != null)
				{
					for (int s = 0; s < toolSlots.Length; s++)
					{
						ItemStack stack = toolSlots[s];
						if (stack != null && !stack.IsEmpty())
						{
							ItemValue iv = StackAccess.Value(stack);
							if (iv != null && StackAccess.TypeId(iv) == type && (!iv.HasModSlots || !iv.HasMods()))
							{
								candidates.Add(new QualityCandidate
								{
									Source = CandidateSource.Inv,
									ChestIndex = -1,
									SlotIndex = s,
									Value = iv,
									Count = StackAccess.Count(stack)
								});
							}
						}
					}
				}
			}

			if (closed != null)
			{
				for (int c = 0; c < closed.Count; c++)
				{
					Chest chest = closed[c];
					if (bench != null && chest.Kind == SourceKind.StationOutput && chest.Pos == bench.ToWorldPos())
					{
						continue;
					}

					if (chest.Storage != null || chest.Kind != SourceKind.Storage)
					{
						ItemStack[] chestSlots = ItemsOf(chest);
						if (chestSlots != null)
						{
							for (int s = 0; s < chestSlots.Length; s++)
							{
								ItemStack stack = chestSlots[s];
								if (Counts(chest, stack, s) && StackAccess.TypeId(StackAccess.Value(stack)) == type)
								{
									candidates.Add(new QualityCandidate
									{
										Source = CandidateSource.Chest,
										ChestIndex = c,
										SlotIndex = s,
										Value = StackAccess.Value(stack),
										Count = StackAccess.Count(stack)
									});
								}
							}
						}
					}
				}
			}

			candidates.Sort(CompareCandidates);

			if (candidates.Count > 0 && candidates[0].Value != null)
			{
				bestQuality = (int)candidates[0].Value.Quality;
				bestWear = candidates[0].Value.UseTimes;
			}

			int taken = 0;
			for (int i = 0; i < candidates.Count && taken < need; i++)
			{
				int canTake = candidates[i].Count;
				int want = need - taken;
				int pull = canTake < want ? canTake : want;
				if (candidates[i].Source == CandidateSource.Grid)
				{
					takeGrid += pull;
				}
				else if (candidates[i].Source == CandidateSource.Inv)
				{
					takeInv += pull;
				}
				taken += pull;
			}
		}

		internal static void IgnoreWorkstationGrid(List<Line> lines)
		{
			if (lines == null)
			{
				return;
			}

			for (int i = 0; i < lines.Count; i++)
			{
				Line line = lines[i];
				line.Grid = 0;
				lines[i] = line;
			}
		}

		internal static void FillFrom(EntityPlayer player, Vector3i origin, bool station, Recipe recipe, int craftCount, List<Line> lines, List<Chest> closed, int tier, Dictionary<int, int> heldOverride = null, Dictionary<int, int> shownPer = null)
		{
			lines.Clear();
			if (player == null || recipe?.ingredients == null)
			{
				return;
			}

			World world = GameManager.Instance?.World;
			TileEntityWorkstation bench = station ? world?.GetTileEntity(origin) as TileEntityWorkstation : null;
			TallyScratch.Clear();
			Tally(closed, TallyScratch, false, station ? origin : default, station);
			bool fromWindow = shownPer != null;
			for (int i = 0; i < recipe.ingredients.Count; i++)
			{
				ItemStack ingredient = recipe.ingredients[i];
				ItemValue item = StackAccess.Value(ingredient);
				int type = StackAccess.TypeId(item);
				if (type == 0)
				{
					continue;
				}

				int per;
				if (!(fromWindow && shownPer.TryGetValue(type, out per)))
				{
					per = RecipeLines.PerCraft(recipe, ingredient, player, tier);
				}

				if (per < 0)
				{
					per = 0;
				}

				int need = per * craftCount;

				int takeGrid;
				int takeInv;
				int bestQuality = 0;
				float bestWear = 0f;
				if (RecipeLines.HasQuality(item))
				{
					CollectAndAllocateQuality(bench, player, closed, type, need, out takeGrid, out takeInv, out bestQuality, out bestWear);
					if (heldOverride != null && heldOverride.TryGetValue(type, out int reportedInv) && takeInv > reportedInv)
					{
						takeInv = reportedInv < 0 ? 0 : reportedInv;
					}
				}
				else
				{
					int haveInv = CountInv(player, item);
					if (heldOverride != null && heldOverride.TryGetValue(type, out int reportedInv))
					{
						haveInv = reportedInv < 0 ? 0 : reportedInv;
					}

					takeInv = need < haveInv ? need : haveInv;
					int haveGrid = CountOutput(bench, item);
					int needGrid = need - takeInv;
					takeGrid = needGrid < haveGrid ? needGrid : haveGrid;
				}

				TallyScratch.TryGetValue(type, out int nearby);
				lines.Add(new Line
				{
					Type = type,
					Need = need,
					Inv = takeInv,
					Grid = takeGrid,
					Nearby = nearby,
					Open = 0,
					Quality = bestQuality,
					Wear = bestWear
				});
			}
		}

		public static void NoteOpen(EntityPlayer player, Vector3i origin, List<Line> lines)
		{
			List<Chest> open = Fresh(player, origin, true);
			TallyScratch.Clear();
			Tally(open, TallyScratch, false, default, false);
			for (int i = 0; i < lines.Count; i++)
			{
				Line line = lines[i];
				TallyScratch.TryGetValue(line.Type, out line.Open);
				lines[i] = line;
			}
		}

		public static bool TryTake(EntityPlayer player, Vector3i origin, List<Line> lines, List<Undo> undos)
		{
			return TakeFrom(Fresh(player, origin, false), lines, undos);
		}

		internal static List<Chest> WithoutOpenStation(List<Chest> chests, Vector3i origin, bool station)
		{
			if (!station || chests == null)
			{
				return chests;
			}

			var copy = new List<Chest>();
			for (int i = 0; i < chests.Count; i++)
			{
				Chest chest = chests[i];
				if (chest.Kind == SourceKind.StationOutput && chest.Pos == origin)
				{
					continue;
				}

				copy.Add(chest);
			}

			return copy;
		}

		internal static bool TakeFrom(List<Chest> chests, List<Line> lines, List<Undo> undos)
		{
			undos.Clear();
			World world = GameManager.Instance?.World;
			if (chests == null || world == null)
			{
				return false;
			}
			for (int i = 0; i < lines.Count; i++)
			{
				int deficit = lines[i].Need - lines[i].Inv - lines[i].Grid;
				if (deficit <= 0)
				{
					continue;
				}

				ItemValue sample = new ItemValue(lines[i].Type);
				if (StackAccess.TypeId(sample) == 0)
				{
					Refund(world, undos);
					undos.Clear();
					return false;
				}

				int got = 0;
				if (RecipeLines.HasQuality(sample))
				{
					got = TakeChestsQuality(chests, lines[i].Type, deficit, undos);
				}
				else
				{
					for (int c = 0; c < chests.Count && got < deficit; c++)
					{
						got += TakeChest(chests[c], sample, deficit - got, undos);
					}
				}

				if (got < deficit)
				{
					Refund(world, undos);
					undos.Clear();
					return false;
				}
			}

			Forget();
			return true;
		}

		internal static void Forget()
		{
			foreach (KeyValuePair<int, Memory> pair in Memories)
			{
				pair.Value.Dirty = true;
			}
		}

		public static void Refund(World world, List<Undo> undos)
		{
			if (world == null || undos == null)
			{
				return;
			}

			for (int i = undos.Count - 1; i >= 0; i--)
			{
				PutBack(world, undos[i]);
			}
		}

		public static byte ShortReason(List<Line> lines)
		{
			bool anyShort = false;
			bool openCovers = true;
			for (int i = 0; i < lines.Count; i++)
			{
				Line line = lines[i];
				int deficit = line.Need - line.Inv - line.Grid;
				if (deficit <= line.Nearby)
				{
					continue;
				}

				anyShort = true;
				if (deficit > line.Nearby + line.Open)
				{
					openCovers = false;
				}
			}

			if (!anyShort)
			{
				return PayCode.Paid;
			}

			return openCovers ? PayCode.Open : PayCode.Missing;
		}

		private static int TakeChestsQuality(List<Chest> chests, int type, int amount, List<Undo> undos)
		{
			if (chests == null || amount <= 0)
			{
				return 0;
			}

			World world = GameManager.Instance?.World;
			var candidates = new List<QualityCandidate>();
			for (int c = 0; c < chests.Count; c++)
			{
				Chest chest = chests[c];
				if (world != null && BindLive(world, ref chest))
				{
					chests[c] = chest;
				}
				if (!Usable(chest) || OpenedByAnyone(chest)) continue;
				ItemStack[] items = ItemsOf(chest);
				if (items == null) continue;
				for (int s = 0; s < items.Length; s++)
				{
					ItemStack stack = items[s];
					if (Counts(chest, stack, s) && StackAccess.TypeId(StackAccess.Value(stack)) == type)
					{
						candidates.Add(new QualityCandidate
						{
							Source = CandidateSource.Chest,
							ChestIndex = c,
							SlotIndex = s,
							Value = StackAccess.Value(stack),
							Count = StackAccess.Count(stack)
						});
					}
				}
			}

			candidates.Sort((a, b) => RecipeLines.CompareQualityAndWear(a.Value, b.Value));

			int got = 0;
			for (int k = 0; k < candidates.Count && got < amount; k++)
			{
				QualityCandidate cand = candidates[k];
				Chest chest = chests[cand.ChestIndex];
				ItemStack[] items = ItemsOf(chest);
				if (items == null || cand.SlotIndex >= items.Length) continue;

				ItemStack stack = items[cand.SlotIndex];
				if (!Counts(chest, stack, cand.SlotIndex) || StackAccess.TypeId(StackAccess.Value(stack)) != type) continue;

				int available = StackAccess.Count(stack);
				int take = available < (amount - got) ? available : (amount - got);
				undos.Add(new Undo
				{
					Pos = chest.Pos,
					Slot = cand.SlotIndex,
					Count = take,
					Item = StackAccess.Value(stack).Clone(),
					Kind = (byte)chest.Kind,
					EntityId = chest.EntityId
				});

				StackAccess.SetCount(stack, available - take);
				if (StackAccess.Count(stack) <= 0)
				{
					WriteSlot(chest, cand.SlotIndex, ItemStack.Empty.Clone());
				}
				else
				{
					WriteSlot(chest, cand.SlotIndex, stack);
				}

				got += take;
			}

			return got;
		}

		private static int TakeChest(Chest chest, ItemValue want, int amount, List<Undo> undos)
		{
			World world = GameManager.Instance?.World;
			if (world != null)
			{
				BindLive(world, ref chest);
			}

			ItemStack[] items = ItemsOf(chest);
			if (items == null || amount <= 0 || !Usable(chest) || OpenedByAnyone(chest))
			{
				return 0;
			}

			int got = 0;
			for (int i = 0; i < items.Length && got < amount; i++)
			{
				ItemStack stack = items[i];
				if (!Counts(chest, stack, i) || StackAccess.TypeId(StackAccess.Value(stack)) != StackAccess.TypeId(want))
				{
					continue;
				}

				int take = StackAccess.Count(stack) < amount - got ? StackAccess.Count(stack) : amount - got;
				undos.Add(new Undo
				{
					Pos = chest.Pos,
					Slot = i,
					Count = take,
					Item = StackAccess.Value(stack).Clone(),
					Kind = (byte)chest.Kind,
					EntityId = chest.EntityId
				});
				StackAccess.SetCount(stack, StackAccess.Count(stack) - (take));
				if (StackAccess.Count(stack) <= 0)
				{
					WriteSlot(chest, i, ItemStack.Empty.Clone());
				}
				else
				{
					WriteSlot(chest, i, stack);
				}

				got += take;
			}

			return got;
		}

		private static void PutBack(World world, Undo undo)
		{
			int left = undo.Count;
			ItemValue itemVal = undo.Item ?? new ItemValue(0);
			if (undo.Kind == (byte)SourceKind.StationOutput)
			{
				if (world.GetTileEntity(undo.Pos) is TileEntityWorkstation station)
				{
					Chest chest = new Chest { Kind = SourceKind.StationOutput, Station = station, Pos = undo.Pos };
					left = AddToOutput(chest, itemVal, left, undo.Slot);
				}
			}
			else if (undo.Kind == (byte)SourceKind.Vehicle || undo.Kind == (byte)SourceKind.Drone)
			{
				Entity entity = world.GetEntity(undo.EntityId);
				Chest chest = new Chest { Kind = (SourceKind)undo.Kind, Entity = entity, EntityId = undo.EntityId, Pos = undo.Pos };
				left = AddToBag(chest, itemVal, left, undo.Slot);
			}

			TileEntity tile = world.GetTileEntity(undo.Pos);
			if (undo.Kind == (byte)SourceKind.Storage && TryContainer(tile, out TEFeatureStorage storage) && StorageAccess.Items(storage) != null)
			{
				left = AddToSlots(storage, itemVal, left, undo.Slot);
				if (left < undo.Count)
				{
					MarkModified(tile, storage);
				}
			}

			if (left <= 0 || GameManager.Instance == null)
			{
				return;
			}

			GameManager.Instance.ItemDropServer(
				new ItemStack(itemVal.Clone(), left),
				undo.Pos.ToVector3() + new Vector3(0.5f, 1f, 0.5f),
				Vector3.zero);
		}

		private static int AddToSlots(TEFeatureStorage storage, ItemValue itemVal, int count, int preferred)
		{
			ItemStack[] items = StorageAccess.Items(storage);
			int stackMax = StackMax(itemVal.type);
			count = AddAt(storage, items, preferred, itemVal, count, stackMax);
			for (int i = 0; i < items.Length && count > 0; i++)
			{
				count = AddAt(storage, items, i, itemVal, count, stackMax);
			}

			return count;
		}

		private static int AddAt(TEFeatureStorage storage, ItemStack[] items, int index, ItemValue itemVal, int count, int stackMax)
		{
			if (index < 0 || index >= items.Length || count <= 0 || IsSlotLocked(storage, index))
			{
				return count;
			}

			int type = itemVal.type;
			ItemStack stack = items[index];
			if (stack == null || stack.IsEmpty())
			{
				int place = count < stackMax ? count : stackMax;
				storage.UpdateSlot(index, new ItemStack(itemVal.Clone(), place));
				return count - place;
			}

			if (StackAccess.TypeId(StackAccess.Value(stack)) != type || (StackAccess.Value(stack).HasModSlots && StackAccess.Value(stack).HasMods()))
			{
				return count;
			}

			int room = stackMax - StackAccess.Count(stack);
			if (room <= 0)
			{
				return count;
			}

			int add = count < room ? count : room;
			StackAccess.SetCount(stack, StackAccess.Count(stack) + (add));
			storage.UpdateSlot(index, stack);
			return count - add;
		}

		private static int StackMax(int type)
		{
			ItemClass itemClass = new ItemValue(type).ItemClass;
			int max = itemClass?.Stacknumber != null ? itemClass.Stacknumber.Value : 1;
			return max < 1 ? 1 : max;
		}

		public static void CollectClosed(EntityPlayer player, Vector3i origin, Dictionary<int, int> counts)
		{
			long started = OpenTrace.Now();
			counts.Clear();
			World world = GameManager.Instance?.World;
			if (world == null || player == null)
			{
				return;
			}

			List<Chest> chests = Fresh(player, origin, false);
			Tally(chests, counts, false, default, false);
			RememberCounted(chests);
			OpenTrace.Slow("qm CollectClosed chests=" + chests.Count, started);
		}

		private static int Sum(List<Chest> chests, ItemValue item)
		{
			if (item == null)
			{
				return 0;
			}

			int count = 0;
			for (int i = 0; i < chests.Count; i++)
			{
				ItemStack[] items = StorageAccess.Items(chests[i].Storage);
				if (items == null)
				{
					continue;
				}

				for (int s = 0; s < items.Length; s++)
				{
					ItemStack stack = items[s];
					if (Counts(chests[i].Storage, stack, s) && StackAccess.TypeId(StackAccess.Value(stack)) == StackAccess.TypeId(item))
					{
						count += StackAccess.Count(stack);
					}
				}
			}

			return count;
		}

		private static bool Counts(TEFeatureStorage storage, ItemStack stack, int index)
		{
			return stack != null
				&& !stack.IsEmpty()
				&& StackAccess.Value(stack) != null
				&& !(StackAccess.Value(stack).HasModSlots && StackAccess.Value(stack).HasMods())
				&& !IsSlotLocked(storage, index);
		}

		private static readonly Dictionary<int, int> TallyScratch = new Dictionary<int, int>();
		private static readonly HashSet<Vector3i> Counted = new HashSet<Vector3i>();
		private static readonly FastTags<TagGroup.Global> CartTag = FastTags<TagGroup.Global>.Parse("sortingcart");
		private static readonly Dictionary<int, Memory> Memories = new Dictionary<int, Memory>();
		private const float MemorySeconds = 4f;

		private sealed class Memory
		{
			public string Key = "";
			public float Until;
			public bool Dirty;
			public bool Scanning;
			public World World;
			public EntityPlayer Player;
			public Vector3i Origin;
			public Vector3i Min;
			public Vector3i Max;
			public List<Vector3i> Claims;
			public List<ClaimGate> Gates;
			public int Radius;
			public PlatformUserIdentifierAbs PlayerId;
			public int Cx;
			public int Cz;
			public int MinCx;
			public int MaxCx;
			public int MinCz;
			public int MaxCz;
			public bool Ready;
			public readonly List<TileEntity> Tiles = new List<TileEntity>();
			public readonly List<Chest> Chests = new List<Chest>();
			public readonly List<Chest> Building = new List<Chest>();
		}

		private static void Tally(List<Chest> chests, Dictionary<int, int> counts, bool skipOpen, Vector3i skipPos, bool skipStation)
		{
			if (chests == null)
			{
				return;
			}

			for (int i = 0; i < chests.Count; i++)
			{
				Chest chest = chests[i];
				if (skipStation && chest.Kind == SourceKind.StationOutput && chest.Pos == skipPos)
				{
					continue;
				}

				if (!Usable(chest) || ItemsOf(chest) == null)
				{
					continue;
				}

				if (skipOpen && OpenedByOther(chest, null))
				{
					continue;
				}

				ItemStack[] items = ItemsOf(chest);
				for (int slot = 0; slot < items.Length; slot++)
				{
					ItemStack stack = items[slot];
					if (!Counts(chest, stack, slot))
					{
						continue;
					}

					int type = StackAccess.TypeId(StackAccess.Value(stack));
					counts.TryGetValue(type, out int have);
					counts[type] = have + StackAccess.Count(stack);
				}
			}
		}

		private static List<Chest> Remember(World world, EntityPlayer player, Vector3i origin)
		{
			int id = player.entityId;
			if (!Memories.TryGetValue(id, out Memory memory))
			{
				memory = new Memory();
				Memories[id] = memory;
			}

			string key = AreaKey(player, origin);
			if (!memory.Dirty && memory.Key == key && Time.unscaledTime <= memory.Until && !memory.Scanning)
			{
				return memory.Chests;
			}

			if (!memory.Scanning || memory.Key != key)
			{
				BeginScan(world, player, origin, memory, key);
			}

			return memory.Chests;
		}

		public static void ForgetPlayer(int entityId)
		{
			Memories.Remove(entityId);
			StationWindows.Forget(entityId);
		}

		public static void TickScan()
		{
			if (!IsServer())
			{
				return;
			}

			foreach (KeyValuePair<int, Memory> pair in Memories)
			{
				Memory memory = pair.Value;
				if (memory == null || !memory.Scanning)
				{
					continue;
				}

				StepScan(memory);
				return;
			}
		}

		private static void BeginScan(World world, EntityPlayer player, Vector3i origin, Memory memory, string key)
		{
			memory.Scanning = false;
			memory.Building.Clear();
			if (!TryBounds(player, origin, out Vector3i min, out Vector3i max, out List<Vector3i> claims))
			{
				memory.Chests.Clear();
				memory.Tiles.Clear();
				memory.Key = key;
				memory.Until = Time.unscaledTime + MemorySeconds;
				memory.Dirty = false;
				memory.Scanning = false;
				memory.Ready = true;
				return;
			}

			memory.World = world;
			memory.Player = player;
			memory.Origin = origin;
			memory.Min = min;
			memory.Max = max;
			memory.Claims = claims;
			memory.Radius = LandClaimRadius();
			memory.Gates = new List<ClaimGate>();
			CollectClaimGates(player, memory.Gates);
			memory.PlayerId = PlayerId(player);
			memory.Tiles.Clear();
			memory.Ready = false;
			memory.MinCx = min.x >> 4;
			memory.MaxCx = max.x >> 4;
			memory.MinCz = min.z >> 4;
			memory.MaxCz = max.z >> 4;
			memory.Cx = memory.MinCx;
			memory.Cz = memory.MinCz;
			memory.Key = key;
			memory.Scanning = true;
		}

		private static void StepScan(Memory memory)
		{
			long started = OpenTrace.Now();
			World world = memory.World ?? GameManager.Instance?.World;
			if (world != null && world.GetChunkFromWorldPos(memory.Cx << 4, 128, memory.Cz << 4) is Chunk chunk)
			{
				AppendChunk(chunk, memory);
			}

			memory.Cz++;
			if (memory.Cz > memory.MaxCz)
			{
				memory.Cz = memory.MinCz;
				memory.Cx++;
			}

			if (memory.Cx <= memory.MaxCx)
			{
				OpenTrace.Slow("qm StepScan " + memory.Cx + "," + memory.Cz, started);
				return;
			}

			GatherEntities(memory);
			memory.Chests.Clear();
			memory.Chests.AddRange(memory.Building);
			memory.Building.Clear();
			memory.Scanning = false;
			memory.Dirty = false;
			memory.Ready = true;
			memory.Until = Time.unscaledTime + MemorySeconds;
			CraftBridge.PoolsReady();
			OpenTrace.Slow("qm StepScan done " + memory.Cx + "," + memory.Cz, started);
		}

		private static void AppendChunk(Chunk chunk, Memory memory)
		{
			DictionaryList<Vector3i, TileEntity> tes = chunk.GetTileEntities();
			if (tes?.dict == null)
			{
				return;
			}

			foreach (KeyValuePair<Vector3i, TileEntity> pair in tes.dict)
			{
				TileEntity tile = pair.Value;
				if (tile == null)
				{
					continue;
				}

				Vector3i pos = tile.ToWorldPos();
				if (!InBounds(pos, memory.Min, memory.Max))
				{
					continue;
				}

				if (memory.Claims != null && memory.Claims.Count > 0 && !InAnyClaim(pos, memory.Claims, memory.Radius))
				{
					continue;
				}

				if (!GateLets(memory.Gates, pos, memory.Radius))
				{
					continue;
				}

				if (tile is TileEntityWorkstation station)
				{
					if (!station.IsPlayerPlaced || station.Output == null || !CanOpen(tile, memory.PlayerId) || StationAccess.Denied(memory.Player, pos))
					{
						continue;
					}

					memory.Building.Add(new Chest
					{
						Kind = SourceKind.StationOutput,
						Tile = tile,
						Station = station,
						Pos = pos,
						Distance = Chebyshev(memory.Origin, pos)
					});
					continue;
				}

				if (!TryContainer(tile, out TEFeatureStorage storage) || !StorageAccess.IsPlayerContainer(storage, tile) || IsWorkstation(tile))
				{
					if (tile.blockValue.Block != null && tile.blockValue.Block.Tags.Test_AnySet(CartTag))
					{
						memory.Tiles.Add(tile);
					}

					continue;
				}

				memory.Tiles.Add(tile);
				if (!CanOpen(tile, memory.PlayerId))
				{
					continue;
				}

				memory.Building.Add(new Chest
				{
					Kind = SourceKind.Storage,
					Tile = tile,
					Storage = storage,
					Pos = pos,
					Distance = Chebyshev(memory.Origin, pos)
				});
			}
		}

		private static string AreaKey(EntityPlayer player, Vector3i origin)
		{
			var claims = new List<Vector3i>();
			int radius = LandClaimRadius();
			CollectClaims(player, origin, radius, claims);
			if (claims.Count == 0)
			{
				return "o:" + (origin.x >> 3) + ":" + (origin.z >> 3);
			}

			claims.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.z.CompareTo(b.z));
			string key = "c";
			for (int i = 0; i < claims.Count; i++)
			{
				key += ":" + claims[i].x + "," + claims[i].z;
			}

			return key;
		}

		private static List<Chest> FindChests(World world, Vector3i origin, EntityPlayer player, bool openOnly, bool anyState)
		{
			var results = new List<Chest>();
			if (!TryBounds(player, origin, out Vector3i min, out Vector3i max, out List<Vector3i> claims))
			{
				return results;
			}

			int radius = LandClaimRadius();
			var gates = new List<ClaimGate>();
			CollectClaimGates(player, gates);
			PlatformUserIdentifierAbs playerId = PlayerId(player);
			int minCx = min.x >> 4;
			int maxCx = max.x >> 4;
			int minCz = min.z >> 4;
			int maxCz = max.z >> 4;
			for (int cx = minCx; cx <= maxCx; cx++)
			{
				for (int cz = minCz; cz <= maxCz; cz++)
				{
					if (!(world.GetChunkFromWorldPos(cx << 4, 128, cz << 4) is Chunk chunk))
					{
						continue;
					}

					DictionaryList<Vector3i, TileEntity> tes = chunk.GetTileEntities();
					if (tes?.dict == null)
					{
						continue;
					}

					foreach (KeyValuePair<Vector3i, TileEntity> pair in tes.dict)
					{
						TileEntity tile = pair.Value;
						if (tile == null)
						{
							continue;
						}

						Vector3i pos = tile.ToWorldPos();
						if (!InBounds(pos, min, max))
						{
							continue;
						}

						if (claims.Count > 0 && !InAnyClaim(pos, claims, radius))
						{
							continue;
						}

						if (!GateLets(gates, pos, radius))
						{
							continue;
						}

						if (!TryContainer(tile, out TEFeatureStorage storage) || !StorageAccess.IsPlayerContainer(storage, tile) || IsWorkstation(tile))
						{
							continue;
						}

						if (!CanOpen(tile, playerId))
						{
							continue;
						}

						if (!anyState && IsInUse(tile) != openOnly)
						{
							continue;
						}

						results.Add(new Chest
						{
							Tile = tile,
							Storage = storage,
							Pos = pos,
							Distance = Chebyshev(origin, pos)
						});
					}
				}
			}

			if (!anyState)
			{
				results.Sort((a, b) => a.Distance.CompareTo(b.Distance));
			}

			return results;
		}

		private static bool TryBounds(EntityPlayer player, Vector3i origin, out Vector3i min, out Vector3i max, out List<Vector3i> claims)
		{
			min = max = default;
			claims = new List<Vector3i>();
			World world = GameManager.Instance?.World;
			if (world == null || !world.GetWorldExtent(out Vector3i worldMin, out Vector3i worldMax))
			{
				return false;
			}

			int radius = LandClaimRadius();
			CollectClaims(player, origin, radius, claims);
			if (claims.Count == 0)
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
				for (int i = 0; i < claims.Count; i++)
				{
					Vector3i claim = claims[i];
					min.x = Mathf.Min(min.x, claim.x - radius);
					max.x = Mathf.Max(max.x, claim.x + radius);
					min.z = Mathf.Min(min.z, claim.z - radius);
					max.z = Mathf.Max(max.z, claim.z + radius);
				}
			}

			min.y = YMin;
			max.y = YMax;
			min.x = Mathf.Max(min.x, worldMin.x);
			max.x = Mathf.Min(max.x, worldMax.x);
			min.y = Mathf.Max(min.y, worldMin.y, YMin);
			max.y = Mathf.Min(max.y, worldMax.y, YMax);
			min.z = Mathf.Max(min.z, worldMin.z);
			max.z = Mathf.Min(max.z, worldMax.z);
			return min.x <= max.x && min.y <= max.y && min.z <= max.z;
		}

		private static int LandClaimRadius()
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

		public static bool Covers(EntityPlayer player, Vector3i origin, Vector3i pos)
		{
			if (player != null && Memories.TryGetValue(player.entityId, out Memory memory) && memory.Claims != null)
			{
				if (!InBounds(pos, memory.Min, memory.Max))
				{
					return false;
				}

				return memory.Claims.Count == 0 || InAnyClaim(pos, memory.Claims, memory.Radius);
			}

			if (!TryBounds(player, origin, out Vector3i min, out Vector3i max, out List<Vector3i> claims))
			{
				return false;
			}

			if (!InBounds(pos, min, max))
			{
				return false;
			}

			return claims.Count == 0 || InAnyClaim(pos, claims, LandClaimRadius());
		}

		public static void NoteUse(TEFeatureStorage storage, bool opened)
		{
			long started = OpenTrace.Now();
			if (storage == null || !IsServer() || !StorageAccess.IsPlayerContainer(storage, storage.Parent as TileEntity))
			{
				return;
			}

			TileEntity tile = storage.Parent as TileEntity;
			if (tile == null)
			{
				return;
			}

			Vector3i pos = tile.ToWorldPos();
			if (opened)
			{
				if (!Counted.Remove(pos))
				{
					return;
				}

				CraftBridge.ShiftCounts(CountOne(storage), -1);
				OpenTrace.Slow("qm NoteUse open", started);
				return;
			}

			if (Counted.Contains(pos) || !KnownStorage(pos))
			{
				return;
			}

			Counted.Add(pos);
			CraftBridge.ShiftCounts(CountOne(storage), 1);
			OpenTrace.Slow("qm NoteUse close", started);
		}

		public static void EnsureScan(EntityPlayer player, Vector3i origin)
		{
			World world = GameManager.Instance?.World;
			if (world == null || player == null)
			{
				return;
			}

			Remember(world, player, origin);
		}

		public static bool TryCopyStorageTiles(EntityPlayer player, Vector3i origin, List<TileEntity> dest)
		{
			if (dest == null)
			{
				return false;
			}

			dest.Clear();
			if (player == null || !Memories.TryGetValue(player.entityId, out Memory memory) || memory.Scanning || !memory.Ready)
			{
				return false;
			}

			_ = origin;
			for (int i = 0; i < memory.Tiles.Count; i++)
			{
				if (memory.Tiles[i] != null)
				{
					dest.Add(memory.Tiles[i]);
				}
			}

			return true;
		}

		private static void RememberCounted(List<Chest> chests)
		{
			Counted.Clear();
			if (chests == null)
			{
				return;
			}

			for (int i = 0; i < chests.Count; i++)
			{
				if (chests[i].Kind == SourceKind.Storage)
				{
					Counted.Add(chests[i].Pos);
				}
			}
		}

		private static bool KnownStorage(Vector3i pos)
		{
			foreach (KeyValuePair<int, Memory> pair in Memories)
			{
				Memory memory = pair.Value;
				if (memory?.Tiles == null)
				{
					continue;
				}

				for (int i = 0; i < memory.Tiles.Count; i++)
				{
					TileEntity tile = memory.Tiles[i];
					if (tile != null && tile.ToWorldPos() == pos)
					{
						return true;
					}
				}
			}

			return false;
		}

		private static Dictionary<int, int> CountOne(TEFeatureStorage storage)
		{
			OneChest.Clear();
			ItemStack[] items = StorageAccess.Items(storage);
			if (items == null)
			{
				return OneChest;
			}

			for (int slot = 0; slot < items.Length; slot++)
			{
				ItemStack stack = items[slot];
				if (!Counts(storage, stack, slot))
				{
					continue;
				}

				int type = StackAccess.TypeId(StackAccess.Value(stack));
				OneChest.TryGetValue(type, out int have);
				OneChest[type] = have + StackAccess.Count(stack);
			}

			return OneChest;
		}

		private static readonly Dictionary<int, int> OneChest = new Dictionary<int, int>();

		private static void CollectClaims(EntityPlayer player, Vector3i source, int radius, List<Vector3i> claims)
		{
			if (player == null)
			{
				return;
			}

			PersistentPlayerList players = GameManager.Instance?.persistentPlayers;
			World world = GameManager.Instance?.World;
			PersistentPlayerData mine = players?.GetPlayerDataFromEntityID(player.entityId);
			if (players?.Players == null || world == null || mine == null)
			{
				return;
			}

			foreach (KeyValuePair<PlatformUserIdentifierAbs, PersistentPlayerData> pair in players.Players)
			{
				PersistentPlayerData owner = pair.Value;
				if (owner == null || !world.IsLandProtectionValidForPlayer(owner))
				{
					continue;
				}

				var blocks = owner.GetLandProtectionBlocks();
				if (blocks == null)
				{
					continue;
				}

				foreach (Vector3i pos in blocks)
				{
					if (InClaim(source, pos, radius) && AllowedInClaim(owner, mine, player))
					{
						claims.Add(pos);
					}
				}
			}
		}

		private static bool InAnyClaim(Vector3i pos, List<Vector3i> claims, int radius)
		{
			for (int i = 0; i < claims.Count; i++)
			{
				if (InClaim(pos, claims[i], radius))
				{
					return true;
				}
			}

			return false;
		}

		private static bool InClaim(Vector3i pos, Vector3i claim, int radius)
		{
			return pos.x >= claim.x - radius && pos.x <= claim.x + radius
				&& pos.z >= claim.z - radius && pos.z <= claim.z + radius;
		}

		private static bool AllowedInClaim(PersistentPlayerData owner, PersistentPlayerData mine, EntityPlayer player)
		{
			if (owner == null || mine == null)
			{
				return false;
			}

			if (owner.PrimaryId != null && owner.PrimaryId.Equals(mine.PrimaryId))
			{
				return true;
			}

			if (owner.IsAlly(mine))
			{
				return true;
			}

			return player?.Party != null && player.Party.ContainsMember(owner.EntityId);
		}

		private struct ClaimGate
		{
			public Vector3i Pos;
			public bool Allowed;
		}

		private static void CollectClaimGates(EntityPlayer player, List<ClaimGate> gates)
		{
			PersistentPlayerList players = GameManager.Instance?.persistentPlayers;
			World world = GameManager.Instance?.World;
			if (players?.Players == null || world == null || player == null)
			{
				return;
			}

			PersistentPlayerData mine = players.GetPlayerDataFromEntityID(player.entityId);
			foreach (KeyValuePair<PlatformUserIdentifierAbs, PersistentPlayerData> pair in players.Players)
			{
				PersistentPlayerData owner = pair.Value;
				if (owner == null || !world.IsLandProtectionValidForPlayer(owner))
				{
					continue;
				}

				var blocks = owner.GetLandProtectionBlocks();
				if (blocks == null)
				{
					continue;
				}

				bool allowed = AllowedInClaim(owner, mine, player);
				foreach (Vector3i claim in blocks)
				{
					gates.Add(new ClaimGate
					{
						Pos = claim,
						Allowed = allowed
					});
				}
			}
		}

		private static bool GateLets(List<ClaimGate> gates, Vector3i pos, int radius)
		{
			bool inside = false;
			for (int i = 0; i < gates.Count; i++)
			{
				if (!InClaim(pos, gates[i].Pos, radius))
				{
					continue;
				}

				inside = true;
				if (gates[i].Allowed)
				{
					return true;
				}
			}

			return !inside;
		}

		private static bool InBounds(Vector3i pos, Vector3i min, Vector3i max)
		{
			return pos.x >= min.x && pos.x <= max.x
				&& pos.y >= min.y && pos.y <= max.y
				&& pos.z >= min.z && pos.z <= max.z;
		}

		private static int Chebyshev(Vector3i a, Vector3i b)
		{
			int dx = a.x > b.x ? a.x - b.x : b.x - a.x;
			int dy = a.y > b.y ? a.y - b.y : b.y - a.y;
			int dz = a.z > b.z ? a.z - b.z : b.z - a.z;
			int m = dx > dy ? dx : dy;
			return m > dz ? m : dz;
		}

		private static PlatformUserIdentifierAbs PlayerId(EntityPlayer player)
		{
			return GameManager.Instance?.persistentPlayers?.GetPlayerDataFromEntityID(player.entityId)?.PrimaryId;
		}

		private static bool CanOpen(TileEntity tile, PlatformUserIdentifierAbs playerId)
		{
			if (!TryLock(tile, out ILockable lockable) || !lockable.IsLocked())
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

		private static bool IsInUse(TileEntity tile)
		{
			if (tile == null || LockManager.Instance == null || !IsServer())
			{
				return false;
			}

			if (tile is ILockTarget tileLock && LockManager.Instance.IsLockedServer(tileLock))
			{
				return true;
			}

			return TryContainer(tile, out TEFeatureStorage storage)
				&& storage is ILockTarget target
				&& LockManager.Instance.IsLockedServer(target);
		}

		private static bool IsWorkstation(TileEntity tile)
		{
			if (tile is TileEntityWorkstation)
			{
				return true;
			}

			Block block = tile?.blockValue.Block;
			return block is BlockWorkstation || block is BlockForge;
		}

		private static bool BindLive(World world, ref Chest chest)
		{
			if (world == null)
			{
				return false;
			}

			if (chest.Kind == SourceKind.Vehicle || chest.Kind == SourceKind.Drone)
			{
				Entity entity = world.GetEntity(chest.EntityId);
				if (entity == null || entity.IsDead())
				{
					return false;
				}

				chest.Entity = entity;
				chest.Pos = new Vector3i(entity.position);
				return BagOf(chest) != null;
			}

			if (chest.Kind == SourceKind.StationOutput)
			{
				if (!(world.GetTileEntity(chest.Pos) is TileEntityWorkstation station) || !station.IsPlayerPlaced || station.Output == null)
				{
					return false;
				}

				chest.Tile = station;
				chest.Station = station;
				return true;
			}

			TileEntity live = world.GetTileEntity(chest.Pos);
			if (live == null || !TryContainer(live, out TEFeatureStorage storage) || StorageAccess.Items(storage) == null)
			{
				return false;
			}

			chest.Tile = live;
			chest.Storage = storage;
			return true;
		}

		private static bool TryContainer(TileEntity tile, out TEFeatureStorage storage)
		{
			storage = null;
			if (tile == null)
			{
				return false;
			}

			if (tile is TileEntityComposite composite)
			{
				storage = composite.GetFeature<TEFeatureStorage>();
				return storage != null;
			}

			if (typeof(TEFeatureStorage).IsInstanceOfType(tile))
			{
				storage = (TEFeatureStorage)(object)tile;
				return true;
			}

			return false;
		}

		private static bool TryLock(TileEntity tile, out ILockable lockable)
		{
			lockable = null;
			if (tile == null)
			{
				return false;
			}

			if (tile is TileEntityComposite composite)
			{
				lockable = composite.GetFeature<TEFeatureLockable>();
				return lockable != null;
			}

			lockable = tile as ILockable;
			return lockable != null;
		}

		private static bool IsSlotLocked(TEFeatureStorage storage, int index)
		{
			return StorageAccess.SlotLocked(storage, index);
		}

		private static void MarkModified(TileEntity tile, TEFeatureStorage storage)
		{
			StorageAccess.TouchGrid(storage);
			storage?.SetModified();
			if (tile is TileEntityComposite composite)
			{
				composite.SetModified();
			}
		}

		private static void GatherEntities(Memory memory)
		{
			World world = memory.World ?? GameManager.Instance?.World;
			if (world?.Entities?.list == null || memory.Player == null)
			{
				return;
			}

			foreach (Entity entity in world.Entities.list)
			{
				SourceKind kind;
				if (entity is EntityVehicle)
				{
					kind = SourceKind.Vehicle;
				}
				else if (entity is EntityDrone)
				{
					kind = SourceKind.Drone;
				}
				else
				{
					continue;
				}

				if (entity.IsDead())
				{
					continue;
				}

				Vector3i pos = new Vector3i(entity.position);
				if (!InBounds(pos, memory.Min, memory.Max))
				{
					continue;
				}

				if (memory.Claims != null && memory.Claims.Count > 0 && !InAnyClaim(pos, memory.Claims, memory.Radius))
				{
					continue;
				}

				if (!GateLets(memory.Gates, pos, memory.Radius))
				{
					continue;
				}

				if (!CanUseEntity(entity, memory.Player))
				{
					continue;
				}

				memory.Building.Add(new Chest
				{
					Kind = kind,
					Entity = entity,
					EntityId = entity.entityId,
					Pos = pos,
					Distance = Chebyshev(memory.Origin, pos)
				});
			}
		}

		private static bool CanUseEntity(Entity entity, EntityPlayer player)
		{
			PlatformUserIdentifierAbs playerId = PlayerId(player);
			if (entity is EntityVehicle vehicle)
			{
				if (vehicle.IsDead() || vehicle.bag == null)
				{
					return false;
				}

				return !vehicle.IsLocked() || (playerId != null && (vehicle.IsOwner(playerId) || vehicle.IsUserAllowed(playerId)));
			}

			if (entity is EntityDrone drone)
			{
				if (drone.IsDead() || drone.bag == null)
				{
					return false;
				}

				return !drone.IsLocked() || (playerId != null && (drone.IsOwner(playerId) || drone.IsUserAllowed(playerId)));
			}

			return false;
		}

		private static bool Usable(Chest chest)
		{
			if (chest.Kind == SourceKind.StationOutput)
			{
				return chest.Station != null && chest.Station.IsPlayerPlaced && chest.Station.Output != null;
			}

			if (chest.Kind == SourceKind.Vehicle || chest.Kind == SourceKind.Drone)
			{
				return BagOf(chest) != null && chest.Entity != null && !chest.Entity.IsDead();
			}

			return StorageAccess.IsPlayerContainer(chest.Storage, chest.Tile) && StorageAccess.Items(chest.Storage) != null;
		}

		private static ItemStack[] ItemsOf(Chest chest)
		{
			if (chest.Kind == SourceKind.StationOutput)
			{
				return chest.Station?.Output;
			}

			if (chest.Kind == SourceKind.Vehicle || chest.Kind == SourceKind.Drone)
			{
				return StorageAccess.BagSlots(BagOf(chest));
			}

			return StorageAccess.Items(chest.Storage);
		}

		private static Bag BagOf(Chest chest)
		{
			if (chest.Entity is EntityVehicle vehicle)
			{
				return vehicle.bag;
			}

			if (chest.Entity is EntityDrone drone)
			{
				return drone.bag;
			}

			return null;
		}

		private static bool Counts(Chest chest, ItemStack stack, int index)
		{
			if (stack == null || stack.IsEmpty() || StackAccess.Value(stack) == null)
			{
				return false;
			}

			ItemValue value = StackAccess.Value(stack);
			if (value.HasModSlots && value.HasMods())
			{
				return false;
			}

			if (chest.Kind == SourceKind.Storage)
			{
				return !IsSlotLocked(chest.Storage, index);
			}

			if (chest.Kind == SourceKind.Vehicle || chest.Kind == SourceKind.Drone)
			{
				Bag bag = BagOf(chest);
				return bag?.ItemGrid == null || !bag.ItemGrid.IsLocked(index);
			}

			return true;
		}

		private static int Holder(Chest chest)
		{
			if (chest.Kind == SourceKind.StationOutput)
			{
				return StationWindows.TryHolder(chest.Pos, out int opener) ? opener : -1;
			}

			if (chest.Kind == SourceKind.Vehicle || chest.Kind == SourceKind.Drone)
			{
				return LockHolder(chest.Entity as ILockTarget);
			}

			int holder = LockHolder(chest.Tile as ILockTarget);
			if (holder != -1)
			{
				return holder;
			}

			return LockHolder(chest.Storage as ILockTarget);
		}

		private static int LockHolder(ILockTarget target)
		{
			if (target == null || LockManager.Instance == null || !IsServer() || !LockManager.Instance.IsLockedServer(target))
			{
				return -1;
			}

			LockManager.LockEntry entry = new LockManager.LockEntry(target, 0);
			if (LockManager.Instance.singleLocks.TryGetByValue(entry, out int holder))
			{
				return holder;
			}

			return -2;
		}

		private static bool OpenedByAnyone(Chest chest)
		{
			return Holder(chest) != -1;
		}

		private static bool OpenedByOther(Chest chest, EntityPlayer player)
		{
			int holder = Holder(chest);
			if (holder == -1)
			{
				return false;
			}

			return player == null || holder != player.entityId;
		}

		private static bool OpenedBySelf(Chest chest, EntityPlayer player)
		{
			return player != null && Holder(chest) == player.entityId;
		}

		private static void WriteSlot(Chest chest, int index, ItemStack stack)
		{
			if (chest.Kind == SourceKind.StationOutput && chest.Station?.Output != null && index >= 0 && index < chest.Station.Output.Length)
			{
				ItemStack[] output = chest.Station.Output;
				output[index] = stack;
				chest.Station.Output = output;
				return;
			}

			if (chest.Kind == SourceKind.Vehicle || chest.Kind == SourceKind.Drone)
			{
				Bag bag = BagOf(chest);
				if (bag == null)
				{
					return;
				}

				bag.SetSlot(index, stack);
				SyncBag(chest);
				return;
			}

			if (chest.Storage == null)
			{
				return;
			}

			chest.Storage.UpdateSlot(index, stack);
			MarkModified(chest.Tile, chest.Storage);
		}

		private static void SyncBag(Chest chest)
		{
			if (chest.Entity is EntityVehicle vehicle)
			{
				vehicle.SetBagModified();
			}
			else if (chest.Entity is EntityDrone drone)
			{
				drone.SendSyncData(EntityDrone.cSyncStorage);
			}
		}

		private static int AddToOutput(Chest chest, ItemValue itemVal, int count, int preferred)
		{
			ItemStack[] items = chest.Station?.Output;
			if (items == null)
			{
				return count;
			}

			int stackMax = StackMax(itemVal.type);
			count = PlaceOutput(items, preferred, itemVal, count, stackMax);
			for (int i = 0; i < items.Length && count > 0; i++)
			{
				count = PlaceOutput(items, i, itemVal, count, stackMax);
			}

			chest.Station.Output = items;
			return count;
		}

		private static int PlaceOutput(ItemStack[] items, int index, ItemValue itemVal, int count, int stackMax)
		{
			if (index < 0 || index >= items.Length || count <= 0)
			{
				return count;
			}

			ItemStack stack = items[index];
			if (stack == null || stack.IsEmpty())
			{
				int place = count < stackMax ? count : stackMax;
				items[index] = new ItemStack(itemVal.Clone(), place);
				return count - place;
			}

			ItemValue value = StackAccess.Value(stack);
			if (value == null || StackAccess.TypeId(value) != itemVal.type || (value.HasModSlots && value.HasMods()))
			{
				return count;
			}

			int room = stackMax - StackAccess.Count(stack);
			if (room <= 0)
			{
				return count;
			}

			int add = count < room ? count : room;
			StackAccess.SetCount(stack, StackAccess.Count(stack) + add);
			items[index] = stack;
			return count - add;
		}

		private static int AddToBag(Chest chest, ItemValue itemVal, int count, int preferred)
		{
			Bag bag = BagOf(chest);
			ItemStack[] items = StorageAccess.BagSlots(bag);
			if (bag == null || items == null)
			{
				return count;
			}

			int stackMax = StackMax(itemVal.type);
			count = PlaceBag(bag, items, preferred, itemVal, count, stackMax);
			for (int i = 0; i < items.Length && count > 0; i++)
			{
				count = PlaceBag(bag, items, i, itemVal, count, stackMax);
			}

			SyncBag(chest);
			return count;
		}

		private static int PlaceBag(Bag bag, ItemStack[] items, int index, ItemValue itemVal, int count, int stackMax)
		{
			if (index < 0 || index >= items.Length || count <= 0 || (bag.ItemGrid != null && bag.ItemGrid.IsLocked(index)))
			{
				return count;
			}

			ItemStack stack = items[index];
			if (stack == null || stack.IsEmpty())
			{
				int place = count < stackMax ? count : stackMax;
				bag.SetSlot(index, new ItemStack(itemVal.Clone(), place));
				return count - place;
			}

			ItemValue value = StackAccess.Value(stack);
			if (value == null || StackAccess.TypeId(value) != itemVal.type || (value.HasModSlots && value.HasMods()))
			{
				return count;
			}

			int room = stackMax - StackAccess.Count(stack);
			if (room <= 0)
			{
				return count;
			}

			int add = count < room ? count : room;
			StackAccess.SetCount(stack, StackAccess.Count(stack) + add);
			bag.SetSlot(index, stack);
			return count - add;
		}

		internal enum SourceKind
		{
			Storage = 0,
			StationOutput = 1,
			Vehicle = 2,
			Drone = 3
		}

		internal struct Chest
		{
			public SourceKind Kind;
			public TileEntity Tile;
			public TEFeatureStorage Storage;
			public TileEntityWorkstation Station;
			public Entity Entity;
			public int EntityId;
			public Vector3i Pos;
			public int Distance;
		}
	}

	internal static class PayCode
	{
		public const byte Paid = 1;
		public const byte Open = 2;
		public const byte Missing = 3;
		public const byte NoNeed = 4;
		public const byte Bad = 5;
	}
}
