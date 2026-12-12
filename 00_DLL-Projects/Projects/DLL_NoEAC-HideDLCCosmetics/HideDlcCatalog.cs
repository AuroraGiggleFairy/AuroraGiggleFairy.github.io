using System;
using System.Collections.Generic;

// List of DLC cosmetic packs and checks for which items to hide.
public static class HideDlcCatalog
{
	public static readonly HideDlcPack[] Packs = new HideDlcPack[]
	{
		new HideDlcPack("beachwear", "BeachwearSet"),
		new HideDlcPack("bigBeak", "BigBeakSet"),
		new HideDlcPack("butcher", "ButcherSet"),
		new HideDlcPack("casual", "CasualSet"),
		new HideDlcPack("classicSurvivor", "ClassicSurvivorSet"),
		new HideDlcPack("crimsonWarlord", "CrimsonWarlordSet"),
		new HideDlcPack("desert", "DesertSet"),
		new HideDlcPack("hellreaver", "HellreaverSet"),
		new HideDlcPack("hoarder", "HoarderSet"),
		new HideDlcPack("holidayHats", "HolidayHatsSet"),
		new HideDlcPack("kegBreaker", "KegBreakerSet"),
		new HideDlcPack("marauder", "MarauderSet"),
		new HideDlcPack("monsterMasks", "MonsterMasksSet"),
		new HideDlcPack("pirate", "PirateSet"),
		new HideDlcPack("redRidingRogue", "RedRidingRogueSet"),
		new HideDlcPack("samurai", "SamuraiSet"),
		new HideDlcPack("scarletScoundrel", "ScarletScoundrelSet"),
		new HideDlcPack("storyMasks", "StoryMasksSet"),
		new HideDlcPack("winter", "WinterSet"),
		new HideDlcPack("workingStiff", "WorkingStiffSet"),
		new HideDlcPack("wraithWitch", "WraithWitchSet")
	};

	private static readonly Dictionary<ItemClass, string> PackKeyByItem = new Dictionary<ItemClass, string>();
	private static readonly Dictionary<string, string> ArmorGroupToPack = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
	{
		{ "groupBeach", "beachwear" },
		{ "groupBigbeak", "bigBeak" },
		{ "groupButcher", "butcher" },
		{ "groupCasual", "casual" },
		{ "groupClassicSurvivor", "classicSurvivor" },
		{ "groupCrimsonWarlord", "crimsonWarlord" },
		{ "groupDesert", "desert" },
		{ "groupHellreaver", "hellreaver" },
		{ "groupHoarder", "hoarder" },
		{ "groupElfHat", "holidayHats" },
		{ "groupReindeerHat", "holidayHats" },
		{ "groupSnowmanHat", "holidayHats" },
		{ "groupTreeHat", "holidayHats" },
		{ "groupKegBreaker", "kegBreaker" },
		{ "groupMarauder", "marauder" },
		{ "groupMonsterMask", "monsterMasks" },
		{ "groupVampireMask", "monsterMasks" },
		{ "groupWerewolfMask", "monsterMasks" },
		{ "groupZombieMask", "monsterMasks" },
		{ "groupPirate", "pirate" },
		{ "groupRedRidingRogue", "redRidingRogue" },
		{ "groupSamurai", "samurai" },
		{ "groupScarletScoundrel", "scarletScoundrel" },
		{ "groupInspectorMask", "storyMasks" },
		{ "groupNobleThiefMask", "storyMasks" },
		{ "groupPennyPincherMask", "storyMasks" },
		{ "groupTheHatterMask", "storyMasks" },
		{ "groupWinter", "winter" },
		{ "groupWorkingStiff", "workingStiff" },
		{ "groupWraithWoodWitch", "wraithWitch" }
	};

	public static bool TryGetPack(string key, out HideDlcPack pack)
	{
		pack = null;
		if (string.IsNullOrEmpty(key))
		{
			return false;
		}

		for (int i = 0; i < Packs.Length; i++)
		{
			if (string.Equals(Packs[i].Key, key, StringComparison.OrdinalIgnoreCase))
			{
				pack = Packs[i];
				return true;
			}
		}

		return false;
	}

	public static bool IsHiddenItem(ItemClass item)
	{
		string packKey;
		return TryGetPackKey(item, out packKey) && HideDlcSettings.IsHidden(packKey);
	}

