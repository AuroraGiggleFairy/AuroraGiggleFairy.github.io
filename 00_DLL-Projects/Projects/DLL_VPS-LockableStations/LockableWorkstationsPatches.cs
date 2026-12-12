using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;
using Audio;
using HarmonyLib;
using Platform;
using UnityEngine;

// Lockable Stations: lets players lock workstations, collectors, power sources and turrets.
namespace LockableWorkstations
{
	internal sealed class LockState
	{
		public bool IsLocked;
		public PlatformUserIdentifierAbs OwnerId;
		public List<PlatformUserIdentifierAbs> AllowedUserIds = new List<PlatformUserIdentifierAbs>();
		public string PasswordHash = string.Empty;
	}

	internal sealed class TileEntityLockAdapter : ILockable
	{
		private readonly TileEntity _tileEntity;
		private readonly LockState _state;

		public TileEntityLockAdapter(TileEntity tileEntity, LockState state)
		{
			_tileEntity = tileEntity;
			_state = state;
		}

		public bool IsLocked()
		{
			return _state.IsLocked;
		}

		public void SetLocked(bool _isLocked)
		{
			_state.IsLocked = _isLocked;
			LockableWorkstationHelpers.NotifyStateChanged(_tileEntity, _state);
		}

		public PlatformUserIdentifierAbs GetOwner()
		{
			return _state.OwnerId;
		}

		public void SetOwner(PlatformUserIdentifierAbs _userIdentifier)
		{
			_state.OwnerId = _userIdentifier;
			LockableWorkstationHelpers.NotifyStateChanged(_tileEntity, _state);
		}

		public bool IsUserAllowed(PlatformUserIdentifierAbs _userIdentifier)
		{
			if (_userIdentifier == null)
			{
				return false;
			}

			if ((_state.OwnerId != null && _state.OwnerId.Equals(_userIdentifier)) || _state.AllowedUserIds.Contains(_userIdentifier))
			{
				return true;
			}

			return false;
		}

		public List<PlatformUserIdentifierAbs> GetUsers()
		{
			return _state.AllowedUserIds;
		}

		public bool LocalPlayerIsOwner()
		{
			return IsOwner(PlatformManager.InternalLocalUserIdentifier);
		}

		public bool IsOwner(PlatformUserIdentifierAbs _userIdentifier)
		{
			return _userIdentifier != null && _state.OwnerId != null && _state.OwnerId.Equals(_userIdentifier);
		}

		public bool HasPassword()
		{
			return !string.IsNullOrEmpty(_state.PasswordHash);
		}

		public bool CheckPassword(string _password, PlatformUserIdentifierAbs _userIdentifier, out bool changed)
		{
			changed = false;
			string hashed = GetHashForPassword(_password);

			if (!LockableWorkstationHelpers.IsServer())
			{
				if (IsOwner(_userIdentifier))
				{
					if (!string.Equals(_state.PasswordHash, hashed, StringComparison.Ordinal))
					{
						changed = true;
						_state.PasswordHash = hashed;
						_state.AllowedUserIds.Clear();
					}

					LockableWorkstationHelpers.SendKeypadServerRequest(_tileEntity, "lw-setcode", hashed);
					return true;
				}

				LockableWorkstationHelpers.SendKeypadServerRequest(_tileEntity, "lw-allow", hashed);

				if (string.Equals(_state.PasswordHash, hashed, StringComparison.Ordinal))
				{
					if (_userIdentifier != null && !_state.AllowedUserIds.Contains(_userIdentifier))
					{
						_state.AllowedUserIds.Add(_userIdentifier);
					}
					return true;
				}

				// Server is authoritative for password checks in multiplayer.
				// Avoid false local rejection from stale client cache.
				return true;
			}

			if (IsOwner(_userIdentifier))
			{
				if (!string.Equals(_state.PasswordHash, hashed, StringComparison.Ordinal))
				{
					changed = true;
					_state.PasswordHash = hashed;
					_state.AllowedUserIds.Clear();
					LockableWorkstationHelpers.NotifyStateChanged(_tileEntity, _state);
				}

				return true;
			}

			if (string.Equals(_state.PasswordHash, hashed, StringComparison.Ordinal))
			{
				if (_userIdentifier != null && !_state.AllowedUserIds.Contains(_userIdentifier))
				{
					_state.AllowedUserIds.Add(_userIdentifier);
					LockableWorkstationHelpers.NotifyStateChanged(_tileEntity, _state);
				}

				return true;
			}

			return false;
		}

		public string GetPassword()
		{
			return _state.PasswordHash;
		}

		public string GetPasswordHash()
		{
			return _state.PasswordHash;
		}

		public string GetHashForPassword(string _password)
		{
			return Utils.HashString(_password ?? string.Empty);
		}

		public bool SetPasswordHash(string _passwordHash, PlatformUserIdentifierAbs _userIdentifier)
		{
			if (!IsOwner(_userIdentifier) && _state.OwnerId != null)
			{
				return false;
			}

			if (_state.OwnerId == null && _userIdentifier != null)
			{
				_state.OwnerId = _userIdentifier;
			}

			ApplyServerPasswordHash(_passwordHash);
			return true;
		}

		public bool CheckPasswordHash(string _password, PlatformUserIdentifierAbs _userIdentifier)
		{
			return CheckPassword(_password, _userIdentifier, out _);
		}

		public void ApplyServerPasswordHash(string passwordHash)
		{
			string normalized = passwordHash ?? string.Empty;
			if (string.Equals(_state.PasswordHash, normalized, StringComparison.Ordinal) && _state.AllowedUserIds.Count == 0)
			{
				return;
			}

			_state.PasswordHash = normalized;
			_state.AllowedUserIds.Clear();
			LockableWorkstationHelpers.NotifyStateChanged(_tileEntity, _state);
		}

		public void AddAllowedUserServer(PlatformUserIdentifierAbs userIdentifier)
		{
			if (userIdentifier == null || _state.AllowedUserIds.Contains(userIdentifier))
			{
				return;
			}

			_state.AllowedUserIds.Add(userIdentifier);
			LockableWorkstationHelpers.NotifyStateChanged(_tileEntity, _state);
		}
	}

	internal static class LockableWorkstationHelpers
	{
		private const int SaveFormatVersion = 1;
		private const string SaveFileName = "lockableWorkstations.dat";
		private static readonly TimeSpan AutosaveInterval = TimeSpan.FromSeconds(5.0);
		private static readonly Dictionary<string, LockState> RuntimeStateByPosition = new Dictionary<string, LockState>();
		private static bool _enhancedAgfLoaded;
		private static bool _serverPersistenceLoaded;
		private static bool _serverPersistenceDirty;
		private static bool _enhancedAgfKnown;
		private static int _saveDeferDepth;
		private static DateTime _nextAutosaveUtc = DateTime.MinValue;
		public static bool DefaultLockedOnPlace = true;

		public static void LoadSettings(string modPath)
		{
			if (string.IsNullOrEmpty(modPath))
				return;

			string path = Path.Combine(modPath, "Config", "LockableStationsSettings.xml");
			if (!File.Exists(path))
				return;

			try
			{
				var doc = new XmlDocument();
				doc.Load(path);
				XmlNode valueNode = doc.SelectSingleNode("//property[@name='DefaultLockedOnPlace']/@value");
				if (valueNode != null && bool.TryParse(valueNode.Value, out bool parsed))
					DefaultLockedOnPlace = parsed;
			}
			catch (Exception ex)
			{
				Console.WriteLine("LockableStations: failed to load settings: " + ex.Message);
			}
		}

