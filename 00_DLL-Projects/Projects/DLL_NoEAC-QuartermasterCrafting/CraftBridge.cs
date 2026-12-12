using System;
using System.Collections.Generic;
using System.IO;
using Audio;
using UnityEngine;
using UnityEngine.Scripting;

// Quartermaster Crafting bridge: lets crafting use items from nearby storage, and refreshes that pool.
namespace QuartermasterCrafting
{
	internal static class CraftBridge
	{
		private const float CacheSeconds = 0.4f;
		private const float PoolSeconds = 1f;
		private const int PoolMove = 4;
		private const float ResortSeconds = 2f;
		private const float BusySeconds = 0.35f;

		private static readonly List<Line> Cache = new List<Line>();
		private static readonly Dictionary<int, int> Nearby = new Dictionary<int, int>();
		private static readonly Dictionary<int, int> NearbyScratch = new Dictionary<int, int>();
		private static string poolSig = "";
		private static string poolRequested = "";
		private static float poolUntil;
		private static Vector3i poolOrigin;
		private static bool poolPlaced;
		private static float poolSendUntil;
		private static int poolRequest;
		private static int waitingPool;
		private static bool poolKnown;
		private static bool listStale;
		private static float nextResort;
		private static string cacheSig = "";
		private static string requestedSig = "";
		private static float cacheUntil;
		private static float nextSend;
		private static int queryId;
		private static int waitingQuery;
		private static bool busy;
		private static float busyUntil;
		private static bool hasClick;
		private static XUi lastXui;
		private static Click pending;

		public static bool TryReady(XUi xui, Recipe recipe, int count, out List<Line> lines)
		{
			lines = Cache;
			if (xui == null || RecipeLines.LeaveVanilla(recipe))
			{
				return false;
			}

			lastXui = xui;
			Vector3i origin;
			bool station;
			Resolve(xui, out origin, out station);
			if (station)
			{
				TileEntityWorkstation bench = GameManager.Instance?.World?.GetTileEntity(origin) as TileEntityWorkstation;
				if (RecipeLines.IsMaterialStation(bench))
				{
					return false;
				}
			}

			string sig = Sig(recipe, count, origin, station);
			bool ready = cacheSig == sig && Cache.Count > 0;
			if (!ready || Time.unscaledTime > cacheUntil)
			{
				Ensure(xui, recipe, count, origin, station, sig);
			}

			return cacheSig == sig && Cache.Count > 0;
		}

		public static bool HandleClick(ItemActionEntryCraft action, XUiC_RecipeCraftCount counter, int tier)
		{
			XUiController controller = action.ItemController;
			XUi xui = controller?.xui;
			XUiC_RecipeEntry entry = controller as XUiC_RecipeEntry;
			Recipe recipe = entry?.Recipe;
			if (xui == null || recipe == null || RecipeLines.LeaveVanilla(recipe))
			{
				return true;
			}

			int count = counter != null ? counter.Count : 1;
			if (count < 1)
			{
				count = 1;
			}

			Vector3i origin;
			bool station;
			Resolve(xui, out origin, out station);
			if (station)
			{
				TileEntityWorkstation bench = GameManager.Instance?.World?.GetTileEntity(origin) as TileEntityWorkstation;
				if (RecipeLines.IsMaterialStation(bench))
				{
					return true;
				}
			}

			if (VanillaReady(xui, recipe, count, station, tier))
			{
				return true;
			}

			RefreshPool(xui);

			if (busy)
			{
				if (Time.unscaledTime <= busyUntil)
				{
					return false;
				}

				busy = false;
				hasClick = false;
			}

			XUiC_CraftingWindowGroup window = Showing(xui);
			if (window == null)
			{
				return true;
			}

			if (QueueFull(window))
			{
				WarnQueueFull(xui);
				return false;
			}

			pending = new Click
			{
				Xui = xui,
				Window = window,
				Recipe = recipe,
				Tier = tier,
				Count = count
			};
			hasClick = true;

			if (Storage.IsServer())
			{
				var lines = new List<Line>();
				var shown = new Dictionary<int, int>();
				CollectShown(xui, recipe, shown);
				int token;
				byte code = ServerPay.Pay(xui.playerUI.entityPlayer, recipe.GetName(), recipe.craftingArea, count, origin, station, lines, out token, tier, null, shown);
				Finish(code, token, lines);
				return false;
			}

			busy = true;
			busyUntil = Time.unscaledTime + BusySeconds;
			NetPackageQuartermasterRequest.Send(RequestKind.Pay, 0, recipe, count, origin, station, tier, xui.playerUI.entityPlayer);
			return false;
		}

		public static void InvalidateNearby()
		{
			poolUntil = 0f;
			poolSendUntil = 0f;
			Dirty();
		}

		public static void ShiftCounts(Dictionary<int, int> delta, int sign)
		{
			if (!poolKnown || delta == null || delta.Count == 0 || sign == 0)
			{
				return;
			}

			bool changed = false;
			foreach (KeyValuePair<int, int> pair in delta)
			{
				Nearby.TryGetValue(pair.Key, out int have);
				int next = have + (sign * pair.Value);
				if (next <= 0)
				{
					if (Nearby.Remove(pair.Key))
					{
						changed = true;
					}
				}
				else if (have != next)
				{
					Nearby[pair.Key] = next;
					changed = true;
				}
			}

			if (!changed)
			{
				return;
			}

			RecipeLines.InvalidateCoverCache();
			listStale = true;
			Dirty();
			poolUntil = Time.unscaledTime + PoolSeconds;
		}

		public static bool RefreshPool(XUi xui)
		{
			long started = OpenTrace.Now();
			try
			{
				return RefreshPoolWork(xui);
			}
			finally
			{
				OpenTrace.Slow("qm RefreshPool", started);
			}
		}

		private static bool RefreshPoolWork(XUi xui)
		{
			if (xui?.playerUI?.entityPlayer == null)
			{
				return false;
			}

			lastXui = xui;

			if (Showing(xui) == null && xui.Recipes?.TrackedRecipe == null)
			{
				return false;
			}

			Resolve(xui, out Vector3i origin, out bool station);
			if (!station)
			{
				origin = Storage.PlayerOrigin(xui.playerUI.entityPlayer);
			}

			if (poolKnown && poolPlaced && Time.unscaledTime <= poolUntil && Moved(poolOrigin, origin) <= PoolMove)
			{
				return false;
			}

			poolOrigin = origin;
			poolPlaced = true;

			if (Storage.IsServer())
			{
				Storage.CollectClosed(xui.playerUI.entityPlayer, origin, NearbyScratch);
				bool changed = ApplyPool("");
				if (changed)
				{
					RecipeLines.InvalidateCoverCache();
					listStale = true;
					Dirty();
				}

				poolUntil = Time.unscaledTime + PoolSeconds;
				return changed;
			}

			string sig = origin.x + "|" + origin.y + "|" + origin.z + "|" + station;
			if (poolRequested == sig && Time.unscaledTime < poolSendUntil)
			{
				return false;
			}

			poolRequest++;
			if (poolRequest == 0)
			{
				poolRequest++;
			}

			waitingPool = poolRequest;
			poolRequested = sig;
			poolSendUntil = Time.unscaledTime + PoolSeconds;
			NetPackageQuartermasterRequest.Send(RequestKind.Pool, poolRequest, null, 0, origin, station, 0);
			return false;
		}

