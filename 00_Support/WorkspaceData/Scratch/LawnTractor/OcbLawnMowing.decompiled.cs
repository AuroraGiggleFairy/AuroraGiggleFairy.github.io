using System;
using System.Collections.Generic;
using System.Reflection;
using Audio;
using HarmonyLib;
using UnityEngine;

public class OcbLawnMowing : IModApi
{
	[HarmonyPatch(typeof(XUiM_PlayerInventory))]
	[HarmonyPatch("GetItemCountWithMods")]
	public class PlayerInventoryGetItemCountPatch
	{
		public static bool Prefix(ItemValue _itemValue, ref int __result)
		{
			if (UseBagForItemCount == null)
			{
				return true;
			}
			__result = UseBagForItemCount.GetItemCount(_itemValue, -1, -1, true);
			return false;
		}
	}

	[HarmonyPatch(typeof(ItemValue))]
	[HarmonyPatch("GetPropertyOverride")]
	public class ItemValueGetPropertyOverridePatch
	{
		public static void Prefix(ItemValue __instance, string _propertyName, ref string _originalValue)
		{
			if (!(_propertyName != Block.PropTintColor))
			{
				__instance.ItemClass.Properties.ParseString(Block.PropTintColor, ref _originalValue);
			}
		}
	}

	[HarmonyPatch(typeof(Vehicle))]
	[HarmonyPatch("SetItemValueMods")]
	public class VehicleSetItemValueModsPatch
	{
		public static void Postfix(Vehicle __instance, ItemValue ___itemValue)
		{
			if (__instance.FindPart("mower") is VPMower vPMower)
			{
				vPMower.UpdateModifications(___itemValue.Modifications);
			}
		}
	}

	[HarmonyPatch(typeof(Vehicle))]
	[HarmonyPatch("SetItemValue")]
	public class VehicleSetItemValuePatch
	{
		public static void Postfix(Vehicle __instance, ItemValue ___itemValue)
		{
			if (__instance.FindPart("mower") is VPMower vPMower)
			{
				vPMower.UpdateModifications(___itemValue.Modifications);
			}
		}
	}

	[HarmonyPatch(typeof(Block))]
	[HarmonyPatch("CopyDroppedFrom")]
	public class BlockCopyDroppedFromPatch
	{
		public static bool Prefix(Block __instance, Block _other)
		{
			//IL_0045: Unknown result type (might be due to invalid IL or missing references)
			//IL_004a: Unknown result type (might be due to invalid IL or missing references)
			//IL_005b: Unknown result type (might be due to invalid IL or missing references)
			//IL_006c: Unknown result type (might be due to invalid IL or missing references)
			//IL_0082: Unknown result type (might be due to invalid IL or missing references)
			//IL_0085: Invalid comparison between Unknown and I4
			//IL_008a: Unknown result type (might be due to invalid IL or missing references)
			//IL_0157: Unknown result type (might be due to invalid IL or missing references)
			//IL_0114: Unknown result type (might be due to invalid IL or missing references)
			//IL_0122: Unknown result type (might be due to invalid IL or missing references)
			//IL_00e6: Unknown result type (might be due to invalid IL or missing references)
			//IL_00a8: Unknown result type (might be due to invalid IL or missing references)
			//IL_00b6: Unknown result type (might be due to invalid IL or missing references)
			bool flag = _other.Properties.GetBool("ExtendHarvestDrops");
			bool flag2 = _other.Properties.GetBool("ExtendDestroyDrops");
			if (!flag && !flag2)
			{
				return true;
			}
			foreach (KeyValuePair<EnumDropEvent, List<SItemDropProb>> item in _other.itemsToDrop)
			{
				EnumDropEvent key = item.Key;
				List<SItemDropProb> value = item.Value;
				if (!__instance.itemsToDrop.TryGetValue(key, out var value2))
				{
					List<SItemDropProb> list = (__instance.itemsToDrop[key] = new List<SItemDropProb>());
					value2 = list;
				}
				if ((flag && (int)key == 2) || (flag2 && (int)key == 0))
				{
					int count = value2.Count;
					for (int i = 0; i < value.Count; i++)
					{
						bool flag3 = true;
						int num = 0;
						while (flag3 && num < count)
						{
							if (value2[num].name == value[i].name)
							{
								flag3 = false;
								break;
							}
							num++;
						}
						if (flag3)
						{
							value2.Add(value[i]);
						}
					}
					continue;
				}
				for (int j = 0; j < value.Count; j++)
				{
					bool flag4 = true;
					int num2 = 0;
					while (flag4 && num2 < value2.Count)
					{
						if (value2[num2].name == value[j].name)
						{
							flag4 = false;
							break;
						}
						num2++;
					}
					if (flag4)
					{
						value2.Add(value[j]);
					}
				}
			}
			return false;
		}
	}

