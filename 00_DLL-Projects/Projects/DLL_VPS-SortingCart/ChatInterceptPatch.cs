using System;
using System.Collections.Generic;
using HarmonyLib;

// Sorting Cart chat intercept: handles its chat commands before they post to chat.
namespace SortingCart
{
	// Catches Sorting Cart chat commands on the server.
	[HarmonyPatch(typeof(GameManager), "ChatMessageServer")]
	public static class ChatInterceptPatch
	{
		private const string CommandPrefix = "/agf-sc";

		public static bool Prefix(ClientInfo _cInfo, EChatType _chatType, int _senderEntityId, string _msg, List<int> _recipientEntityIds, EMessageSender _msgSender, GeneratedTextManager.BbCodeSupportMode _bbMode)
		{
			_ = _chatType;
			_ = _recipientEntityIds;
			_ = _bbMode;

			if (_msgSender == EMessageSender.Server)
			{
				return true;
			}

			ConnectionManager manager = SingletonMonoBehaviour<ConnectionManager>.Instance;
			if (manager == null || !manager.IsServer)
			{
				return true;
			}

			if (string.IsNullOrWhiteSpace(_msg) || !_msg.StartsWith(CommandPrefix, StringComparison.OrdinalIgnoreCase))
			{
				return true;
			}

			try
			{
				HandleCommand(_senderEntityId, _msg);
			}
			catch (Exception ex)
			{
				Log.Error("Chat command handle failed", ex);
			}

			return false; // Consume message so it never displays in chat
		}

		private static void HandleCommand(int senderEntityId, string message)
		{
			World world = GameManager.Instance?.World;
			if (world == null || !(world.GetEntity(senderEntityId) is EntityPlayer player))
			{
				return;
			}

			string[] parts = message.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
			if (parts.Length < 2)
			{
				return;
			}

			string sub = parts[1].ToLowerInvariant();
			if (sub == "proto" && parts.Length >= 3 && parts[2].Equals("hello", StringComparison.OrdinalIgnoreCase))
			{
				ChatWire.Mark(player.entityId);
				return;
			}

			if (sub == "snap")
			{
				ChatWire.TryReceive(player, parts);
				return;
			}

			if (sub == "sort")
			{
				if (parts.Length < 3 || parts[2].Equals("backpack", StringComparison.OrdinalIgnoreCase))
				{
					// A remote backpack has to arrive as a slot snapshot.
					// Sorting the server copy overwrites the items the player has.
					if (player is EntityPlayerLocal)
					{
						SortingCartApi.SortPlayerBag(player);
					}

					return;
				}

				if (parts.Length >= 4 && int.TryParse(parts[3], out int entityId))
				{
					Entity target = world.GetEntity(entityId);
					if (target == null)
					{
						return;
					}

					// Verify distance between player and target entity (must be within interaction distance)
					float distSq = (player.position - target.position).sqrMagnitude;
					if (distSq > 100f) // 10 blocks max
					{
						return;
					}

					if (target is EntityVehicle vehicle && vehicle.bag != null)
					{
						SortingCartApi.SortEntityBag(vehicle, vehicle.bag, player);
					}
					else if (target is EntityDrone drone && drone.bag != null)
					{
						SortingCartApi.SortEntityBag(drone, drone.bag, player);
					}
				}
			}
		}
	}
}