		public static void ShowCraftable(XUiC_RecipeList list)
		{
			if (!poolKnown || list?.xui == null)
			{
				return;
			}

			XUiC_RecipeEntry[] entries = list.GetChildrenByType<XUiC_RecipeEntry>();
			if (entries == null)
			{
				return;
			}

			bool refreshCraft = false;
			for (int i = 0; i < entries.Length; i++)
			{
				XUiC_RecipeEntry entry = entries[i];
				Recipe recipe = entry?.Recipe;
				if (recipe == null || entry.HasIngredients || RecipeLines.LeaveVanilla(recipe))
				{
					continue;
				}

				if (!ReadHeldCovers(list.xui, recipe, 1, SelectedTier(list.xui, recipe)))
				{
					continue;
				}

				entry.HasIngredients = true;
				if (entry.IsSelected)
				{
					refreshCraft = true;
				}
			}

			if (!refreshCraft)
			{
				return;
			}

			XUiC_ItemActionList actions = Showing(list.xui)?.GetChildByType<XUiC_ItemActionList>();
			if (actions != null)
			{
				actions.IsDirty = true;
			}
		}

		public static bool TakeListResort()
		{
			if (!listStale || Time.unscaledTime < nextResort)
			{
				return false;
			}

			listStale = false;
			nextResort = Time.unscaledTime + ResortSeconds;
			return true;
		}

		public static int ShownCraftCount(XUiController root)
		{
			int frame = Time.frameCount;
			if (countRoot != root || countFrame != frame)
			{
				countFrame = frame;
				countRoot = root;
				countControl = root?.GetChildByType<XUiC_RecipeCraftCount>();
			}

			int count = countControl != null ? countControl.Count : 1;
			return count < 1 ? 1 : count;
		}

		private static int countFrame = -1;
		private static XUiController countRoot;
		private static XUiC_RecipeCraftCount countControl;

		public static int SelectedTier(XUi xui, Recipe recipe)
		{
			XUiC_CraftingWindowGroup window = Showing(xui);
			XUiC_CraftingInfoWindow info = window != null ? window.GetChildByType<XUiC_CraftingInfoWindow>() : null;
			if (info != null && info.SelectedCraftingTier > 0)
			{
				return info.SelectedCraftingTier;
			}

			EntityPlayer player = xui?.playerUI?.entityPlayer;
			int skill = recipe != null && player != null ? recipe.GetCraftingTier(player) : 1;
			return skill < 1 ? 1 : skill;
		}

		private static ItemStack Priced(Recipe recipe, ItemStack shown)
		{
			int type = shown != null ? StackAccess.TypeId(StackAccess.Value(shown)) : 0;
			if (recipe?.ingredients == null || type == 0)
			{
				return shown;
			}

			for (int i = 0; i < recipe.ingredients.Count; i++)
			{
				ItemStack raw = recipe.ingredients[i];
				if (StackAccess.TypeId(StackAccess.Value(raw)) == type)
				{
					return raw;
				}
			}

			return shown;
		}

		private static bool VanillaReady(XUi xui, Recipe recipe, int count, bool station, int tier)
		{
			if (RecipeLines.HasQualityIngredient(recipe))
			{
				return false;
			}

			EntityPlayer player = xui?.playerUI?.entityPlayer;
			if (player == null || recipe?.ingredients == null)
			{
				return false;
			}

			TileEntityWorkstation bench = null;
			if (station)
			{
				Resolve(xui, out Vector3i origin, out _);
				bench = GameManager.Instance?.World?.GetTileEntity(origin) as TileEntityWorkstation;
			}

			for (int i = 0; i < recipe.ingredients.Count; i++)
			{
				ItemStack ingredient = recipe.ingredients[i];
				if (StackAccess.Value(ingredient) == null || StackAccess.TypeId(StackAccess.Value(ingredient)) == 0)
				{
					continue;
				}

				int per;
				if (!TryShownCount(xui, recipe, StackAccess.Value(ingredient), out per))
				{
					per = RecipeLines.PerCraft(recipe, ingredient, player, tier);
				}

				int need = per * count;
				if (need < 1)
				{
					continue;
				}

				int have = station
					? Storage.CountGrid(bench, StackAccess.Value(ingredient))
					: Storage.CountInv(player, StackAccess.Value(ingredient));
				if (have < need)
				{
					return false;
				}
			}

			return true;
		}

		public static bool TryNearby(XUi xui, out Dictionary<int, int> counts)
		{
			counts = Nearby;
			return poolKnown && xui != null;
		}

		public static bool ReadHeld(XUi xui, Recipe recipe, ItemStack ingredient, int craftCount, out int held, out int total, out int need, int tier = 0)
		{
			held = 0;
			total = 0;
			need = 0;
			if (xui?.playerUI?.entityPlayer == null || recipe == null || StackAccess.Value(ingredient) == null)
			{
				return false;
			}

			EntityPlayer player = xui.playerUI.entityPlayer;
			held = Storage.CountInv(player, StackAccess.Value(ingredient));
			Resolve(xui, out Vector3i origin, out bool station);
			int input = 0;
			if (station)
			{
				TileEntityWorkstation bench = GameManager.Instance?.World?.GetTileEntity(origin) as TileEntityWorkstation;
				input = Storage.CountGrid(bench, StackAccess.Value(ingredient));
			}

			int nearby = 0;
			if (TryNearby(xui, out Dictionary<int, int> pool))
			{
				pool.TryGetValue(StackAccess.TypeId(StackAccess.Value(ingredient)), out nearby);
			}

			if (craftCount < 1)
			{
				craftCount = 1;
			}

			if (!TryShownCount(xui, recipe, StackAccess.Value(ingredient), out int per))
			{
				per = RecipeLines.PerCraft(recipe, ingredient, player, tier);
			}

			need = per > 0 ? per * craftCount : 0;
			int combined = held + nearby;
			total = input > combined ? input : combined;
			if (total < held)
			{
				total = held;
			}

			return true;
		}

