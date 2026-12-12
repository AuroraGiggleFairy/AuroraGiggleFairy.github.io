using System;
using System.Collections.Generic;
using Audio;
using HarmonyLib;
using UnityEngine;

public static class ResearchRecipeGate_Patches
{
	[HarmonyPatch(typeof(Recipe), "IsUnlocked")]
	public class RecipeIsUnlockedPatch
	{
		private static bool Prefix(Recipe __instance, EntityPlayer _ep, ref bool __result)
		{
			if (!XUiM_Recipes.CraftingProgression || !ResearchRecipeGate.Active || __instance == null)
			{
				return true;
			}
			__result = ResearchRecipeGate.IsUnlocked((EntityAlive)(object)_ep, __instance.GetName());
			return false;
		}
	}

	[HarmonyPatch(typeof(XUiM_Recipes), "GetRecipeIsUnlockable")]
	public class RecipeIsUnlockablePatch
	{
		private static void Postfix(Recipe _recipe, ref bool __result)
		{
			if (_recipe != null && ResearchRecipeGate.Active)
			{
				__result = ResearchRecipeGate.IsGated(_recipe.GetName());
			}
		}
	}

	[HarmonyPatch(typeof(XUiC_CraftingInfoWindow), "GetBindingValueInternal")]
	public class InfoUnlockedByTabPatch
	{
		private static void Postfix(XUiC_CraftingInfoWindow __instance, ref string value, string bindingName, Recipe ___recipe)
		{
			if (___recipe == null || bindingName != "showunlockedbytab" || !ResearchRecipeGate.Active)
			{
				return;
			}
			string name = ___recipe.GetName();
			if (ResearchRecipeGate.IsGated(name))
			{
				XUi xui = ((XUiController)__instance).xui;
				object obj;
				if (xui == null)
				{
					obj = null;
				}
				else
				{
					LocalPlayerUI playerUI = xui.playerUI;
					obj = ((playerUI != null) ? playerUI.entityPlayer : null);
				}
				EntityPlayer player = (EntityPlayer)obj;
				value = (ResearchRecipeGate.IsUnlocked((EntityAlive)(object)player, name) ? "false" : "true");
			}
		}
	}

	public sealed class ResearchUnlockMarker : RecipeUnlockData
	{
		public string Text = "";

		public string Icon = "";

		public string Atlas = "UIAtlas";

		public string Level = "";

		public string NodeId;

		public ResearchUnlockMarker()
			: base("")
		{
		}
	}

	[HarmonyPatch(typeof(XUiC_UnlockByList), "Update")]
	public class UnlockByListPatch
	{
		private static void Prefix(XUiC_UnlockByList __instance, Recipe ___recipe, List<XUiController> ___unlockByEntries)
		{
			if (!((XUiController)__instance).IsDirty || ___recipe == null || ___unlockByEntries == null || !ResearchRecipeGate.Active || !ResearchRecipeGate.IsGated(___recipe.GetName()))
			{
				return;
			}
			try
			{
				List<ResearchRegistry.Node> list = ResearchRecipeGate.NodesFor(___recipe.GetName());
				if (list.Count == 0)
				{
					return;
				}
				int num = 0;
				if (___unlockByEntries.Count > 0)
				{
					ResearchUnlockMarker researchUnlockMarker = Marker(0);
					researchUnlockMarker.Text = Localization.Get("researchGateHint", false, (string)null);
					researchUnlockMarker.Icon = "ui_game_symbol_book";
					researchUnlockMarker.Atlas = "UIAtlas";
					researchUnlockMarker.Level = "";
					researchUnlockMarker.NodeId = list[0].Id;
					Set(___unlockByEntries[0], researchUnlockMarker, ___recipe);
					num = 1;
				}
				for (int i = num; i < ___unlockByEntries.Count; i++)
				{
					XUiController obj = ___unlockByEntries[i];
					XUiC_UnlockByEntry val = (XUiC_UnlockByEntry)(object)((obj is XUiC_UnlockByEntry) ? obj : null);
					if (val != null)
					{
						val.UnlockData = null;
					}
				}
				((XUiController)__instance).IsDirty = false;
			}
			catch (Exception ex)
			{
				Log.Warning("[Research] unlocked-by list: " + ex.Message);
			}
		}

		private static void Set(XUiController c, ResearchUnlockMarker m, Recipe r)
		{
			XUiC_UnlockByEntry val = (XUiC_UnlockByEntry)(object)((c is XUiC_UnlockByEntry) ? c : null);
			if (val != null)
			{
				val.UnlockData = (RecipeUnlockData)(object)m;
				val.Recipe = r;
			}
		}
	}

	[HarmonyPatch(typeof(XUiC_UnlockByEntry), "GetBindingValueInternal")]
	public class UnlockByEntryPatch
	{
		private static bool Prefix(ref string value, string bindingName, RecipeUnlockData ___unlockData, ref bool __result)
		{
			if (!(___unlockData is ResearchUnlockMarker researchUnlockMarker))
			{
				return true;
			}
			switch (bindingName)
			{
			case "name":
				value = researchUnlockMarker.Text;
				break;
			case "itemicon":
				value = researchUnlockMarker.Icon;
				break;
			case "itemiconatlas":
				value = researchUnlockMarker.Atlas;
				break;
			case "itemicontint":
				value = "255,255,255,255";
				break;
			case "level":
				value = researchUnlockMarker.Level;
				break;
			default:
				return true;
			}
			__result = true;
			return false;
		}
	}