		public static bool TryDenyLockedUse(string commandName, WorldBase world, int clrIdx, Vector3i blockPos, EntityPlayerLocal player, ref bool result)
		{
			if (string.Equals(commandName, "lock", StringComparison.Ordinal) ||
				string.Equals(commandName, "unlock", StringComparison.Ordinal) ||
				string.Equals(commandName, "keypad", StringComparison.Ordinal))
			{
				return false;
			}

			if (!TryGetAdapter(world, clrIdx, blockPos, out _, out TileEntityLockAdapter adapter, createIfMissing: false))
				return false;

			PlatformUserIdentifierAbs user = ResolveUserIdentifier(world, player != null ? player.entityId : -1);
			if (!IsAccessDenied(world, adapter, user))
				return false;

			Manager.BroadcastPlayByLocalPlayer(blockPos.ToVector3() + Vector3.one * 0.5f, "Misc/locked");
			result = false;
			return true;
		}

		public static bool TryGetAdapter(WorldBase world, int clrIdx, Vector3i blockPos, out TileEntity tileEntity, out TileEntityLockAdapter adapter, bool createIfMissing = false)
		{
			adapter = null;
			tileEntity = null;
			EnsureServerPersistenceLoaded();

			if (world == null)
			{
				return false;
			}

			blockPos = ResolveParentIfChild(world, clrIdx, blockPos);
			tileEntity = world.GetTileEntity(blockPos);
			if (tileEntity == null)
			{
				return false;
			}

			if (!IsSupportedTileEntity(tileEntity))
			{
				return false;
			}

			string positionKey = ResolvePositionKey(tileEntity, blockPos);
			LockState state = createIfMissing
				? GetOrCreateState(tileEntity, positionKey, blockPos)
				: TryGetExistingState(tileEntity, positionKey, blockPos);
			if (state == null)
			{
				adapter = null;
				return false;
			}

			adapter = new TileEntityLockAdapter(tileEntity, state);
			return true;
		}

		public static bool TryGetAdapter(WorldBase world, TileEntity tileEntity, out TileEntityLockAdapter adapter, bool createIfMissing = false)
		{
			adapter = null;
			if (world == null || tileEntity == null || !IsSupportedTileEntity(tileEntity))
			{
				return false;
			}

			return TryGetAdapter(world, 0, tileEntity.ToWorldPos(), out _, out adapter, createIfMissing);
		}

		public static string FormatUiReply(WorldBase world, Vector3i blockPos, int senderEntityId, PlatformUserIdentifierAbs senderUserId)
		{
			Vector3i pos = ResolveParentIfChild(world, 0, blockPos);
			if (!TryGetAdapter(world, 0, pos, out _, out TileEntityLockAdapter adapter, createIfMissing: false))
				return "AGF-LS-UI " + pos.x + "," + pos.y + "," + pos.z + " 0";

			bool isAdmin = IsAdminEntityId(senderEntityId);
			bool locked = adapter.IsLocked();
			bool denied = IsAccessDenied(world, adapter, senderUserId);
			bool canLock = CanChangeLock(world, adapter, senderUserId, isAdmin, lockNow: true);
			bool canUnlock = CanChangeLock(world, adapter, senderUserId, isAdmin, lockNow: false);
			string owner = adapter.GetOwner()?.CombinedString ?? "";
			return "AGF-LS-UI " + pos.x + "," + pos.y + "," + pos.z
				+ " 1 " + (locked ? "1" : "0") + " " + (denied ? "1" : "0")
				+ " " + (canLock ? "1" : "0") + " " + (canUnlock ? "1" : "0")
				+ " " + (adapter.HasPassword() ? "1" : "0")
				+ " " + owner;
		}

		public static bool TryGetPromptLock(WorldBase world, Vector3i blockPos, out bool isLocked, out PlatformUserIdentifierAbs owner, out bool accessDenied)
		{
			isLocked = false;
			owner = null;
			accessDenied = false;
			if (world == null)
				return false;

			EnsureServerPersistenceLoaded();
			blockPos = ResolveParentIfChild(world, 0, blockPos);
			TileEntity tileEntity = world.GetTileEntity(blockPos);
			if (tileEntity == null || !IsSupportedTileEntity(tileEntity))
				return false;

			string positionKey = ResolvePositionKey(tileEntity, blockPos);
			LockState state = TryGetExistingState(tileEntity, positionKey, blockPos);
			if (state == null)
				return false;

			owner = state.OwnerId ?? GetNativeOwner(tileEntity);
			isLocked = state.IsLocked;
			if (!isLocked)
				return true;

			PlatformUserIdentifierAbs user = PlatformManager.InternalLocalUserIdentifier;
			bool allowed = user != null &&
				((owner != null && owner.Equals(user)) ||
				 (state.AllowedUserIds != null && state.AllowedUserIds.Contains(user)));
			accessDenied = !allowed;
			return true;
		}

		public static void NotifyStateChanged(TileEntity tileEntity, LockState state)
		{
			if (tileEntity == null || state == null || !IsServerContext())
			{
				return;
			}

			string positionKey = ResolvePositionKey(tileEntity, null);
			if (string.IsNullOrEmpty(positionKey))
			{
				return;
			}

			RuntimeStateByPosition[positionKey] = CloneState(state);
			MarkPersistenceDirty();
			if (_saveDeferDepth == 0)
			{
				TrySaveServerStateImmediate();
			}
			BroadcastState(tileEntity, state);
		}

		public static void BeginDeferredSave()
		{
			_saveDeferDepth++;
		}

		public static void EndDeferredSave()
		{
			if (_saveDeferDepth > 0)
			{
				_saveDeferDepth--;
			}

			if (_saveDeferDepth == 0 && _serverPersistenceDirty)
			{
				TrySaveServerStateImmediate();
			}
		}

		public static void ApplySyncedState(int clrIdx, Vector3i blockPos, bool isLocked, string ownerCombined, string passwordHash, List<string> allowedUsersCombined)
		{
			_ = clrIdx;
			EnsureServerPersistenceLoaded();
			string key = BuildPositionKey(blockPos);
			LockState state = new LockState
			{
				IsLocked = isLocked,
				OwnerId = ParseUser(ownerCombined),
				PasswordHash = passwordHash ?? string.Empty,
				AllowedUserIds = new List<PlatformUserIdentifierAbs>()
			};

			if (allowedUsersCombined != null)
			{
				for (int i = 0; i < allowedUsersCombined.Count; i++)
				{
					PlatformUserIdentifierAbs parsed = ParseUser(allowedUsersCombined[i]);
					if (parsed != null)
					{
						state.AllowedUserIds.Add(parsed);
					}
				}
			}

			RuntimeStateByPosition[key] = state;
			if (IsServerContext())
			{
				MarkPersistenceDirty();
			}
		}

		public static bool IsAccessDenied(TileEntityLockAdapter adapter)
		{
			return IsAccessDenied(null, adapter, PlatformManager.InternalLocalUserIdentifier);
		}

		public static bool IsAccessDenied(TileEntityLockAdapter adapter, PlatformUserIdentifierAbs userId)
		{
			return IsAccessDenied(null, adapter, userId);
		}

		public static bool IsAccessDenied(WorldBase world, TileEntityLockAdapter adapter, PlatformUserIdentifierAbs userId)
		{
			_ = world;
			if (adapter == null)
			{
				return false;
			}

			if (!adapter.IsLocked())
			{
				return false;
			}

			return !adapter.IsUserAllowed(userId);
		}

