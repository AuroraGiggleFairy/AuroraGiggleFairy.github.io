using System;
using System.Collections.Generic;
using HarmonyLib;

// Quartermaster Crafting patches: count and craft with items in nearby storage.
namespace QuartermasterCrafting
{
	// Shows have/need counts that include nearby storage on ingredient rows.
	[HarmonyPatch(typeof(XUiC_IngredientEntry), "GetBindingValueInternal")]
	internal static class Patch_IngredientEntry
	{
		private static bool Prefix(XUiC_IngredientEntry __instance, ref bool __result, ref string value, string bindingName)
		{
			if (bindingName != "haveneedcount")
			{
				return true;
			}

			try
			{
				if (__instance.windowGroup == null || !__instance.windowGroup.isShowing)
				{
					return true;
				}

				ItemStack ingredient = __instance.Ingredient;
				Recipe recipe = CraftBridge.RecipeFor(__instance);
				if (recipe == null || ingredient == null || RecipeLines.LeaveVanilla(recipe) || __instance.xui == null)
				{
					return true;
				}

				int count = CraftBridge.ShownCraftCount(__instance.windowGroup.Controller);
				if (!CraftBridge.ReadHeld(__instance.xui, recipe, ingredient, count, out int held, out int total, out int need))
				{
					return true;
				}

				value = CraftBridge.FormatHeld(held, total, need);
				__result = true;
				return false;
			}
			catch (Exception ex)
			{
				Log.Error("ingredient line", ex);
				return true;
			}
		}
	}

	// Shows counts that include nearby storage in the recipe tracker.
	[HarmonyPatch(typeof(XUiC_RecipeTrackerIngredientEntry), "GetBindingValueInternal")]
	internal static class Patch_RecipeTrackerIngredient
	{
		public static bool Prefix(XUiC_RecipeTrackerIngredientEntry __instance, ref bool __result, ref string value, string bindingName)
		{
			if (bindingName != "itemcount" && bindingName != "ingredientcompletehexcolor")
			{
				return true;
			}

			if (__instance?.Ingredient == null || __instance.Owner?.Recipe == null || __instance.xui == null)
			{
				return true;
			}

			try
			{
				CraftBridge.RefreshPool(__instance.xui);
				int count = __instance.Owner.Count;
				if (count < 1)
				{
					count = 1;
				}

				if (!CraftBridge.ReadTracked(__instance.xui, __instance.Owner.Recipe, __instance.Ingredient, count, out int held, out int total, out int need))
				{
					return true;
				}

				__instance.IsComplete = total >= need;
				if (bindingName == "itemcount")
				{
					value = CraftBridge.FormatHeld(held, total, need);
				}
				else
				{
					value = total >= need ? __instance.Owner.completeHexColor : __instance.Owner.incompleteHexColor;
				}

				__result = true;
				return false;
			}
			catch (Exception ex)
			{
				Log.Error("tracked ingredient", ex);
				return true;
			}
		}
	}

	// Turns the craft button on when nearby storage has what is missing.
	[HarmonyPatch(typeof(ItemActionEntryCraft), "RefreshEnabled")]
	internal static class Patch_RefreshCraft
	{
		private static void Postfix(ItemActionEntryCraft __instance, XUiC_RecipeCraftCount ___craftCountControl, int ___craftingTier)
		{
			if (__instance == null || __instance.Enabled)
			{
				return;
			}

			try
			{
				XUiC_RecipeEntry entry = __instance.ItemController as XUiC_RecipeEntry;
				Recipe recipe = entry?.Recipe;
				XUi xui = __instance.ItemController?.xui;
				EntityPlayer player = xui?.playerUI?.entityPlayer;
				if (recipe == null || xui == null || player == null || !entry.IsCurrentWorkstation)
				{
					return;
				}

				if (!XUiM_Recipes.GetRecipeIsUnlocked(xui, recipe) || ___craftingTier > recipe.GetCraftingTier(player))
				{
					return;
				}

				int count = ___craftCountControl != null ? ___craftCountControl.Count : 1;
				if (CraftBridge.ReadHeldCovers(xui, recipe, count, ___craftingTier))
				{
					__instance.Enabled = true;
				}
			}
			catch (Exception ex)
			{
				Log.Error("craft button", ex);
			}
		}
	}

	// Counts nearby storage when checking if a recipe has its items.
	[HarmonyPatch(typeof(ItemActionEntryCraft), "hasItems")]
	internal static class Patch_HasItems
	{
		private static void Postfix(ref bool __result, XUi _xui, Recipe _recipe, XUiC_RecipeCraftCount ___craftCountControl, int ___craftingTier)
		{
			if (__result || RecipeLines.LeaveVanilla(_recipe))
			{
				return;
			}

			try
			{
				int count = ___craftCountControl != null ? ___craftCountControl.Count : 1;
				if (CraftBridge.CoversFromPool(_xui, _recipe, count, ___craftingTier) || CraftBridge.ReadHeldCovers(_xui, _recipe, count, ___craftingTier))
				{
					__result = true;
				}
			}
			catch (Exception ex)
			{
				Log.Error("has items", ex);
			}
		}
	}

	// Crafts with items from nearby storage when the craft button is clicked.
	[HarmonyPatch(typeof(ItemActionEntryCraft), "OnActivated")]
	internal static class Patch_OnActivated
	{
		private static bool Prefix(ItemActionEntryCraft __instance, XUiC_RecipeCraftCount ___craftCountControl, int ___craftingTier)
		{
			try
			{
				return CraftBridge.HandleClick(__instance, ___craftCountControl, ___craftingTier);
			}
			catch (Exception ex)
			{
				Log.Error("craft click", ex);
				return true;
			}
		}
	}