		public static bool ReadTracked(XUi xui, Recipe recipe, ItemStack ingredient, int craftCount, out int held, out int total, out int need)
		{
			if (ReadHeld(xui, recipe, ingredient, craftCount, out held, out total, out need))
			{
				return true;
			}

			held = 0;
			total = 0;
			need = 0;
			if (xui?.playerUI?.entityPlayer == null || recipe == null || ingredient == null || RecipeLines.LeaveVanilla(recipe) || StackAccess.Value(ingredient) == null)
			{
				return false;
			}

			EntityPlayer player = xui.playerUI.entityPlayer;
			held = Storage.CountInv(player, StackAccess.Value(ingredient));
			int nearby = 0;
			if (TryNearby(xui, out Dictionary<int, int> pool))
			{
				pool.TryGetValue(StackAccess.TypeId(StackAccess.Value(ingredient)), out nearby);
			}

			if (craftCount < 1)
			{
				craftCount = 1;
			}

			int per = RecipeLines.PerCraft(recipe, ingredient, player, 0);
			need = per > 0 ? per * craftCount : 0;
			total = held + nearby;
			if (total < held)
			{
				total = held;
			}

			return true;
		}

		public static string FormatHeld(int held, int total, int need)
		{
			if (total < held)
			{
				total = held;
			}

			return total + "/" + need;
		}

		public static bool ReadHeldCovers(XUi xui, Recipe recipe, int craftCount, int tier)
		{
			if (xui?.playerUI?.entityPlayer == null || recipe?.ingredients == null || RecipeLines.LeaveVanilla(recipe))
			{
				return false;
			}

			if (craftCount < 1)
			{
				craftCount = 1;
			}

			for (int i = 0; i < recipe.ingredients.Count; i++)
			{
				ItemStack ingredient = recipe.ingredients[i];
				if (!ReadHeld(xui, recipe, ingredient, craftCount, out _, out int total, out int need, tier))
				{
					return false;
				}

				if (need > 0 && total < need)
				{
					return false;
				}
			}

			return true;
		}

		public static bool CoversFromPool(XUi xui, Recipe recipe, int craftCount, int tier)
		{
			if (xui?.playerUI?.entityPlayer == null || RecipeLines.LeaveVanilla(recipe) || recipe?.ingredients == null)
			{
				return false;
			}

			if (!TryNearby(xui, out Dictionary<int, int> nearby))
			{
				return false;
			}

			if (craftCount < 1)
			{
				craftCount = 1;
			}

			EntityPlayer player = xui.playerUI.entityPlayer;
			Resolve(xui, out Vector3i origin, out bool station);
			TileEntityWorkstation bench = station ? GameManager.Instance?.World?.GetTileEntity(origin) as TileEntityWorkstation : null;
			if (RecipeLines.IsMaterialStation(bench))
			{
				return false;
			}

			for (int i = 0; i < recipe.ingredients.Count; i++)
			{
				ItemStack ingredient = recipe.ingredients[i];
				if (StackAccess.Value(ingredient) == null || StackAccess.TypeId(StackAccess.Value(ingredient)) == 0)
				{
					continue;
				}

				if (!TryShownCount(xui, recipe, StackAccess.Value(ingredient), out int per))
				{
					per = RecipeLines.PerCraft(recipe, ingredient, player, tier);
				}

				int required = per * craftCount;
				if (required < 1)
				{
					continue;
				}

				int have = Storage.CountInv(player, StackAccess.Value(ingredient));
				if (nearby.TryGetValue(StackAccess.TypeId(StackAccess.Value(ingredient)), out int extra))
				{
					have += extra;
				}

				if (have < required)
				{
					return false;
				}
			}

			return true;
		}

		public static void OnPool(int requestId, List<Line> lines)
		{
			if (requestId != waitingPool)
			{
				return;
			}

			NearbyScratch.Clear();
			if (lines != null)
			{
				for (int i = 0; i < lines.Count; i++)
				{
					if (lines[i].Type == 0 || lines[i].Nearby <= 0)
					{
						continue;
					}

					NearbyScratch[lines[i].Type] = lines[i].Nearby;
				}
			}

			if (ApplyPool(poolRequested))
			{
				RecipeLines.InvalidateCoverCache();
				listStale = true;
				Dirty();
			}

			poolUntil = Time.unscaledTime + PoolSeconds;
		}

		private static bool ApplyPool(string sig)
		{
			bool changed = !poolKnown || !SamePool();
			if (!changed)
			{
				return false;
			}

			Nearby.Clear();
			foreach (KeyValuePair<int, int> pair in NearbyScratch)
			{
				Nearby[pair.Key] = pair.Value;
			}

			poolSig = sig;
			poolKnown = true;
			return true;
		}

		private static bool SamePool()
		{
			if (Nearby.Count != NearbyScratch.Count)
			{
				return false;
			}

			foreach (KeyValuePair<int, int> pair in NearbyScratch)
			{
				if (!Nearby.TryGetValue(pair.Key, out int have) || have != pair.Value)
				{
					return false;
				}
			}

			return true;
		}

		public static void OnQuery(int requestId, List<Line> lines)
		{
			if (requestId != waitingQuery)
			{
				return;
			}

			Cache.Clear();
			Cache.AddRange(lines);
			cacheSig = requestedSig;
			cacheUntil = Time.unscaledTime + CacheSeconds;
			Dirty();
		}

		public static void OnPay(byte code, int token, List<Line> lines)
		{
			busy = false;
			Finish(code, token, lines);
		}

		public static Recipe RecipeFor(XUiC_IngredientEntry entry)
		{
			if (entry == null)
			{
				return null;
			}

			if (entry.Recipe != null)
			{
				return entry.Recipe;
			}

			XUiController cursor = entry.Parent;
			while (cursor != null)
			{
				XUiC_IngredientList list = cursor as XUiC_IngredientList;
				if (list != null && list.Recipe != null)
				{
					return list.Recipe;
				}

				cursor = cursor.Parent;
			}

			return null;
		}

		public static int IndexOf(XUiC_IngredientEntry entry)
		{
			XUiC_IngredientList list = null;
			XUiController cursor = entry?.Parent;
			while (cursor != null && list == null)
			{
				list = cursor as XUiC_IngredientList;
				cursor = cursor.Parent;
			}

			if (list != null)
			{
				XUiC_IngredientEntry[] rows = list.GetChildrenByType<XUiC_IngredientEntry>();
				for (int i = 0; i < rows.Length; i++)
				{
					if (rows[i] == entry)
					{
						return i;
					}
				}
			}

			return -1;
		}

		public static void CollectShown(XUi xui, Recipe recipe, Dictionary<int, int> dest)
		{
			dest?.Clear();
			if (dest == null || recipe?.ingredients == null)
			{
				return;
			}

			XUiC_IngredientList list = Showing(xui)?.GetChildByType<XUiC_IngredientList>();
			if (list == null || !SameRecipe(list.Recipe, recipe))
			{
				return;
			}

			for (int i = 0; i < recipe.ingredients.Count; i++)
			{
				ItemValue item = StackAccess.Value(recipe.ingredients[i]);
				int type = StackAccess.TypeId(item);
				if (type == 0 || dest.ContainsKey(type))
				{
					continue;
				}

				if (!TryShownCount(xui, recipe, item, out int per))
				{
					continue;
				}

				dest[type] = per;
			}
		}

