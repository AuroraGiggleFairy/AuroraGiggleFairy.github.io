using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

// Party Group Plus core patches: bigger parties, XP sharing and the party list.
namespace PartyGroupPlus
{
	// Says a party is never full, so parties can grow past the vanilla limit.
	[HarmonyPatch(typeof(Party), nameof(Party.IsFull))]
	public static class Patch_Party_IsFull
	{
		public static bool Prefix(ref bool __result)
		{
			__result = false;
			return false;
		}
	}

	// Removes the vanilla party size cap when adding a player.
	[HarmonyPatch(typeof(Party), nameof(Party.AddPlayer))]
	public static class Patch_Party_AddPlayer
	{
		public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
		{
			int replaced = 0;
			foreach (CodeInstruction instruction in instructions)
			{
				if (replaced == 0 && instruction.opcode == OpCodes.Ldc_I4_8)
				{
					replaced++;
					yield return new CodeInstruction(OpCodes.Ldc_I4, int.MaxValue);
					continue;
				}

				yield return instruction;
			}

			if (replaced == 0)
			{
				Debug.LogWarning("PartyGroupPlus: AddPlayer cap (8) was not found; party size may still be 8.");
			}
		}
	}

	// Splits kill XP with nearby party members using the mod's own rule.
	[HarmonyPatch(typeof(Party), nameof(Party.GetPartyXP))]
	public static class Patch_Party_GetPartyXP
	{
		public static bool Prefix(EntityPlayer player, int startingXP, ref int __result)
		{
			__result = PartyGroupPlusXP.SplitKillXP(player, startingXP);
			return false;
		}
	}

	// Handles shared kill XP on the server with the mod's rule.
	[HarmonyPatch(typeof(GameManager), nameof(GameManager.SharedKillServer))]
	public static class Patch_GameManager_SharedKillServer
	{
		public static bool Prefix(GameManager __instance, int _entityID, int _killerID, float _xpModifier)
		{
			try
			{
				if (!SingletonMonoBehaviour<ConnectionManager>.Instance.IsServer)
				{
					SingletonMonoBehaviour<ConnectionManager>.Instance.SendToServer(
						NetPackageManager.GetPackage<NetPackageSharedPartyKill>().Setup(_entityID, _killerID));
					return false;
				}

				World world = __instance.World;
				EntityPlayer killer = world.GetEntity(_killerID) as EntityPlayer;
				EntityAlive killed = world.GetEntity(_entityID) as EntityAlive;
				if (killer == null || killed == null || killer.Party == null)
				{
					return false;
				}

				int experienceValue = EntityClass.list[killed.entityClass].ExperienceValue;
				experienceValue = (int)EffectManager.GetValue(
					PassiveEffects.ExperienceGain,
					killed.inventory.holdingItemItemValue,
					experienceValue,
					killed);
				if (_xpModifier != 1f)
				{
					experienceValue = (int)((float)experienceValue * _xpModifier + 0.5f);
				}

				experienceValue = PartyGroupPlusXP.SplitKillXP(killer, experienceValue);
				int range = GameStats.GetInt(EnumGameStats.PartySharedKillRange);
				for (int i = 0; i < killer.Party.MemberList.Count; i++)
				{
					EntityPlayer member = killer.Party.MemberList[i];
					if (member == null || member == killer
						|| Vector3.Distance(killer.position, member.position) >= range)
					{
						continue;
					}

					if (world.IsLocalPlayer(member.entityId))
					{
						__instance.SharedKillClient(killed.entityClass, experienceValue, null, killed.entityId);
					}
					else
					{
						SingletonMonoBehaviour<ConnectionManager>.Instance.SendPackage(
							NetPackageManager.GetPackage<NetPackageSharedPartyKill>()
								.Setup(killed.entityClass, experienceValue, _killerID, killed.entityId),
							_onlyClientsAttachedToAnEntity: false,
							member.entityId);
					}
				}

				return false;
			}
			catch
			{
				return true;
			}
		}
	}

	// Fills the party list with the mod's sorted order.
	[HarmonyPatch(typeof(XUiC_PartyEntryList), nameof(XUiC_PartyEntryList.RefreshPartyList))]
	public static class Patch_PartyEntryList_Refresh
	{
		public static bool Prefix(XUiC_PartyEntryList __instance)
		{
			PartyGroupPlusHud.ApplySortedList(__instance);
			return false;
		}
	}

	// Re-sorts the party window now and then, so the order stays current.
	[HarmonyPatch(typeof(XUiC_PartyWindow), nameof(XUiC_PartyWindow.Update))]
	public static class Patch_PartyWindow_SlowResort
	{
		public static void Postfix(XUiC_PartyWindow __instance)
		{
			PartyGroupPlusHud.TrySlowRefresh(__instance);
		}
	}

	// Answers the party count binding, so the window shows the full party size.
	[HarmonyPatch(typeof(XUiC_PartyWindow), "GetBindingValueInternal")]
	public static class Patch_PartyWindow_PartyCount
	{
		public static void Postfix(XUiC_PartyWindow __instance, ref string _value, string _bindingName, ref bool __result)
		{
			if (_bindingName != "partycount" && _bindingName != "partycountvisible")
			{
				return;
			}

			try
			{
				EntityPlayer localPlayer = XUiC_PartyGroupPlusColorChoice.SafeLocal(__instance.xui);
				bool show = PartyGroupPlusHud.TryGetPartyCount(localPlayer, out int count);
				if (_bindingName == "partycountvisible")
				{
					_value = show ? "true" : "false";
					__result = true;
					return;
				}

				_value = show ? count.ToString() : string.Empty;
				__result = true;
			}
			catch
			{
				_value = _bindingName == "partycountvisible" ? "false" : string.Empty;
				__result = true;
			}
		}
	}
}
