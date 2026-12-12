using System.IO;

// Network message where a client says it has Lockable Stations installed.
namespace LockableWorkstations
{
	public class NetPackageLockableWorkstationsClientHello : NetPackage
	{
		private int _entityId = -1;
		private string _userCombined = string.Empty;

		public NetPackageLockableWorkstationsClientHello Setup(int entityId, string userCombined)
		{
			_entityId = entityId;
			_userCombined = userCombined ?? string.Empty;
			return this;
		}

		public override void read(PooledBinaryReader reader)
		{
			_entityId = reader.ReadInt32();
			_userCombined = reader.ReadString();
		}

		public override void write(PooledBinaryWriter writer)
		{
			base.write(writer);
			((BinaryWriter)writer).Write(_entityId);
			((BinaryWriter)writer).Write(_userCombined ?? string.Empty);
		}

		public override void ProcessPackage(World world, GameManager callbacks)
		{
			_ = callbacks;
			ConnectionManager manager = SingletonMonoBehaviour<ConnectionManager>.Instance;
			if (manager == null || !manager.IsServer || Sender == null || Sender.entityId < 0)
			{
				return;
			}

			string userCombined = Sender.InternalId?.CombinedString ?? string.Empty;
			LockableWorkstationHybridRouting.MarkClientCapability(Sender.entityId, userCombined);
			World serverWorld = world ?? GameManager.Instance?.World;
			LockableWorkstationHelpers.SyncAllStatesToPlayer(serverWorld, Sender.entityId);
		}

	}
}