	// Times the ingredient check while testing; the timing only logs when its flag is turned on.
	[HarmonyPatch(typeof(XUiM_Recipes), nameof(XUiM_Recipes.HasIngredientsForRecipe))]
	internal static class Patch_HasIngredients
	{
		private static void Prefix(out long __state)
		{
			__state = OpenTrace.Now();
		}

		private static void Postfix(ref bool __result, IList<ItemStack> allItems, Recipe _recipe, EntityAlive _ea, long __state)
		{
			try
			{
				if (__result || RecipeLines.LeaveVanilla(_recipe))
				{
					return;
				}

				EntityPlayerLocal player = _ea as EntityPlayerLocal;
				XUi xui = player?.playerUI?.xui;
				if (xui == null)
				{
					return;
				}

				if (CraftBridge.ReadHeldCovers(xui, _recipe, 1, CraftBridge.SelectedTier(xui, _recipe)))
				{
					__result = true;
					return;
				}

				if (!CraftBridge.TryNearby(xui, out Dictionary<int, int> nearby))
				{
					return;
				}

				if (RecipeLines.CoveredFromPool(allItems, _recipe, player, nearby, CraftBridge.SelectedTier(xui, _recipe)))
				{
					__result = true;
				}
			}
			catch (Exception ex)
			{
				Log.Error("recipe list", ex);
			}
			finally
			{
				OpenTrace.AddFrame("qm HasIngredients", __state);
			}
		}
	}

	// Counts nearby storage when working out how many of a recipe can be crafted.
	[HarmonyPatch(typeof(XUiC_RecipeCraftCount), "calcMaxCraftable")]
	internal static class Patch_MaxCraft
	{
		private static void Postfix(XUiC_RecipeCraftCount __instance, ref int __result, Recipe ___recipe)
		{
			if (RecipeLines.LeaveVanilla(___recipe) || __instance?.xui == null)
			{
				return;
			}

			try
			{
				CraftBridge.RefreshPool(__instance.xui);
				if (!CraftBridge.TryNearby(__instance.xui, out Dictionary<int, int> nearby))
				{
					return;
				}

				int crafts = RecipeLines.MaxCrafts(__instance.xui, ___recipe, nearby);
				if (crafts > __result)
				{
					__result = crafts;
				}
			}
			catch (Exception ex)
			{
				Log.Error("craft count", ex);
			}
		}
	}

	// Marks nearby storage as busy when someone opens it, so crafting does not take from an open chest.
	[HarmonyPatch]
	internal static class Patch_StorageOpened
	{
		private static bool Prepare()
		{
			return TargetMethod() != null;
		}

		private static System.Reflection.MethodBase TargetMethod()
		{
			return AccessTools.Method(typeof(TEFeatureStorage), "OnLockRequestServer")
				?? AccessTools.Method(typeof(TEFeatureStorage), "OnLockedServer");
		}

		private static void Postfix(TEFeatureStorage __instance)
		{
			Storage.NoteUse(__instance, true);
		}
	}

	// Frees nearby storage when it is closed, so crafting can use it again.
	[HarmonyPatch(typeof(TEFeatureStorage), "OnUnlockedServer")]
	internal static class Patch_StorageClosed
	{
		private static bool Prepare()
		{
			return AccessTools.Method(typeof(TEFeatureStorage), "OnUnlockedServer") != null;
		}

		private static void Postfix(TEFeatureStorage __instance)
		{
			Storage.NoteUse(__instance, false);
		}
	}

	// Refreshes the nearby storage pool while the recipe tracker updates.
	[HarmonyPatch(typeof(XUiC_RecipeTrackerIngredientsList), "Update")]
	internal static class Patch_RecipeTrackerUpdate
	{
		private static void Postfix(XUiC_RecipeTrackerIngredientsList __instance)
		{
			if (__instance?.xui == null || __instance.Recipe == null)
			{
				return;
			}

			try
			{
				CraftBridge.RefreshPool(__instance.xui);
			}
			catch (Exception ex)
			{
				Log.Error("tracked recipe refresh", ex);
			}
		}
	}

	// Re-sorts and refreshes the recipe list when nearby storage changes what can be crafted.
	[HarmonyPatch(typeof(XUiC_RecipeList), "Update")]
	internal static class Patch_RecipeList
	{
		private static readonly AccessTools.FieldRef<XUiC_RecipeList, bool> ResortRecipes =
			AccessTools.FieldRefAccess<XUiC_RecipeList, bool>("resortRecipes");

		private static readonly AccessTools.FieldRef<XUiC_RecipeList, bool> PageChanged =
			AccessTools.FieldRefAccess<XUiC_RecipeList, bool>("pageChanged");

		private static void Prefix(XUiC_RecipeList __instance)
		{
			if (__instance?.xui == null || __instance.windowGroup == null || !__instance.windowGroup.isShowing)
			{
				return;
			}

			try
			{
				bool numbers = CraftBridge.RefreshPool(__instance.xui);
				if (numbers && __instance.CraftCount != null)
				{
					__instance.CraftCount.IsDirty = true;
					__instance.CraftCount.CalculateMaxCount();
				}

				if (!CraftBridge.TakeListResort())
				{
					return;
				}

				__instance.IsDirty = true;
				ResortRecipes(__instance) = true;
				PageChanged(__instance) = true;
			}
			catch (Exception ex)
			{
				Log.Error("recipe list refresh", ex);
			}
		}

		private static void Postfix(XUiC_RecipeList __instance)
		{
			if (__instance?.xui == null || __instance.windowGroup == null || !__instance.windowGroup.isShowing)
			{
				return;
			}

			try
			{
				CraftBridge.ShowCraftable(__instance);
			}
			catch (Exception ex)
			{
				Log.Error("recipe row", ex);
			}
		}
	}
}
