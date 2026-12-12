using System;
using System.Collections.Generic;
using UnityEngine.Pool;

public class LockManager
{
	[PublicizedFrom(EAccessModifier.Private)]
	public readonly struct LockEntry(ILockTarget target, ushort channel = 0) : IEquatable<LockEntry>
	{
		public readonly ILockTarget Target = target;

		public readonly ushort Channel = channel;

		public bool Equals(LockEntry other)
		{
			if (Target == other.Target)
			{
				return Channel == other.Channel;
			}
			return false;
		}

		public override int GetHashCode()
		{
			return HashCode.Combine(Target?.GetHashCode() ?? 0, Channel);
		}

		public override bool Equals(object obj)
		{
			if (obj is LockEntry other)
			{
				return Equals(other);
			}
			return false;
		}

		public static bool operator ==(LockEntry left, LockEntry right)
		{
			return left.Equals(right);
		}

		public static bool operator !=(LockEntry left, LockEntry right)
		{
			return !left.Equals(right);
		}
	}

	[PublicizedFrom(EAccessModifier.Private)]
	public const int MaxLocksPerPlayer = 5;

	[PublicizedFrom(EAccessModifier.Private)]
	public const float KeepOpenTimeoutSeconds = 10f;

	[PublicizedFrom(EAccessModifier.Private)]
	public const float KeepOpenPeriodSeconds = 2.5f;

	[PublicizedFrom(EAccessModifier.Private)]
	public static LockManager _instance;

	[PublicizedFrom(EAccessModifier.Private)]
	public HashSet<int> playersWithLocks = new HashSet<int>();

	[PublicizedFrom(EAccessModifier.Private)]
	public OneToManyDictionary<int, LockEntry> singleLocks = new OneToManyDictionary<int, LockEntry>();

	[PublicizedFrom(EAccessModifier.Private)]
	public ManyToManyDictionary<int, LockEntry> sharedLocks = new ManyToManyDictionary<int, LockEntry>();

	[PublicizedFrom(EAccessModifier.Private)]
	public HashSet<LockEntry> pendingClientLocks = new HashSet<LockEntry>();

	[PublicizedFrom(EAccessModifier.Private)]
	public readonly ILockTarget[] requestTargets = new ILockTarget[5];

	[PublicizedFrom(EAccessModifier.Private)]
	public Dictionary<int, DateTime> keepOpenTimes = new Dictionary<int, DateTime>();

	[PublicizedFrom(EAccessModifier.Private)]
	public DateTime lastUpdate;

	public static LockManager Instance
	{
		get
		{
			if (_instance == null)
			{
				_instance = new LockManager();
			}
			return _instance;
		}
	}

	public void Init()
	{
		if (pendingClientLocks.Count > 0 || singleLocks.CountKeys > 0 || sharedLocks.CountValues > 0)
		{
			Log.Warning("[LockManager] had locked entities from a previous session!");
			pendingClientLocks.Clear();
			singleLocks.Clear();
			sharedLocks.Clear();
		}
		playersWithLocks.Clear();
		keepOpenTimes.Clear();
		lastUpdate = DateTime.UtcNow;
	}

	public void Update()
	{
		if (GameManager.Instance.World == null || (DateTime.UtcNow - lastUpdate).TotalSeconds <= 2.5)
		{
			return;
		}
		lastUpdate = DateTime.UtcNow;
		int primaryPlayerId = GameManager.Instance.World.GetPrimaryPlayerId();
		if (SingletonMonoBehaviour<ConnectionManager>.Instance.IsServer)
		{
			List<int> list = null;
			foreach (KeyValuePair<int, DateTime> keepOpenTime in keepOpenTimes)
			{
				if (keepOpenTime.Key != primaryPlayerId && (DateTime.UtcNow - keepOpenTime.Value).TotalSeconds > 10.0)
				{
					if (list == null)
					{
						list = new List<int>();
					}
					list.Add(keepOpenTime.Key);
				}
			}
			if (list == null)
			{
				return;
			}
			{
				foreach (int item in list)
				{
					Log.Warning(string.Format("[{0}] No keep-open packet received from player {1}.", "LockManager", item));
					ForceUnlockByPlayer(item);
				}
				return;
			}
		}
		if (playersWithLocks.Contains(primaryPlayerId))
		{
			SingletonMonoBehaviour<ConnectionManager>.Instance.SendToServer(NetPackageManager.GetPackage<NetPackageInventoryKeepOpen>().Setup());
		}
	}

