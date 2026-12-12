using System.IO;
using Platform;

// Network message that tells the server or client when an admin turns debug mode on or off.
public class NetPackageAdminDebugMode : NetPackage
{
	private bool _enabled;

	public NetPackageAdminDebugMode Setup(bool enabled)
	{
		_enabled = enabled;
		return this;
	}

	public override void read(PooledBinaryReader _reader)
	{
		_enabled = _reader.ReadBoolean();
	}

	public override void write(PooledBinaryWriter _writer)
	{
		base.write(_writer);
		((BinaryWriter)_writer).Write(_enabled);
	}

	public override void ProcessPackage(World _world, GameManager _callbacks)
	{
		ConnectionManager manager = SingletonMonoBehaviour<ConnectionManager>.Instance;
		if (manager == null || !manager.IsServer)
		{
			return;
		}

		ClientInfo sender = Sender;
		if (sender == null || !AdminDebug.IsAdminClient(sender))
		{
			return;
		}

		AdminDebug.SetRemote(sender.InternalId, _enabled);
	}
}
