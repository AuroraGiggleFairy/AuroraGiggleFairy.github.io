using System.Collections.Generic;
using System.IO;
using UnityEngine.Scripting;

// Network messages for the Storage Laptop, such as queries, pulls and deliveries.
namespace StorageLaptop
{
	[Preserve]
	public abstract class NetPackageStorageLaptop : NetPackage
	{
		private const byte ActionQuery = 1;
		private const byte ActionPull = 2;
		private const byte ActionResult = 3;
		private const byte ActionRelease = 4;
		private const byte ActionConsume = 5;
		private const byte ActionAck = 6;

		private byte action;
		private int requestId;
		private byte status;
		private Vector3i blockPos;
		private Vector3i chestPos;
		private int slot = -1;
		private int quality;
		private int amount;
		private string itemName = string.Empty;
		private int openStorages;
		private int ownedStorages;
		private bool deliver;
		private List<StorageRow> rows = new List<StorageRow>();
		private ItemStack[] items = new ItemStack[0];

		public override NetPackageDirection PackageDirection => NetPackageDirection.Both;

		public NetPackageStorageLaptop SetupQuery(Vector3i pos, int request)
		{
			Clear();
			action = ActionQuery;
			blockPos = pos;
			requestId = request;
			return this;
		}

		public NetPackageStorageLaptop SetupPull(Vector3i pos, int request, string name, int itemQuality, Vector3i fromChest, int fromSlot, int pullAmount)
		{
			Clear();
			action = ActionPull;
			blockPos = pos;
			requestId = request;
			itemName = name ?? string.Empty;
			quality = itemQuality;
			chestPos = fromChest;
			slot = fromSlot;
			amount = pullAmount;
			return this;
		}

		public NetPackageStorageLaptop SetupConsume(Vector3i pos, int request, string name, int itemQuality, Vector3i fromChest, int fromSlot, int pullAmount)
		{
			Clear();
			action = ActionConsume;
			blockPos = pos;
			requestId = request;
			itemName = name ?? string.Empty;
			quality = itemQuality;
			chestPos = fromChest;
			slot = fromSlot;
			amount = pullAmount;
			return this;
		}

		public NetPackageStorageLaptop SetupRelease(Vector3i pos)
		{
			Clear();
			action = ActionRelease;
			blockPos = pos;
			return this;
		}

		public NetPackageStorageLaptop SetupAck(Vector3i pos, int request, ItemStack[] leftovers)
		{
			Clear();
			action = ActionAck;
			blockPos = pos;
			requestId = request;
			items = leftovers ?? new ItemStack[0];
			return this;
		}

		public NetPackageStorageLaptop SetupResult(int request, byte resultStatus, List<StorageRow> resultRows, int openCount, int ownedCount, bool hasDelivery, ItemStack[] delivery)
		{
			Clear();
			action = ActionResult;
			requestId = request;
			status = resultStatus;
			rows = resultRows ?? new List<StorageRow>();
			openStorages = openCount;
			ownedStorages = ownedCount;
			deliver = hasDelivery;
			items = delivery ?? new ItemStack[0];
			return this;
		}

		public override void read(PooledBinaryReader _br)
		{
			action = _br.ReadByte();
			requestId = _br.ReadInt32();
			status = _br.ReadByte();
			blockPos = StreamUtils.ReadVector3i(_br);
			chestPos = StreamUtils.ReadVector3i(_br);
			slot = _br.ReadInt32();
			quality = _br.ReadInt32();
			amount = _br.ReadInt32();
			itemName = _br.ReadString();
			openStorages = _br.ReadInt32();
			ownedStorages = _br.ReadInt32();
			deliver = _br.ReadBoolean();
			int count = _br.ReadInt32();
			if (count < 0 || count > 8000)
			{
				rows = new List<StorageRow>();
				items = new ItemStack[0];
				return;
			}

			rows = new List<StorageRow>(count);
			for (int i = 0; i < count; i++)
			{
				var row = new StorageRow
				{
					ItemName = _br.ReadString(),
					Quality = _br.ReadInt32(),
					Count = _br.ReadInt32(),
					Locked = _br.ReadBoolean(),
					ChestPos = StreamUtils.ReadVector3i(_br),
					ChestBlock = _br.ReadString(),
					Distance = _br.ReadInt32(),
					HasDurability = _br.ReadBoolean(),
					DurabilityFill = _br.ReadSingle(),
					Slot = _br.ReadInt32()
				};
				if (_br.ReadBoolean())
				{
					row.Display = new ItemValue();
					row.Display.Read(_br);
				}

				rows.Add(row);
			}

			items = GameUtils.ReadItemStack(_br) ?? new ItemStack[0];
		}

		public override void write(PooledBinaryWriter _bw)
		{
			base.write(_bw);
			BinaryWriter writer = _bw;
			writer.Write(action);
			writer.Write(requestId);
			writer.Write(status);
			StreamUtils.Write(writer, blockPos);
			StreamUtils.Write(writer, chestPos);
			writer.Write(slot);
			writer.Write(quality);
			writer.Write(amount);
			writer.Write(itemName ?? string.Empty);
			writer.Write(openStorages);
			writer.Write(ownedStorages);
			writer.Write(deliver);
			int count = rows != null ? rows.Count : 0;
			writer.Write(count);
			for (int i = 0; i < count; i++)
			{
				StorageRow row = rows[i];
				writer.Write(row.ItemName ?? string.Empty);
				writer.Write(row.Quality);
				writer.Write(row.Count);
				writer.Write(row.Locked);
				StreamUtils.Write(writer, row.ChestPos);
				writer.Write(row.ChestBlock ?? string.Empty);
				writer.Write(row.Distance);
				writer.Write(row.HasDurability);
				writer.Write(row.DurabilityFill);
				writer.Write(row.Slot);
				bool hasDisplay = row.Display != null && !row.Display.IsEmpty();
				writer.Write(hasDisplay);
				if (hasDisplay)
				{
					row.Display.Write(_bw);
				}
			}

			GameUtils.WriteItemStack(_bw, items ?? new ItemStack[0]);
		}