	public bool IsLockedByLocalPlayer(ILockTarget _target, ushort _channel = 0)
	{
		if (_target == null)
		{
			return false;
		}
		LockEntry lockEntry = new LockEntry(_target, _channel);
		if (pendingClientLocks.Contains(lockEntry))
		{
			return true;
		}
		int primaryPlayerId = GameManager.Instance.World.GetPrimaryPlayerId();
		if (primaryPlayerId == -1)
		{
			return false;
		}
		if (_target.IsSharedLock(_channel) && sharedLocks.TryGetByValue(lockEntry, out var keys))
		{
			foreach (int item in keys)
			{
				if (item == primaryPlayerId)
				{
					return true;
				}
			}
			return false;
		}
		if (!_target.IsSharedLock(_channel) && singleLocks.TryGetByValue(lockEntry, out var key))
		{
			return key == primaryPlayerId;
		}
		return false;
	}

	public bool IsLockedServer(ILockTarget _target, ushort _channel = 0)
	{
		if (!SingletonMonoBehaviour<ConnectionManager>.Instance.IsServer)
		{
			Log.Warning("[LockManager] Clients may only check local lock states by using IsLockedByLocalPlayer.");
			return false;
		}
		LockEntry value = new LockEntry(_target, _channel);
		if (_target.IsSharedLock(_channel) && sharedLocks.ContainsValue(value))
		{
			return true;
		}
		if (!_target.IsSharedLock(_channel) && singleLocks.ContainsValue(value))
		{
			return true;
		}
		return false;
	}

	public void LockRequestLocal(ILockTarget _target, ushort _channel = 0)
	{
		if (_target == null)
		{
			Log.Error("[LockManager] target supplied for locking was null.");
			return;
		}
		requestTargets[0] = _target;
		LockRequestLocal(1, _channel);
	}

	public void LockRequestLocal(ILockTarget _targetA, ILockTarget _targetB, ushort _channel = 0)
	{
		if (_targetA == null || _targetB == null)
		{
			Log.Error("[LockManager] target supplied for locking was null.");
			return;
		}
		requestTargets[0] = _targetA;
		requestTargets[1] = _targetB;
		LockRequestLocal(2, _channel);
	}

	[PublicizedFrom(EAccessModifier.Private)]
	public void LockRequestLocal(int _count, ushort _channel)
	{
		LockRequestLocal(new ReadOnlySpan<ILockTarget>(requestTargets, 0, _count), _channel);
		Array.Clear(requestTargets, 0, _count);
	}

	public void LockRequestLocal(ReadOnlySpan<ILockTarget> _targets, ushort _channel = 0)
	{
		if (_targets == null || _targets.Length == 0)
		{
			Log.Error("[LockManager] no targets supplied for locking.");
			return;
		}
		if (SingletonMonoBehaviour<ConnectionManager>.Instance.IsClient)
		{
			if (pendingClientLocks.Count > 0)
			{
				Log.Warning("[LockManager] lock request already in progress.");
				return;
			}
			for (int i = 0; i < _targets.Length; i++)
			{
				pendingClientLocks.Add(new LockEntry(_targets[i], _channel));
			}
		}
		PooledExpandableMemoryStream pooledExpandableMemoryStream = MemoryPools.poolMemoryStream.AllocSync(_bReset: true);
		try
		{
			using (PooledBinaryWriter pooledBinaryWriter = MemoryPools.poolBinaryWriter.AllocSync(_bReset: false))
			{
				pooledBinaryWriter.SetBaseStream(pooledExpandableMemoryStream);
				pooledBinaryWriter.Write(true);
				pooledBinaryWriter.Write(_channel);
				pooledBinaryWriter.Write(_targets.Length);
				for (int j = 0; j < _targets.Length; j++)
				{
					WorldAddress.Create(_targets[j]).Write(pooledBinaryWriter);
				}
				for (int k = 0; k < _targets.Length; k++)
				{
					_targets[k].OnLockRequestLocal(pooledBinaryWriter, _channel);
				}
			}
			DispatchRequest(pooledExpandableMemoryStream);
		}
		finally
		{
			MemoryPools.poolMemoryStream.FreeSync(pooledExpandableMemoryStream);
		}
	}

