using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security;
using System.Text;
using System.Xml.Linq;

public static class ResearchUnlock
{
	public const int MaxCount = 100000;

	public const string BlockDropsAttr = "block_drops";

	public const string MadeFromAttr = "made_from";

	private const string LegacyKillMadeFrom = "kill_made_from";

	private const ResearchMatchSource Pri = ResearchMatchSource.Primary;

	private const ResearchMatchSource Sec = ResearchMatchSource.Secondary;

	private const ResearchMatchSource Tl = ResearchMatchSource.Tool;

	private const ResearchMatchSource Tg = ResearchMatchSource.Tags;

	private const ResearchMatchSource Ex = ResearchMatchSource.Extra;

	private const ResearchMatchSource Pm = ResearchMatchSource.Param;

	public static readonly ResearchTriggerDef[] TriggerDefs = new ResearchTriggerDef[53]
	{
		Def(ResearchTriggerType.Harvest, "harvest", true, "Gathering", A("block", ResearchMatchSource.Secondary), A("item", ResearchMatchSource.Primary), A("tool", ResearchMatchSource.Tool), MF(ResearchMatchSource.MadeFromTool), BD(), A("entity", ResearchMatchSource.Extra), A("entity_tags", ResearchMatchSource.Tags)),
		Def(ResearchTriggerType.BreakBlock, "break_block", false, "Building", A("block", ResearchMatchSource.Primary), A("block_tags", ResearchMatchSource.Tags), A("tool", ResearchMatchSource.Tool), MF(ResearchMatchSource.MadeFromTool), BD()),
		Def(ResearchTriggerType.Pickup, "pickup", true, "Gathering", A("item", ResearchMatchSource.Primary), A("item_tags", ResearchMatchSource.Tags), MF(ResearchMatchSource.MadeFromPrimary)),
		Def(ResearchTriggerType.Kill, "kill", false, "Combat", A("entity", ResearchMatchSource.Primary), A("entity_tags", ResearchMatchSource.Tags), A("tool", ResearchMatchSource.Tool), MF(ResearchMatchSource.MadeFromTool)),
		Tip(Def(ResearchTriggerType.Craft, "craft", true, "Crafting", A("item", ResearchMatchSource.Primary), A("item_tags", ResearchMatchSource.Tags), new ResearchAttrDef("made_from", "researchUnlockAttr_craft_made_from", ResearchMatchSource.MadeFromPrimary)), "researchUnlockEventTip_craft2"),
		Def(ResearchTriggerType.Scrap, "scrap", true, "Crafting", A("item", ResearchMatchSource.Primary), A("item_tags", ResearchMatchSource.Tags), MF(ResearchMatchSource.MadeFromPrimary)),
		Def(ResearchTriggerType.Repair, "repair", false, "Crafting", A("item", ResearchMatchSource.Primary), A("item_tags", ResearchMatchSource.Tags), MF(ResearchMatchSource.MadeFromPrimary)),
		Def(ResearchTriggerType.Wear, "wear", false, "Items", A("item", ResearchMatchSource.Primary), A("item_tags", ResearchMatchSource.Tags), MF(ResearchMatchSource.MadeFromPrimary)),
		Def(ResearchTriggerType.EnterBiome, "enter_biome", false, "World", A("biome", ResearchMatchSource.Primary)),
		Def(ResearchTriggerType.PlaceBlock, "place_block", false, "Building", A("block", ResearchMatchSource.Primary), A("block_tags", ResearchMatchSource.Tags), MF(ResearchMatchSource.MadeFromPrimary), BD()),
		Def(ResearchTriggerType.FinishQuest, "finish_quest", false, "Social", A("quest", ResearchMatchSource.Primary), A("quest_tags", ResearchMatchSource.Tags)),
		Def(ResearchTriggerType.Carry, "carry", false, "Items", A("item", ResearchMatchSource.Primary), A("item_tags", ResearchMatchSource.Tags), MF(ResearchMatchSource.MadeFromPrimary)),
		Srv(Def(ResearchTriggerType.InWater, "in_water", true, "Items", A("item", ResearchMatchSource.Primary), A("item_tags", ResearchMatchSource.Tags))),
		Def(ResearchTriggerType.ScrapYield, "scrap_yield", true, "Crafting", A("item", ResearchMatchSource.Primary), A("item_tags", ResearchMatchSource.Tags), MF(ResearchMatchSource.MadeFromPrimary)),
		Def(ResearchTriggerType.EffectEvent, "effect_event", false, "Advanced", A("event", ResearchMatchSource.Primary), A("entity", ResearchMatchSource.Secondary), A("item", ResearchMatchSource.Tool), A("context", ResearchMatchSource.Extra)),
		Def(ResearchTriggerType.UseItem, "use_item", false, "Items", A("item", ResearchMatchSource.Primary), A("item_tags", ResearchMatchSource.Tags), MF(ResearchMatchSource.MadeFromPrimary)),
		Def(ResearchTriggerType.UpgradeBlock, "upgrade_block", false, "Building", A("block", ResearchMatchSource.Primary), A("block_tags", ResearchMatchSource.Tags), A("tool", ResearchMatchSource.Tool), BD()),
		Def(ResearchTriggerType.PickupBlock, "pickup_block", false, "Building", A("block", ResearchMatchSource.Primary), A("block_tags", ResearchMatchSource.Tags), BD()),
		Def(ResearchTriggerType.HoldItem, "hold_item", false, "Items", A("item", ResearchMatchSource.Primary), A("item_tags", ResearchMatchSource.Tags), MF(ResearchMatchSource.MadeFromPrimary)),
		Def(ResearchTriggerType.Assemble, "assemble", false, "Crafting", A("item", ResearchMatchSource.Primary), A("item_tags", ResearchMatchSource.Tags)),
		Def(ResearchTriggerType.Exchange, "exchange", false, "Items", A("item", ResearchMatchSource.Primary), A("item_tags", ResearchMatchSource.Tags)),
		Def(ResearchTriggerType.MeetTrader, "meet_trader", false, "Social", A("entity", ResearchMatchSource.Primary), A("entity_tags", ResearchMatchSource.Tags)),
		Def(ResearchTriggerType.TalkNpc, "talk_npc", false, "Social", A("entity", ResearchMatchSource.Primary), A("entity_tags", ResearchMatchSource.Tags)),
		Def(ResearchTriggerType.SurviveBloodMoon, "survive_blood_moon", false, "World"),
		Ret(Def(ResearchTriggerType.SpendSkillPoint, "spend_skill_point", false, "Progress", A("skill", ResearchMatchSource.Primary))),
		Def(ResearchTriggerType.AwardStat, "award_stat", true, "Advanced", A("stat", ResearchMatchSource.Primary)),
		Note(Srv(Def(ResearchTriggerType.ReadItem, "read_item", false, "Items"))),
		Def(ResearchTriggerType.LevelUp, "level_up", true, "Progress"),
		Def(ResearchTriggerType.Explosion, "explosion", false, "Combat", new ResearchAttrDef("block", "researchUnlockAttr_expl_block", ResearchMatchSource.Secondary), A("block_tags", ResearchMatchSource.Tags), new ResearchAttrDef("item", "researchUnlockAttr_expl_item", ResearchMatchSource.Primary), BD()),
		Def(ResearchTriggerType.LootContainer, "loot_container", false, "World", A("block", ResearchMatchSource.Primary), A("block_tags", ResearchMatchSource.Tags), new ResearchAttrDef("item", "researchUnlockAttr_loot_item", ResearchMatchSource.Secondary)),
		Def(ResearchTriggerType.Buy, "buy", true, "Social", A("item", ResearchMatchSource.Primary), A("item_tags", ResearchMatchSource.Tags), A("trader", ResearchMatchSource.Secondary)),
		Def(ResearchTriggerType.Sell, "sell", true, "Social", A("item", ResearchMatchSource.Primary), A("item_tags", ResearchMatchSource.Tags), A("trader", ResearchMatchSource.Secondary)),
		Def(ResearchTriggerType.ClearPoi, "clear_poi", false, "World", A("poi", ResearchMatchSource.Primary)),
		Def(ResearchTriggerType.SurviveTime, "survive_time", false, "Progress"),
		Def(ResearchTriggerType.CompleteChallenge, "complete_challenge", false, "Progress", A("challenge", ResearchMatchSource.Primary)),
		Def(ResearchTriggerType.CureDebuff, "cure_debuff", false, "Items", A("buff", ResearchMatchSource.Primary)),
		Srv(Def(ResearchTriggerType.GainBuff, "gain_buff", false, "World", A("buff", ResearchMatchSource.Primary))),
		Srv(Def(ResearchTriggerType.EnterVehicle, "enter_vehicle", false, "World", A("entity", ResearchMatchSource.Primary))),
		Timed(Def(ResearchTriggerType.TimeInBiome, "time_in_biome", false, "World", A("biome", ResearchMatchSource.Primary))),
		Tip(Timed(Def(ResearchTriggerType.StandingNear, "standing_near", false, "World", A("block", ResearchMatchSource.Primary), A("block_tags", ResearchMatchSource.Tags), A("radius", ResearchMatchSource.Param), A("turned_on", ResearchMatchSource.Param), BD())), "researchUnlockEventTip_standing_near2"),
		Srv(Def(ResearchTriggerType.ReachLevel, "reach_level", false, "Progress")),
		Srv(Def(ResearchTriggerType.MeltItem, "melt_item", true, "Crafting", A("item", ResearchMatchSource.Primary), A("item_tags", ResearchMatchSource.Tags), MF(ResearchMatchSource.MadeFromPrimary))),
		Srv(Def(ResearchTriggerType.DropNearEntity, "drop_near_entity", true, "Items", A("item", ResearchMatchSource.Primary), A("entity", ResearchMatchSource.Secondary), A("entity_tags", ResearchMatchSource.Tags), A("radius", ResearchMatchSource.Param))),
		Srv(Def(ResearchTriggerType.DropOnBlock, "drop_on_block", true, "Items", A("item", ResearchMatchSource.Primary), A("block", ResearchMatchSource.Secondary), A("block_tags", ResearchMatchSource.Tags), A("block_material", ResearchMatchSource.Extra), new ResearchAttrDef("made_from", "researchUnlockAttr_block_made_from", ResearchMatchSource.MadeFromSecondary), A("turned_on", ResearchMatchSource.Param), BD())),
		Def(ResearchTriggerType.DamageBlock, "damage_block", false, "Building", A("block", ResearchMatchSource.Primary), A("block_material", ResearchMatchSource.Extra), new ResearchAttrDef("made_from", "researchUnlockAttr_block_made_from", ResearchMatchSource.MadeFromPrimary), A("tool", ResearchMatchSource.Tool), A("tool_tags", ResearchMatchSource.Tags), BD()),
		Def(ResearchTriggerType.DamageEntity, "damage_entity", false, "Combat", A("entity", ResearchMatchSource.Primary), A("entity_tags", ResearchMatchSource.Tags), A("weapon", ResearchMatchSource.Tool), A("weapon_tags", ResearchMatchSource.ToolTags), A("head_shot", ResearchMatchSource.Param)),
		Srv(Def(ResearchTriggerType.KillWithTrap, "kill_with_trap", false, "Combat", A("entity", ResearchMatchSource.Primary), A("entity_tags", ResearchMatchSource.Tags), A("trap", ResearchMatchSource.Tool))),
		Srv(Def(ResearchTriggerType.ConnectPower, "connect_power", false, "Building", A("powered_block", ResearchMatchSource.Primary), A("block_tags", ResearchMatchSource.Tags), A("wired_from", ResearchMatchSource.Secondary), A("only_powered", ResearchMatchSource.Param))),
		Srv(Def(ResearchTriggerType.GiveBuff, "give_buff", false, "Combat", A("buff", ResearchMatchSource.Secondary), A("entity", ResearchMatchSource.Primary), A("entity_tags", ResearchMatchSource.Tags), A("tool", ResearchMatchSource.Tool))),
		Def(ResearchTriggerType.WeaponUse, "weapon_use", false, "Combat", A("weapon", ResearchMatchSource.Tool), A("weapon_tags", ResearchMatchSource.ToolTags), A("action", ResearchMatchSource.Param)),
		Def(ResearchTriggerType.LockpickSuccess, "lockpick_success", false, "World", A("block", ResearchMatchSource.Primary), A("block_tags", ResearchMatchSource.Tags)),
		Def(ResearchTriggerType.LockpickBreak, "lockpick_break", false, "World", A("block", ResearchMatchSource.Primary), A("block_tags", ResearchMatchSource.Tags)),
		Def(ResearchTriggerType.Travel, "travel", false, "World", A("mode", ResearchMatchSource.Primary))
	};

