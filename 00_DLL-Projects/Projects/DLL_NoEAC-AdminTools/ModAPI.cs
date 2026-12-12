using System.Collections.Generic;
using HarmonyLib;
using Platform;

// Admin Tools: lets an admin in debug mode open and change player locks on storage and doors.
public class AdminToolsInit : IModApi
{
	public void InitMod(Mod _modInstance)
	{
		new Harmony("agf.admintools").PatchAll();
		Log.Out("[AdminTools] Loaded. Debug mode lets an admin open and change player locks on storage and doors.");
	}
}

public static class AdminDebug
{
	private static readonly HashSet<string> RemoteDebugUserIds = new HashSet<string>();

	public static bool Bypass(PlatformUserIdentifierAbs userId)
	{
		if (userId == null)
		{
			return false;
		}

		if (GamePrefs.GetBool(EnumGamePrefs.DebugMenuEnabled) && LocalAdminMatches(userId))
		{
			return true;
		}

		string key = userId.CombinedString;
		return !string.IsNullOrEmpty(key) && RemoteDebugUserIds.Contains(key);
	}

	public static void SetRemote(PlatformUserIdentifierAbs userId, bool enabled)
	{
		if (userId == null)
		{
			return;
		}

		string key = userId.CombinedString;
		if (string.IsNullOrEmpty(key))
		{
			return;
		}

		if (enabled)
		{
			RemoteDebugUserIds.Add(key);
		}
		else
		{
			RemoteDebugUserIds.Remove(key);
		}
	}

	public static bool IsAdminClient(ClientInfo clientInfo)
	{
		if (clientInfo == null)
		{
			return false;
		}

		try
		{
			int level = GameManager.Instance?.adminTools?.Users?.GetUserPermissionLevel(clientInfo) ?? 1000;
			return level == 0;
		}
		catch
		{
			return false;
		}
	}

	private static bool LocalAdminMatches(PlatformUserIdentifierAbs userId)
	{
		EntityPlayerLocal local = GameManager.Instance?.World?.GetPrimaryPlayer();
		if (local == null || !local.IsAdmin)
		{
			return false;
		}

		PlatformUserIdentifierAbs localId = PlatformManager.InternalLocalUserIdentifier;
		return localId != null && localId.Equals(userId);
	}
}
