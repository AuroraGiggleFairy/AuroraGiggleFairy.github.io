using UnityEngine;
using UnityEngine.Scripting;

[Preserve]
public class NetPackageTileEntity : NetPackage
{
	[PublicizedFrom(EAccessModifier.Private)]
	public const int MaxPackageSize = 65535;

	[PublicizedFrom(EAccessModifier.Private)]
	public byte handle;

	[PublicizedFrom(EAccessModifier.Private)]
	public Vector3i teWorldPos;

	[PublicizedFrom(EAccessModifier.Private)]
	public int teBlockId;

	[PublicizedFrom(EAccessModifier.Private)]
	public PooledExpandableMemoryStream ms = MemoryPools.poolMemoryStream.AllocSync(_bReset: true);

	public NetPackageTileEntity Setup(TileEntity _te, StreamModeWrite _eStreamMode)
	{
		return Setup(_te, _eStreamMode, byte.MaxValue);
	}

	public NetPackageTileEntity Setup(TileEntity _te, StreamModeWrite _eStreamMode, byte _handle)
	{
		handle = _handle;
		teWorldPos = _te.ToWorldPos();
		teBlockId = _te.blockValue.type;
		using (PooledBinaryWriter pooledBinaryWriter = MemoryPools.poolBinaryWriter.AllocSync(_bReset: false))
		{
			pooledBinaryWriter.SetBaseStream(ms);
			_te.write(pooledBinaryWriter, _eStreamMode);
		}
		if (ms.Length > 65535)
		{
			Log.Warning($"[NetPackageTileEntity] Oversized TE payload: {ms.Length}B for {_te.GetTileEntityType()} at {teWorldPos}.");
		}
		return this;
	}

	[PublicizedFrom(EAccessModifier.Protected)]
	~NetPackageTileEntity()
	{
		MemoryPools.poolMemoryStream.FreeSync(ms);
	}

	public override void read(PooledBinaryReader _br)
	{
		handle = _br.ReadByte();
		teWorldPos = StreamUtils.ReadVector3i(_br);
		teBlockId = _br.ReadInt32();
		int length = _br.ReadInt32();
		StreamUtils.StreamCopy(_br.BaseStream, ms, length);
	}

	public override void write(PooledBinaryWriter _bw)
	{
		base.write(_bw);
		_bw.Write(handle);
		StreamUtils.Write(_bw, teWorldPos);
		_bw.Write(teBlockId);
		_bw.Write((int)ms.Length);
		ms.WriteTo(_bw.BaseStream);
	}

	public override void ProcessPackage(World _world, GameManager _callbacks)
	{
		if (_world == null)
		{
			return;
		}
		TileEntity tileEntity = _world.GetTileEntity(teWorldPos);
		if (tileEntity == null)
		{
			return;
		}
		if (_world.GetBlock(teWorldPos).type != teBlockId)
		{
			Log.Warning("[NetPackageTileEntity] Block type changed. Dropping package.");
			return;
		}
		tileEntity.SetHandle(handle);
		using (PooledBinaryReader pooledBinaryReader = MemoryPools.poolBinaryReader.AllocSync(_bReset: false))
		{
			lock (ms)
			{
				pooledBinaryReader.SetBaseStream(ms);
				ms.Position = 0L;
				tileEntity.read(pooledBinaryReader, _world.IsRemote() ? StreamModeRead.FromServer : StreamModeRead.FromClient);
			}
		}
		tileEntity.NotifyListeners();
		if (SingletonMonoBehaviour<ConnectionManager>.Instance.IsServer)
		{
			tileEntity.SetChunkModified();
			Vector3? entitiesInRangeOfWorldPos = tileEntity.ToWorldCenterPos();
			if (entitiesInRangeOfWorldPos.Value == Vector3.zero)
			{
				entitiesInRangeOfWorldPos = null;
			}
			SingletonMonoBehaviour<ConnectionManager>.Instance.SendPackage(NetPackageManager.GetPackage<NetPackageTileEntity>().Setup(tileEntity, StreamModeWrite.ToClient, handle), _onlyClientsAttachedToAnEntity: true, -1, -1, -1, entitiesInRangeOfWorldPos);
		}
	}
}