		public static bool IsOwnerOrAcl(WorldBase world, TileEntityLockAdapter adapter, PlatformUserIdentifierAbs requestUser)
		{
			if (adapter == null)
			{
				return false;
			}

			if (adapter.IsOwner(requestUser))
			{
				return true;
			}

			return IsAllyOfOwner(world, adapter, requestUser);
		}

		public static bool IsAllyOfOwner(WorldBase world, TileEntityLockAdapter adapter, PlatformUserIdentifierAbs requestUser)
		{
			if (adapter == null || requestUser == null || world == null)
			{
				return false;
			}

			PlatformUserIdentifierAbs owner = adapter.GetOwner();
			if (owner == null)
			{
				return false;
			}

			PersistentPlayerData ownerData = world.GetGameManager()?.GetPersistentPlayerList()?.GetPlayerData(owner);
			return ownerData != null && ownerData.IsAlly(requestUser);
		}

		public static bool CanChangeLock(WorldBase world, TileEntityLockAdapter adapter, PlatformUserIdentifierAbs requestUser, bool isAdmin, bool lockNow)
		{
			if (adapter == null)
			{
				return false;
			}

			if (isAdmin)
			{
				return true;
			}

			if (adapter.IsOwner(requestUser))
			{
				return true;
			}

			if (adapter.GetOwner() == null)
			{
				return lockNow;
			}

			return lockNow && IsAllyOfOwner(world, adapter, requestUser);
		}

		public static bool IsAdminEntityId(int entityId)
		{
			if (entityId < 0)
			{
				return true;
			}

			World world = GameManager.Instance?.World;
			if (world?.GetEntity(entityId) is EntityPlayer player && player.IsAdmin)
			{
				return true;
			}

			ConnectionManager manager = SingletonMonoBehaviour<ConnectionManager>.Instance;
			ClientInfo clientInfo = manager?.Clients?.ForEntityId(entityId);
			return IsAdminClientInfo(clientInfo);
		}

		public static bool IsAdminUser(WorldBase world, PlatformUserIdentifierAbs userId)
		{
			if (userId == null)
			{
				return false;
			}

			PlatformUserIdentifierAbs localId = PlatformManager.InternalLocalUserIdentifier;
			if (localId != null && localId.Equals(userId))
			{
				EntityPlayerLocal local = GameManager.Instance?.World?.GetPrimaryPlayer();
				if (local != null && local.IsAdmin)
				{
					return true;
				}

				if (IsServer() && (local == null || local.IsAdmin))
				{
					return true;
				}
			}

			World liveWorld = world as World ?? GameManager.Instance?.World;
			ConnectionManager manager = SingletonMonoBehaviour<ConnectionManager>.Instance;
			if (liveWorld?.Players?.list != null)
			{
				for (int i = 0; i < liveWorld.Players.list.Count; i++)
				{
					EntityPlayer player = liveWorld.Players.list[i];
					if (player == null || !player.IsAdmin)
					{
						continue;
					}

					ClientInfo byEntity = manager?.Clients?.ForEntityId(player.entityId);
					if (byEntity?.InternalId != null && byEntity.InternalId.Equals(userId))
					{
						return true;
					}
				}
			}

			if (manager?.Clients == null)
			{
				return false;
			}

			foreach (ClientInfo clientInfo in manager.Clients.List)
			{
				if (clientInfo?.InternalId != null && clientInfo.InternalId.Equals(userId) && IsAdminClientInfo(clientInfo))
				{
					return true;
				}
			}

			return false;
		}

		public static bool IsAdminClientInfo(ClientInfo clientInfo)
		{
			if (clientInfo == null)
			{
				return false;
			}

			try
			{
				int level = GameManager.Instance?.adminTools?.Users?.GetUserPermissionLevel(clientInfo) ?? 1000;
				if (level == 0)
				{
					return true;
				}
			}
			catch
			{
			}

			return false;
		}

		public static bool IsEnhancedAgfLoaded()
		{
			if (_enhancedAgfKnown)
			{
				return _enhancedAgfLoaded;
			}

			try
			{
				List<Mod> mods = ModManager.GetLoadedMods();
				if (mods == null)
				{
					return false;
				}

				_enhancedAgfKnown = true;
				for (int i = 0; i < mods.Count; i++)
				{
					string name = mods[i]?.Name;
					if (string.Equals(name, "AGF-EnhancedAGF", StringComparison.OrdinalIgnoreCase))
					{
						_enhancedAgfLoaded = true;
						return true;
					}
				}
			}
			catch
			{
			}

			return false;
		}

		public static bool IsServer()
		{
			return SingletonMonoBehaviour<ConnectionManager>.Instance != null && SingletonMonoBehaviour<ConnectionManager>.Instance.IsServer;
		}

		public static void SendKeypadServerRequest(TileEntity tileEntity, string action, string payload)
		{
			if (tileEntity == null || IsServer())
			{
				return;
			}

			EntityPlayerLocal localPlayer = GameManager.Instance?.World?.GetPrimaryPlayer();
			if (localPlayer == null)
			{
				return;
			}

			ConnectionManager manager = SingletonMonoBehaviour<ConnectionManager>.Instance;
			manager?.SendToServer(NetPackageManager.GetPackage<NetPackageLockableWorkstationCommand>()
				.Setup(tileEntity.ToWorldPos(), localPlayer.entityId, action, payload ?? string.Empty));
		}

		public static PlatformUserIdentifierAbs ResolveUserIdentifier(EntityAlive entity)
		{
			_ = entity;
			return PlatformManager.InternalLocalUserIdentifier;
		}

		public static PlatformUserIdentifierAbs ResolveUserIdentifier(WorldBase world, int entityId)
		{
			ConnectionManager manager = SingletonMonoBehaviour<ConnectionManager>.Instance;
			if (manager != null && manager.IsServer)
			{
				ClientInfo clientInfo = manager.Clients?.ForEntityId(entityId);
				if (clientInfo != null && clientInfo.InternalId != null)
				{
					return clientInfo.InternalId;
				}

				EntityPlayerLocal local = GameManager.Instance?.World?.GetPrimaryPlayer();
				if (local != null && local.entityId == entityId)
				{
					return PlatformManager.InternalLocalUserIdentifier;
				}

				return null;
			}

			_ = world;
			return PlatformManager.InternalLocalUserIdentifier;
		}

		public static string BuildStorageStyleActivationText(WorldBase world, BlockValue blockValue, int clrIdx, Vector3i blockPos, EntityAlive focusingEntity)
		{
			if (!(focusingEntity is EntityPlayerLocal localPlayer))
			{
				return string.Empty;
			}

			if (!TryGetAdapter(world, clrIdx, blockPos, out _, out TileEntityLockAdapter adapter))
			{
				return string.Empty;
			}

			PlayerActionsLocal playerInput = localPlayer.playerInput;
			string hotkey = playerInput.Activate.GetBindingXuiMarkupString() + playerInput.PermanentActions.Activate.GetBindingXuiMarkupString();
			string blockName = blockValue.Block.GetLocalizedBlockName();
			PlatformUserIdentifierAbs requestUser = ResolveUserIdentifier(focusingEntity);

			if (!adapter.IsLocked())
			{
				return string.Format(Localization.Get("tooltipUnlocked"), hotkey, blockName) + " " + Localization.Get("xuiAccessibleAGF");
			}

			if (IsAccessDenied(adapter, requestUser))
			{
				return string.Format(Localization.Get("tooltipJammed"), hotkey, blockName) + " " + Localization.Get("xuiDeniedAGF");
			}

			return string.Format(Localization.Get("tooltipLocked"), hotkey, blockName) + " " + Localization.Get("xuiSecuredAGF");
		}