	public void ProcessRequest(PooledBinaryReader _br, int _playerId)
	{
		if (!SingletonMonoBehaviour<ConnectionManager>.Instance.IsServer)
		{
			Log.Warning("[LockManager] Clients must only request a lock by using LockRequestLocal.");
		}
		else if (_br.ReadBoolean())
		{
			LockRequestServer(_playerId, _br);
		}
		else
		{
			UnlockRequestServer(_playerId, _isForceUnlocked: false);
		}
	}

	[PublicizedFrom(EAccessModifier.Private)]
	public void LockRequestServer(int _playerId, PooledBinaryReader _br)
	{
		ushort num = _br.ReadUInt16();
		int num2 = _br.ReadInt32();
		if (num2 < 1 || num2 > 5)
		{
			Log.Warning(string.Format("[{0}] Player {1} requested {2} lock targets, limit is {3}.", "LockManager", _playerId, num2, 5));
			return;
		}
		ILockTarget[] array = new ILockTarget[num2];
		for (int i = 0; i < num2; i++)
		{
			array[i] = WorldAddress.Read(_br).Resolve<ILockTarget>();
		}
		if (playersWithLocks.Contains(_playerId))
		{
			Log.Warning(string.Format("[{0}] Invalid lock state for player {1} when calling {2}. The player tried requesting a lock despite having an existing lock state.", "LockManager", _playerId, "LockRequestServer"));
			ForceUnlockByPlayer(_playerId);
			return;
		}
		bool flag = false;
		string text = null;
		try
		{
			for (int j = 0; j < array.Length; j++)
			{
				if (array[j] == null)
				{
					text = "[LockManager] Failed to lock targets. A requested target was null.";
					return;
				}
			}
			foreach (ILockTarget lockTarget in array)
			{
				LockEntry value = new LockEntry(lockTarget, num);
				if (!lockTarget.IsSharedLock(num) && singleLocks.ContainsValue(value))
				{
					text = string.Format("[{0}] Failed to lock {1} on channel {2}. It is already locked by another player.", "LockManager", lockTarget.GetType(), num);
					return;
				}
			}
			foreach (ILockTarget lockTarget2 in array)
			{
				if (!lockTarget2.OnLockRequestServer(_playerId, _br, num))
				{
					text = string.Format("[{0}] Failed to lock {1} on channel {2}. Target refused to be locked on server.", "LockManager", lockTarget2.GetType(), num);
					return;
				}
			}
			flag = true;
		}
		finally
		{
			PooledExpandableMemoryStream pooledExpandableMemoryStream = MemoryPools.poolMemoryStream.AllocSync(_bReset: true);
			try
			{
				using (PooledBinaryWriter pooledBinaryWriter = MemoryPools.poolBinaryWriter.AllocSync(_bReset: false))
				{
					pooledBinaryWriter.SetBaseStream(pooledExpandableMemoryStream);
					pooledBinaryWriter.Write(true);
					pooledBinaryWriter.Write(flag);
					pooledBinaryWriter.Write(text ?? string.Empty);
					pooledBinaryWriter.Write(num);
					pooledBinaryWriter.Write(array.Length);
					for (int m = 0; m < array.Length; m++)
					{
						WorldAddress.Create(array[m]).Write(pooledBinaryWriter);
					}
					if (flag)
					{
						foreach (ILockTarget lockTarget3 in array)
						{
							LockEntry value2 = new LockEntry(lockTarget3, num);
							if (lockTarget3.IsSharedLock(num))
							{
								sharedLocks.Add(_playerId, value2);
							}
							else
							{
								singleLocks.Add(_playerId, value2);
							}
						}
						RefreshPlayerActive(_playerId);
						for (int num3 = 0; num3 < array.Length; num3++)
						{
							array[num3].OnLockResponseServer(_playerId, pooledBinaryWriter, num);
						}
					}
				}
				DispatchResponse(pooledExpandableMemoryStream, _playerId);
			}
			finally
			{
				MemoryPools.poolMemoryStream.FreeSync(pooledExpandableMemoryStream);
			}
		}
	}

