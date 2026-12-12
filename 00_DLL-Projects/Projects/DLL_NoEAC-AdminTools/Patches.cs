using HarmonyLib;
using Platform;

// Lets an admin in debug mode count as the owner of any lock, so they can open and manage it.
[HarmonyPatch(typeof(TEFeatureLockable), nameof(TEFeatureLockable.IsOwner))]
public static class Patch_LockOwner
{
	public static void Postfix(PlatformUserIdentifierAbs _userIdentifier, ref bool __result)
	{
		if (!__result && AdminDebug.Bypass(_userIdentifier))
		{
			__result = true;
		}
	}
}

// Syncs debug mode to the server when an admin toggles it, so the lock bypass matches what they see.
[HarmonyPatch(typeof(GamePrefs), nameof(GamePrefs.Set), typeof(EnumGamePrefs), typeof(bool))]
public static class Patch_DebugMenuSync
{
	public static void Postfix(EnumGamePrefs _eProperty, bool _value)
	{
		if (_eProperty != EnumGamePrefs.DebugMenuEnabled)
		{
			return;
		}

		if (GameManager.IsDedicatedServer)
		{
			return;
		}

		ConnectionManager manager = SingletonMonoBehaviour<ConnectionManager>.Instance;
		if (manager == null || manager.IsServer)
		{
			return;
		}

		EntityPlayerLocal local = GameManager.Instance?.World?.GetPrimaryPlayer();
		if (local == null || !local.IsAdmin)
		{
			return;
		}

		manager.SendToServer(NetPackageManager.GetPackage<NetPackageAdminDebugMode>().Setup(_value));
	}
}

// Clears a player's debug mode when they disconnect, so the bypass never sticks around.
[HarmonyPatch(typeof(ConnectionManager), nameof(ConnectionManager.DisconnectClient))]
public static class Patch_ClearDebugOnDisconnect
{
	public static void Prefix(ClientInfo _cInfo)
	{
		if (_cInfo != null)
		{
			AdminDebug.SetRemote(_cInfo.InternalId, false);
		}
	}
}