		public static BlockActivationCommand[] BuildCommands(WorldBase world, TileEntityLockAdapter adapter, BlockActivationCommand[] existingCommands)
		{
			if (adapter == null || IsEnhancedAgfLoaded())
			{
				return existingCommands;
			}

			PlatformUserIdentifierAbs localUser = PlatformManager.InternalLocalUserIdentifier;
			bool owner = adapter.LocalPlayerIsOwner();
			bool keypadEnabled = adapter.IsLocked() || owner;

			BlockActivationCommand lockCommand;
			if (adapter.IsLocked())
			{
				lockCommand = new BlockActivationCommand("unlock", "unlock", _enabled: true);
			}
			else
			{
				lockCommand = new BlockActivationCommand("lock", "lock", _enabled: true);
			}

			BlockActivationCommand keypadCommand = new BlockActivationCommand("keypad", "keypad", keypadEnabled);

			int existingCount = existingCommands?.Length ?? 0;
			BlockActivationCommand[] commands = new BlockActivationCommand[existingCount + 2];
			if (existingCount > 0)
			{
				Array.Copy(existingCommands, commands, existingCount);
			}

			commands[existingCount] = lockCommand;
			commands[existingCount + 1] = keypadCommand;
			return commands;
		}

		public static bool HandleActivationCommand(string commandName, WorldBase world, ref Vector3i blockPos, ref BlockValue blockValue, EntityPlayerLocal player, ref bool result)
		{
			RewriteToParent(world, ref blockPos, ref blockValue);
			if (HandleLockCommand(commandName, world, 0, blockPos, player))
			{
				result = true;
				return false;
			}

			if (TryDenyLockedUse(commandName, world, 0, blockPos, player, ref result))
			{
				return false;
			}

			return true;
		}

		public static bool HandleLockCommand(string commandName, WorldBase world, int clrIdx, Vector3i blockPos, EntityPlayerLocal player)
		{
			bool create = string.Equals(commandName, "lock", StringComparison.Ordinal);
			if (!TryGetAdapter(world, clrIdx, blockPos, out TileEntity tileEntity, out TileEntityLockAdapter adapter, createIfMissing: create))
			{
				return false;
			}

			if (!string.Equals(commandName, "lock", StringComparison.Ordinal) &&
				!string.Equals(commandName, "unlock", StringComparison.Ordinal) &&
				!string.Equals(commandName, "keypad", StringComparison.Ordinal))
			{
				return false;
			}

			if (string.Equals(commandName, "keypad", StringComparison.Ordinal))
			{
				LocalPlayerUI playerUi = LocalPlayerUI.GetUIForPlayer(player);
				if (playerUi != null)
				{
					XUiC_KeypadWindow.Open(playerUi, adapter);
				}

				return true;
			}

			if (!IsServerContext())
			{
				string customAction = string.Equals(commandName, "lock", StringComparison.Ordinal) ? "lock" : "unlock";
				Vector3i targetPos = tileEntity?.ToWorldPos() ?? blockPos;
				int targetEntityId = player != null ? player.entityId : -1;
				SingletonMonoBehaviour<ConnectionManager>.Instance?.SendToServer(
					NetPackageManager.GetPackage<NetPackageLockableWorkstationCommand>()
						.Setup(targetPos, targetEntityId, customAction, string.Empty));
				return true;
			}

			PlatformUserIdentifierAbs requestUser = IsServerContext()
				? ResolveUserIdentifier(world, player != null ? player.entityId : -1)
				: ResolveUserIdentifier(player);
			bool isAdmin = IsServerContext() && player != null && IsAdminEntityId(player.entityId);
			bool lockNow = string.Equals(commandName, "lock", StringComparison.Ordinal);
			if (!CanChangeLock(world, adapter, requestUser, isAdmin, lockNow))
			{
				Manager.BroadcastPlayByLocalPlayer(blockPos.ToVector3() + Vector3.one * 0.5f, "Misc/locked");
				return true;
			}

			if (adapter.GetOwner() == null)
			{
				adapter.SetOwner(requestUser);
			}

			if (string.Equals(commandName, "lock", StringComparison.Ordinal))
			{
				adapter.SetLocked(_isLocked: true);
				Manager.BroadcastPlayByLocalPlayer(blockPos.ToVector3() + Vector3.one * 0.5f, "Misc/locking");
				GameManager.ShowTooltip(player, "containerLocked");
			}
			else
			{
				adapter.SetLocked(_isLocked: false);
				Manager.BroadcastPlayByLocalPlayer(blockPos.ToVector3() + Vector3.one * 0.5f, "Misc/unlocking");
				GameManager.ShowTooltip(player, "containerUnlocked");
			}

			return true;
		}

		public static PlatformUserIdentifierAbs GetNativeOwner(TileEntity tileEntity)
		{
			if (tileEntity is TileEntityPoweredRangedTrap trap)
				return trap.GetOwner();
			if (tileEntity is TileEntityPowerSource power)
				return power.GetOwner();
			return null;
		}

		public static Vector3i ResolveParentIfChild(WorldBase world, int clrIdx, Vector3i blockPos)
		{
			_ = clrIdx;
			if (world == null)
			{
				return blockPos;
			}

			BlockValue block = world.GetBlock(blockPos);
			if (!block.ischild || block.Block?.multiBlockPos == null)
			{
				return blockPos;
			}

			return block.Block.multiBlockPos.GetParentPos(blockPos, block);
		}

		public static void RewriteToParent(WorldBase world, ref Vector3i blockPos, ref BlockValue blockValue)
		{
			Vector3i parent = ResolveParentIfChild(world, 0, blockPos);
			if (parent.Equals(blockPos))
			{
				return;
			}

			blockPos = parent;
			if (world != null)
			{
				blockValue = world.GetBlock(parent);
			}
		}

		public static void EnsureOwnerOnPlace(WorldBase world, int clrIdx, Vector3i blockPos, EntityAlive placingEntity)
		{
			if (!IsServer() || !(placingEntity is EntityPlayer) || !TryGetAdapter(world, clrIdx, blockPos, out _, out TileEntityLockAdapter adapter, createIfMissing: true))
			{
				return;
			}

			if (adapter.GetOwner() == null)
			{
				adapter.SetOwner(ResolveUserIdentifier(world, placingEntity.entityId));
				if (DefaultLockedOnPlace && !adapter.IsLocked())
				{
					adapter.SetLocked(_isLocked: true);
				}
			}
		}

		public static void EnsureStateForAddedBlock(WorldBase world, int clrIdx, Vector3i blockPos, PlatformUserIdentifierAbs addedByPlayer)
		{
			if (!IsServer() || addedByPlayer == null || !TryGetAdapter(world, clrIdx, blockPos, out _, out TileEntityLockAdapter adapter, createIfMissing: true))
			{
				return;
			}

			if (addedByPlayer != null && adapter.GetOwner() == null)
			{
				adapter.SetOwner(addedByPlayer);
				if (DefaultLockedOnPlace && !adapter.IsLocked())
				{
					adapter.SetLocked(_isLocked: true);
				}
				MarkPersistenceDirty();
			}
		}

		public static void RemoveStateIfParent(WorldBase world, Vector3i blockPos)
		{
			Vector3i parent = ResolveParentIfChild(world, 0, blockPos);
			if (!parent.Equals(blockPos))
			{
				return;
			}

			RemoveState(world?.GetTileEntity(parent));
		}