	public const string MinEventAttr = "min_event";

	public const string TravelModeAttr = "mode";

	public const string TravelWalk = "walk";

	public const string TravelSprint = "sprint";

	public const string TravelSwim = "swim";

	public const string TravelVehicle = "vehicle";

	public const string WeaponActionAttr = "action";

	public const string ActShot = "shot";

	public const string ActDraw = "draw";

	public const string ActSwing = "swing";

	public const string ActReload = "reload";

	public const string ActEmpty = "empty";

	public static readonly string[] WeaponActions = new string[6] { "", "shot", "draw", "swing", "reload", "empty" };

	public const string TrapAttr = "trap";

	public const string PoweredBlockAttr = "powered_block";

	public const string WiredFromAttr = "wired_from";

	public const string OnlyPoweredAttr = "only_powered";

	public const string WeaponAttr = "weapon";

	public const string WeaponTagsAttr = "weapon_tags";

	public const string HeadShotAttr = "head_shot";

	public const string HeadShotValue = "head";

	public const string ToolTagsAttr = "tool_tags";

	public const string TurnedOnAttr = "turned_on";

	public const string BlockMaterialAttr = "block_material";

	private static readonly string[] StatNames = new string[5] { "Health", "Stamina", "Food", "Water", "Armor" };

	private static readonly string[] StatNamesNoArmor = new string[4] { "Health", "Stamina", "Food", "Water" };

