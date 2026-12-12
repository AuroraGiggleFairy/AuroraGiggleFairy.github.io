using System;
using System.Collections.Generic;
using System.IO;

// Sends and reads Sorting Cart slot data through chat for vanilla clients.
namespace SortingCart
{
	internal static class ChatWire
	{
		private const int ChunkChars = 160;
		private const int MaxChunks = 80;
		private const float ReplySeconds = 20f;

		private static readonly HashSet<int> Marked = new HashSet<int>();
		private static readonly Dictionary<int, Incoming> IncomingByPlayer = new Dictionary<int, Incoming>();
		private static readonly Dictionary<int, float> ReplyUntil = new Dictionary<int, float>();

		internal static void Mark(int playerId)
		{
			if (playerId >= 0)
			{
				Marked.Add(playerId);
			}
		}

		internal static bool IsMarked(int playerId)
		{
			return playerId >= 0 && Marked.Contains(playerId);
		}

		internal static bool TryReceive(EntityPlayer player, string[] parts)
		{
			if (player == null || !IsMarked(player.entityId) || parts.Length < 7)
			{
				return false;
			}

			if (!int.TryParse(parts[2], out int token)
				|| !int.TryParse(parts[3], out int index)
				|| !int.TryParse(parts[4], out int count)
				|| !byte.TryParse(parts[5], out byte mode)
				|| !int.TryParse(parts[6], out int entityId))
			{
				return false;
			}

			if (count < 1 || count > MaxChunks || index < 0 || index >= count)
			{
				return false;
			}

			string payload = parts.Length > 7 ? parts[7] : string.Empty;
			if (!IncomingByPlayer.TryGetValue(player.entityId, out Incoming incoming) || incoming.Token != token)
			{
				incoming = new Incoming
				{
					Token = token,
					Chunks = new string[count]
				};
				IncomingByPlayer[player.entityId] = incoming;
			}

			if (incoming.Chunks.Length != count)
			{
				return false;
			}

			if (incoming.Chunks[index] == null)
			{
				incoming.Got++;
			}

			incoming.Chunks[index] = payload;
			if (incoming.Got < count)
			{
				return true;
			}

			IncomingByPlayer.Remove(player.entityId);
			ItemStack[] slots = Decode(string.Concat(incoming.Chunks));
			if (slots == null)
			{
				return false;
			}

			ReplyUntil[player.entityId] = UnityEngine.Time.unscaledTime + ReplySeconds;
			if (mode == 0)
			{
				SortingCartApi.SortBackpackSnapshot(player, slots, token);
				return true;
			}

			World world = GameManager.Instance?.World;
			Entity target = world?.GetEntity(entityId);
			if (target?.bag == null || (!(target is EntityVehicle) && !(target is EntityDrone)))
			{
				return false;
			}

			if ((player.position - target.position).sqrMagnitude > 100f)
			{
				return false;
			}

			SortOperations.SortFromBag(target.bag, new Vector3i(target.position), player, target, slots, token);
			return true;
		}

		internal static void SendSlots(EntityPlayer player, ItemStack[] slots, int sourceEntityId, bool replaceAll, int token)
		{
			ConnectionManager manager = SingletonMonoBehaviour<ConnectionManager>.Instance;
			if (player == null || slots == null || manager == null || !manager.IsServer)
			{
				return;
			}

			if (!ReplyUntil.TryGetValue(player.entityId, out float until) || UnityEngine.Time.unscaledTime > until)
			{
				return;
			}

			string payload = Encode(slots);
			if (payload == null)
			{
				return;
			}

			int count = Math.Max(1, (payload.Length + ChunkChars - 1) / ChunkChars);
			if (count > MaxChunks)
			{
				Log.Warn("SortingCart reply too large");
				return;
			}

			string flag = replaceAll ? "1" : "0";
			for (int i = 0; i < count; i++)
			{
				int start = i * ChunkChars;
				int len = Math.Min(ChunkChars, payload.Length - start);
				string message = "/agf-sc slots " + token + " " + i + " " + count + " " + sourceEntityId + " " + flag + " " + payload.Substring(start, len);
				NetPackageChat chat = NetPackageManager.GetPackage<NetPackageChat>();
				if (chat == null)
				{
					return;
				}

				manager.SendPackage(
					chat.Setup(EChatType.Whisper, -1, message, null, EMessageSender.Server, GeneratedTextManager.BbCodeSupportMode.Supported),
					false,
					player.entityId);
			}
		}

		private static string Encode(ItemStack[] slots)
		{
			using (MemoryStream stream = new MemoryStream())
			using (PooledBinaryWriter writer = new PooledBinaryWriter())
			{
				writer.SetBaseStream(stream);
				GameUtils.WriteItemStack(writer, slots);
				writer.Flush();
				return Convert.ToBase64String(stream.ToArray());
			}
		}

		private static ItemStack[] Decode(string payload)
		{
			if (string.IsNullOrEmpty(payload))
			{
				return null;
			}

			try
			{
				byte[] bytes = Convert.FromBase64String(payload);
				using (MemoryStream stream = new MemoryStream(bytes))
				using (PooledBinaryReader reader = new PooledBinaryReader())
				{
					reader.SetBaseStream(stream);
					return GameUtils.ReadItemStack(reader) ?? new ItemStack[0];
				}
			}
			catch (Exception ex)
			{
				Log.Error("SortingCart snap decode failed", ex);
				return null;
			}
		}

		private sealed class Incoming
		{
			public int Token;
			public string[] Chunks;
			public int Got;
		}
	}
}