		public static void RemoveState(TileEntity tileEntity)
		{
			if (tileEntity == null)
			{
				return;
			}

			string positionKey = ResolvePositionKey(tileEntity, null);
			if (string.IsNullOrEmpty(positionKey))
			{
				return;
			}

			RuntimeStateByPosition.Remove(positionKey);
			MarkPersistenceDirty();
			TrySaveServerStateImmediate();
		}

		public static void CopyState(TileEntity fromTileEntity, TileEntity toTileEntity)
		{
			if (fromTileEntity == null || toTileEntity == null)
			{
				return;
			}

			string fromPositionKey = ResolvePositionKey(fromTileEntity, null);
			if (string.IsNullOrEmpty(fromPositionKey) || !RuntimeStateByPosition.TryGetValue(fromPositionKey, out LockState sourceState))
			{
				return;
			}

			LockState clonedState = CloneState(sourceState);
			string toPositionKey = ResolvePositionKey(toTileEntity, null);
			if (string.IsNullOrEmpty(toPositionKey))
			{
				return;
			}

			RuntimeStateByPosition[toPositionKey] = CloneState(clonedState);
			MarkPersistenceDirty();
			TrySaveServerStateImmediate();
		}

		private static LockState TryGetExistingState(TileEntity tileEntity, string positionKey, Vector3i? legacyPos = null)
		{
			if (string.IsNullOrEmpty(positionKey) && tileEntity != null)
			{
				positionKey = BuildPositionKey(tileEntity.ToWorldPos());
			}

			MigrateLegacyKey(positionKey, legacyPos);

			if (string.IsNullOrEmpty(positionKey) || !RuntimeStateByPosition.TryGetValue(positionKey, out LockState state) || state == null)
			{
				return null;
			}

			if (state.OwnerId == null && tileEntity != null)
			{
				PlatformUserIdentifierAbs nativeOwner = GetNativeOwner(tileEntity);
				if (nativeOwner != null)
					state.OwnerId = nativeOwner;
			}

			return state;
		}

		private static LockState GetOrCreateState(TileEntity tileEntity, string positionKey, Vector3i? legacyPos = null)
		{
			LockState existing = TryGetExistingState(tileEntity, positionKey, legacyPos);
			if (existing != null)
			{
				return existing;
			}

			if (string.IsNullOrEmpty(positionKey))
			{
				positionKey = BuildPositionKey(tileEntity.ToWorldPos());
			}

			LockState state = new LockState
			{
				IsLocked = false
			};

			RuntimeStateByPosition[positionKey] = state;
			MarkPersistenceDirty();

			if (state.OwnerId == null)
			{
				PlatformUserIdentifierAbs nativeOwner = GetNativeOwner(tileEntity);
				if (nativeOwner != null)
					state.OwnerId = nativeOwner;
			}

			return state;
		}

		private static void MigrateLegacyKey(string positionKey, Vector3i? legacyPos)
		{
			if (!legacyPos.HasValue)
			{
				return;
			}

			string legacyKey = BuildPositionKey(legacyPos.Value);
			if (string.IsNullOrEmpty(legacyKey) || string.Equals(legacyKey, positionKey, StringComparison.Ordinal))
			{
				return;
			}

			if (!RuntimeStateByPosition.ContainsKey(positionKey) && RuntimeStateByPosition.TryGetValue(legacyKey, out LockState legacyState) && legacyState != null)
			{
				RuntimeStateByPosition.Remove(legacyKey);
				RuntimeStateByPosition[positionKey] = legacyState;
				MarkPersistenceDirty();
			}
		}

		private static bool IsServerContext()
		{
			return IsServer();
		}

		private static void BroadcastState(TileEntity tileEntity, LockState state)
		{
			ConnectionManager manager = SingletonMonoBehaviour<ConnectionManager>.Instance;
			if (tileEntity == null || state == null || manager == null || manager.Clients == null)
			{
				return;
			}

			List<string> allowed = new List<string>();
			for (int i = 0; i < state.AllowedUserIds.Count; i++)
			{
				PlatformUserIdentifierAbs user = state.AllowedUserIds[i];
				if (user != null)
				{
					allowed.Add(user.CombinedString);
				}
			}

			for (int i = 0; i < manager.Clients.List.Count; i++)
			{
				ClientInfo clientInfo = manager.Clients.List[i];
				if (clientInfo == null || clientInfo.entityId < 0 || !LockableWorkstationHybridRouting.HasClientCapability(clientInfo))
				{
					continue;
				}

				manager.SendPackage(
					NetPackageManager.GetPackage<NetPackageLockableWorkstationState>().Setup(
						0,
						tileEntity.ToWorldPos(),
						state.IsLocked,
						state.OwnerId?.CombinedString ?? string.Empty,
						state.PasswordHash ?? string.Empty,
						allowed),
					_onlyClientsAttachedToAnEntity: false,
					clientInfo.entityId);
			}
		}

		private static bool IsSupportedTileEntity(TileEntity tileEntity)
		{
			return tileEntity is TileEntityWorkstation
				|| tileEntity is TileEntityCollector
				|| tileEntity is TileEntityPowerSource
				|| tileEntity is TileEntityPoweredRangedTrap;
		}

		private static string BuildPositionKey(Vector3i blockPos)
		{
			return blockPos.x + "," + blockPos.y + "," + blockPos.z;
		}

		private static bool TryParsePositionKey(string key, out Vector3i blockPos)
		{
			blockPos = Vector3i.zero;
			if (string.IsNullOrEmpty(key))
			{
				return false;
			}

			string[] parts = key.Split(',');
			if (parts.Length != 3)
			{
				return false;
			}

			if (!int.TryParse(parts[0], out int x) || !int.TryParse(parts[1], out int y) || !int.TryParse(parts[2], out int z))
			{
				return false;
			}

			blockPos = new Vector3i(x, y, z);
			return true;
		}

		private static string ResolvePositionKey(TileEntity tileEntity, Vector3i? fallbackPos)
		{
			if (tileEntity != null)
			{
				return BuildPositionKey(tileEntity.ToWorldPos());
			}

			if (fallbackPos.HasValue)
			{
				return BuildPositionKey(fallbackPos.Value);
			}

			return null;
		}

		public static void InitializeServerPersistence()
		{
			if (!IsServerContext())
			{
				return;
			}

			_serverPersistenceLoaded = false;
			_serverPersistenceDirty = false;
			_nextAutosaveUtc = DateTime.UtcNow + AutosaveInterval;
			EnsureServerPersistenceLoaded();
		}

		public static void FlushServerPersistence()
		{
			if (!IsServerContext())
			{
				return;
			}

			EnsureServerPersistenceLoaded();
			SaveServerState();
		}

		public static void TickServerPersistence()
		{
			if (!IsServerContext())
			{
				return;
			}

			EnsureServerPersistenceLoaded();
			if (!_serverPersistenceDirty)
			{
				return;
			}

			DateTime now = DateTime.UtcNow;
			if (now < _nextAutosaveUtc)
			{
				return;
			}

			SaveServerState();
			_nextAutosaveUtc = now + AutosaveInterval;
		}