		public static void Submit(NetPackageStorageLaptop package)
		{
			ConnectionManager manager = SingletonMonoBehaviour<ConnectionManager>.Instance;
			if (package == null || manager == null)
			{
				return;
			}

			if (manager.IsServer)
			{
				package.HandleServer(GameManager.Instance?.World);
				return;
			}

			manager.SendToServer(package);
		}

		public override void ProcessPackage(World _world, GameManager _callbacks)
		{
			ConnectionManager manager = SingletonMonoBehaviour<ConnectionManager>.Instance;
			if (manager != null && manager.IsServer)
			{
				if (action != ActionResult)
				{
					HandleServer(_world);
				}

				return;
			}

			if (action == ActionResult)
			{
				StorageLaptopWindow.Receive(requestId, status, rows, openStorages, ownedStorages, deliver, items);
			}
		}

		// 3.2 NetPackage.GetLength. Not an override: 3.3 removed that method. PackageEmit adds the override on 3.2.
		public int GetLength()
		{
			int length = 96 + (itemName != null ? itemName.Length * 2 : 0);
			length += items != null ? items.Length * 128 : 0;
			if (rows != null)
			{
				foreach (StorageRow row in rows)
				{
					length += 80;
					length += row.ItemName != null ? row.ItemName.Length * 2 : 0;
					length += row.ChestBlock != null ? row.ChestBlock.Length * 2 : 0;
					if (row.Display != null)
					{
						length += 256;
					}
				}
			}

			return length;
		}

		private void Clear()
		{
			action = 0;
			requestId = 0;
			status = 0;
			blockPos = Vector3i.zero;
			chestPos = Vector3i.zero;
			slot = -1;
			quality = 0;
			amount = 0;
			itemName = string.Empty;
			openStorages = 0;
			ownedStorages = 0;
			deliver = false;
			rows = new List<StorageRow>();
			items = new ItemStack[0];
		}

		private void HandleServer(World world)
		{
			EntityPlayer player = Player(world);
			if (action == ActionAck)
			{
				StorageService.AckDelivery(world, player, requestId, items);
				return;
			}

			if (player == null || world == null || !(world.GetBlock(blockPos).Block is BlockStorageLaptop))
			{
				return;
			}

			if (action == ActionRelease)
			{
				StorageService.Release(world, blockPos, player.entityId);
				return;
			}

			if (!StorageService.WithinReach(player, blockPos))
			{
				Reply(world, player, StorageService.StatusTooFar, null, false);
				return;
			}

			if (!BlockStorageLaptop.IsPoweredAt(world, blockPos))
			{
				StorageService.Release(world, blockPos, player.entityId);
				Reply(world, player, StorageService.StatusNoPower, null, false);
				return;
			}

			if (!StorageService.TryClaim(world, blockPos, player.entityId))
			{
				Reply(world, player, StorageService.StatusInUse, null, false);
				return;
			}

			if ((action == ActionPull || action == ActionConsume) && StorageService.DeliveryBusy(player.entityId))
			{
				Reply(world, player, StorageService.StatusWait, null, false);
				return;
			}

			bool hasDelivery = false;
			ItemStack[] delivery = null;
			if (action == ActionPull)
			{
				StorageService.Pull(world, blockPos, player, itemName, quality, chestPos, slot, amount, out List<ItemStack> grants);
				if (grants.Count > 0)
				{
					StorageService.HoldDelivery(player.entityId, requestId, blockPos, grants);
					delivery = grants.ToArray();
					hasDelivery = true;
				}
			}
			else if (action == ActionConsume)
			{
				StorageService.Consume(world, blockPos, player, itemName, quality, chestPos, slot, amount);
			}

			Reply(world, player, StorageService.StatusOk, delivery, hasDelivery);
		}

		private void Reply(World world, EntityPlayer player, byte resultStatus, ItemStack[] delivery, bool hasDelivery)
		{
			List<StorageRow> resultRows = new List<StorageRow>();
			int openCount = 0;
			int ownedCount = 0;
			if (resultStatus == StorageService.StatusOk || resultStatus == StorageService.StatusWait)
			{
				resultRows = StorageService.Scan(world, blockPos, player, out openCount, out ownedCount);
			}

			SendResult(player, requestId, resultStatus, resultRows, openCount, ownedCount, hasDelivery, delivery);
		}

		// Remote players arrive with Sender set. Single player and the listen host run this on the server with no sender.
		private EntityPlayer Player(World world)
		{
			if (world == null)
			{
				return null;
			}

			int senderId = Sender != null ? Sender.entityId : -1;
			if (senderId < 0)
			{
				senderId = world.GetPrimaryPlayerId();
			}

			return world.GetEntity(senderId) as EntityPlayer;
		}

		private static void SendResult(EntityPlayer player, int request, byte resultStatus, List<StorageRow> resultRows, int openCount, int ownedCount, bool hasDelivery, ItemStack[] delivery)
		{
			if (player == null)
			{
				return;
			}

			if (player is EntityPlayerLocal)
			{
				StorageLaptopWindow.Receive(request, resultStatus, resultRows, openCount, ownedCount, hasDelivery, delivery);
				return;
			}

			SingletonMonoBehaviour<ConnectionManager>.Instance.SendPackage(
				PackageEmit.Take<NetPackageStorageLaptop>().SetupResult(request, resultStatus, resultRows, openCount, ownedCount, hasDelivery, delivery),
				false,
				player.entityId);
		}
	}
}