	public const string OpBetween = "Between";

	public static readonly ResearchRequirementDef[] RequirementDefs = new ResearchRequirementDef[55]
	{
		Req("InBiome", "World", P("biome", ResearchParamKind.Biome, "")),
		Cus(Req("TimeOfDay", "World", Op("GreaterOrEqual", "Equals", "NotEquals", "Less", "Greater", "LessOrEqual", "GreaterOrEqual", "Between"), If(Num("2200", 0f, 2400f, 100), "operation", "Between", not: true), If(new ResearchParamDef("from", "researchUnlockParam_from", ResearchParamKind.Number, "2200")
		{
			Min = 0f,
			Max = 2400f,
			Step = 100
		}, "operation", "Between", not: false), If(new ResearchParamDef("to", "researchUnlockParam_to", ResearchParamKind.Number, "400")
		{
			Min = 0f,
			Max = 2400f,
			Step = 100
		}, "operation", "Between", not: false)), (ResearchRequirement r) => (IRequirement)(object)(string.Equals(r.Get("operation"), "Between", StringComparison.OrdinalIgnoreCase) ? new ResearchReqTimeBetween(r) : null)),
		Req("IsDay", "World"),
		Req("IsDayNumber", "World", Op("GreaterOrEqual"), Num("7", 1f)),
		Cus(Req("IsBloodMoon", "World"), (ResearchRequirement r) => (IRequirement)(object)new ResearchReqBloodMoon(r)),
		Ver(Req("IsIndoors", "World")),
		Ver(Req("CompareLightLevel", "World", Op("LessOrEqual"), Num("50", 0f, 100f), Tgt("self"))),
		Cus(Req("Chance", "World", Num("50", 1f, 100f)), (ResearchRequirement r) => (IRequirement)(object)new ResearchReqChance(r)),
		Req("PlayerLevel", "Player", Op("GreaterOrEqual"), Num("1", 1f)),
		RetR(Req("ProgressionLevel", "Player", P("progression_name", ResearchParamKind.Text, ""), Op("GreaterOrEqual"), Num("1"))),
		RetR(Req("PerksUnlocked", "Player", P("skill_name", ResearchParamKind.Text, ""), Op("GreaterOrEqual"), Num("1"))),
		Req("RecipeUnlocked", "Player", P("item_name", ResearchParamKind.Text, "")),
		Req("CVarCompare", "Player", P("cvar", ResearchParamKind.Text, ""), Op("GreaterOrEqual"), Num("1", float.MinValue)),
		Req("HasBuff", "Player", P("buff", ResearchParamKind.Text, ""), Tgt("self")),
		Req("IsAttachedToEntity", "Player", Tgt("self")),
		Ver(Req("IsOnLadder", "Player", Tgt("self"))),
		Ver(Req("BlockStandingOn", "Player", P("tags", ResearchParamKind.Text, ""), P("has_all_tags", ResearchParamKind.Bool, "false"), Tgt("self"))),
		Ver(Req("EntityHasMovementTag", "Player", P("tags", ResearchParamKind.Text, ""), P("has_all_tags", ResearchParamKind.Bool, "false"), Tgt("self"))),
		Ver(Req("EntityHasStanceTag", "Player", P("tags", ResearchParamKind.Text, ""), P("has_all_tags", ResearchParamKind.Bool, "false"), Tgt("self"))),
		Ver(Req("IsMale", "Player", Tgt("self"))),
		Req("StatCompareCurrent", "Stats", Ch("stat", "Health", StatNames), Op("GreaterOrEqual"), Num("50"), Tgt("self")),
		Req("StatComparePercCurrentToMax", "Stats", Ch("stat", "Health", StatNames), Op("GreaterOrEqual"), Num("50", 0f, 100f), Tgt("self")),
		Req("StatCompareMax", "Stats", Ch("stat", "Health", StatNames), Op("GreaterOrEqual"), Num("100"), Tgt("self")),
		Req("StatCompareModMax", "Stats", Ch("stat", "Health", StatNames), Op("GreaterOrEqual"), Num("100"), Tgt("self")),
		Req("StatComparePercCurrentToModMax", "Stats", Ch("stat", "Health", StatNames), Op("GreaterOrEqual"), Num("50", 0f, 100f), Tgt("self")),
		Req("StatComparePercModMaxToMax", "Stats", Ch("stat", "Health", StatNames), Op("GreaterOrEqual"), Num("50", 0f, 100f), Tgt("self")),
		Req("IsStatAtMax", "Stats", Ch("stat", "Health", StatNamesNoArmor), Tgt("self")),
		Req("PlayerItemCount", "Items", P("item_name", ResearchParamKind.Text, ""), Op("GreaterOrEqual"), Num("1")),
		Req("PlayerItemCountByTags", "Items", P("item_tags", ResearchParamKind.Text, ""), Op("GreaterOrEqual"), Num("1")),
		Req("HoldingItemHasTags", "Items", P("tags", ResearchParamKind.Text, ""), P("has_all_tags", ResearchParamKind.Bool, "false")),
		Req("ItemHasTags", "Items", P("tags", ResearchParamKind.Text, ""), P("has_all_tags", ResearchParamKind.Bool, "false")),
		Req("RequirementItemTier", "Items", Op("GreaterOrEqual"), Num("1", 0f, 6f)),
		Req("RequirementItemModTier", "Items", P("mod_name", ResearchParamKind.Text, ""), Op("GreaterOrEqual"), Num("1", 0f, 6f)),
		Req("IsEquipped", "Items"),
		Req("HoldingItemBroken", "Items"),
		Req("WornItems", "Items", P("tags", ResearchParamKind.Text, ""), Op("GreaterOrEqual"), Num("1")),
		Req("WornItemMods", "Items", P("tags", ResearchParamKind.Text, ""), Op("GreaterOrEqual"), Num("1")),
		Req("ArmorGroupCount", "Items", P("group_name", ResearchParamKind.Text, ""), Op("GreaterOrEqual"), Num("1")),
		Req("ArmorGroupLowestQuality", "Items", P("group_name", ResearchParamKind.Text, ""), Op("GreaterOrEqual"), Num("1", 0f, 6f)),
		Req("BlockHasTags", "Target", P("tags", ResearchParamKind.Text, ""), P("has_all_tags", ResearchParamKind.Bool, "false")),
		Req("EntityTagCompare", "Target", P("tags", ResearchParamKind.Text, ""), P("has_all_tags", ResearchParamKind.Bool, "false"), Tgt("other")),
		Req("IsAlive", "Target", Tgt("other")),
		Req("WasAlive", "Target", Tgt("other")),
		Req("IsCorpse", "Target", Tgt("other")),
		Req("IsSleeping", "Target", Tgt("other")),
		Req("NPCIsAlert", "Target", Tgt("other")),
		Req("GameStatBool", "Server", P("gamestat", ResearchParamKind.Text, "")),
		Req("GameStatInt", "Server", P("gamestat", ResearchParamKind.Text, ""), Op("GreaterOrEqual"), Num("1", float.MinValue)),
		Req("GameStatFloat", "Server", P("gamestat", ResearchParamKind.Text, ""), Op("GreaterOrEqual"), Num("1", float.MinValue)),
		Req("SandboxOptionBool", "Server", P("option", ResearchParamKind.Text, "")),
		Req("SandboxOptionInt", "Server", P("option", ResearchParamKind.Text, ""), Op("GreaterOrEqual"), Num("1", float.MinValue)),
		Req("SandboxOptionFloat", "Server", P("option", ResearchParamKind.Text, ""), Op("GreaterOrEqual"), Num("1", float.MinValue)),
		Cus(Req("SampleLevel", "Research", P("item", ResearchParamKind.Text, ""), Op("GreaterOrEqual", "GreaterOrEqual", "Equals", "LessOrEqual"), Num("1", 1f, 6f)), (ResearchRequirement r) => (IRequirement)(object)new ResearchReqSampleLevel(r)),
		Cus(Req("StatLevelTotal", "Research", P("item", ResearchParamKind.Text, ""), Op("GreaterOrEqual"), Num("40")), (ResearchRequirement r) => (IRequirement)(object)new ResearchReqStatLevelTotal(r)),
		Cus(Req("InAge", "Research", P("age", ResearchParamKind.Text, ""), Op("Equals", "Less", "Equals", "GreaterOrEqual")), (ResearchRequirement r) => (IRequirement)(object)new ResearchReqInAge(r))
	};