	public void ProcessResponse(PooledBinaryReader _br)
	{
		if (_br.ReadBoolean())
		{
			LockResponseLocal(_br);
		}
		else
		{
			UnlockResponseLocal(_br);
		}
	}

	[PublicizedFrom(EAccessModifier.Private)]
	public void LockResponseLocal(PooledBinaryReader _br)
	{
		bool flag = _br.ReadBoolean();
		string text = _br.ReadString();
		ushort num = _br.ReadUInt16();
		int num2 = _br.ReadInt32();
		ILockTarget[] array = new ILockTarget[num2];
		for (int i = 0; i < num2; i++)
		{
			array[i] = WorldAddress.Read(_br).Resolve<ILockTarget>();
		}
		pendingClientLocks.Clear();
		if (!string.IsNullOrEmpty(text))
		{
			Log.Warning(text);
		}
		if (GameManager.Instance.World == null)
		{
			Log.Warning("[LockManager] World not fully initialized.");
			return;
		}
		for (int j = 0; j < array.Length; j++)
		{
			if (array[j] == null)
			{
				Log.Warning("[LockManager] target supplied for locking was null.");
				if (flag)
				{
					UnlockRequestLocal();
				}
				return;
			}
		}
		int primaryPlayerId = GameManager.Instance.World.GetPrimaryPlayerId();
		if (flag && SingletonMonoBehaviour<ConnectionManager>.Instance.IsClient)
		{
			foreach (ILockTarget lockTarget in array)
			{
				LockEntry value = new LockEntry(lockTarget, num);
				if (lockTarget.IsSharedLock(num))
				{
					sharedLocks.Add(primaryPlayerId, value);
				}
				else
				{
					singleLocks.Add(primaryPlayerId, value);
				}
			}
			RefreshPlayerActive(primaryPlayerId);
		}
		foreach (ILockTarget lockTarget2 in array)
		{
			if (!lockTarget2.OnLockResponseLocal(flag, _br, num) && flag)
			{
				Log.Warning(string.Format("[{0}] {1} on channel {2} refused the lock locally, unlocking.", "LockManager", lockTarget2.GetType(), num));
				UnlockRequestLocal();
				break;
			}
		}
	}

	public void UnlockRequestLocal()
	{
		if (SingletonMonoBehaviour<ConnectionManager>.Instance.IsClient)
		{
			LocalPlayerUI.GetUIForPrimaryPlayer().windowManager.CloseAllOpenModalWindows();
		}
		PooledExpandableMemoryStream pooledExpandableMemoryStream = MemoryPools.poolMemoryStream.AllocSync(_bReset: true);
		try
		{
			using (PooledBinaryWriter pooledBinaryWriter = MemoryPools.poolBinaryWriter.AllocSync(_bReset: false))
			{
				pooledBinaryWriter.SetBaseStream(pooledExpandableMemoryStream);
				pooledBinaryWriter.Write(false);
			}
			DispatchRequest(pooledExpandableMemoryStream);
		}
		finally
		{
			MemoryPools.poolMemoryStream.FreeSync(pooledExpandableMemoryStream);
		}
	}