		public static void SyncAllStatesToPlayer(WorldBase world, int entityId)
		{
			if (!IsServerContext() || world == null || entityId < 0 || !LockableWorkstationHybridRouting.HasClientCapabilityEntityId(entityId))
			{
				return;
			}

			EnsureServerPersistenceLoaded();

			ConnectionManager manager = SingletonMonoBehaviour<ConnectionManager>.Instance;
			if (manager == null)
			{
				return;
			}

			foreach (KeyValuePair<string, LockState> entry in RuntimeStateByPosition)
			{
				if (entry.Value == null || !TryParsePositionKey(entry.Key, out Vector3i pos))
				{
					continue;
				}

				TileEntity tileEntity = world.GetTileEntity(pos);
				int clrIdx = tileEntity != null ? 0 : -1;

				List<string> allowed = new List<string>();
				for (int i = 0; i < entry.Value.AllowedUserIds.Count; i++)
				{
					PlatformUserIdentifierAbs user = entry.Value.AllowedUserIds[i];
					if (user != null)
					{
						allowed.Add(user.CombinedString);
					}
				}

				manager.SendPackage(
					NetPackageManager.GetPackage<NetPackageLockableWorkstationState>().Setup(
						clrIdx,
						pos,
						entry.Value.IsLocked,
						entry.Value.OwnerId?.CombinedString ?? string.Empty,
						entry.Value.PasswordHash ?? string.Empty,
						allowed),
					_onlyClientsAttachedToAnEntity: false,
					entityId);
			}
		}

		private static void LoadServerState()
		{
			RuntimeStateByPosition.Clear();

			string path = GetPersistencePath();
			if (string.IsNullOrEmpty(path) || !File.Exists(path))
			{
				return;
			}

			try
			{
				using FileStream stream = File.OpenRead(path);
				using BinaryReader reader = new BinaryReader(stream);

				int version = reader.ReadInt32();
				if (version != SaveFormatVersion)
				{
					return;
				}

				int count = reader.ReadInt32();
				for (int i = 0; i < count; i++)
				{
					string positionKey = reader.ReadString();
					LockState state = new LockState
					{
						IsLocked = reader.ReadBoolean(),
						OwnerId = ParseUser(reader.ReadString()),
						PasswordHash = reader.ReadString(),
						AllowedUserIds = new List<PlatformUserIdentifierAbs>()
					};

					int allowedCount = reader.ReadInt32();
					for (int j = 0; j < allowedCount; j++)
					{
						PlatformUserIdentifierAbs parsed = ParseUser(reader.ReadString());
						if (parsed != null)
						{
							state.AllowedUserIds.Add(parsed);
						}
					}

					if (!string.IsNullOrEmpty(positionKey))
					{
						RuntimeStateByPosition[positionKey] = state;
					}
				}
			}
			catch (Exception ex)
			{
				RuntimeStateByPosition.Clear();
				Console.WriteLine("LockableWorkstations: Failed loading persistence file: " + ex.Message);
			}
		}

		private static void TrySaveServerStateImmediate()
		{
			if (!IsServerContext())
			{
				return;
			}

			EnsureServerPersistenceLoaded();
			SaveServerState();
		}

