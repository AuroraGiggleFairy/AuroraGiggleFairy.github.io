using System.Collections.Generic;
using HarmonyLib;

// Party Group Plus colors: gives each member a color in the party list and chat.
namespace PartyGroupPlus
{
	// Gives a new party member a color when they join.
	[HarmonyPatch(typeof(Party), nameof(Party.AddPlayer))]
	public static class Patch_Party_AddPlayer_Color
	{
		public static void Postfix(Party __instance, EntityPlayer player, bool __result)
		{
			if (!__result || player == null)
			{
				return;
			}

			if (PartyGroupPlusColorStore.IsServer)
			{
				PartyGroupPlusColorStore.ServerAssignDefault(player);
				PartyGroupPlusColorStore.ServerSendPartySync(player);
			}
			else
			{
				EntityPlayerLocal local = GameManager.Instance?.World?.GetPrimaryPlayer();
				if (local != null && local.entityId == player.entityId)
				{
					PartyGroupPlusColorStore.RequestSync();
				}
			}

			PartyGroupPlusColorStore.ApplyToParty(__instance);
		}
	}

	// Applies member colors when the party list updates.
	[HarmonyPatch(typeof(Party), "UpdateMemberList")]
	public static class Patch_Party_UpdateMemberList_Color
	{
		public static void Postfix(Party __instance)
		{
			PartyGroupPlusColorStore.ApplyToParty(__instance);
		}
	}

	// Colors each member's name arrow in the party list.
	[HarmonyPatch(typeof(XUiC_PartyEntry), "GetBindingValueInternal")]
	public static class Patch_PartyEntry_ArrowColor
	{
		public static bool Prefix(XUiC_PartyEntry __instance, ref string value, string bindingName, ref bool __result)
		{
			if (bindingName != "name" || __instance.Player == null || __instance.Player.PlayerDisplayName != null)
			{
				return true;
			}

			value = "";
			__result = true;
			return false;
		}

		public static void Postfix(XUiC_PartyEntry __instance, ref string value, string bindingName, ref bool __result)
		{
			if (bindingName != "arrowcolor" || __instance.Player == null)
			{
				return;
			}

			if (!PartyGroupPlusColorStore.TryGet(__instance.Player.entityId, out int color))
			{
				EntityPlayerLocal local = GameManager.Instance?.World?.GetPrimaryPlayer();
				if (local == null || local.entityId != __instance.Player.entityId)
				{
					return;
				}

				color = PartyGroupPlusColorStore.GetLocalDisplayColor();
			}

			value = PartyGroupPlusPalette.ToBinding(color);
			__result = true;
		}
	}

	// Colors party member names in chat.
	[HarmonyPatch(typeof(XUiC_ChatOutput), "addMessage")]
	public static class Patch_ChatOutput_PartyNameColor
	{
		public static void Prefix(EnumGameMessages _messageType, ref string _senderDisplayName, string _senderHandlerId)
		{
			if (_messageType != EnumGameMessages.Chat
				|| string.IsNullOrEmpty(_senderDisplayName)
				|| _senderDisplayName.IndexOf('[') >= 0)
			{
				return;
			}

			string serverName = Localization.Get("xuiChatServer");
			if (!string.IsNullOrEmpty(serverName) && _senderDisplayName == serverName)
			{
				return;
			}

			if (!TryColorForSender(_senderHandlerId, out int color))
			{
				return;
			}

			_senderDisplayName = "[" + PartyGroupPlusPalette.ToChatHex(color) + "]" + _senderDisplayName + "[-]";
		}

		static bool TryColorForSender(string senderHandlerId, out int color)
		{
			color = 0;
			int entityId;
			if (int.TryParse(senderHandlerId, out entityId) && entityId >= 0)
			{
				if (PartyGroupPlusColorStore.TryGet(entityId, out color))
				{
					return true;
				}

				EntityPlayerLocal local = GameManager.Instance?.World?.GetPrimaryPlayer();
				if (local != null && local.entityId == entityId)
				{
					color = PartyGroupPlusColorStore.GetLocalDisplayColor();
					return true;
				}

				return false;
			}

			return TryColorForSenderName(senderHandlerId, out color);
		}

		static bool TryColorForSenderName(string senderName, out int color)
		{
			color = 0;
			if (string.IsNullOrEmpty(senderName) || GameManager.Instance?.World?.Players?.list == null)
			{
				return false;
			}

			List<EntityPlayer> list = GameManager.Instance.World.Players.list;
			for (int i = 0; i < list.Count; i++)
			{
				EntityPlayer player = list[i];
				if (player == null || player.PlayerDisplayName != senderName)
				{
					continue;
				}

				if (PartyGroupPlusColorStore.TryGet(player.entityId, out color))
				{
					return true;
				}

				EntityPlayerLocal local = GameManager.Instance.World.GetPrimaryPlayer();
				if (local != null && local.entityId == player.entityId)
				{
					color = PartyGroupPlusColorStore.GetLocalDisplayColor();
					return true;
				}
			}

			return false;
		}
	}
}