		private static bool SameRecipe(Recipe shown, Recipe recipe)
		{
			if (shown == null || recipe == null)
			{
				return false;
			}

			if (ReferenceEquals(shown, recipe))
			{
				return true;
			}

			string shownArea = shown.craftingArea ?? "";
			string area = recipe.craftingArea ?? "";
			return shown.itemValueType == recipe.itemValueType
				&& string.Equals(shown.GetName(), recipe.GetName())
				&& string.Equals(shownArea, area)
				&& SameIngredientTypes(shown, recipe);
		}

		private static bool SameIngredientTypes(Recipe left, Recipe right)
		{
			int leftCount = CountRealIngredients(left);
			int rightCount = CountRealIngredients(right);
			if (leftCount != rightCount)
			{
				return false;
			}

			if (left?.ingredients == null)
			{
				return true;
			}

			for (int i = 0; i < left.ingredients.Count; i++)
			{
				int type = StackAccess.TypeId(StackAccess.Value(left.ingredients[i]));
				if (type == 0)
				{
					continue;
				}

				if (!HasIngredientType(right, type))
				{
					return false;
				}
			}

			return true;
		}

		private static int CountRealIngredients(Recipe recipe)
		{
			if (recipe?.ingredients == null)
			{
				return 0;
			}

			int count = 0;
			for (int i = 0; i < recipe.ingredients.Count; i++)
			{
				if (StackAccess.TypeId(StackAccess.Value(recipe.ingredients[i])) != 0)
				{
					count++;
				}
			}

			return count;
		}

		private static bool HasIngredientType(Recipe recipe, int type)
		{
			if (recipe?.ingredients == null)
			{
				return false;
			}

			for (int i = 0; i < recipe.ingredients.Count; i++)
			{
				if (StackAccess.TypeId(StackAccess.Value(recipe.ingredients[i])) == type)
				{
					return true;
				}
			}

			return false;
		}

		public static bool TryShownCount(XUi xui, Recipe recipe, ItemValue item, out int per)
		{
			per = 0;
			int type = StackAccess.TypeId(item);
			XUiC_IngredientList list = Showing(xui)?.GetChildByType<XUiC_IngredientList>();
			if (list == null || !SameRecipe(list.Recipe, recipe) || type == 0)
			{
				return false;
			}

			XUiC_IngredientEntry[] rows = list.GetChildrenByType<XUiC_IngredientEntry>();
			for (int i = 0; i < rows.Length; i++)
			{
				ItemStack shown = rows[i]?.Ingredient;
				if (shown == null || StackAccess.TypeId(StackAccess.Value(shown)) != type)
				{
					continue;
				}

				per = StackAccess.Count(shown);
				return true;
			}

			return false;
		}

		public static void Resolve(XUi xui, out Vector3i origin, out bool station)
		{
			station = false;
			EntityPlayerLocal player = xui.playerUI.entityPlayer;
			origin = new Vector3i(player.position);
			XUiC_CraftingWindowGroup window = Showing(xui);
			XUiC_WorkstationWindowGroup bench = window as XUiC_WorkstationWindowGroup;
			if (bench?.WorkstationData?.TileEntity == null)
			{
				return;
			}

			origin = bench.WorkstationData.TileEntity.ToWorldPos();
			station = true;
		}

		private static void Ensure(XUi xui, Recipe recipe, int count, Vector3i origin, bool station, string sig)
		{
			if (cacheSig == sig && Time.unscaledTime <= cacheUntil)
			{
				return;
			}

			if (Storage.IsServer())
			{
				var shown = new Dictionary<int, int>();
				CollectShown(xui, recipe, shown);
				ServerPay.Query(xui.playerUI.entityPlayer, recipe.GetName(), recipe.craftingArea, count, origin, station, Cache, SelectedTier(xui, recipe), shown);
				cacheSig = sig;
				cacheUntil = Time.unscaledTime + CacheSeconds;
				return;
			}

			if (requestedSig == sig && Time.unscaledTime < nextSend)
			{
				return;
			}

			queryId++;
			if (queryId == 0)
			{
				queryId++;
			}

			waitingQuery = queryId;
			requestedSig = sig;
			nextSend = Time.unscaledTime + CacheSeconds;
			NetPackageQuartermasterRequest.Send(RequestKind.Query, queryId, recipe, count, origin, station, SelectedTier(xui, recipe), xui.playerUI.entityPlayer);
		}

		private static void Finish(byte code, int token, List<Line> lines)
		{
			if (!hasClick)
			{
				busy = false;
				return;
			}

			Click click = pending;
			hasClick = false;
			busy = false;
			if (click.Xui == null)
			{
				if (token != 0)
				{
					Refund(click, token);
				}

				return;
			}

			cacheUntil = 0f;
			if (code == PayCode.Paid || code == PayCode.NoNeed)
			{
				poolUntil = 0f;
			}

			if (code == PayCode.Open)
			{
				Tooltip(click.Xui, "agfQmStorageOpen", "Can't craft that yet. Those materials are in storage someone has open.");
				return;
			}

			if (code == PayCode.Missing)
			{
				InvalidateNearby();
				Tooltip(click.Xui, "agfQmStorageGone", "Can't craft that. Those materials are no longer in storage.");
				return;
			}

			if (code == PayCode.Bad)
			{
				if (token != 0)
				{
					Refund(click, token);
				}

				return;
			}

			if (code != PayCode.Paid && code != PayCode.NoNeed)
			{
				if (token != 0)
				{
					Refund(click, token);
				}

				return;
			}

			if (!SpendLocal(click, lines))
			{
				InvalidateNearby();
				Tooltip(click.Xui, "agfQmStorageGone", "Can't craft that. Those materials are no longer in storage.");
				Refund(click, token);
				return;
			}

			if (!Queue(click, lines))
			{
				GiveBackLocal(click, lines);
				Refund(click, token);
				WarnQueueFull(click.Xui);
				return;
			}

			if (token != 0)
			{
				Ack(click, token);
			}

			Recipe recipe = click.Recipe;
			if (recipe == click.Xui.Recipes.TrackedRecipe)
			{
				click.Xui.Recipes.TrackedRecipe = null;
				click.Xui.Recipes.ResetToPreviousTracked(click.Xui.playerUI.entityPlayer);
			}

			Dirty(click.Window);
		}

		private struct LocalInvSlot
		{
			public bool IsToolbelt;
			public int Index;
			public ItemStack Stack;
			public ItemValue Value;
		}

		private static readonly List<ItemStack> SpentQuality = new List<ItemStack>();
		private static readonly List<ItemStack> SpentQualityGrid = new List<ItemStack>();
		private static readonly List<ItemStack> SpentPlainGrid = new List<ItemStack>();