	private static readonly string[] AliasFrom = new string[2] { "NotHasBuff", "IsNight" };

	private static readonly string[] AliasTo = new string[2] { "HasBuff", "IsDay" };

	public static readonly string[] DefaultOps = new string[6] { "Equals", "NotEquals", "Less", "Greater", "LessOrEqual", "GreaterOrEqual" };

	public static readonly string[] Ops = new string[7] { "Equals", "NotEquals", "Less", "Greater", "LessOrEqual", "GreaterOrEqual", "Between" };

	public static readonly string[] OpSymbols = new string[7] { "=", "≠", "<", ">", "≤", "≥", "~" };

	public static readonly string[] Targets = new string[2] { "self", "other" };

	public const string ModeSuffix = "_mode";

	public const string ModeAll = "all";

	public const int NoteMaxLength = 400;

	private static ResearchAttrDef A(string attr, ResearchMatchSource src)
	{
		return new ResearchAttrDef(attr, "researchUnlockAttr_" + attr, src);
	}

	private static ResearchAttrDef MF(ResearchMatchSource src)
	{
		return A("made_from", src);
	}

	private static ResearchAttrDef BD()
	{
		return A("block_drops", ResearchMatchSource.BlockDrops);
	}

	public static int AttrIndex(ResearchTriggerDef def, string attr)
	{
		if (def == null)
		{
			return -1;
		}
		for (int i = 0; i < def.Attrs.Length; i++)
		{
			if (def.Attrs[i].Attr == attr)
			{
				return i;
			}
		}
		return -1;
	}

