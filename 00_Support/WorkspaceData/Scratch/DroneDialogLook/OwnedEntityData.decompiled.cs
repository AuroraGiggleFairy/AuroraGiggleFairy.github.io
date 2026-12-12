using UnityEngine;
using UnityEngine.Scripting;

[Preserve]
public class OwnedEntityData
{
	public int Id = -1;

	public int ClassId = -1;

	public Vector3 LastKnownPosition;

	[PublicizedFrom(EAccessModifier.Private)]
	public ushort saveFlags;

	[PublicizedFrom(EAccessModifier.Private)]
	public const ushort cHasLastKnownPosition = 1;

	public bool hasLastKnownPosition => (saveFlags & 1) > 0;

	public OwnedEntityData()
	{
	}

	public OwnedEntityData(Entity _entity)
	{
		Id = _entity.entityId;
		ClassId = _entity.entityClass;
	}

	public OwnedEntityData(int _entityId, int _classId)
	{
		Id = _entityId;
		ClassId = _classId;
	}

	public void SetLastKnownPosition(Vector3 pos)
	{
		LastKnownPosition = pos;
		saveFlags |= 1;
	}

	public void ClearLastKnownPostition()
	{
		LastKnownPosition = Vector3.zero;
		saveFlags = (ushort)(saveFlags & -2);
	}

	public void Read(PooledBinaryReader _br)
	{
		Id = _br.ReadInt32();
		ClassId = _br.ReadInt32();
		saveFlags = _br.ReadUInt16();
		if ((saveFlags & 1) > 0)
		{
			LastKnownPosition.x = _br.ReadInt32();
			LastKnownPosition.y = _br.ReadInt32();
			LastKnownPosition.z = _br.ReadInt32();
		}
	}

	public void Write(PooledBinaryWriter _bw)
	{
		_bw.Write(Id);
		_bw.Write(ClassId);
		_bw.Write(saveFlags);
		if ((saveFlags & 1) > 0)
		{
			_bw.Write((int)LastKnownPosition.x);
			_bw.Write((int)LastKnownPosition.y);
			_bw.Write((int)LastKnownPosition.z);
		}
	}

	public override string ToString()
	{
		return $"entityId: {Id} classId: {ClassId}";
	}
}
