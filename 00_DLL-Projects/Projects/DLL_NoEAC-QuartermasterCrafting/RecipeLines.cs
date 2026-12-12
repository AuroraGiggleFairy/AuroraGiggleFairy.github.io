using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace QuartermasterCrafting
{
	internal struct Line
	{
		// Type Need Inv Grid Nearby Open (int32 x6) + Quality (int16) + Wear (single)
		public const int WireSize = 30;

		public int Type;
		public int Need;
		public int Inv;
		public int Grid;
		public int Nearby;
		public int Open;
		public int Quality;
		public float Wear;

		public void Write(BinaryWriter writer)
		{
			writer.Write(Type);
			writer.Write(Need);
			writer.Write(Inv);
			writer.Write(Grid);
			writer.Write(Nearby);
			writer.Write(Open);
			writer.Write(ToWireQuality(Quality));
			writer.Write(Wear);
		}

		public static Line Read(PooledBinaryReader reader)
		{
			return new Line
			{
				Type = reader.ReadInt32(),
				Need = reader.ReadInt32(),
				Inv = reader.ReadInt32(),
				Grid = reader.ReadInt32(),
				Nearby = reader.ReadInt32(),
				Open = reader.ReadInt32(),
				Quality = reader.ReadInt16(),
				Wear = reader.ReadSingle()
			};
		}

		public static short ToWireQuality(int quality)
		{
			if (quality > short.MaxValue)
			{
				return short.MaxValue;
			}

			if (quality < 0)
			{
				return 0;
			}

			return (short)quality;
		}

		public static int WireCount(int count)
		{
			if (count < 0)
			{
				return 0;
			}

			if (count > short.MaxValue)
			{
				return short.MaxValue;
			}

			return count;
		}
	}

	internal static class PacketWire
	{
		public static int StringSize(string text)
		{
			if (text == null)
			{
				text = "";
			}

			int bytes = Encoding.UTF8.GetByteCount(text);
			int lengthBytes = 1;
			int value = bytes;
			while (value >= 0x80)
			{
				value >>= 7;
				lengthBytes++;
			}

			return lengthBytes + bytes;
		}
	}

	internal static class RecipeLines
	{
		public static bool LeaveVanilla(Recipe recipe)
		{
			if (recipe == null || recipe.materialBasedRecipe || recipe.ingredients == null)
			{
				return true;
			}

			if (IsMaterialArea(recipe.craftingArea))
			{
				return true;
			}

			if (XUiM_Recipes.GetCraftingInputModifier(recipe) == 0f)
			{
				return true;
			}

			return false;
		}

		public static bool IsMaterialArea(string area)
		{
			return !string.IsNullOrEmpty(area)
				&& area.Equals("forge", StringComparison.OrdinalIgnoreCase);
		}

		public static bool IsMaterialStation(TileEntityWorkstation bench)
		{
			if (bench == null)
			{
				return false;
			}

			Block block = bench.blockValue.Block;
			string blockName = block != null ? block.GetBlockName() : null;
			if (!string.IsNullOrEmpty(blockName)
				&& blockName.IndexOf("campfire", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				return false;
			}

			string[] names = bench.MaterialNames;
			return names != null && names.Length > 0;
		}

		public static bool IsCookArea(string area)
		{
			return !string.IsNullOrEmpty(area)
				&& area.Equals("campfire", StringComparison.OrdinalIgnoreCase);
		}

		public static bool HasQuality(ItemValue value)
		{
			ItemClass item = value?.ItemClass;
			if (item == null || item is ItemClassModifier)
			{
				return false;
			}

			return value.HasQuality;
		}

		public static bool HasQualityIngredient(Recipe recipe)
		{
			if (recipe?.ingredients == null)
			{
				return false;
			}

			for (int i = 0; i < recipe.ingredients.Count; i++)
			{
				ItemValue item = StackAccess.Value(recipe.ingredients[i]);
				if (HasQuality(item))
				{
					return true;
				}
			}

			return false;
		}

		public static int CompareQualityAndWear(ItemValue left, ItemValue right)
		{
			if (left == null && right == null) return 0;
			if (left == null) return 1;
			if (right == null) return -1;

			int qLeft = (int)left.Quality;
			int qRight = (int)right.Quality;
			int cmp = qLeft.CompareTo(qRight);
			if (cmp != 0)
			{
				return cmp;
			}

			float wearLeft = left.PercentUsesLeft;
			float wearRight = right.PercentUsesLeft;
			cmp = wearLeft.CompareTo(wearRight);
			if (cmp != 0)
			{
				return cmp;
			}

			return right.UseTimes.CompareTo(left.UseTimes);
		}

		private static readonly Dictionary<int, int> NeedCache = new Dictionary<int, int>();
		private static readonly Dictionary<string, FastTags<TagGroup.Global>> TagCache = new Dictionary<string, FastTags<TagGroup.Global>>();
		private static int needFrame = -1;
		private static int tierFrame = -1;
		private static int tierPlayer;
		private static int tierRecipe;
		private static int tierArea;
		private static int tierValue;

		public static int PerCraft(Recipe recipe, ItemStack ingredient, EntityPlayer player, int tier)
		{
			if (recipe == null || ingredient == null || player == null)
			{
				return 0;
			}

			if (tier < 1)
			{
				tier = Tier(recipe, player);
			}

			return CachedNeed(recipe, ingredient, player, tier);
		}

		public static int NeedAtTier(Recipe recipe, ItemStack ingredient, EntityAlive actor, int tier)
		{
			if (recipe == null || ingredient == null)
			{
				return 0;
			}

			return CachedNeed(recipe, ingredient, actor, tier);
		}

		private static int Tier(Recipe recipe, EntityPlayer player)
		{
			int frame = Time.frameCount;
			int playerId = player.entityId;
			int area = recipe.craftingArea != null ? recipe.craftingArea.GetHashCode() : 0;
			if (tierFrame == frame && tierPlayer == playerId && tierRecipe == recipe.itemValueType && tierArea == area)
			{
				return tierValue;
			}

			tierFrame = frame;
			tierPlayer = playerId;
			tierRecipe = recipe.itemValueType;
			tierArea = area;
			tierValue = recipe.GetCraftingTier(player);
			return tierValue;
		}

		private static int CachedNeed(Recipe recipe, ItemStack ingredient, EntityAlive actor, int tier)
		{
			int frame = Time.frameCount;
			if (needFrame != frame)
			{
				NeedCache.Clear();
				needFrame = frame;
			}

			int type = StackAccess.Value(ingredient) != null ? StackAccess.TypeId(StackAccess.Value(ingredient)) : 0;
			int actorId = actor != null ? actor.entityId : 0;
			unchecked
			{
				int key = recipe.itemValueType;
				key = (key * 31) ^ actorId;
				key = (key * 31) ^ type;
				key = (key * 31) ^ StackAccess.Count(ingredient);
				key = (key * 31) ^ tier;
				key = (key * 31) ^ (recipe.craftingArea != null ? recipe.craftingArea.GetHashCode() : 0);
				if (NeedCache.TryGetValue(key, out int cached))
				{
					return cached;
				}

				int count = ComputeNeed(recipe, ingredient, actor, tier);
				NeedCache[key] = count;
				return count;
			}
		}

		private static int ComputeNeed(Recipe recipe, ItemStack ingredient, EntityAlive actor, int tier)
		{
			if (XUiM_Recipes.GetCraftingInputModifier(recipe) == 0f)
			{
				return 0;
			}

			int count = StackAccess.Count(ingredient);
			if (!recipe.UseIngredientModifier || StackAccess.Value(ingredient)?.ItemClass == null)
			{
				return count;
			}

			string name = StackAccess.Value(ingredient).ItemClass.GetItemName();
			if (name == null)
			{
				name = "";
			}

			if (!TagCache.TryGetValue(name, out FastTags<TagGroup.Global> tags))
			{
				tags = FastTags<TagGroup.Global>.Parse(name);
				TagCache[name] = tags;
			}

			count = (int)EffectManager.GetValue(
				PassiveEffects.CraftingIngredientCount,
				null,
				StackAccess.Count(ingredient),
				actor,
				recipe,
				tags,
				true,
				true,
				true,
				true,
				true,
				tier);
			if (count <= 0)
			{
				return count;
			}

			count = (int)(count * XUiM_Recipes.GetCraftingInputModifier(recipe));
			if (XUiM_Recipes.CraftingInputModifier > 0f)
			{
				count = Utils.FastMax(1, count);
			}

			return count;
		}

		private static readonly Dictionary<int, bool> CoverCache = new Dictionary<int, bool>();

		public static void InvalidateCoverCache()
		{
			CoverCache.Clear();
		}

		public static bool CoveredFromPool(IList<ItemStack> items, Recipe recipe, EntityPlayer player, Dictionary<int, int> nearby, int tier)
		{
			if (recipe?.ingredients == null || player == null || nearby == null || !TouchesPool(recipe, nearby))
			{
				return false;
			}

			if (tier < 1)
			{
				tier = recipe.GetCraftingTier(player);
			}

			int key = CoverKey(recipe, items, nearby, tier, player.entityId);
			if (CoverCache.TryGetValue(key, out bool cached))
			{
				return cached;
			}

			bool covered = TierCovered(items, recipe, player, nearby, tier);
			if (CoverCache.Count > 2048)
			{
				CoverCache.Clear();
			}

			CoverCache[key] = covered;
			return covered;
		}

		private static bool TouchesPool(Recipe recipe, Dictionary<int, int> nearby)
		{
			for (int i = 0; i < recipe.ingredients.Count; i++)
			{
				ItemValue item = StackAccess.Value(recipe.ingredients[i]);
				if (item != null && nearby.TryGetValue(StackAccess.TypeId(item), out int extra) && extra > 0)
				{
					return true;
				}
			}

			return false;
		}

		private static int CoverKey(Recipe recipe, IList<ItemStack> items, Dictionary<int, int> nearby, int tier, int playerId)
		{
			unchecked
			{
				int key = recipe.itemValueType;
				key = (key * 31) ^ playerId;
				key = (key * 31) ^ (recipe.craftingArea != null ? recipe.craftingArea.GetHashCode() : 0);
				key = (key * 31) ^ tier;
				for (int i = 0; i < recipe.ingredients.Count; i++)
				{
					ItemValue item = StackAccess.Value(recipe.ingredients[i]);
					int type = item != null ? StackAccess.TypeId(item) : 0;
					nearby.TryGetValue(type, out int extra);
					key = (key * 31) ^ type;
					key = (key * 31) ^ CountOf(items, type);
					key = (key * 31) ^ extra;
				}

				return key;
			}
		}

		public static int MaxCrafts(XUi xui, Recipe recipe, Dictionary<int, int> nearby)
		{
			if (xui?.playerUI?.entityPlayer == null || recipe?.ingredients == null || nearby == null)
			{
				return -1;
			}

			EntityPlayer player = xui.playerUI.entityPlayer;
			int best = int.MaxValue;
			bool required = false;
			for (int i = 0; i < recipe.ingredients.Count; i++)
			{
				ItemStack ingredient = recipe.ingredients[i];
				if (StackAccess.Value(ingredient) == null || StackAccess.TypeId(StackAccess.Value(ingredient)) == 0)
				{
					continue;
				}

				int need;
				if (!CraftBridge.TryShownCount(xui, recipe, StackAccess.Value(ingredient), out need))
				{
					need = PerCraft(recipe, ingredient, player, 0);
				}
				if (need < 1)
				{
					continue;
				}

				required = true;
				int have = Storage.CountInv(player, StackAccess.Value(ingredient));
				if (nearby.TryGetValue(StackAccess.TypeId(StackAccess.Value(ingredient)), out int extra))
				{
					have += extra;
				}

				int crafts = have / need;
				if (crafts < best)
				{
					best = crafts;
				}
			}

			if (!required)
			{
				return 10000;
			}

			if (best == int.MaxValue)
			{
				return 0;
			}

			return Mathf.Clamp(best, 0, 10000);
		}

		private static int ShownOrNeed(EntityAlive actor, Recipe recipe, ItemStack ingredient, int tier)
		{
			EntityPlayerLocal local = actor as EntityPlayerLocal;
			if (local != null && CraftBridge.TryShownCount(local.playerUI?.xui, recipe, StackAccess.Value(ingredient), out int shown))
			{
				return shown;
			}

			return NeedAtTier(recipe, ingredient, actor, tier);
		}

		private static bool TierCovered(IList<ItemStack> items, Recipe recipe, EntityAlive actor, Dictionary<int, int> nearby, int tier)
		{
			for (int i = 0; i < recipe.ingredients.Count; i++)
			{
				ItemStack ingredient = recipe.ingredients[i];
				if (StackAccess.Value(ingredient) == null || StackAccess.TypeId(StackAccess.Value(ingredient)) == 0)
				{
					continue;
				}

				int need = ShownOrNeed(actor, recipe, ingredient, tier);
				if (need < 0)
				{
					return false;
				}

				if (need < 1)
				{
					continue;
				}

				int have = CountOf(items, StackAccess.TypeId(StackAccess.Value(ingredient)));
				if (nearby.TryGetValue(StackAccess.TypeId(StackAccess.Value(ingredient)), out int extra))
				{
					have += extra;
				}

				if (have < need)
				{
					return false;
				}
			}

			return true;
		}

		private static int CountOf(IList<ItemStack> items, int type)
		{
			if (items == null)
			{
				return 0;
			}

			int count = 0;
			for (int i = 0; i < items.Count; i++)
			{
				ItemStack stack = items[i];
				if (StackAccess.Value(stack) == null || StackAccess.TypeId(StackAccess.Value(stack)) != type)
				{
					continue;
				}

				if (StackAccess.Value(stack).HasModSlots && StackAccess.Value(stack).HasMods())
				{
					continue;
				}

				count += StackAccess.Count(stack);
			}

			return count;
		}

		public static bool Covers(List<Line> lines)
		{
			for (int i = 0; i < lines.Count; i++)
			{
				Line line = lines[i];
				if (line.Inv + line.Grid + line.Nearby < line.Need)
				{
					return false;
				}
			}

			return true;
		}

		public static bool VanillaPays(List<Line> lines, bool station)
		{
			for (int i = 0; i < lines.Count; i++)
			{
				Line line = lines[i];
				int local = line.Inv + (station ? line.Grid : 0);
				if (local < line.Need)
				{
					return false;
				}
			}

			return true;
		}
	}
}