	public static bool IsChoiceParam(ResearchTriggerDef d, int i)
	{
		return d != null && i >= 0 && i < d.Attrs.Length && d.Attrs[i].Source == ResearchMatchSource.Param && d.Attrs[i].Attr == "action";
	}

	public static string WeaponActionCaption(string v)
	{
		return Localization.Get("researchUnlockWeaponAction_" + (string.IsNullOrEmpty(v) ? "any" : v.ToLowerInvariant()), false, (string)null);
	}

	public static bool IsWeaponAction(string v)
	{
		for (int i = 1; i < WeaponActions.Length; i++)
		{
			if (string.Equals(WeaponActions[i], v, StringComparison.Ordinal))
			{
				return true;
			}
		}
		return false;
	}

	public static bool WeaponActionMatches(string picked, string action)
	{
		if (string.IsNullOrEmpty(picked))
		{
			return !string.Equals(action, "empty", StringComparison.Ordinal);
		}
		if (string.Equals(picked, action, StringComparison.OrdinalIgnoreCase))
		{
			return true;
		}
		return string.Equals(picked, "shot", StringComparison.OrdinalIgnoreCase) && string.Equals(action, "draw", StringComparison.Ordinal);
	}

	public static string ParamValueText(ResearchTriggerDef d, int i, string v)
	{
		return IsChoiceParam(d, i) ? WeaponActionCaption(v) : v;
	}

	public static bool IsToggleParam(ResearchTriggerDef d, int i)
	{
		return d != null && i >= 0 && i < d.Attrs.Length && d.Attrs[i].Source == ResearchMatchSource.Param && (d.Attrs[i].Attr == "turned_on" || d.Attrs[i].Attr == "head_shot" || d.Attrs[i].Attr == "only_powered");
	}

	private static ResearchTriggerDef Def(ResearchTriggerType t, string xml, bool stack, string cat, params ResearchAttrDef[] attrs)
	{
		return new ResearchTriggerDef
		{
			Type = t,
			Xml = xml,
			LabelKey = "researchUnlockEvent_" + xml,
			StackCount = stack,
			Attrs = attrs,
			Category = cat
		};
	}

	private static ResearchTriggerDef Srv(ResearchTriggerDef d)
	{
		d.ServerOnly = true;
		return d;
	}

	private static ResearchTriggerDef Timed(ResearchTriggerDef d)
	{
		d.ServerOnly = true;
		d.Timed = true;
		return d;
	}

	private static ResearchTriggerDef Ret(ResearchTriggerDef d)
	{
		d.Retired = true;
		return d;
	}

	private static ResearchRequirementDef RetR(ResearchRequirementDef d)
	{
		d.Retired = true;
		return d;
	}

	private static ResearchTriggerDef Tip(ResearchTriggerDef d, string tipKey)
	{
		d.TipKey = tipKey;
		return d;
	}

	private static ResearchTriggerDef Note(ResearchTriggerDef d)
	{
		d.LabelKey = "researchUnlockEvent_read_note";
		d.TipKey = "researchUnlockEventTip_read_note";
		return d;
	}

	public static string TriggerTipKey(ResearchTriggerDef d)
	{
		return (d == null) ? "" : (d.TipKey ?? ("researchUnlockEventTip_" + d.Xml));
	}

	public static bool IsRetired(ResearchTrigger t)
	{
		return (t?.Def)?.Retired ?? false;
	}

	public static void TriggerNumberRange(ResearchTriggerDef d, int i, out float min, out float max, out float dflt)
	{
		min = 0f;
		max = 9999f;
		dflt = 0f;
		if (d != null && i >= 0 && i < d.Attrs.Length && d.Attrs[i].Attr == "radius")
		{
			min = 1f;
			max = 16f;
			dflt = 4f;
		}
	}

	public static bool IsServerOnly(ResearchTriggerType t)
	{
		return GetTriggerDef(t)?.ServerOnly ?? false;
	}

	private static ResearchParamDef P(string attr, ResearchParamKind kind, string def)
	{
		return new ResearchParamDef(attr, "researchUnlockParam_" + attr, kind, def);
	}

	private static ResearchParamDef Op(string def, params string[] ops)
	{
		return new ResearchParamDef("operation", "researchUnlockParam_operation", ResearchParamKind.Op, def)
		{
			Ops = ((ops.Length != 0) ? ops : null)
		};
	}

	private static ResearchParamDef Num(string def, float min = 0f, float max = float.MaxValue, int step = 1)
	{
		return new ResearchParamDef("value", "researchUnlockParam_value", ResearchParamKind.Number, def)
		{
			Min = min,
			Max = max,
			Step = step
		};
	}

	private static ResearchParamDef Tgt(string def)
	{
		return P("target", ResearchParamKind.Target, def);
	}

	private static ResearchParamDef Ch(string attr, string def, params string[] choices)
	{
		return new ResearchParamDef(attr, "researchUnlockParam_" + attr, ResearchParamKind.Choice, def)
		{
			Choices = choices
		};
	}

	private static ResearchParamDef If(ResearchParamDef p, string attr, string value, bool not)
	{
		p.ShowIfAttr = attr;
		p.ShowIfValue = value;
		p.ShowIfNot = not;
		return p;
	}