	public static bool ShouldHideFromWardrobeList(Equipment equipment, ItemClass item)
	{
		if (IsHiddenItem(item))
		{
			return true;
		}

		string filter = HideDlcSettings.CosmeticListFilter;
		if (string.Equals(filter, HideDlcSettings.CosmeticListAll, StringComparison.OrdinalIgnoreCase))
		{
			return IsDlcStoreItem(equipment, item);
		}

		if (string.Equals(filter, HideDlcSettings.CosmeticListUnpurchased, StringComparison.OrdinalIgnoreCase))
		{
			return IsUnpurchasedStoreItem(equipment, item);
		}

		return false;
	}

	public static bool IsDlcStoreItem(Equipment equipment, ItemClass item)
	{
		if (equipment == null || item == null || item == ItemClass.MissingItem)
		{
			return false;
		}

		try
		{
			return equipment.HasCosmeticUnlocked(item).set != EntitlementSetEnum.None;
		}
		catch
		{
			return false;
		}
	}

	public static bool IsUnpurchasedStoreItem(Equipment equipment, ItemClass item)
	{
		if (equipment == null || item == null || item == ItemClass.MissingItem)
		{
			return false;
		}

		try
		{
			(bool isUnlocked, EntitlementSetEnum set) unlocked = equipment.HasCosmeticUnlocked(item);
			return !unlocked.isUnlocked && unlocked.set != EntitlementSetEnum.None;
		}
		catch
		{
			return false;
		}
	}

	public static bool TryGetPackKey(ItemClass item, out string packKey)
	{
		packKey = null;
		if (item == null || item == ItemClass.MissingItem)
		{
			return false;
		}

		if (PackKeyByItem.TryGetValue(item, out string cached))
		{
			packKey = cached;
			return !string.IsNullOrEmpty(cached);
		}

		ItemClassArmor armor = item as ItemClassArmor;
		if (armor != null && armor.ArmorGroup != null && armor.ArmorGroup.Length > 0)
		{
			string group = armor.ArmorGroup[0];
			if (!string.IsNullOrEmpty(group) && ArmorGroupToPack.TryGetValue(group, out packKey))
			{
				PackKeyByItem[item] = packKey;
				return true;
			}
		}

		if (item.SDCSData != null && !string.IsNullOrEmpty(item.SDCSData.PrefabName))
		{
			try
			{
				EntitlementManager manager = EntitlementManager.Instance;
				if (manager == null)
				{
					return false;
				}

				packKey = PackKeyFromEntitlement(manager.GetSetForAsset(item.SDCSData.PrefabName));
				if (!string.IsNullOrEmpty(packKey))
				{
					PackKeyByItem[item] = packKey;
					return true;
				}
			}
			catch
			{
			}
		}

		PackKeyByItem[item] = null;
		return false;
	}

	private static string PackKeyFromEntitlement(EntitlementSetEnum set)
	{
		switch (set)
		{
			case EntitlementSetEnum.BeachCosmetic:
				return "beachwear";
			case EntitlementSetEnum.HenpocalypseCosmetic:
				return "bigBeak";
			case EntitlementSetEnum.ButcherCosmetic:
				return "butcher";
			case EntitlementSetEnum.CasualCosmetic:
				return "casual";
			case EntitlementSetEnum.ClassicSurvivorCosmetic:
				return "classicSurvivor";
			case EntitlementSetEnum.CrimsonWarlordCosmetic:
				return "crimsonWarlord";
			case EntitlementSetEnum.DesertCosmetic:
				return "desert";
			case EntitlementSetEnum.HellreaverCosmetic:
				return "hellreaver";
			case EntitlementSetEnum.HoarderCosmetic:
				return "hoarder";
			case EntitlementSetEnum.ChristmasCosmetics:
				return "holidayHats";
			case EntitlementSetEnum.OktoberfestCosmetic:
				return "kegBreaker";
			case EntitlementSetEnum.MarauderCosmetic:
				return "marauder";
			case EntitlementSetEnum.MonsterMaskCosmetics:
				return "monsterMasks";
			case EntitlementSetEnum.PirateCosmetic:
				return "pirate";
			case EntitlementSetEnum.RedRidingRogue:
				return "redRidingRogue";
			case EntitlementSetEnum.SamuraiCosmetic:
				return "samurai";
			case EntitlementSetEnum.ScarletScoundrel:
				return "scarletScoundrel";
			case EntitlementSetEnum.StoryMaskCosmetics:
				return "storyMasks";
			case EntitlementSetEnum.WinterCosmetic:
				return "winter";
			case EntitlementSetEnum.WorkingStiffCosmetic:
				return "workingStiff";
			case EntitlementSetEnum.WraithWoodWitch:
				return "wraithWitch";
			default:
				return null;
		}
	}
}
