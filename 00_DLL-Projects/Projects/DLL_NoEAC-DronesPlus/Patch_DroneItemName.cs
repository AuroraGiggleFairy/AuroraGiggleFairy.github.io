using System;
using HarmonyLib;

namespace DronesPlus
{
	[HarmonyPatch]
	public static class Patch_DroneItemName
	{
		// Item persistence: keep the name on the drone item for pickup.
		[HarmonyPatch(typeof(EntityDrone), nameof(EntityDrone.GetUpdatedItemValue))]
		[HarmonyPostfix]
		public static void Postfix_GetUpdatedItemValue(EntityDrone __instance, ItemValue __result)
		{
			if (__result == null || __result.IsEmpty() || !DroneItemName.HasCustomName(__instance))
			{
				return;
			}

			DroneItemName.SetName(__result, __instance.EntityName);
		}

		// Item persistence: read the name back when the drone is placed.
		[HarmonyPatch(typeof(EntityDrone), nameof(EntityDrone.OnAddedToWorld))]
		[HarmonyPostfix]
		public static void Postfix_OnAddedToWorld(EntityDrone __instance)
		{
			try
			{
				DroneItemName.ApplyFromItem(__instance);
			}
			catch (Exception e)
			{
				Log.Warning($"{ModAPI.LogPrefix} Drone item name was not applied. {e.Message}");
			}
		}

		// Inspect title.
		[HarmonyPatch(typeof(XUiC_ItemInfoWindow), "GetBindingValueInternal")]
		[HarmonyPostfix]
		public static void Postfix_ItemInfoBinding(XUiC_ItemInfoWindow __instance, ref string value, string bindingName, bool __result)
		{
			if (!__result || bindingName != "itemname" || __instance.selectedTraderItemStack != null)
			{
				return;
			}

			string name = DroneItemName.GetCustomName(__instance.itemStack);
			if (name != null)
			{
				value = name;
			}
		}

		// Inventory and container slot name.
		[HarmonyPatch(typeof(XUiC_ItemStack), nameof(XUiC_ItemStack.ItemNameText), MethodType.Getter)]
		[HarmonyPostfix]
		public static void Postfix_ItemNameText(XUiC_ItemStack __instance, ref string __result)
		{
			if (string.IsNullOrEmpty(__result))
			{
				return;
			}

			__result = SwapName(__instance?.itemStack, __result);
		}

		// Other slot views that build their own name text.
		[HarmonyPatch(typeof(XUiC_ItemStackSlot), "itemName")]
		[HarmonyPostfix]
		public static void Postfix_ItemStackSlotName(ItemStack _stack, ref string __result)
		{
			if (string.IsNullOrEmpty(__result))
			{
				return;
			}

			__result = SwapName(_stack, __result);
		}

		// Action wheel (toolbelt radial).
		[HarmonyPatch(typeof(XUiC_Radial), nameof(XUiC_Radial.SetupToolbeltMenu))]
		[HarmonyPostfix]
		public static void Postfix_SetupToolbeltMenu(XUiC_Radial __instance)
		{
			EntityPlayerLocal player = __instance?.xui?.playerUI?.entityPlayer;
			XUiC_RadialEntry[] entries = __instance?.menuItem;
			bool[] states = __instance?.menuItemState;
			if (player?.inventory == null || entries == null || states == null)
			{
				return;
			}

			for (int i = 0; i < entries.Length && i < states.Length; i++)
			{
				XUiC_RadialEntry entry = entries[i];
				if (!states[i] || entry == null)
				{
					continue;
				}

				int slot = entry.CommandIndex;
				if (slot < 0 || slot >= player.inventory.Length)
				{
					continue;
				}

				string name = DroneItemName.GetCustomName(player.inventory.GetItem(slot));
				if (name != null)
				{
					entry.SelectionText = name;
				}
			}
		}

		// Dropped drone "pick up" prompt.
		[HarmonyPatch(typeof(EntityItem), nameof(EntityItem.GetActivationText))]
		[HarmonyPostfix]
		public static void Postfix_EntityItemActivationText(EntityItem __instance, ref string __result)
		{
			if (string.IsNullOrEmpty(__result) || __instance == null || !__instance.onGround || !__instance.CanCollect())
			{
				return;
			}

			string name = DroneItemName.GetCustomName(__instance.itemStack);
			if (name == null)
			{
				return;
			}

			EntityPlayerLocal player = GameManager.Instance?.World?.GetPrimaryPlayer();
			PlayerActionsLocal input = player?.playerInput;
			if (input == null)
			{
				return;
			}

			string arg = input.Activate.GetBindingXuiMarkupString() + input.PermanentActions.Activate.GetBindingXuiMarkupString();
			__result = __instance.itemStack.count > 1
				? string.Format(Localization.Get("itemTooltipFocusedSeveral"), arg, name, __instance.itemStack.count)
				: string.Format(Localization.Get("itemTooltipFocusedOne"), arg, name);
		}