	private static ResearchRequirementDef Req(string name, string cat, params ResearchParamDef[] ps)
	{
		return new ResearchRequirementDef
		{
			Name = name,
			LabelKey = "researchUnlockReq_" + name,
			Params = ps,
			Category = cat
		};
	}

	private static ResearchRequirementDef Cus(ResearchRequirementDef d, Func<ResearchRequirement, IRequirement> f)
	{
		d.Custom = f;
		return d;
	}

	private static ResearchRequirementDef Ver(ResearchRequirementDef d)
	{
		d.Verify = true;
		return d;
	}

	public static bool ParamShown(ResearchRequirementDef def, ResearchRequirement r, string attr)
	{
		if (def == null)
		{
			return true;
		}
		for (int i = 0; i < def.Params.Length; i++)
		{
			if (string.Equals(def.Params[i].Attr, attr, StringComparison.OrdinalIgnoreCase))
			{
				return def.Params[i].Visible(r);
			}
		}
		return true;
	}

	public static string[] OpsFor(ResearchParamDef pd)
	{
		return (pd != null && pd.Ops != null) ? pd.Ops : DefaultOps;
	}

	public static ResearchTriggerDef GetTriggerDef(ResearchTriggerType t)
	{
		for (int i = 0; i < TriggerDefs.Length; i++)
		{
			if (TriggerDefs[i].Type == t)
			{
				return TriggerDefs[i];
			}
		}
		return null;
	}

	public static ResearchTriggerDef GetTriggerDef(string xml)
	{
		if (string.IsNullOrEmpty(xml))
		{
			return null;
		}
		for (int i = 0; i < TriggerDefs.Length; i++)
		{
			if (string.Equals(TriggerDefs[i].Xml, xml.Trim(), StringComparison.OrdinalIgnoreCase))
			{
				return TriggerDefs[i];
			}
		}
		return null;
	}

	public static ResearchRequirementDef GetRequirementDef(string name)
	{
		if (string.IsNullOrEmpty(name))
		{
			return null;
		}
		for (int i = 0; i < RequirementDefs.Length; i++)
		{
			if (string.Equals(RequirementDefs[i].Name, name, StringComparison.OrdinalIgnoreCase))
			{
				return RequirementDefs[i];
			}
		}
		return null;
	}

	public static int OpIndex(string op)
	{
		for (int i = 0; i < Ops.Length; i++)
		{
			if (string.Equals(Ops[i], op, StringComparison.OrdinalIgnoreCase))
			{
				return i;
			}
		}
		return -1;
	}

	public static int NextUid(ResearchRegistry.Node n)
	{
		int num = n.TriggerUidHigh;
		for (int i = 0; i < n.Triggers.Count; i++)
		{
			if (n.Triggers[i].Uid > num)
			{
				num = n.Triggers[i].Uid;
			}
		}
		n.TriggerUidHigh = num + 1;
		return num + 1;
	}

	public static ResearchTrigger NewTrigger(ResearchRegistry.Node n, ResearchTriggerType type)
	{
		ResearchTrigger researchTrigger = new ResearchTrigger
		{
			Type = type,
			Uid = NextUid(n),
			Count = 1,
			Node = n
		};
		for (int i = 0; i < 7; i++)
		{
			researchTrigger.Values[i] = "";
		}
		return researchTrigger;
	}

	public static ResearchRequirement NewRequirement(ResearchRequirementDef def)
	{
		ResearchRequirement researchRequirement = new ResearchRequirement
		{
			Name = def.Name
		};
		for (int i = 0; i < def.Params.Length; i++)
		{
			researchRequirement.Set(def.Params[i].Attr, def.Params[i].Default);
		}
		return researchRequirement;
	}