		private static int SpendQualityInv(XUiM_PlayerInventory playerInv, int type, int count, List<ItemStack> spent)
		{
			if (playerInv == null || count <= 0)
			{
				return 0;
			}
			var candidates = new List<LocalInvSlot>();
			Bag bag = playerInv.Backpack;
			if (bag != null)
			{
				ItemStack[] bagSlots = StorageAccess.BagSlots(bag);
				if (bagSlots != null)
				{
					for (int i = 0; i < bagSlots.Length; i++)
					{
						ItemStack s = bagSlots[i];
						if (s != null && !s.IsEmpty())
						{
							ItemValue iv = StackAccess.Value(s);
							if (iv != null && StackAccess.TypeId(iv) == type && (!iv.HasModSlots || !iv.HasMods()))
							{
								candidates.Add(new LocalInvSlot { IsToolbelt = false, Index = i, Stack = s, Value = iv });
							}
						}
					}
				}
			}
			Inventory toolbelt = playerInv.Toolbelt;
			if (toolbelt != null)
			{
				ItemStack[] toolSlots = StorageAccess.ToolbeltSlots(toolbelt);
				if (toolSlots != null)
				{
					for (int i = 0; i < toolSlots.Length; i++)
					{
						ItemStack s = toolSlots[i];
						if (s != null && !s.IsEmpty())
						{
							ItemValue iv = StackAccess.Value(s);
							if (iv != null && StackAccess.TypeId(iv) == type && (!iv.HasModSlots || !iv.HasMods()))
							{
								candidates.Add(new LocalInvSlot { IsToolbelt = true, Index = i, Stack = s, Value = iv });
							}
						}
					}
				}
			}

			candidates.Sort((a, b) => RecipeLines.CompareQualityAndWear(a.Value, b.Value));

			int needed = count;
			for (int i = 0; i < candidates.Count && needed > 0; i++)
			{
				LocalInvSlot slot = candidates[i];
				int have = StackAccess.Count(slot.Stack);
				int pull = have < needed ? have : needed;
				spent?.Add(new ItemStack(slot.Value.Clone(), pull));
				int remain = have - pull;
				if (remain <= 0)
				{
					if (slot.IsToolbelt) toolbelt.SetItem(slot.Index, ItemStack.Empty.Clone());
					else bag.SetSlot(slot.Index, ItemStack.Empty.Clone());
				}
				else
				{
					StackAccess.SetCount(slot.Stack, remain);
					if (slot.IsToolbelt) toolbelt.SetItem(slot.Index, slot.Stack);
					else bag.SetSlot(slot.Index, slot.Stack);
				}
				needed -= pull;
			}

			return count - needed;
		}

		private static int OutputCount(XUiC_WorkstationOutputGrid grid, ItemValue item)
		{
			if (grid == null || item == null)
			{
				return 0;
			}

			ItemStack[] slots = grid.GetSlots();
			if (slots == null)
			{
				return 0;
			}

			int type = StackAccess.TypeId(item);
			int count = 0;
			for (int i = 0; i < slots.Length; i++)
			{
				ItemValue value = StackAccess.Value(slots[i]);
				if (value == null || StackAccess.TypeId(value) != type || (value.HasModSlots && value.HasMods()))
				{
					continue;
				}

				count += StackAccess.Count(slots[i]);
			}

			return count;
		}

		private static void WriteOutput(XUiC_WorkstationOutputGrid grid, ItemStack[] slots)
		{
			if (grid == null || slots == null)
			{
				return;
			}

			grid.SetSlots(slots);
			grid.UpdateData(slots);
		}

		private static int SpendQualityGrid(XUiC_WorkstationOutputGrid grid, int type, int count, List<ItemStack> spent)
		{
			if (grid == null || count <= 0)
			{
				return 0;
			}

			ItemStack[] slots = grid.GetSlots();
			if (slots == null)
			{
				return 0;
			}

			var candidates = new List<LocalInvSlot>();
			for (int i = 0; i < slots.Length; i++)
			{
				ItemStack s = slots[i];
				if (s != null && !s.IsEmpty())
				{
					ItemValue iv = StackAccess.Value(s);
					if (iv != null && StackAccess.TypeId(iv) == type && (!iv.HasModSlots || !iv.HasMods()))
					{
						candidates.Add(new LocalInvSlot { IsToolbelt = false, Index = i, Stack = s, Value = iv });
					}
				}
			}

			candidates.Sort((a, b) => RecipeLines.CompareQualityAndWear(a.Value, b.Value));

			int needed = count;
			for (int i = 0; i < candidates.Count && needed > 0; i++)
			{
				LocalInvSlot slot = candidates[i];
				int have = StackAccess.Count(slot.Stack);
				int pull = have < needed ? have : needed;
				spent?.Add(new ItemStack(slot.Value.Clone(), pull));
				int remain = have - pull;
				if (remain <= 0)
				{
					slots[slot.Index] = ItemStack.Empty.Clone();
				}
				else
				{
					StackAccess.SetCount(slots[slot.Index], remain);
				}
				needed -= pull;
			}

			WriteOutput(grid, slots);
			return count - needed;
		}

		private static int DecGridPlain(XUiC_WorkstationOutputGrid grid, ItemValue item, int count, List<ItemStack> spent)
		{
			if (grid == null || item == null || count <= 0)
			{
				return 0;
			}

			ItemStack[] slots = grid.GetSlots();
			if (slots == null)
			{
				return 0;
			}

			ItemStack[] snapshot = new ItemStack[slots.Length];
			for (int i = 0; i < slots.Length; i++)
			{
				snapshot[i] = slots[i] != null ? slots[i].Clone() : ItemStack.Empty.Clone();
			}

			int type = StackAccess.TypeId(item);
			int left = count;
			var taken = new List<ItemStack>();
			for (int i = 0; i < slots.Length && left > 0; i++)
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

				int have = StackAccess.Count(stack);
				int pull = have < left ? have : left;
				taken.Add(new ItemStack(value.Clone(), pull));
				int remain = have - pull;
				if (remain <= 0)
				{
					slots[i] = ItemStack.Empty.Clone();
				}
				else
				{
					StackAccess.SetCount(slots[i], remain);
				}

				left -= pull;
			}

			if (left > 0)
			{
				WriteOutput(grid, snapshot);
				return 0;
			}

			WriteOutput(grid, slots);
			if (spent != null)
			{
				spent.AddRange(taken);
			}

			return count;
		}

