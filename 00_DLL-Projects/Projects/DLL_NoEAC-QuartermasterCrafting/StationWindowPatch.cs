using System.IO;
using HarmonyLib;

// Quartermaster station window: tells the server when a crafting station window opens or closes.
namespace QuartermasterCrafting
{
	// Reports a crafting station window opening to the server.
	[HarmonyPatch(typeof(XUiC_WorkstationWindowGroup), nameof(XUiC_WorkstationWindowGroup.OnOpen))]
	internal static class StationWindowOpenPatch
	{
		private static void Postfix(XUiC_WorkstationWindowGroup __instance)
		{
			StationWindowNotice.Report(__instance, true);
		}
	}

	// Reports a crafting station window closing to the server.
	[HarmonyPatch(typeof(XUiC_WorkstationWindowGroup), nameof(XUiC_WorkstationWindowGroup.OnClose))]
	internal static class StationWindowClosePatch
	{
		private static void Postfix(XUiC_WorkstationWindowGroup __instance)
		{
			StationWindowNotice.Report(__instance, false);
		}
	}

	internal static class StationWindowNotice
	{
		public static void Report(XUiC_WorkstationWindowGroup window, bool open)
		{
			TileEntity tile = window?.WorkstationData?.TileEntity;
			EntityPlayer player = window?.xui?.playerUI?.entityPlayer;
			if (tile == null || player == null)
			{
				return;
			}

			Vector3i pos = tile.ToWorldPos();
			ConnectionManager manager = SingletonMonoBehaviour<ConnectionManager>.Instance;
			if (manager == null)
			{
				return;
			}

			if (manager.IsServer)
			{
				StationWindows.Set(player.entityId, pos, open);
				return;
			}

			manager.SendToServer(PackageEmit.Take<NetPackageQuartermasterStation>().Setup(pos, open));
		}
	}

	[UnityEngine.Scripting.Preserve]
	public abstract class NetPackageQuartermasterStation : NetPackage
	{
		private int x;
		private int y;
		private int z;
		private bool open;

		public override NetPackageDirection PackageDirection => NetPackageDirection.ToServer;

		public NetPackageQuartermasterStation Setup(Vector3i pos, bool open)
		{
			x = pos.x;
			y = pos.y;
			z = pos.z;
			this.open = open;
			return this;
		}

		public override void read(PooledBinaryReader reader)
		{
			x = reader.ReadInt32();
			y = reader.ReadInt32();
			z = reader.ReadInt32();
			open = reader.ReadBoolean();
		}

		public override void write(PooledBinaryWriter writer)
		{
			base.write(writer);
			BinaryWriter raw = writer;
			raw.Write(x);
			raw.Write(y);
			raw.Write(z);
			raw.Write(open);
		}

		public int GetLength()
		{
			return 13;
		}

		public override void ProcessPackage(World world, GameManager callbacks)
		{
			if (world == null || Sender == null || !SingletonMonoBehaviour<ConnectionManager>.Instance.IsServer)
			{
				return;
			}

			if (world.GetEntity(Sender.entityId) as EntityPlayer == null)
			{
				return;
			}

			StationWindows.Set(Sender.entityId, new Vector3i(x, y, z), open);
		}
	}
}