	public static void Parse(XElement unlock, ResearchRegistry.Node node)
	{
		bool flag = false;
		foreach (XElement item in unlock.Elements("trigger"))
		{
			string text = (string)item.Attribute("event");
			string text2 = null;
			if (text != null && string.Equals(text.Trim(), "kill_made_from", StringComparison.OrdinalIgnoreCase))
			{
				text2 = (((string)item.Attribute("material")) ?? "").Trim();
				if (text2.Length == 0)
				{
					text2 = ((!string.IsNullOrEmpty(node.UItem)) ? node.UItem : (ResearchRegistry.IsUiIcon(node.Icon) ? "" : (node.Icon ?? "")));
				}
				if (text2.Length == 0)
				{
					Log.Warning("[Research] Node '" + node.Id + "': old kill_made_from trigger has no material and no own item; ignored.");
					continue;
				}
				text = "kill";
			}
			ResearchTriggerDef triggerDef = GetTriggerDef(text);
			if (triggerDef == null)
			{
				Log.Warning("[Research] Node '" + node.Id + "': unknown unlock event '" + text + "' ignored.");
				continue;
			}
			if (triggerDef.Retired && !flag)
			{
				flag = true;
				WarnRetired(node);
			}
			ResearchTrigger researchTrigger = new ResearchTrigger
			{
				Type = triggerDef.Type,
				Node = node
			};
			string text3 = (string)item.Attribute("id");
			int result = 0;
			if (!string.IsNullOrEmpty(text3) && text3.Length > 1 && (text3[0] == 't' || text3[0] == 'T'))
			{
				int.TryParse(text3.Substring(1), NumberStyles.Integer, CultureInfo.InvariantCulture, out result);
			}
			bool flag2 = result <= 0;
			for (int i = 0; i < node.Triggers.Count; i++)
			{
				if (flag2)
				{
					break;
				}
				if (node.Triggers[i].Uid == result)
				{
					flag2 = true;
				}
			}
			researchTrigger.Uid = (flag2 ? NextUid(node) : result);
			for (int j = 0; j < 7; j++)
			{
				string text4 = ((j < triggerDef.Attrs.Length) ? triggerDef.Attrs[j].Attr : null);
				string text5 = ((text4 == null) ? null : ((string)item.Attribute(text4)));
				if (j == 0 && text4 == "event" && string.Equals(triggerDef.Xml, "effect_event", StringComparison.Ordinal))
				{
					string text6 = (string)item.Attribute("min_event");
					if (!string.IsNullOrEmpty(text6))
					{
						text5 = text6;
					}
				}
				researchTrigger.Values[j] = (text5 ?? "").Trim();
			}
			for (int k = 0; k < triggerDef.Attrs.Length && k < 7; k++)
			{
				researchTrigger.AllOf[k] = triggerDef.Attrs[k].Source != ResearchMatchSource.Param && string.Equals((((string)item.Attribute(triggerDef.Attrs[k].Attr + "_mode")) ?? "").Trim(), "all", StringComparison.OrdinalIgnoreCase);
			}
			if (text2 != null)
			{
				int num = AttrIndex(triggerDef, "made_from");
				if (num >= 0)
				{
					researchTrigger.Values[num] = text2;
				}
				researchTrigger.Values[2] = "";
				Log.Out("[Research] Node '" + node.Id + "': kill_made_from migrated to kill + made_from=\"" + text2 + "\".");
			}
			int result2 = 1;
			string text7 = (string)item.Attribute("count");
			if (!string.IsNullOrEmpty(text7))
			{
				int.TryParse(text7.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out result2);
			}
			researchTrigger.Count = ClampCount(result2);
			string a = (string)item.Attribute("per");
			researchTrigger.PerEvents = triggerDef.StackCount && string.Equals(a, "events", StringComparison.OrdinalIgnoreCase);
			string text8 = (string)item.Attribute("xp");
			if (!string.IsNullOrEmpty(text8) && int.TryParse(text8.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var result3))
			{
				researchTrigger.Xp = Math.Max(-1000000, Math.Min(1000000, result3));
			}
			researchTrigger.Note = ReadNote(item);
			researchTrigger.NoteProgress = ReadNoteProgress(item);
			foreach (XElement item2 in item.Elements("requirement"))
			{
				string text9 = ((string)item2.Attribute("name")) ?? "";
				bool flag3 = text9.StartsWith("!", StringComparison.Ordinal);
				if (flag3)
				{
					text9 = text9.Substring(1);
				}
				for (int l = 0; l < AliasFrom.Length; l++)
				{
					if (string.Equals(text9, AliasFrom[l], StringComparison.OrdinalIgnoreCase))
					{
						text9 = AliasTo[l];
						flag3 = !flag3;
						break;
					}
				}
				ResearchRequirementDef requirementDef = GetRequirementDef(text9);
				if (requirementDef == null)
				{
					Log.Warning("[Research] Node '" + node.Id + "': requirement '" + text9 + "' ignored (unknown requirement).");
					continue;
				}
				if (requirementDef.Retired && !flag)
				{
					flag = true;
					WarnRetired(node);
				}
				ResearchRequirement researchRequirement = new ResearchRequirement
				{
					Name = requirementDef.Name,
					Invert = flag3
				};
				foreach (XAttribute item3 in item2.Attributes())
				{
					string localName = item3.Name.LocalName;
					if (!string.Equals(localName, "name", StringComparison.OrdinalIgnoreCase))
					{
						researchRequirement.Keys.Add(localName);
						researchRequirement.Values.Add(item3.Value ?? "");
					}
				}
				researchTrigger.Requirements.Add(researchRequirement);
			}
			node.Triggers.Add(researchTrigger);
		}
	}

	private static void WarnRetired(ResearchRegistry.Node node)
	{
		Log.Warning("[Research] Node '" + node.Id + "': uses a retired unlock part (vanilla skills, perks or skill points). It no longer counts; open the node's How to unlock and delete it.");
	}

	public static int CountList(string v)
	{
		if (string.IsNullOrEmpty(v))
		{
			return 0;
		}
		int num = 0;
		bool flag = false;
		foreach (char c in v)
		{
			if (c == ',')
			{
				if (flag)
				{
					num++;
				}
				flag = false;
			}
			else if (!char.IsWhiteSpace(c))
			{
				flag = true;
			}
		}
		return flag ? (num + 1) : num;
	}

	public static string[] SplitList(string v)
	{
		if (string.IsNullOrEmpty(v))
		{
			return new string[0];
		}
		string[] array = v.Split(',', StringSplitOptions.None);
		List<string> list = new List<string>(array.Length);
		for (int i = 0; i < array.Length; i++)
		{
			string text = array[i].Trim();
			if (text.Length > 0)
			{
				list.Add(text);
			}
		}
		return list.ToArray();
	}

	public static string ListParamOf(ResearchRequirementDef def)
	{
		if (def == null)
		{
			return null;
		}
		for (int i = 0; i < def.Params.Length; i++)
		{
			ResearchParamDef researchParamDef = def.Params[i];
			if (researchParamDef.Kind == ResearchParamKind.Text)
			{
				if (researchParamDef.Attr == "item_tags" || researchParamDef.Attr == "tags")
				{
					return researchParamDef.Attr;
				}
				if ((researchParamDef.Attr == "item_name" || researchParamDef.Attr == "buff") && ListNeedsSplit(def))
				{
					return researchParamDef.Attr;
				}
			}
		}
		return null;
	}

	public static bool ListNeedsSplit(ResearchRequirementDef def)
	{
		return def != null && (string.Equals(def.Name, "PlayerItemCount", StringComparison.OrdinalIgnoreCase) || string.Equals(def.Name, "HasBuff", StringComparison.OrdinalIgnoreCase));
	}

	public static bool HasAllTagsParam(ResearchRequirementDef def)
	{
		if (def == null)
		{
			return false;
		}
		for (int i = 0; i < def.Params.Length; i++)
		{
			if (def.Params[i].Attr == "has_all_tags")
			{
				return true;
			}
		}
		return false;
	}