		private static bool SpendLocal(Click click, List<Line> lines)
		{
			Recipe recipe = click.Recipe;
			if (recipe?.ingredients == null || lines == null || lines.Count != recipe.ingredients.Count)
			{
				return false;
			}

			SpentQuality.Clear();
			SpentQualityGrid.Clear();
			SpentPlainGrid.Clear();
			var plainInv = new List<ItemStack>();
			XUiC_WorkstationOutputGrid grid = click.Window.GetChildByType<XUiC_WorkstationOutputGrid>();
			EntityPlayer spender = click.Xui.playerUI?.entityPlayer;
			var beforeInv = new Dictionary<int, int>();
			for (int i = 0; i < lines.Count; i++)
			{
				ItemValue item = StackAccess.Value(recipe.ingredients[i]);
				int takeInv = lines[i].Inv > lines[i].Need ? lines[i].Need : lines[i].Inv;
				if (takeInv > 0)
				{
					int type = StackAccess.TypeId(item);
					if (!beforeInv.ContainsKey(type))
					{
						beforeInv[type] = Storage.CountInv(spender, item);
					}

					if (beforeInv[type] < takeInv)
					{
						return false;
					}

					if (!RecipeLines.HasQuality(item))
					{
						plainInv.Add(new ItemStack(item.Clone(), takeInv));
					}
				}

				int remNeed = lines[i].Need - takeInv;
				int takeGrid = lines[i].Grid > remNeed ? remNeed : lines[i].Grid;
				if (takeGrid > 0 && (grid == null || OutputCount(grid, item) < takeGrid))
				{
					return false;
				}
			}

			bool plainRemoved = false;
			if (plainInv.Count > 0)
			{
				click.Xui.PlayerInventory.RemoveItems(plainInv, 1, null);
				for (int i = 0; i < plainInv.Count; i++)
				{
					ItemValue item = StackAccess.Value(plainInv[i]);
					int type = StackAccess.TypeId(item);
					beforeInv.TryGetValue(type, out int before);
					int after = Storage.CountInv(spender, item);
					if (before - after < StackAccess.Count(plainInv[i]))
					{
						if (plainRemoved || before != after)
						{
							GiveBackLocal(click, lines, true);
						}

						return false;
					}
				}

				plainRemoved = true;
			}

			for (int i = 0; i < lines.Count; i++)
			{
				ItemValue item = StackAccess.Value(recipe.ingredients[i]);
				int takeInv = lines[i].Inv > lines[i].Need ? lines[i].Need : lines[i].Inv;
				int remNeed = lines[i].Need - takeInv;
				int takeGrid = lines[i].Grid > remNeed ? remNeed : lines[i].Grid;
				bool shortSpend = false;

				if (RecipeLines.HasQuality(item))
				{
					if (takeInv > 0 && SpendQualityInv(click.Xui.PlayerInventory, item.type, takeInv, SpentQuality) < takeInv)
					{
						shortSpend = true;
					}

					if (!shortSpend && takeGrid > 0 && (grid == null || SpendQualityGrid(grid, item.type, takeGrid, SpentQualityGrid) < takeGrid))
					{
						shortSpend = true;
					}
				}
				else if (takeGrid > 0 && DecGridPlain(grid, item, takeGrid, SpentPlainGrid) < takeGrid)
				{
					shortSpend = true;
				}

				if (shortSpend)
				{
					GiveBackLocal(click, lines, plainRemoved);
					return false;
				}
			}

			return true;
		}

		private static void GiveBackLocal(Click click, List<Line> lines)
		{
			GiveBackLocal(click, lines, true);
		}

		private static void GiveBackLocal(Click click, List<Line> lines, bool restorePlain)
		{
			Recipe recipe = click.Recipe;
			if (recipe?.ingredients == null || lines == null)
			{
				return;
			}

			var inv = new List<ItemStack>();
			XUiC_WorkstationOutputGrid grid = click.Window.GetChildByType<XUiC_WorkstationOutputGrid>();
			for (int i = 0; i < lines.Count && i < recipe.ingredients.Count; i++)
			{
				ItemValue item = StackAccess.Value(recipe.ingredients[i]);
				if (RecipeLines.HasQuality(item))
				{
					continue;
				}

				if (!restorePlain)
				{
					continue;
				}

				item = item.Clone();
				int takeInv = lines[i].Inv > lines[i].Need ? lines[i].Need : lines[i].Inv;
				if (takeInv > 0)
				{
					inv.Add(new ItemStack(item, takeInv));
				}

			}

			if (SpentPlainGrid.Count > 0)
			{
				for (int i = 0; i < SpentPlainGrid.Count; i++)
				{
					ItemStack stack = SpentPlainGrid[i];
					if (stack == null || stack.IsEmpty())
					{
						continue;
					}

					if (grid == null || grid.AddToItemStackArray(stack) == -1)
					{
						inv.Add(stack);
					}
				}
			}

			SpentPlainGrid.Clear();

			if (SpentQualityGrid.Count > 0)
			{
				for (int i = 0; i < SpentQualityGrid.Count; i++)
				{
					ItemStack stack = SpentQualityGrid[i];
					if (stack == null || stack.IsEmpty())
					{
						continue;
					}

					if (grid == null || grid.AddToItemStackArray(stack) == -1)
					{
						inv.Add(stack);
					}
				}

				SpentQualityGrid.Clear();
			}

			if (SpentQuality.Count > 0)
			{
				inv.AddRange(SpentQuality);
				SpentQuality.Clear();
			}

			if (inv.Count > 0)
			{
				click.Xui.PlayerInventory.AddItems(inv.ToArray());
			}
		}

		private static bool Queue(Click click, List<Line> lines)
		{
			Recipe source = click.Recipe;
			XUi xui = click.Xui;
			var recipe = new Recipe
			{
				itemValueType = source.itemValueType,
				count = XUiM_Recipes.GetRecipeCraftOutputCount(xui, source),
				craftingArea = source.craftingArea,
				craftExpGain = source.craftExpGain,
				craftingTime = XUiM_Recipes.GetRecipeCraftTime(xui, source),
				craftingToolType = source.craftingToolType,
				craftingTier = click.Tier,
				tags = source.tags,
				UseIngredientModifier = false
			};
			var ingredients = new List<ItemStack>();
			int count = click.Count < 1 ? 1 : click.Count;
			for (int i = 0; i < source.ingredients.Count && i < lines.Count; i++)
			{
				int per = lines[i].Need / count;
				if (per < 1)
				{
					continue;
				}

				ItemValue queueItem = StackAccess.Value(source.ingredients[i]).Clone();
				if (RecipeLines.HasQuality(queueItem))
				{
					if (lines[i].Quality > 0)
					{
						queueItem = new ItemValue(lines[i].Type, lines[i].Quality, lines[i].Quality);
						queueItem.UseTimes = lines[i].Wear;
					}
					else
					{
						ItemValue worst = WorstSpent(lines[i].Type);
						if (worst != null)
						{
							queueItem = worst.Clone();
						}
					}
				}

				ingredients.Add(new ItemStack(queueItem, per));
			}

			recipe.AddIngredients(ingredients);
			if (click.Window is XUiC_WorkstationWindowGroup bench)
			{
				bench.GetChildByType<XUiC_WorkstationFuelGrid>()?.TurnOn();
			}

			return click.Window.AddItemToQueue(recipe, click.Count);
		}

