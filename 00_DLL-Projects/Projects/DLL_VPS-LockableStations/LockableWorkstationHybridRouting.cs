using System;
using System.Collections.Generic;

// Tracks which players have the Lockable Stations client parts, so the server sends the right messages.
namespace LockableWorkstations
{
	internal static class LockableWorkstationHybridRouting
	{
		private static readonly HashSet<string> ModClientUsers = new HashSet<string>(StringComparer.Ordinal);
		private static readonly Dictionary<int, string> ModClientByEntityId = new Dictionary<int, string>();
		private static readonly HashSet<int> EnhancedUiByEntityId = new HashSet<int>();

		public static void MarkClientCapability(int entityId, string userCombined)
		{
			if (entityId < 0)
			{
				return;
			}

			ModClientByEntityId[entityId] = userCombined ?? string.Empty;
			if (!string.IsNullOrEmpty(userCombined))
			{
				ModClientUsers.Add(userCombined);
			}
		}

		public static void MarkEnhancedUi(int entityId)
		{
			if (entityId >= 0)
			{
				EnhancedUiByEntityId.Add(entityId);
			}
		}

		public static bool HasEnhancedUi(int entityId)
		{
			if (entityId >= 0 && EnhancedUiByEntityId.Contains(entityId))
			{
				return true;
			}

			EntityPlayerLocal local = GameManager.Instance?.World?.GetPrimaryPlayer();
			return local != null
				&& local.entityId == entityId
				&& LockableWorkstationHelpers.IsEnhancedAgfLoaded();
		}

		public static void ForgetClientByEntityId(int entityId)
		{
			if (entityId >= 0)
			{
				ModClientByEntityId.Remove(entityId);
				EnhancedUiByEntityId.Remove(entityId);
			}
		}

		public static bool HasClientCapability(ClientInfo clientInfo)
		{
			if (clientInfo == null)
			{
				return false;
			}

			if (clientInfo.entityId >= 0 && ModClientByEntityId.TryGetValue(clientInfo.entityId, out string byEntity) && !string.IsNullOrEmpty(byEntity))
			{
				return true;
			}

			string userCombined = clientInfo.InternalId?.CombinedString;
			return !string.IsNullOrEmpty(userCombined) && ModClientUsers.Contains(userCombined);
		}

		public static bool HasClientCapabilityEntityId(int entityId)
		{
			if (entityId < 0)
			{
				return false;
			}

			ConnectionManager manager = SingletonMonoBehaviour<ConnectionManager>.Instance;
			ClientInfo clientInfo = manager?.Clients?.ForEntityId(entityId);
			return HasClientCapability(clientInfo);
		}
	}
}