	[HarmonyPatch(typeof(XUiC_UnlockByEntry), "Init")]
	public class UnlockByEntryInitPatch
	{
		private static void Postfix(XUiC_UnlockByEntry __instance)
		{
			if (!GameManager.IsDedicatedServer && __instance != null)
			{
				((XUiController)__instance).OnPress -= rowPressHandler;
				((XUiController)__instance).OnPress += rowPressHandler;
			}
		}
	}

	[HarmonyPatch(/*Could not decode attribute arguments.*/)]
	public class UnlockByEntryTipPatch
	{
		private static void Postfix(XUiC_UnlockByEntry __instance, RecipeUnlockData value)
		{
			XUiView val = ((__instance != null) ? ((XUiController)__instance).ViewComponent : null);
			if (val == null)
			{
				return;
			}
			string text = "";
			if (value is ResearchUnlockMarker researchUnlockMarker)
			{
				if (tipJump == null)
				{
					tipJump = Localization.Get("researchGateJumpTooltip", false, (string)null);
					tipOpen = Localization.Get("researchGateOpenTooltip", false, (string)null);
				}
				text = (string.IsNullOrEmpty(researchUnlockMarker.NodeId) ? tipOpen : tipJump);
			}
			if (!string.Equals(val.ToolTip ?? "", text, StringComparison.Ordinal))
			{
				val.ToolTip = text;
			}
		}
	}

	public sealed class ItemActionEntryResearch : BaseItemActionEntry
	{
		private readonly string nodeId;

		public ItemActionEntryResearch(XUiController controller, string focusNodeId)
			: base(controller, "researchGateAction", "ui_game_symbol_book", (GamepadShortCut)2, "crafting/craft_click_craft", "ui/ui_denied")
		{
			nodeId = focusNodeId;
		}

		public override void RefreshEnabled()
		{
			((BaseItemActionEntry)this).Enabled = true;
		}

		public override void OnActivated()
		{
			XUi val = ((((BaseItemActionEntry)this).ItemController != null) ? ((BaseItemActionEntry)this).ItemController.xui : null);
			GUIWindowManager val2 = (((Object)(object)val != (Object)null && (Object)(object)val.playerUI != (Object)null) ? val.playerUI.windowManager : null);
			if ((Object)(object)val2 == (Object)null)
			{
				return;
			}
			try
			{
				XUiC_ResearchWindow.RequestFocus(nodeId);
				ResearchVanilla_Patches.OpenResearchNextFrame(val2);
			}
			catch (Exception ex)
			{
				Log.Warning("[Research] research action: " + ex.Message);
			}
		}
	}

	[HarmonyPatch(typeof(XUiC_ItemActionList), "HandleUnlockedBy")]
	public class ActionListUnlockedByPatch
	{
		private static bool Prefix(XUiC_ItemActionList __instance, XUiController itemController, XUiC_RecipeEntry entry)
		{
			if (GameManager.IsDedicatedServer || __instance == null || entry == null || entry.Recipe == null || !ResearchRecipeGate.Active)
			{
				return true;
			}
			string name = entry.Recipe.GetName();
			if (!ResearchRecipeGate.IsGated(name))
			{
				return true;
			}
			try
			{
				EntityPlayer player = (EntityPlayer)(object)(((Object)(object)((XUiController)__instance).xui != (Object)null && (Object)(object)((XUiController)__instance).xui.playerUI != (Object)null) ? ((XUiController)__instance).xui.playerUI.entityPlayer : null);
				if (ResearchRecipeGate.IsUnlocked((EntityAlive)(object)player, name))
				{
					return false;
				}
				List<ResearchRegistry.Node> list = ResearchRecipeGate.NodesFor(name);
				__instance.AddActionListEntry((BaseItemActionEntry)(object)new ItemActionEntryResearch(itemController, (list.Count > 0) ? list[0].Id : null));
				return false;
			}
			catch (Exception ex)
			{
				Log.Warning("[Research] research action list: " + ex.Message);
				return true;
			}
		}
	}

	private const int MarkerMax = 1;

	private static readonly ResearchUnlockMarker[] markers = new ResearchUnlockMarker[1];

	private static readonly XUiEvent_OnPressEventHandler rowPressHandler = new XUiEvent_OnPressEventHandler(OnRowPress);

	private static string tipJump;

	private static string tipOpen;

	private static ResearchUnlockMarker Marker(int i)
	{
		return markers[i] ?? (markers[i] = new ResearchUnlockMarker());
	}

	private static void OnRowPress(XUiController sender, int mouseButton)
	{
		XUiC_UnlockByEntry val = (XUiC_UnlockByEntry)(object)((sender is XUiC_UnlockByEntry) ? sender : null);
		if (val == null || !(val.UnlockData is ResearchUnlockMarker researchUnlockMarker))
		{
			return;
		}
		GUIWindowManager val2 = (((Object)(object)((XUiController)val).xui != (Object)null && (Object)(object)((XUiController)val).xui.playerUI != (Object)null) ? ((XUiController)val).xui.playerUI.windowManager : null);
		if ((Object)(object)val2 == (Object)null)
		{
			return;
		}
		try
		{
			Manager.PlayButtonClick();
			XUiC_ResearchWindow.RequestFocus(researchUnlockMarker.NodeId);
			ResearchVanilla_Patches.OpenResearchNextFrame(val2);
		}
		catch (Exception ex)
		{
			Log.Warning("[Research] unlocked-by jump: " + ex.Message);
		}
	}
}
