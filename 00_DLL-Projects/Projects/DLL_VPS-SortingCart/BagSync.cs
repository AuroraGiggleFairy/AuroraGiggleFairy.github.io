using System.IO;
using UnityEngine.Scripting;

// Sorting Cart bag sync: sends bag slots between server and owner.
namespace SortingCart
{
	internal static class BagSync
	{
		internal static void SendSlots(EntityPlayer player, ItemStack[] slots, int sourceEntityId, bool replaceAll, int token = 0)
		{
			if (player is EntityPlayerLocal || slots == null)
			{
				return;
			}

			ConnectionManager manager = SingletonMonoBehaviour<ConnectionManager>.Instance;
			if (manager == null || !manager.IsServer)
			{
				return;
			}

			ChatWire.SendSlots(player, slots, sourceEntityId, replaceAll, token);
		}

		internal static void SendToOwner(EntityPlayer player, Bag bag, int sourceEntityId = 0)
		{
			if (player is EntityPlayerLocal || bag == null)
			{
				return;
			}

			ConnectionManager manager = SingletonMonoBehaviour<ConnectionManager>.Instance;
			if (manager == null || !manager.IsServer)
			{
				return;
			}

			SendSlots(player, CloneSlots(BagAccess.GetSlots(bag)), sourceEntityId, true, 0);
		}

		internal static ItemStack[] CloneSlots(ItemStack[] source)
		{
			if (source == null)
			{
				return null;
			}

			ItemStack[] copy = new ItemStack[source.Length];
			for (int i = 0; i < source.Length; i++)
			{
				copy[i] = (source[i] ?? ItemStack.Empty).Clone();
			}

			return copy;
		}

		internal static void RefreshSortButtons(XUi xui)
		{
			if (xui == null)
			{
				return;
			}

			var controls = xui.GetChildrenByType<XUiC_ContainerStandardControls>();
			if (controls == null)
			{
				return;
			}

			for (int i = 0; i < controls.Count; i++)
			{
				XUiController btn = controls[i]?.GetChildById("btnSortingCartSort");
				if (btn?.ViewComponent == null)
				{
					continue;
				}

				btn.ViewComponent.IsVisible = true;
			}
		}
	}

	[Preserve]
	public abstract class NetPackageSortingCartBag : NetPackage
	{
		private ItemStack[] slots;
		private int sourceEntityId;
		private bool replaceAll;
		private int token;

		public override NetPackageDirection PackageDirection => NetPackageDirection.ToClient;

		internal NetPackageSortingCartBag Setup(ItemStack[] source, int entityId = 0, bool replace = false, int requestToken = 0)
		{
			slots = BagSync.CloneSlots(source) ?? new ItemStack[0];
			sourceEntityId = entityId;
			replaceAll = replace;
			token = requestToken;
			return this;
		}

		public override void read(PooledBinaryReader reader)
		{
			sourceEntityId = reader.ReadInt32();
			replaceAll = reader.ReadBoolean();
			token = reader.ReadInt32();
			slots = GameUtils.ReadItemStack(reader) ?? new ItemStack[0];
		}

		public override void write(PooledBinaryWriter writer)
		{
			base.write(writer);
			BinaryWriter raw = writer;
			raw.Write(sourceEntityId);
			raw.Write(replaceAll);
			raw.Write(token);
			GameUtils.WriteItemStack(writer, slots ?? new ItemStack[0]);
		}

		public override void ProcessPackage(World world, GameManager callbacks)
		{
			_ = callbacks;
			if (world == null || slots == null)
			{
				return;
			}

			EntityPlayerLocal local = world.GetPrimaryPlayer();
			if (local == null)
			{
				return;
			}

			if (sourceEntityId != 0)
			{
				ApplyEntityBag(world, local, sourceEntityId, slots, replaceAll, token);
				return;
			}

			if (local.bag == null)
			{
				return;
			}

			ItemStack[] applied = BagLedger.ClientAccept(local, 0, slots, replaceAll, token, local.bag, out ItemStack[] leftovers);
			if (applied == null)
			{
				return;
			}

			if (BagAccess.GetSlots(local.bag) == null || BagAccess.GetSlots(local.bag).Length != applied.Length)
			{
				SortingCartApi.MarkSortFinished();
				return;
			}

			BagAccess.SetSlots(local.bag, applied);
			local.bPlayerStatsChanged = true;
			SortingCartApi.MarkSortFinished();
			if (!replaceAll)
			{
				BagLedger.SendAck(leftovers);
			}
		}