	public static bool ReqAllOf(ResearchRequirement r, ResearchRequirementDef def)
	{
		if (r == null || def == null)
		{
			return false;
		}
		if (HasAllTagsParam(def))
		{
			return string.Equals(r.Get("has_all_tags"), "true", StringComparison.OrdinalIgnoreCase);
		}
		string text = ListParamOf(def);
		return text != null && string.Equals(r.Get(text + "_mode"), "all", StringComparison.OrdinalIgnoreCase);
	}

	public static void SetReqAllOf(ResearchRequirement r, ResearchRequirementDef def, bool all)
	{
		if (r == null || def == null)
		{
			return;
		}
		if (HasAllTagsParam(def))
		{
			r.Set("has_all_tags", all ? "true" : "false");
			return;
		}
		string text = ListParamOf(def);
		if (text != null)
		{
			r.Set(text + "_mode", all ? "all" : "");
		}
	}

	private static bool ModeKeyKept(ResearchRequirement r, string key, string value)
	{
		if (!key.EndsWith("_mode", StringComparison.OrdinalIgnoreCase))
		{
			return true;
		}
		if (!string.Equals(value, "all", StringComparison.OrdinalIgnoreCase))
		{
			return false;
		}
		return CountList(r.Get(key.Substring(0, key.Length - "_mode".Length))) >= 2;
	}

	public static int ClampCount(int c)
	{
		return (c < 1) ? 1 : ((c > 100000) ? 100000 : c);
	}

	public static void Write(StringBuilder sb, ResearchRegistry.Node n)
	{
		if (n.Triggers.Count == 0)
		{
			return;
		}
		sb.Append("\n\t\t\t\t<unlock>");
		for (int i = 0; i < n.Triggers.Count; i++)
		{
			ResearchTrigger researchTrigger = n.Triggers[i];
			ResearchTriggerDef def = researchTrigger.Def;
			if (def == null)
			{
				continue;
			}
			sb.Append("\n\t\t\t\t\t<trigger");
			Attr(sb, "id", "t" + researchTrigger.Uid.ToString(CultureInfo.InvariantCulture));
			Attr(sb, "event", def.Xml);
			for (int j = 0; j < def.Attrs.Length && j < 7; j++)
			{
				if (!string.IsNullOrEmpty(researchTrigger.Values[j]))
				{
					string text = ((j == 0 && string.Equals(def.Attrs[j].Attr, "event", StringComparison.Ordinal) && string.Equals(def.Xml, "effect_event", StringComparison.Ordinal)) ? "min_event" : def.Attrs[j].Attr);
					Attr(sb, text, researchTrigger.Values[j]);
					if (researchTrigger.AllOf[j] && CountList(researchTrigger.Values[j]) >= 2)
					{
						Attr(sb, text + "_mode", "all");
					}
				}
			}
			Attr(sb, "count", researchTrigger.Count.ToString(CultureInfo.InvariantCulture));
			if (def.StackCount && researchTrigger.PerEvents)
			{
				Attr(sb, "per", "events");
			}
			if (researchTrigger.Xp != 0)
			{
				Attr(sb, "xp", researchTrigger.Xp.ToString(CultureInfo.InvariantCulture));
			}
			WriteNote(sb, researchTrigger.Note, (researchTrigger.NoteProgress < researchTrigger.Count) ? researchTrigger.NoteProgress : researchTrigger.Count);
			if (researchTrigger.Requirements.Count == 0)
			{
				sb.Append(" />");
				continue;
			}
			sb.Append('>');
			for (int k = 0; k < researchTrigger.Requirements.Count; k++)
			{
				ResearchRequirement researchRequirement = researchTrigger.Requirements[k];
				sb.Append("\n\t\t\t\t\t\t<requirement");
				Attr(sb, "name", (researchRequirement.Invert ? "!" : "") + researchRequirement.Name);
				ResearchRequirementDef requirementDef = GetRequirementDef(researchRequirement.Name);
				for (int l = 0; l < researchRequirement.Keys.Count; l++)
				{
					if (!string.IsNullOrEmpty(researchRequirement.Keys[l]) && !string.IsNullOrEmpty(researchRequirement.Values[l]) && ParamShown(requirementDef, researchRequirement, researchRequirement.Keys[l]) && ModeKeyKept(researchRequirement, researchRequirement.Keys[l], researchRequirement.Values[l]))
					{
						Attr(sb, researchRequirement.Keys[l], researchRequirement.Values[l]);
					}
				}
				sb.Append(" />");
			}
			sb.Append("\n\t\t\t\t\t</trigger>");
		}
		sb.Append("\n\t\t\t\t</unlock>");
	}

	public static string ReadNote(XElement e)
	{
		string text = ((e != null) ? ((string)e.Attribute("note")) : null);
		if (string.IsNullOrEmpty(text))
		{
			return "";
		}
		text = text.Replace("\r", "").Trim();
		return (text.Length > 400) ? text.Substring(0, 400) : text;
	}

	public static int ReadNoteProgress(XElement e)
	{
		string text = ((e != null) ? ((string)e.Attribute("note_progress")) : null);
		int result = 0;
		if (!string.IsNullOrEmpty(text))
		{
			int.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out result);
		}
		return ClampNoteProgress(result);
	}

	public static int ClampNoteProgress(int v)
	{
		return (v >= 0) ? ((v > 100000) ? 100000 : v) : 0;
	}

	public static void WriteNote(StringBuilder sb, string note, int progress)
	{
		if (!string.IsNullOrEmpty(note))
		{
			string text = SecurityElement.Escape(note) ?? "";
			text = text.Replace("\r", "").Replace("\n", "&#10;").Replace("\t", "&#9;");
			sb.Append(" note=\"").Append(text).Append('"');
			if (progress > 0)
			{
				Attr(sb, "note_progress", progress.ToString(CultureInfo.InvariantCulture));
			}
		}
	}

	private static void Attr(StringBuilder sb, string name, string value)
	{
		sb.Append(' ').Append(name).Append("=\"")
			.Append(SecurityElement.Escape(value ?? ""))
			.Append('"');
	}
}
