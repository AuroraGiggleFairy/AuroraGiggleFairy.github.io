using HarmonyLib;

// Shows the cosmetic lock icon in the combine grid, so locked cosmetics are easy to spot.
[HarmonyPatch(typeof(XUiC_CombineGrid), "GetBindingValueInternal")]
public class Patch_CombineGrid_UI
{
	private static bool Prefix(ref bool __result, XUiC_CombineGrid __instance, ref string value, string bindingName)
	{
		bool isIconBinding = bindingName == "itemtypeicon" || bindingName == "altitemtypeicon" || bindingName == "hasitemtypeicon";
		bool isTintBinding = bindingName == "itemtypeicontint" || bindingName == "altitemtypeiconcolor";
		if (!isIconBinding && !isTintBinding)
		{
			return true;
		}

		ItemStack item = __instance.result;
		if (item == null || item.IsEmpty())
		{
			return true;
		}
		ItemValue itemValue = ItemStacks.Value(item);
		ItemClass itemClass = itemValue?.ItemClass;
		EntityPlayerLocal entityPlayerLocal = CosmeticLockIconUiHelpers.GetEntityPlayerLocal(__instance);
		string icon;
		if (isIconBinding && ArmorIconUIHarmonyPatches.TryGetCosmeticArmorIcon(itemClass, entityPlayerLocal, bindingName, out icon, itemValue))
		{
			value = icon;
			__result = true;
			return false;
		}
		ItemClassArmor itemClassArmor = itemClass as ItemClassArmor;
		if (isTintBinding && itemClassArmor != null && itemClassArmor.IsCosmetic && entityPlayerLocal != null && !ArmorIconUIHarmonyPatches.HasMagnitudeIndicator(itemClassArmor, itemValue))
		{
			if (ArmorIconUIHarmonyPatches.IsCosmeticUnlocked(entityPlayerLocal, itemClassArmor))
			{
				value = CosmeticLockIconUiHelpers.FormatXuiRgbaColor(__instance, itemClassArmor.AltItemTypeIconColor);
				__result = true;
				return false;
			}
		}
		return true;
	}
}