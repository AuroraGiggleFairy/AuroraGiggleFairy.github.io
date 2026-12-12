using System.Collections.Generic;
using HarmonyLib;

namespace AGF.Compat.SevenDaysToAutomate
{
	public static class Patch_TractorUnlock
	{
		const string Chassis = "vehicleLawnTractorChassis";
		const string Accessories = "vehicleLawnTractorAccessories";
		const string MinibikeNode = "cat_vehicleMinibikeChassis";

		public static void Postfix(Recipe __instance, EntityPlayer _ep, ref bool __result)
		{
			if (__instance == null || !ResearchRecipeGate.Active)
				return;

			string name = __instance.GetName();
			if (!FollowsMinibike(name) || ResearchRecipeGate.IsGated(name))
				return;

			__result = MinibikeUnlocked(_ep);
		}

		public static void UnlockList(XUiC_UnlockByList __instance, Recipe ___recipe, List<XUiController> ___unlockByEntries)
		{
			if (__instance == null || ___recipe == null || ___unlockByEntries == null || !ResearchRecipeGate.Active)
				return;

			string name = ___recipe.GetName();
			if (!FollowsMinibike(name) || ResearchRecipeGate.IsGated(name) || ___unlockByEntries.Count == 0)
			{
				for (int i = 0; i < ___unlockByEntries.Count; i++)
					SetIconVisible(___unlockByEntries[i], true);
				return;
			}

			ResearchRegistry.Node node = ResearchRegistry.GetNode(MinibikeNode);
			string label = NodeLabel(node);
			ResearchRecipeGate_Patches.ResearchUnlockMarker marker = new ResearchRecipeGate_Patches.ResearchUnlockMarker();
			marker.Text = "Unlocks with " + label;
			marker.Icon = "";
			marker.Atlas = "UIAtlas";
			marker.Level = "";
			marker.NodeId = node != null ? node.Id : "";
			SetEntry(___unlockByEntries[0], marker, ___recipe);
			SetIconVisible(___unlockByEntries[0], false);
			for (int i = 1; i < ___unlockByEntries.Count; i++)
			{
				XUiC_UnlockByEntry entry = ___unlockByEntries[i] as XUiC_UnlockByEntry;
				if (entry != null)
					entry.UnlockData = null;
				SetIconVisible(___unlockByEntries[i], false);
			}
		}

		public static void UnlockTab(XUiC_CraftingInfoWindow __instance, ref string value, string bindingName, Recipe ___recipe)
		{
			if (___recipe == null || bindingName != "showunlockedbytab" || !ResearchRecipeGate.Active)
				return;

			string name = ___recipe.GetName();
			if (!FollowsMinibike(name) || ResearchRecipeGate.IsGated(name))
				return;

			EntityPlayer player = __instance != null && __instance.xui != null && __instance.xui.playerUI != null
				? __instance.xui.playerUI.entityPlayer
				: null;
			value = MinibikeUnlocked(player) ? "false" : "true";
		}

		static bool FollowsMinibike(string name)
		{
			return name == Chassis || name == Accessories;
		}

		static bool MinibikeUnlocked(EntityAlive player)
		{
			return ResearchRecipeGate.IsUnlocked(player, "vehicleMinibikeChassis")
				&& ResearchRecipeGate.IsUnlocked(player, "vehicleMinibikeHandlebars");
		}

		static string NodeLabel(ResearchRegistry.Node node)
		{
			if (node == null)
				return "Minibike";
			if (!string.IsNullOrEmpty(node.Name))
				return node.Name;
			if (!string.IsNullOrEmpty(node.NameKey))
			{
				string text = Localization.Get(node.NameKey);
				if (!string.IsNullOrEmpty(text) && text != node.NameKey)
					return text;
			}
			return "Minibike";
		}

		static void SetIconVisible(XUiController row, bool show)
		{
			XUiView icon = row?.GetChildById("icon")?.ViewComponent;
			if (icon != null)
				icon.IsVisible = show;
		}

		static void SetEntry(XUiController controller, ResearchRecipeGate_Patches.ResearchUnlockMarker marker, Recipe recipe)
		{
			XUiC_UnlockByEntry entry = controller as XUiC_UnlockByEntry;
			if (entry == null)
				return;
			entry.UnlockData = marker;
			entry.Recipe = recipe;
		}
	}
}