		private static void SaveServerState()
		{
			if (!IsServerContext())
			{
				return;
			}

			string path = GetPersistencePath();
			if (string.IsNullOrEmpty(path))
			{
				_serverPersistenceDirty = true;
				return;
			}

			try
			{
				string directory = Path.GetDirectoryName(path);
				if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
				{
					Directory.CreateDirectory(directory);
				}

				string tempPath = path + ".tmp";
				List<KeyValuePair<string, LockState>> entries = new List<KeyValuePair<string, LockState>>();
				foreach (KeyValuePair<string, LockState> entry in RuntimeStateByPosition)
				{
					if (!string.IsNullOrEmpty(entry.Key) && entry.Value != null)
					{
						entries.Add(entry);
					}
				}

				using (FileStream stream = File.Open(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
				using (BinaryWriter writer = new BinaryWriter(stream))
				{
					writer.Write(SaveFormatVersion);
					writer.Write(entries.Count);

					for (int entryIndex = 0; entryIndex < entries.Count; entryIndex++)
					{
						KeyValuePair<string, LockState> entry = entries[entryIndex];
						LockState state = entry.Value;

						writer.Write(entry.Key ?? string.Empty);
						writer.Write(state.IsLocked);
						writer.Write(state.OwnerId?.CombinedString ?? string.Empty);
						writer.Write(state.PasswordHash ?? string.Empty);

						int allowedCount = 0;
						for (int i = 0; i < state.AllowedUserIds.Count; i++)
						{
							if (state.AllowedUserIds[i] != null)
							{
								allowedCount++;
							}
						}

						writer.Write(allowedCount);
						for (int i = 0; i < state.AllowedUserIds.Count; i++)
						{
							PlatformUserIdentifierAbs user = state.AllowedUserIds[i];
							if (user != null)
							{
								writer.Write(user.CombinedString);
							}
						}
					}
				}

				if (File.Exists(path))
				{
					File.Delete(path);
				}

				File.Move(tempPath, path);
				_serverPersistenceDirty = false;
			}
			catch (Exception ex)
			{
				_serverPersistenceDirty = true;
				Console.WriteLine("LockableWorkstations: Failed writing persistence file: " + ex.Message);
			}
		}

		private static void EnsureServerPersistenceLoaded()
		{
			if (!IsServerContext() || _serverPersistenceLoaded)
			{
				return;
			}

			LoadServerState();
			_serverPersistenceLoaded = true;
		}

		private static void MarkPersistenceDirty()
		{
			if (!IsServerContext())
			{
				return;
			}

			_serverPersistenceDirty = true;
		}

		private static string GetPersistencePath()
		{
			try
			{
				string saveDir = GameIO.GetSaveGameDir();
				if (string.IsNullOrEmpty(saveDir))
				{
					return null;
				}

				return Path.Combine(saveDir, SaveFileName);
			}
			catch
			{
				return null;
			}
		}

		private static PlatformUserIdentifierAbs ParseUser(string combined)
		{
			if (string.IsNullOrEmpty(combined))
			{
				return null;
			}

			return PlatformUserIdentifierAbs.FromCombinedString(combined, _logErrors: false);
		}

		private static LockState CloneState(LockState source)
		{
			return new LockState
			{
				IsLocked = source.IsLocked,
				OwnerId = source.OwnerId,
				PasswordHash = source.PasswordHash,
				AllowedUserIds = new List<PlatformUserIdentifierAbs>(source.AllowedUserIds)
			};
		}
	}

	// Adds lock options to workstation interact menus.
	[HarmonyPatch(typeof(BlockWorkstation), nameof(BlockWorkstation.GetBlockActivationCommands))]
	public static class Patch_BlockWorkstation_GetBlockActivationCommands
	{
		public static void Postfix(ref BlockActivationCommand[] __result, WorldBase _world, BlockValue _blockValue, Vector3i _blockPos, EntityAlive _entityFocusing)
		{
			_ = _blockValue;
			_ = _entityFocusing;
			if (!LockableWorkstationHelpers.TryGetAdapter(_world, 0, _blockPos, out _, out TileEntityLockAdapter adapter))
			{
				return;
			}

			__result = LockableWorkstationHelpers.BuildCommands(_world, adapter, __result);
		}
	}

	// Adds lock options to collector interact menus.
	[HarmonyPatch(typeof(BlockCollector), nameof(BlockCollector.GetBlockActivationCommands))]
	public static class Patch_BlockCollector_GetBlockActivationCommands
	{
		public static void Postfix(ref BlockActivationCommand[] __result, WorldBase _world, BlockValue _blockValue, Vector3i _blockPos, EntityAlive _entityFocusing)
		{
			_ = _blockValue;
			_ = _entityFocusing;
			if (!LockableWorkstationHelpers.TryGetAdapter(_world, 0, _blockPos, out _, out TileEntityLockAdapter adapter))
			{
				return;
			}

			__result = LockableWorkstationHelpers.BuildCommands(_world, adapter, __result);
		}
	}

	// Adds lock options to power source interact menus.
	[HarmonyPatch(typeof(BlockPowerSource), nameof(BlockPowerSource.GetBlockActivationCommands))]
	public static class Patch_BlockPowerSource_GetBlockActivationCommands
	{
		public static void Postfix(ref BlockActivationCommand[] __result, WorldBase _world, BlockValue _blockValue, Vector3i _blockPos, EntityAlive _entityFocusing)
		{
			_ = _blockValue;
			_ = _entityFocusing;
			if (!LockableWorkstationHelpers.TryGetAdapter(_world, 0, _blockPos, out _, out TileEntityLockAdapter adapter))
			{
				return;
			}

			__result = LockableWorkstationHelpers.BuildCommands(_world, adapter, __result);
		}
	}

	// Adds lock options to launcher turret interact menus.
	[HarmonyPatch(typeof(BlockLauncher), nameof(BlockLauncher.GetBlockActivationCommands))]
	public static class Patch_BlockLauncher_GetBlockActivationCommands
	{
		public static void Postfix(ref BlockActivationCommand[] __result, WorldBase _world, BlockValue _blockValue, Vector3i _blockPos, EntityAlive _entityFocusing)
		{
			_ = _blockValue;
			_ = _entityFocusing;
			if (!LockableWorkstationHelpers.TryGetAdapter(_world, 0, _blockPos, out _, out TileEntityLockAdapter adapter))
			{
				return;
			}

			__result = LockableWorkstationHelpers.BuildCommands(_world, adapter, __result);
		}
	}

	// Adds lock options to ranged turret interact menus.
	[HarmonyPatch(typeof(BlockRanged), nameof(BlockRanged.GetBlockActivationCommands))]
	public static class Patch_BlockRanged_GetBlockActivationCommands
	{
		public static void Postfix(ref BlockActivationCommand[] __result, WorldBase _world, BlockValue _blockValue, Vector3i _blockPos, EntityAlive _entityFocusing)
		{
			_ = _blockValue;
			_ = _entityFocusing;
			if (!LockableWorkstationHelpers.TryGetAdapter(_world, 0, _blockPos, out _, out TileEntityLockAdapter adapter))
			{
				return;
			}

			__result = LockableWorkstationHelpers.BuildCommands(_world, adapter, __result);
		}
	}

	// Handles lock commands picked on a workstation.
	[HarmonyPatch(typeof(BlockWorkstation), nameof(BlockWorkstation.OnBlockActivated), typeof(string), typeof(WorldBase), typeof(Vector3i), typeof(BlockValue), typeof(EntityPlayerLocal))]
	public static class Patch_BlockWorkstation_OnBlockActivated_Command
	{
		public static bool Prefix(string _commandName, WorldBase _world, ref Vector3i _blockPos, ref BlockValue _blockValue, EntityPlayerLocal _player, ref bool __result)
		{
			return LockableWorkstationHelpers.HandleActivationCommand(_commandName, _world, ref _blockPos, ref _blockValue, _player, ref __result);
		}
	}

	// Handles lock commands picked on a collector.
	[HarmonyPatch(typeof(BlockCollector), nameof(BlockCollector.OnBlockActivated), typeof(string), typeof(WorldBase), typeof(Vector3i), typeof(BlockValue), typeof(EntityPlayerLocal))]
	public static class Patch_BlockCollector_OnBlockActivated_Command
	{
		public static bool Prefix(string _commandName, WorldBase _world, ref Vector3i _blockPos, ref BlockValue _blockValue, EntityPlayerLocal _player, ref bool __result)
		{
			return LockableWorkstationHelpers.HandleActivationCommand(_commandName, _world, ref _blockPos, ref _blockValue, _player, ref __result);
		}
	}

	// Blocks opening a locked collector for players without access.
	[HarmonyPatch(typeof(BlockCollector), nameof(BlockCollector.OnBlockActivated), typeof(WorldBase), typeof(Vector3i), typeof(BlockValue), typeof(EntityPlayerLocal))]
	public static class Patch_BlockCollector_OnBlockActivated_Open
	{
		public static bool Prefix(WorldBase _world, ref Vector3i _blockPos, ref BlockValue _blockValue, EntityPlayerLocal _player)
		{
			LockableWorkstationHelpers.RewriteToParent(_world, ref _blockPos, ref _blockValue);
			bool denied = false;
			return !LockableWorkstationHelpers.TryDenyLockedUse("open", _world, 0, _blockPos, _player, ref denied);
		}
	}

	// Blocks opening a locked workstation for players without access.
	[HarmonyPatch(typeof(BlockWorkstation), nameof(BlockWorkstation.OnBlockActivated), typeof(WorldBase), typeof(Vector3i), typeof(BlockValue), typeof(EntityPlayerLocal))]
	public static class Patch_BlockWorkstation_OnBlockActivated_Open
	{
		public static bool Prefix(WorldBase _world, ref Vector3i _blockPos, ref BlockValue _blockValue, EntityPlayerLocal _player)
		{
			LockableWorkstationHelpers.RewriteToParent(_world, ref _blockPos, ref _blockValue);
			bool denied = false;
			return !LockableWorkstationHelpers.TryDenyLockedUse("open", _world, 0, _blockPos, _player, ref denied);
		}
	}

	// Handles lock commands picked on a power source.
	[HarmonyPatch(typeof(BlockPowerSource), nameof(BlockPowerSource.OnBlockActivated), typeof(string), typeof(WorldBase), typeof(Vector3i), typeof(BlockValue), typeof(EntityPlayerLocal))]
	public static class Patch_BlockPowerSource_OnBlockActivated_Command
	{
		public static bool Prefix(string _commandName, WorldBase _world, ref Vector3i _blockPos, ref BlockValue _blockValue, EntityPlayerLocal _player, ref bool __result)
		{
			return LockableWorkstationHelpers.HandleActivationCommand(_commandName, _world, ref _blockPos, ref _blockValue, _player, ref __result);
		}
	}

	// Handles lock commands picked on a launcher turret.
	[HarmonyPatch(typeof(BlockLauncher), nameof(BlockLauncher.OnBlockActivated), typeof(string), typeof(WorldBase), typeof(Vector3i), typeof(BlockValue), typeof(EntityPlayerLocal))]
	public static class Patch_BlockLauncher_OnBlockActivated_Command
	{
		public static bool Prefix(string _commandName, WorldBase _world, ref Vector3i _blockPos, ref BlockValue _blockValue, EntityPlayerLocal _player, ref bool __result)
		{
			return LockableWorkstationHelpers.HandleActivationCommand(_commandName, _world, ref _blockPos, ref _blockValue, _player, ref __result);
		}
	}

	// Handles lock commands picked on a ranged turret.
	[HarmonyPatch(typeof(BlockRanged), nameof(BlockRanged.OnBlockActivated), typeof(string), typeof(WorldBase), typeof(Vector3i), typeof(BlockValue), typeof(EntityPlayerLocal))]
	public static class Patch_BlockRanged_OnBlockActivated_Command
	{
		public static bool Prefix(string _commandName, WorldBase _world, ref Vector3i _blockPos, ref BlockValue _blockValue, EntityPlayerLocal _player, ref bool __result)
		{
			return LockableWorkstationHelpers.HandleActivationCommand(_commandName, _world, ref _blockPos, ref _blockValue, _player, ref __result);
		}
	}

	// Sets the owner when a workstation is placed.
	[HarmonyPatch(typeof(BlockWorkstation), nameof(BlockWorkstation.PlaceBlock))]
	public static class Patch_BlockWorkstation_PlaceBlock
	{
		public static void Postfix(WorldBase _world, BlockPlacement.Result _result, EntityAlive _ea)
		{
			LockableWorkstationHelpers.EnsureOwnerOnPlace(_world, 0, _result.blockPos, _ea);
		}
	}

	// Sets the owner when a collector is placed.
	[HarmonyPatch(typeof(BlockCollector), nameof(BlockCollector.PlaceBlock))]
	public static class Patch_BlockCollector_PlaceBlock
	{
		public static void Postfix(WorldBase _world, BlockPlacement.Result _result, EntityAlive _ea)
		{
			LockableWorkstationHelpers.EnsureOwnerOnPlace(_world, 0, _result.blockPos, _ea);
		}
	}

	// Sets up lock state when a workstation block is added.
	[HarmonyPatch(typeof(BlockWorkstation), nameof(BlockWorkstation.OnBlockAdded))]
	public static class Patch_BlockWorkstation_OnBlockAdded
	{
		public static void Postfix(WorldBase world, Chunk _chunk, Vector3i _blockPos, BlockValue _blockValue, PlatformUserIdentifierAbs _addedByPlayer)
		{
			 _ = _blockValue;
			LockableWorkstationHelpers.EnsureStateForAddedBlock(world, 0, _blockPos, _addedByPlayer);
		}
	}

	// Sets up lock state when a collector block is added.
	[HarmonyPatch(typeof(BlockCollector), nameof(BlockCollector.OnBlockAdded))]
	public static class Patch_BlockCollector_OnBlockAdded
	{
		public static void Postfix(WorldBase world, Chunk _chunk, Vector3i _blockPos, BlockValue _blockValue, PlatformUserIdentifierAbs _addedByPlayer)
		{
			 _ = _blockValue;
			LockableWorkstationHelpers.EnsureStateForAddedBlock(world, 0, _blockPos, _addedByPlayer);
		}
	}

	// Removes lock state when a workstation is removed.
	[HarmonyPatch(typeof(BlockWorkstation), nameof(BlockWorkstation.OnBlockRemoved))]
	public static class Patch_BlockWorkstation_OnBlockRemoved
	{
		public static void Prefix(WorldBase world, Chunk _chunk, Vector3i _blockPos)
		{
			_ = _chunk;
			LockableWorkstationHelpers.RemoveStateIfParent(world, _blockPos);
		}
	}

	// Removes lock state when a collector is removed.
	[HarmonyPatch(typeof(BlockCollector), nameof(BlockCollector.OnBlockRemoved))]
	public static class Patch_BlockCollector_OnBlockRemoved
	{
		public static void Prefix(WorldBase world, Chunk _chunk, Vector3i _blockPos)
		{
			_ = _chunk;
			LockableWorkstationHelpers.RemoveStateIfParent(world, _blockPos);
		}
	}

	// Sets the owner for other lockable blocks that use the base place code.
	[HarmonyPatch(typeof(Block), nameof(Block.PlaceBlock))]
	public static class Patch_Block_PlaceBlock_InheritedLockables
	{
		public static void Postfix(Block __instance, WorldBase _world, BlockPlacement.Result _result, EntityAlive _ea)
		{
			if (!(__instance is BlockPowerSource) && !(__instance is BlockLauncher) && !(__instance is BlockRanged))
				return;

			LockableWorkstationHelpers.EnsureOwnerOnPlace(_world, 0, LockableWorkstationHelpers.ResolveParentIfChild(_world, 0, _result.blockPos), _ea);
		}
	}

	// Removes lock state for other lockable blocks that use the base remove code.
	[HarmonyPatch(typeof(Block), nameof(Block.OnBlockRemoved))]
	public static class Patch_Block_OnBlockRemoved_InheritedLockables
	{
		public static void Prefix(Block __instance, WorldBase _world, Chunk _chunk, Vector3i _blockPos)
		{
			_ = _chunk;
			if (!(__instance is BlockLauncher) && !(__instance is BlockRanged))
				return;

			LockableWorkstationHelpers.RemoveStateIfParent(_world, _blockPos);
		}
	}

	// Sets up lock state when a power source block is added.
	[HarmonyPatch(typeof(BlockPowerSource), nameof(BlockPowerSource.OnBlockAdded))]
	public static class Patch_BlockPowerSource_OnBlockAdded
	{
		public static void Postfix(WorldBase world, Chunk _chunk, Vector3i _blockPos, BlockValue _blockValue, PlatformUserIdentifierAbs _addedByPlayer)
		{
			_ = _chunk;
			_ = _blockValue;
			LockableWorkstationHelpers.EnsureStateForAddedBlock(world, 0, LockableWorkstationHelpers.ResolveParentIfChild(world, 0, _blockPos), _addedByPlayer);
		}
	}

	// Sets up lock state when a launcher turret block is added.
	[HarmonyPatch(typeof(BlockLauncher), nameof(BlockLauncher.OnBlockAdded))]
	public static class Patch_BlockLauncher_OnBlockAdded
	{
		public static void Postfix(WorldBase _world, Chunk _chunk, Vector3i _blockPos, BlockValue _blockValue, PlatformUserIdentifierAbs _addedByPlayer)
		{
			_ = _chunk;
			_ = _blockValue;
			LockableWorkstationHelpers.EnsureStateForAddedBlock(_world, 0, LockableWorkstationHelpers.ResolveParentIfChild(_world, 0, _blockPos), _addedByPlayer);
		}
	}

	// Sets up lock state when a ranged turret block is added.
	[HarmonyPatch(typeof(BlockRanged), nameof(BlockRanged.OnBlockAdded))]
	public static class Patch_BlockRanged_OnBlockAdded
	{
		public static void Postfix(WorldBase _world, Chunk _chunk, Vector3i _blockPos, BlockValue _blockValue, PlatformUserIdentifierAbs _addedByPlayer)
		{
			_ = _chunk;
			_ = _blockValue;
			LockableWorkstationHelpers.EnsureStateForAddedBlock(_world, 0, LockableWorkstationHelpers.ResolveParentIfChild(_world, 0, _blockPos), _addedByPlayer);
		}
	}

	// Removes lock state when a power source is removed.
	[HarmonyPatch(typeof(BlockPowerSource), nameof(BlockPowerSource.OnBlockRemoved))]
	public static class Patch_BlockPowerSource_OnBlockRemoved
	{
		public static void Prefix(WorldBase world, Chunk _chunk, Vector3i _blockPos)
		{
			_ = _chunk;
			LockableWorkstationHelpers.RemoveStateIfParent(world, _blockPos);
		}
	}

	// Denies the server lock request for a locked station when the player has no access.
	[HarmonyPatch(typeof(TileEntity), nameof(TileEntity.OnLockRequestServer), new System.Type[] { typeof(int), typeof(PooledBinaryReader), typeof(ushort) })]
	public static class Patch_TileEntity_OnLockRequestServer
	{
		public static bool Prefix(TileEntity __instance, int _lockingPlayerID, ref bool __result)
		{
			if (!LockableWorkstationHelpers.IsServer())
				return true;

			WorldBase world = GameManager.Instance?.World;
			if (!LockableWorkstationHelpers.TryGetAdapter(world, __instance, out TileEntityLockAdapter adapter, createIfMissing: false))
				return true;

			PlatformUserIdentifierAbs user = LockableWorkstationHelpers.ResolveUserIdentifier(world, _lockingPlayerID);
			if (!LockableWorkstationHelpers.IsAccessDenied(world, adapter, user))
				return true;

			__result = false;
			return false;
		}
	}

}