		private static ItemValue WorstSpent(int type)
		{
			ItemValue worst = null;
			ConsiderWorst(SpentQuality, type, ref worst);
			ConsiderWorst(SpentQualityGrid, type, ref worst);
			return worst;
		}

		private static void ConsiderWorst(List<ItemStack> spent, int type, ref ItemValue worst)
		{
			if (spent == null)
			{
				return;
			}

			for (int i = 0; i < spent.Count; i++)
			{
				ItemValue value = StackAccess.Value(spent[i]);
				if (value == null || StackAccess.TypeId(value) != type)
				{
					continue;
				}

				if (worst == null || RecipeLines.CompareQualityAndWear(value, worst) < 0)
				{
					worst = value;
				}
			}
		}

		private static void Ack(Click click, int token)
		{
			if (Storage.IsServer())
			{
				ServerPay.Ack(click.Xui.playerUI.entityPlayer.entityId, token);
				return;
			}

			NetPackageQuartermasterRequest.Send(RequestKind.Ack, 0, click.Recipe, click.Count, Vector3i.zero, false, token);
		}

		private static void Refund(Click click, int token)
		{
			if (token == 0)
			{
				return;
			}

			if (Storage.IsServer())
			{
				int entityId = click.Xui != null ? click.Xui.playerUI.entityPlayer.entityId : -1;
				if (entityId >= 0)
				{
					ServerPay.Refund(entityId, token);
				}

				return;
			}

			NetPackageQuartermasterRequest.Send(RequestKind.Refund, 0, click.Recipe, click.Count, Vector3i.zero, false, token);
		}

		internal static void PoolsReady()
		{
			poolUntil = 0f;
			listStale = true;
		}

		private static XUiC_CraftingWindowGroup Showing(XUi xui)
		{
			if (xui?.WindowGroups == null)
			{
				return null;
			}

			for (int i = 0; i < xui.WindowGroups.Count; i++)
			{
				XUiWindowGroup group = xui.WindowGroups[i];
				if (group == null || !group.isShowing)
				{
					continue;
				}

				if (group.Controller is XUiC_CraftingWindowGroup crafting)
				{
					return crafting;
				}
			}

			return null;
		}

		private static bool QueueFull(XUiC_CraftingWindowGroup window)
		{
			if (window?.craftingQueue == null)
			{
				return false;
			}

			XUiC_RecipeStack[] slots = window.craftingQueue.GetRecipesToCraft();
			if (slots == null || slots.Length == 0)
			{
				return false;
			}

			for (int i = 0; i < slots.Length; i++)
			{
				if (slots[i] == null || slots[i].GetRecipe() == null)
				{
					return false;
				}
			}

			return true;
		}

		private static void Tooltip(XUi xui, string key, string fallback)
		{
			string text = Localization.Get(key);
			if (string.IsNullOrEmpty(text) || text == key)
			{
				text = fallback;
			}

			GameManager.ShowTooltip(xui.playerUI.entityPlayer, text);
			Manager.PlayInsidePlayerHead("ui_denied");
		}

		private static void WarnQueueFull(XUi xui)
		{
			GameManager.ShowTooltip(xui.playerUI.entityPlayer, Localization.Get("xuiCraftQueueFull"));
			Manager.PlayInsidePlayerHead("ui_denied");
		}

		private static void Dirty(XUiC_CraftingWindowGroup window = null)
		{
			if (window != null)
			{
				window.SetAllChildrenDirty();
				return;
			}

			XUi xui = pending.Xui ?? lastXui ?? GameManager.Instance?.World?.GetPrimaryPlayer()?.playerUI?.xui;
			if (xui == null)
			{
				return;
			}

			Showing(xui)?.SetAllChildrenDirty();
			xui.GetChildByType<XUiC_RecipeTrackerIngredientEntry>()?.Owner?.SetAllChildrenDirty();
		}

		private static int Moved(Vector3i a, Vector3i b)
		{
			int dx = a.x > b.x ? a.x - b.x : b.x - a.x;
			int dy = a.y > b.y ? a.y - b.y : b.y - a.y;
			int dz = a.z > b.z ? a.z - b.z : b.z - a.z;
			int m = dx > dy ? dx : dy;
			return m > dz ? m : dz;
		}

		private static string Sig(Recipe recipe, int count, Vector3i origin, bool station)
		{
			return recipe.GetName() + "|" + (recipe.craftingArea ?? "") + "|" + count + "|" + origin.x + "|" + origin.y + "|" + origin.z + "|" + station;
		}

