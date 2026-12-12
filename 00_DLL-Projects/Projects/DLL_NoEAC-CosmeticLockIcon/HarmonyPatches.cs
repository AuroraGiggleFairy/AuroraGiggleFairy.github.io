using System.Reflection;
using HarmonyLib;

// Cosmetic Lock Icon patches for crafting and item stacks, so cosmetic items show their lock icon.
public static class HarmonyPatches
{
	// Checks cosmetic unlocks when a workstation finishes crafting, so the icon updates.
	[HarmonyPatch(typeof(TileEntityWorkstation), "AddCraftComplete")]
	public class Patch_CraftComplete
	{
		private static void Postfix(TileEntityWorkstation __instance, int crafterEntityID, ItemValue itemCrafted, string recipeName, string itemScrapped, int craftExpGain, int craftedCount)
		{
			EntityPlayer entityPlayer = GameManager.Instance.World.GetEntity(crafterEntityID) as EntityPlayer;
			if (!(entityPlayer == null))
			{
				ItemClass itemClass = ItemClass.GetItemClass(itemCrafted.ItemClass.GetItemName());
				if (itemClass != null)
				{
					entityPlayer.equipment.UnlockCosmeticItem(itemClass);
				}
			}
		}
	}

	// Shows the right icon on scrap output in the crafting queue.
	[HarmonyPatch(typeof(XUiC_RecipeStack), "outputStack")]
	public class Patch_OutputStack
	{
		private static void Postfix(XUiC_RecipeStack __instance)
		{
			Recipe recipe = __instance.recipe;
			if (recipe != null && recipe.IsScrap)
			{
				(__instance.windowGroup?.Controller)?.RefreshBindingsSelfAndChildren();
			}
		}
	}

	// Updates the item stack lock icon for cosmetic items.
	[HarmonyPatch(typeof(XUiC_ItemStack), "updateLockTypeIcon")]
	public class Patch_UpdateLockTypeIcon
	{
		private static void Postfix(XUiC_ItemStack __instance)
		{
			ItemClass itemClassOrMissing = __instance.itemClassOrMissing;
			EntityPlayerLocal entityPlayerLocal = CosmeticLockIconUiHelpers.GetEntityPlayerLocal(__instance);
			if (itemClassOrMissing != null && !(entityPlayerLocal == null))
			{
				ItemStack itemStack = __instance.ItemStack;
				ItemValue itemValue = ItemStacks.Value(itemStack);
				if (ArmorIconUIHarmonyPatches.HasMagnitudeIndicator(itemClassOrMissing, itemValue))
				{
					return;
				}

				bool isUnlocked = false;
				ItemClassArmor armorClass = itemClassOrMissing as ItemClassArmor;
				if (armorClass != null)
				{
					isUnlocked = ArmorIconUIHarmonyPatches.IsCosmeticUnlocked(entityPlayerLocal, armorClass);
				}

				if (isUnlocked)
				{
					if (__instance.itemIconSprite != null)
					{
						__instance.itemIconSprite.SpriteName = __instance.ItemIcon ?? "";
					}
					return;
				}

				string text = itemClassOrMissing.Properties.Values.ContainsKey("ItemTypeIcon") ? itemClassOrMissing.Properties.Values["ItemTypeIcon"] : null;
				if (!string.IsNullOrEmpty(text) && __instance.itemIconSprite != null)
				{
					__instance.itemIconSprite.SpriteName = "ui_game_symbol_" + text;
				}
			}
		}
	}

	public static void ApplyPatches()
	{
		GameCompat.Initialize();
		var harmony = new Harmony("com.agfprojects.cosmeticlockicon");
		harmony.PatchAll(Assembly.GetExecutingAssembly());
	}
}