	[HarmonyPatch(typeof(EntityVehicle))]
	[HarmonyPatch("ApplyDamage")]
	public class EntityVehicleApplyDamagePatch
	{
		private static void Prefix(EntityVehicle __instance, ref int damage)
		{
			foreach (VehiclePart part in __instance.vehicle.GetParts())
			{
				if (part is VPMower vPMower)
				{
					damage = (int)(vPMower.DamageModifier * (float)damage);
				}
			}
		}
	}

	[HarmonyPatch(typeof(Manager), "Play")]
	[HarmonyPatch(new Type[]
	{
		typeof(Entity),
		typeof(string),
		typeof(float),
		typeof(bool)
	})]
	public class AudioManagerPlayPatch
	{
		private static void Prefix(Entity _entity, string soundGroupName, float volumeScale, bool wantHandle, ref bool __state)
		{
			//IL_0038: Unknown result type (might be due to invalid IL or missing references)
			//IL_003e: Expected O, but got Unknown
			//IL_0051: Unknown result type (might be due to invalid IL or missing references)
			if (_entity.entityId >= 0 && soundGroupName == "lawnmower_plant")
			{
				Entity entity = ((WorldBase)GameManager.Instance.World).GetEntity(_entity.entityId);
				EntityAlive val = (EntityAlive)((entity is EntityAlive) ? entity : null);
				if ((Object)(object)val != (Object)null)
				{
					__state = val.Crouching;
				}
				((EntityAlive)entity).Crouching = true;
			}
		}

		private static void Postfix(Entity _entity, string soundGroupName, float volumeScale, bool wantHandle, bool __state)
		{
			//IL_0038: Unknown result type (might be due to invalid IL or missing references)
			//IL_003e: Expected O, but got Unknown
			if (_entity.entityId >= 0 && soundGroupName == "lawnmower_plant")
			{
				Entity entity = ((WorldBase)GameManager.Instance.World).GetEntity(_entity.entityId);
				EntityAlive val = (EntityAlive)((entity is EntityAlive) ? entity : null);
				if ((Object)(object)val != (Object)null)
				{
					val.Crouching = __state;
				}
			}
		}
	}

	[HarmonyPatch(typeof(VehiclePart))]
	[HarmonyPatch("SetColors")]
	public class VehiclePartSetColorsPatch
	{
		private static void Postfix(VehiclePart __instance, Color _color)
		{
			//IL_0007: Unknown result type (might be due to invalid IL or missing references)
			//IL_0008: Unknown result type (might be due to invalid IL or missing references)
			Transform transform = __instance.GetTransform("paints");
			if ((Object)(object)transform != (Object)null)
			{
				Array.ForEach(((Component)transform).GetComponentsInChildren<Renderer>(), delegate(Renderer renderer)
				{
					//IL_0007: Unknown result type (might be due to invalid IL or missing references)
					renderer.material.color = _color;
				});
			}
		}
	}

	[HarmonyPatch(typeof(RecipeUnlockData))]
	[HarmonyPatch("GetLevel")]
	public class RecipeUnlockDataGetLevelPatch
	{
		public static bool Prefix(RecipeUnlockData __instance, string recipeName, ref string __result)
		{
			//IL_0001: Unknown result type (might be due to invalid IL or missing references)
			//IL_0007: Invalid comparison between Unknown and I4
			if ((int)__instance.unlockType == 1)
			{
				string text = "UnlockFor" + char.ToUpper(__instance.perk.Name[0]) + __instance.perk.Name.Substring(1);
				ItemClass itemClass = ItemClass.GetItemClass(recipeName, false);
				if (itemClass != null)
				{
					string text2 = itemClass.Properties.GetString(text);
					if (string.IsNullOrEmpty(text2))
					{
						return true;
					}
					__result = text2;
					return false;
				}
			}
			return true;
		}
	}

	public static Bag UseBagForItemCount;

	public void InitMod(Mod mod)
	{
		//IL_0025: Unknown result type (might be due to invalid IL or missing references)
		Log.Out("OCB Harmony Patch: " + GetType().ToString());
		new Harmony(GetType().ToString()).PatchAll(Assembly.GetExecutingAssembly());
	}
}
