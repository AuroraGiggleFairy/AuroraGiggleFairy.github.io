using HarmonyLib;

// Refreshes visible item icons when a cosmetic is unlocked, so the lock icon goes away right away.
[HarmonyPatch(typeof(Equipment), "UnlockCosmeticItem")]
public class Patch_UnlockCosmeticItem_RefreshUI
{
	private static void Prefix(Equipment __instance, ItemClass itemClass, out bool __state)
	{
		__state = false;
		if (__instance == null || itemClass == null)
		{
			return;
		}
		try
		{
			__state = __instance.HasCosmeticUnlocked(itemClass).isUnlocked;
		}
		catch
		{
			__state = false;
		}
	}

	private static void Postfix(Equipment __instance, ItemClass itemClass, bool __state)
	{
		if (__state || __instance == null || itemClass == null)
		{
			return;
		}

		try
		{
			if (!__instance.HasCosmeticUnlocked(itemClass).isUnlocked)
			{
				return;
			}
		}
		catch
		{
			return;
		}

		EntityPlayerLocal localPlayer = __instance.m_entity as EntityPlayerLocal;
		if (localPlayer == null)
		{
			return;
		}

		LocalPlayerUI playerUI = localPlayer.playerUI;
		if (playerUI == null || playerUI.xui == null)
		{
			return;
		}

		RefreshIfVisible(playerUI.xui.GetChildByType<XUiC_ItemInfoWindow>());
		RefreshIfVisible(playerUI.xui.CurrentCombineGrid);
	}

	private static void RefreshIfVisible(XUiController controller)
	{
		if (controller == null || controller.ViewComponent == null || !controller.ViewComponent.IsVisible)
		{
			return;
		}
		controller.RefreshBindings();
	}
}