		private struct Click
		{
			public XUi Xui;
			public XUiC_CraftingWindowGroup Window;
			public Recipe Recipe;
			public int Tier;
			public int Count;
		}
	}

	internal static class RequestKind
	{
		public const byte Query = 1;
		public const byte Pay = 2;
		public const byte Ack = 3;
		public const byte Refund = 4;
		public const byte Pool = 5;
	}

	[Preserve]
	public abstract class NetPackageQuartermasterRequest : NetPackage
	{
		private byte kind;
		private int requestId;
		private string name = "";
		private string area = "";
		private short count;
		private int x;
		private int y;
		private int z;
		private bool station;
		private int token;
		private readonly Dictionary<int, int> held = new Dictionary<int, int>();
		private readonly Dictionary<int, int> shown = new Dictionary<int, int>();

		public override NetPackageDirection PackageDirection => NetPackageDirection.ToServer;

		public static void Send(byte kind, int requestId, Recipe recipe, int count, Vector3i origin, bool station, int token, EntityPlayer heldFrom = null)
		{
			ConnectionManager manager = SingletonMonoBehaviour<ConnectionManager>.Instance;
			if (manager == null)
			{
				return;
			}

			manager.SendToServer(PackageEmit.Take<NetPackageQuartermasterRequest>().Setup(
				kind,
				requestId,
				recipe != null ? recipe.GetName() : "",
				recipe != null ? recipe.craftingArea ?? "" : "",
				count,
				origin,
				station,
				token,
				heldFrom,
				recipe));
		}

		public NetPackageQuartermasterRequest Setup(byte kind, int requestId, string name, string area, int count, Vector3i origin, bool station, int token, EntityPlayer heldFrom = null, Recipe recipe = null)
		{
			this.kind = kind;
			this.requestId = requestId;
			this.name = name ?? "";
			this.area = area ?? "";
			this.count = (short)(count > short.MaxValue ? short.MaxValue : count);
			x = origin.x;
			y = origin.y;
			z = origin.z;
			this.station = station;
			this.token = token;
			held.Clear();
			shown.Clear();
			if (kind == RequestKind.Pay)
			{
				Storage.CollectHeld(heldFrom, recipe, held);
			}

			if (kind == RequestKind.Pay || kind == RequestKind.Query)
			{
				EntityPlayerLocal local = heldFrom as EntityPlayerLocal;
				CraftBridge.CollectShown(local?.playerUI?.xui, recipe, shown);
			}

			return this;
		}

		public override void read(PooledBinaryReader reader)
		{
			kind = reader.ReadByte();
			requestId = reader.ReadInt32();
			name = reader.ReadString();
			area = reader.ReadString();
			count = reader.ReadInt16();
			x = reader.ReadInt32();
			y = reader.ReadInt32();
			z = reader.ReadInt32();
			station = reader.ReadBoolean();
			token = reader.ReadInt32();
			held.Clear();
			int heldCount = reader.ReadInt16();
			if (heldCount < 0)
			{
				heldCount = 0;
			}

			for (int i = 0; i < heldCount; i++)
			{
				int type = reader.ReadInt32();
				int have = reader.ReadInt32();
				if (type != 0)
				{
					held[type] = have;
				}
			}

			shown.Clear();
			int shownCount = reader.ReadInt16();
			if (shownCount < 0)
			{
				shownCount = 0;
			}

			for (int i = 0; i < shownCount; i++)
			{
				int type = reader.ReadInt32();
				int per = reader.ReadInt32();
				if (type != 0)
				{
					shown[type] = per;
				}
			}
		}

		public override void write(PooledBinaryWriter writer)
		{
			base.write(writer);
			WritePayload(writer);
		}

		private void WritePayload(BinaryWriter raw)
		{
			raw.Write(kind);
			raw.Write(requestId);
			raw.Write(name ?? "");
			raw.Write(area ?? "");
			raw.Write(count);
			raw.Write(x);
			raw.Write(y);
			raw.Write(z);
			raw.Write(station);
			raw.Write(token);
			int heldCount = Line.WireCount(held.Count);
			raw.Write((short)heldCount);
			int written = 0;
			foreach (KeyValuePair<int, int> pair in held)
			{
				if (written >= heldCount)
				{
					break;
				}

				raw.Write(pair.Key);
				raw.Write(pair.Value);
				written++;
			}

			int shownCount = Line.WireCount(shown.Count);
			raw.Write((short)shownCount);
			written = 0;
			foreach (KeyValuePair<int, int> pair in shown)
			{
				if (written >= shownCount)
				{
					break;
				}

				raw.Write(pair.Key);
				raw.Write(pair.Value);
				written++;
			}
		}

		public override void ProcessPackage(World world, GameManager callbacks)
		{
			if (world == null || Sender == null)
			{
				return;
			}

			EntityPlayer player = world.GetEntity(Sender.entityId) as EntityPlayer;
			if (player == null)
			{
				return;
			}

			Vector3i origin = new Vector3i(x, y, z);
			if (kind == RequestKind.Ack)
			{
				ServerPay.Ack(player.entityId, token);
				return;
			}

			if (kind == RequestKind.Refund)
			{
				ServerPay.Refund(player.entityId, token);
				return;
			}

			var lines = new List<Line>();
			if (kind == RequestKind.Pool)
			{
				ServerPay.Remember(player, origin, station, requestId);
				ServerPay.Pool(player, origin, station, lines);
				Reply(player.entityId, RequestKind.Pool, 0, requestId, 0, lines);
				return;
			}
			if (kind == RequestKind.Query)
			{
				ServerPay.Query(player, name, area, count, origin, station, lines, token, shown);
				Reply(player.entityId, RequestKind.Query, 0, requestId, 0, lines);
				return;
			}

			if (kind == RequestKind.Pay)
			{
				int payToken;
				byte code = ServerPay.Pay(player, name, area, count, origin, station, lines, out payToken, token, held, shown);
				Reply(player.entityId, RequestKind.Pay, code, requestId, payToken, lines);
			}
		}

		// 3.2 NetPackage.GetLength. Not an override: 3.3 removed that method. PackageEmit adds the override on 3.2.
		// Must match WritePayload exactly. A padded guess kicks 3.2 the same way a short/int mismatch kicks 3.3.
		public int GetLength()
		{
			return 28 + PacketWire.StringSize(name) + PacketWire.StringSize(area) + (Line.WireCount(held.Count) * 8) + (Line.WireCount(shown.Count) * 8);
		}

		internal static void Reply(int entityId, byte kind, byte code, int requestId, int token, List<Line> lines)
		{
			ConnectionManager manager = SingletonMonoBehaviour<ConnectionManager>.Instance;
			if (manager == null)
			{
				return;
			}

			manager.SendPackage(
				PackageEmit.Take<NetPackageQuartermasterReply>().Setup(kind, code, requestId, token, lines),
				false,
				entityId);
		}
	}

	[Preserve]
	public abstract class NetPackageQuartermasterReply : NetPackage
	{
		private byte kind;
		private byte code;
		private int requestId;
		private int token;
		private readonly List<Line> lines = new List<Line>();

		public override NetPackageDirection PackageDirection => NetPackageDirection.ToClient;

		internal NetPackageQuartermasterReply Setup(byte kind, byte code, int requestId, int token, List<Line> source)
		{
			this.kind = kind;
			this.code = code;
			this.requestId = requestId;
			this.token = token;
			lines.Clear();
			if (source != null)
			{
				lines.AddRange(source);
			}

			return this;
		}

		public override void read(PooledBinaryReader reader)
		{
			kind = reader.ReadByte();
			code = reader.ReadByte();
			requestId = reader.ReadInt32();
			token = reader.ReadInt32();
			lines.Clear();
			int count = reader.ReadInt16();
			for (int i = 0; i < count; i++)
			{
				lines.Add(Line.Read(reader));
			}
		}

		public override void write(PooledBinaryWriter writer)
		{
			base.write(writer);
			WritePayload(writer);
		}

		private void WritePayload(BinaryWriter raw)
		{
			int count = Line.WireCount(lines.Count);
			raw.Write(kind);
			raw.Write(code);
			raw.Write(requestId);
			raw.Write(token);
			raw.Write((short)count);
			for (int i = 0; i < count; i++)
			{
				lines[i].Write(raw);
			}
		}

		public override void ProcessPackage(World world, GameManager callbacks)
		{
			if (kind == RequestKind.Query)
			{
				CraftBridge.OnQuery(requestId, lines);
				return;
			}

			if (kind == RequestKind.Pool)
			{
				CraftBridge.OnPool(requestId, lines);
				return;
			}

			if (kind == RequestKind.Pay)
			{
				CraftBridge.OnPay(code, token, lines);
			}
		}

		// 3.2 NetPackage.GetLength. Not an override: 3.3 removed that method. PackageEmit adds the override on 3.2.
		public int GetLength()
		{
			return 12 + Line.WireCount(lines.Count) * Line.WireSize;
		}
	}
}