	public void UnlockRequestServer(int _playerId, bool _isForceUnlocked)
	{
		if (!SingletonMonoBehaviour<ConnectionManager>.Instance.IsServer)
		{
			Log.Warning("[LockManager] Clients must unlock by using UnlockRequestLocal.");
			return;
		}
		bool value = false;
		string text = null;
		try
		{
			if (!playersWithLocks.Contains(_playerId))
			{
				text = "[LockManager] Player entity has nothing to unlock.";
				return;
			}
			List<LockEntry> value2;
			using (CollectionPool<List<LockEntry>, LockEntry>.Get(out value2))
			{
				singleLocks.TryGetByKey(_playerId, value2);
				sharedLocks.TryGetByKey(_playerId, value2);
				singleLocks.RemoveByKey(_playerId);
				sharedLocks.RemoveByKey(_playerId);
				RefreshPlayerActive(_playerId);
				if (value2.Count == 0)
				{
					text = string.Format("[{0}] Found no targets while trying to unlock for player {1}.", "LockManager", _playerId);
					return;
				}
				for (int i = 0; i < value2.Count; i++)
				{
					value2[i].Target.OnUnlockedServer(_playerId, value2[i].Channel);
				}
			}
			value = true;
		}
		finally
		{
			if (GameManager.Instance.World.GetPrimaryPlayerId() == _playerId)
			{
				LocalPlayerUI.GetUIForPrimaryPlayer().windowManager.CloseAllOpenModalWindows();
			}
			PooledExpandableMemoryStream pooledExpandableMemoryStream = MemoryPools.poolMemoryStream.AllocSync(_bReset: true);
			try
			{
				using (PooledBinaryWriter pooledBinaryWriter = MemoryPools.poolBinaryWriter.AllocSync(_bReset: false))
				{
					pooledBinaryWriter.SetBaseStream(pooledExpandableMemoryStream);
					pooledBinaryWriter.Write(false);
					pooledBinaryWriter.Write(value);
					pooledBinaryWriter.Write(text ?? string.Empty);
					pooledBinaryWriter.Write(_isForceUnlocked);
				}
				DispatchResponse(pooledExpandableMemoryStream, _playerId);
			}
			finally
			{
				MemoryPools.poolMemoryStream.FreeSync(pooledExpandableMemoryStream);
			}
		}
	}

	[PublicizedFrom(EAccessModifier.Private)]
	public void DispatchRequest(PooledExpandableMemoryStream _request)
	{
		if (SingletonMonoBehaviour<ConnectionManager>.Instance.IsClient)
		{
			SingletonMonoBehaviour<ConnectionManager>.Instance.SendToServer(NetPackageManager.GetPackage<NetPackageLockTarget>().Setup(_request));
			return;
		}
		using PooledBinaryReader pooledBinaryReader = MemoryPools.poolBinaryReader.AllocSync(_bReset: false);
		pooledBinaryReader.SetBaseStream(_request);
		_request.Position = 0L;
		ProcessRequest(pooledBinaryReader, GameManager.Instance.World.GetPrimaryPlayerId());
	}

	[PublicizedFrom(EAccessModifier.Private)]
	public void DispatchResponse(PooledExpandableMemoryStream _response, int _playerId)
	{
		if (GameManager.Instance.World.GetPrimaryPlayerId() != _playerId)
		{
			SingletonMonoBehaviour<ConnectionManager>.Instance.SendPackage(NetPackageManager.GetPackage<NetPackageLockTarget>().Setup(_response), _onlyClientsAttachedToAnEntity: false, _playerId);
			return;
		}
		using PooledBinaryReader pooledBinaryReader = MemoryPools.poolBinaryReader.AllocSync(_bReset: false);
		pooledBinaryReader.SetBaseStream(_response);
		_response.Position = 0L;
		ProcessResponse(pooledBinaryReader);
	}

	[PublicizedFrom(EAccessModifier.Private)]
	public void UnlockResponseLocal(PooledBinaryReader _br)
	{
		bool num = _br.ReadBoolean();
		string text = _br.ReadString();
		bool flag = _br.ReadBoolean();
		int primaryPlayerId = GameManager.Instance.World.GetPrimaryPlayerId();
		singleLocks.RemoveByKey(primaryPlayerId);
		sharedLocks.RemoveByKey(primaryPlayerId);
		RefreshPlayerActive(primaryPlayerId);
		if (!num && !string.IsNullOrEmpty(text))
		{
			Log.Warning(text);
		}
		if (flag)
		{
			LocalPlayerUI.GetUIForPrimaryPlayer().windowManager.CloseAllOpenModalWindows();
			pendingClientLocks.Clear();
		}
	}

	public void ForceUnlockAll()
	{
		if (!SingletonMonoBehaviour<ConnectionManager>.Instance.IsServer)
		{
			Log.Warning("[LockManager] Only servers can use ForceUnlockAll");
			return;
		}
		List<int> value;
		using (CollectionPool<List<int>, int>.Get(out value))
		{
			value.AddRange(playersWithLocks);
			for (int i = 0; i < value.Count; i++)
			{
				ForceUnlockByPlayer(value[i]);
			}
		}
	}