		// Combine station item names.
		[HarmonyPatch(typeof(XUiC_CombineGrid), "GetBindingValueInternal")]
		[HarmonyPostfix]
		public static void Postfix_CombineBinding(XUiC_CombineGrid __instance, ref string value, string bindingName, bool __result)
		{
			if (!__result || bindingName == null || !bindingName.StartsWith("itemstackname"))
			{
				return;
			}

			int index = (int)char.GetNumericValue(bindingName[bindingName.Length - 1]);
			XUiC_RequiredItemStack slot = index == 1 ? __instance.merge1 : __instance.merge2;
			string name = DroneItemName.GetCustomName(slot?.ItemStack);
			if (name != null)
			{
				value = name;
			}
		}

		// Combine rule: one named drone passes its name on; the first slot wins when both are named.
		[HarmonyPatch(typeof(XUiC_CombineGrid), "Merge_SlotChangedEvent")]
		[HarmonyPostfix]
		public static void Postfix_MergeSlotChanged(XUiC_CombineGrid __instance)
		{
			ItemStack result = __instance?.result;
			if (result == null || result.IsEmpty())
			{
				return;
			}

			string first = DroneItemName.GetCustomName(__instance.merge1?.ItemStack);
			string second = DroneItemName.GetCustomName(__instance.merge2?.ItemStack);
			if (first == null && second == null)
			{
				return;
			}

			string current = DroneItemName.GetCustomName(result.itemValue);
			string wanted = first ?? second;
			if (current == wanted)
			{
				return;
			}

			DroneItemName.SetName(result.itemValue, wanted);
			__instance.RefreshBindings();
		}

		// Search box: also match a drone by its custom name, keeping the category filter.
		[HarmonyPatch(typeof(XUiC_ContainerStandardControls), nameof(XUiC_ContainerStandardControls.GetActiveFilters))]
		[HarmonyPostfix]
		public static void Postfix_GetActiveFilters(XUiC_ContainerStandardControls __instance, ref XUiC_ContainerStandardControls.MatchesFiltersDelegate __result)
		{
			if (__result == null || __instance == null || !__instance.FilterTextSelected)
			{
				return;
			}

			string filterText = __instance.FilterText;
			if (string.IsNullOrEmpty(filterText))
			{
				return;
			}

			string group = __instance.FilterCategories ? __instance.FilterCategory : null;
			XUiC_ContainerStandardControls.MatchesFiltersDelegate original = __result;
			__result = stack => original(stack) || (NameMatches(stack, filterText) && CategoryPasses(stack, group));
		}

		static bool NameMatches(ItemStack stack, string filterText)
		{
			string name = DroneItemName.GetCustomName(stack);
			return name != null && name.IndexOf(filterText, StringComparison.CurrentCultureIgnoreCase) >= 0;
		}

		// Same check as the game's category filter.
		static bool CategoryPasses(ItemStack stack, string group)
		{
			if (string.IsNullOrEmpty(group))
			{
				return true;
			}

			if (stack == null || stack.IsEmpty())
			{
				return false;
			}

			ItemClass itemClass = stack.itemValue.ItemClass;
			if (itemClass == null)
			{
				return false;
			}

			string[] groups = itemClass.Groups;
			if (itemClass.IsBlock())
			{
				groups = Block.list[stack.itemValue.type].GroupNames;
			}

			if (groups == null)
			{
				return false;
			}

			for (int i = 0; i < groups.Length; i++)
			{
				if (groups[i] != null && groups[i].EqualsCaseInsensitive(group))
				{
					return true;
				}
			}

			return false;
		}

		static string SwapName(ItemStack stack, string text)
		{
			if (string.IsNullOrEmpty(text))
			{
				return text;
			}

			string name = DroneItemName.GetCustomName(stack);
			if (name == null)
			{
				return text;
			}

			string original = stack.itemValue.ItemClassOrMissing?.GetLocalizedItemName();
			if (!string.IsNullOrEmpty(original) && text.StartsWith(original, StringComparison.Ordinal))
			{
				return name + text.Substring(original.Length);
			}

			return name;
		}
	}
}