		private static void ApplyEntityBag(World world, EntityPlayerLocal local, int entityId, ItemStack[] slots, bool replaceAll, int token)
		{
			Entity entity = world.GetEntity(entityId);
			Bag bag = null;
			if (entity is EntityVehicle vehicle)
			{
				bag = vehicle.bag;
			}
			else if (entity is EntityDrone drone)
			{
				bag = drone.bag;
			}

			XUi xui = local.PlayerUI?.xui;
			XUiC_BagStorageWindowGroup group = null;
			if (xui?.playerUI?.windowManager != null && !string.IsNullOrEmpty(XUiC_BagStorageWindowGroup.ID))
			{
				group = xui.FindWindowGroupByName(XUiC_BagStorageWindowGroup.ID)
					?.GetChildByType<XUiC_BagStorageWindowGroup>();
				if (group != null && (group.Entity == null || group.Entity.entityId != entityId))
				{
					group = null;
				}
			}

			Bag windowBag = group?.Bag;
			Bag acceptFrom = windowBag ?? bag;
			ItemStack[] applied = BagLedger.ClientAccept(local, entityId, slots, replaceAll, token, acceptFrom, out ItemStack[] leftovers);
			if (applied == null)
			{
				return;
			}

			bool wrote = false;
			if (bag != null && !ReferenceEquals(bag, windowBag))
			{
				wrote |= ApplySlotsInPlace(bag, applied);
			}

			if (windowBag != null)
			{
				// SetSlots raises the window callback, which refreshes the
				// slots on screen and sends this bag back to the server.
				wrote |= ApplySlotsInPlace(windowBag, applied);
			}

			if (!wrote)
			{
				SortingCartApi.MarkSortFinished();
				return;
			}

			SortingCartApi.MarkSortFinished();
			if (!replaceAll)
			{
				BagLedger.SendAck(leftovers);
			}
		}

		private static bool ApplySlotsInPlace(Bag bag, ItemStack[] slots)
		{
			ItemStack[] current = BagAccess.GetSlots(bag);
			if (current == null || slots == null || current.Length != slots.Length)
			{
				return false;
			}

			BagAccess.SetSlots(bag, slots);
			return true;
		}

		public int GetLength()
		{
			return 20 + (slots == null ? 0 : slots.Length * 48);
		}
	}

	[Preserve]
	public abstract class NetPackageSortingCartSortRequest : NetPackage
	{
		private byte mode;
		private int entityId;
		private int token;
		private ItemStack[] slots;

		public override NetPackageDirection PackageDirection => NetPackageDirection.ToServer;

		internal NetPackageSortingCartSortRequest Setup(byte sourceMode, int sourceEntityId, ItemStack[] sourceSlots, int requestToken = 0)
		{
			mode = sourceMode;
			entityId = sourceEntityId;
			token = requestToken;
			slots = BagSync.CloneSlots(sourceSlots) ?? new ItemStack[0];
			return this;
		}

		public override void read(PooledBinaryReader reader)
		{
			mode = reader.ReadByte();
			entityId = reader.ReadInt32();
			token = reader.ReadInt32();
			slots = GameUtils.ReadItemStack(reader) ?? new ItemStack[0];
		}

		public override void write(PooledBinaryWriter writer)
		{
			base.write(writer);
			BinaryWriter raw = writer;
			raw.Write(mode);
			raw.Write(entityId);
			raw.Write(token);
			GameUtils.WriteItemStack(writer, slots ?? new ItemStack[0]);
		}

		public override void ProcessPackage(World world, GameManager callbacks)
		{
			_ = callbacks;
			if (world == null || Sender == null)
			{
				return;
			}

			if (!(world.GetEntity(Sender.entityId) is EntityPlayer player))
			{
				return;
			}

			if (mode == 2)
			{
				BagLedger.Ack(player, slots);
				return;
			}

			if (mode == 0)
			{
				SortingCartApi.SortBackpackSnapshot(player, slots, token);
				return;
			}

			Entity target = world.GetEntity(entityId);
			if (target?.bag == null)
			{
				return;
			}

			SortOperations.SortFromBag(target.bag, new Vector3i(target.position), player, target, slots, token);
		}

		public int GetLength()
		{
			return 24 + (slots == null ? 0 : slots.Length * 48);
		}
	}
}