	public void ForceUnlockByPlayer(int _playerId)
	{
		if (!SingletonMonoBehaviour<ConnectionManager>.Instance.IsServer)
		{
			Log.Warning("[LockManager] Only servers can use ForceUnlockByPlayer");
		}
		else
		{
			UnlockRequestServer(_playerId, _isForceUnlocked: true);
		}
	}

	public void ForceUnlockLockTarget(ILockTarget _target)
	{
		if (!SingletonMonoBehaviour<ConnectionManager>.Instance.IsServer)
		{
			Log.Warning("[LockManager] Only servers can use ForceUnlockLockTarget");
		}
		else
		{
			if (_target == null)
			{
				return;
			}
			List<int> list = new List<int>();
			foreach (LockEntry value in singleLocks.Values)
			{
				if (value.Target == _target && singleLocks.TryGetByValue(value, out var key) && !list.Contains(key))
				{
					list.Add(key);
				}
			}
			foreach (LockEntry value2 in sharedLocks.Values)
			{
				if (value2.Target != _target || !sharedLocks.TryGetByValue(value2, out var keys))
				{
					continue;
				}
				foreach (int item in keys)
				{
					if (!list.Contains(item))
					{
						list.Add(item);
					}
				}
			}
			if (list.Count > 0)
			{
				foreach (int item2 in list)
				{
					UnlockRequestServer(item2, _isForceUnlocked: true);
				}
				return;
			}
			Log.Warning("[LockManager] Target is not locked.");
		}
	}

	public void ForceUnlockByChunk(HashSetLong chunks)
	{
		if (!SingletonMonoBehaviour<ConnectionManager>.Instance.IsServer)
		{
			Log.Warning("[LockManager] Only servers can use ForceUnlockByChunk");
			return;
		}
		List<ILockTarget> list = new List<ILockTarget>();
		foreach (long chunk5 in chunks)
		{
			foreach (LockEntry value in singleLocks.Values)
			{
				if (value.Target is TileEntity tileEntity)
				{
					Chunk chunk = tileEntity.GetChunk();
					if ((chunk == null || chunk.Key == chunk5) && !list.Contains(value.Target))
					{
						list.Add(value.Target);
					}
				}
				else if (value.Target is TEFeatureAbs tEFeatureAbs)
				{
					Chunk chunk2 = tEFeatureAbs.Parent?.GetChunk();
					if ((chunk2 == null || chunk2.Key == chunk5) && !list.Contains(value.Target))
					{
						list.Add(value.Target);
					}
				}
			}
			foreach (LockEntry value2 in sharedLocks.Values)
			{
				if (value2.Target is TileEntity tileEntity2)
				{
					Chunk chunk3 = tileEntity2.GetChunk();
					if ((chunk3 == null || chunk3.Key == chunk5) && !list.Contains(value2.Target))
					{
						list.Add(value2.Target);
					}
				}
				else if (value2.Target is TEFeatureAbs tEFeatureAbs2)
				{
					Chunk chunk4 = tEFeatureAbs2.Parent?.GetChunk();
					if ((chunk4 == null || chunk4.Key == chunk5) && !list.Contains(value2.Target))
					{
						list.Add(value2.Target);
					}
				}
			}
		}
		foreach (ILockTarget item in list)
		{
			ForceUnlockLockTarget(item);
		}
	}

	public void ProcessKeepOpen(int _playerId)
	{
		if (SingletonMonoBehaviour<ConnectionManager>.Instance.IsServer)
		{
			RefreshPlayerActive(_playerId);
			if (!playersWithLocks.Contains(_playerId))
			{
				Log.Warning("[LockManager] Keep Open request received but player owns no locks.");
				ForceUnlockByPlayer(_playerId);
			}
		}
	}

	[PublicizedFrom(EAccessModifier.Private)]
	public void RefreshPlayerActive(int playerId)
	{
		if (singleLocks.ContainsKey(playerId) || sharedLocks.ContainsKey(playerId))
		{
			playersWithLocks.Add(playerId);
			keepOpenTimes[playerId] = DateTime.UtcNow;
		}
		else
		{
			playersWithLocks.Remove(playerId);
			keepOpenTimes.Remove(playerId);
		}
	}
}
