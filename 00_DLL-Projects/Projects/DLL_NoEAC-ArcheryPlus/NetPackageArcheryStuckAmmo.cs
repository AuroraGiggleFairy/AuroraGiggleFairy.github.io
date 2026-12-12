using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Scripting;

// Network message that keeps stuck arrows in sync between the server and players.
namespace AGFProjects.ArcheryPlus
{
	[Preserve]
	public class NetPackageArcheryStuckAmmo : NetPackage
	{
		public const byte Snapshot = 1;
		public const byte Upsert = 2;
		public const byte Remove = 3;
		public const byte Pickup = 4;
		public const byte Grant = 5;

		private byte action;
		private int id;
		private string itemName = string.Empty;
		private Vector3 position;
		private Quaternion rotation = Quaternion.identity;
		private readonly List<StuckWire> wires = new List<StuckWire>();

		public override NetPackageDirection PackageDirection => NetPackageDirection.Both;

		internal NetPackageArcheryStuckAmmo SetupSnapshot(List<StuckWire> records)
		{
			Clear();
			action = Snapshot;
			CopyWires(records);
			return this;
		}

		internal NetPackageArcheryStuckAmmo SetupUpsert(List<StuckWire> records)
		{
			Clear();
			action = Upsert;
			CopyWires(records);
			return this;
		}

		internal NetPackageArcheryStuckAmmo SetupRemove(int recordId)
		{
			Clear();
			action = Remove;
			id = recordId;
			return this;
		}

		internal NetPackageArcheryStuckAmmo SetupPickup(int recordId)
		{
			Clear();
			action = Pickup;
			id = recordId;
			return this;
		}

		internal NetPackageArcheryStuckAmmo SetupGrant(string name, Vector3 pose, Quaternion turn)
		{
			Clear();
			action = Grant;
			itemName = name ?? string.Empty;
			position = pose;
			rotation = turn;
			return this;
		}

		public override void read(PooledBinaryReader _reader)
		{
			Clear();
			action = _reader.ReadByte();
			id = _reader.ReadInt32();
			itemName = ReadText(_reader, 80);
			position = new Vector3(_reader.ReadSingle(), _reader.ReadSingle(), _reader.ReadSingle());
			rotation = new Quaternion(_reader.ReadSingle(), _reader.ReadSingle(), _reader.ReadSingle(), _reader.ReadSingle());
			int count = _reader.ReadInt32();
			if (count < 0 || count > 20000)
			{
				return;
			}

			for (int i = 0; i < count; i++)
			{
				wires.Add(ReadWire(_reader));
			}
		}

		public override void write(PooledBinaryWriter _writer)
		{
			base.write(_writer);
			BinaryWriter writer = _writer;
			writer.Write(action);
			writer.Write(id);
			writer.Write(itemName ?? string.Empty);
			writer.Write(position.x);
			writer.Write(position.y);
			writer.Write(position.z);
			writer.Write(rotation.x);
			writer.Write(rotation.y);
			writer.Write(rotation.z);
			writer.Write(rotation.w);
			writer.Write(wires.Count);
			for (int i = 0; i < wires.Count; i++)
			{
				WriteWire(writer, wires[i]);
			}
		}

		public override void ProcessPackage(World _world, GameManager _callbacks)
		{
			try
			{
				int sender = Sender != null ? Sender.entityId : -1;
				StuckAmmo.Receive(action, id, itemName, position, rotation, wires, sender);
			}
			catch (Exception ex)
			{
				Log.Warning("[ArcheryPlus] Stuck ammo packet failed: " + ex.Message);
			}
		}

		private void Clear()
		{
			action = 0;
			id = 0;
			itemName = string.Empty;
			position = Vector3.zero;
			rotation = Quaternion.identity;
			wires.Clear();
		}

		private void CopyWires(List<StuckWire> records)
		{
			if (records == null)
			{
				return;
			}

			for (int i = 0; i < records.Count; i++)
			{
				if (records[i] != null)
				{
					wires.Add(records[i].Copy());
				}
			}
		}

		private static StuckWire ReadWire(PooledBinaryReader reader)
		{
			StuckWire wire = new StuckWire();
			wire.Id = reader.ReadInt32();
			wire.Token = reader.ReadInt32();
			wire.ItemName = ReadText(reader, 80);
			wire.Position = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
			wire.Rotation = new Quaternion(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
			wire.EntityId = reader.ReadInt32();
			wire.LocalPosition = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
			wire.LocalRotation = new Quaternion(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
			wire.Falling = reader.ReadBoolean();
			wire.Bone = ReadText(reader, 80);
			return wire;
		}

		private static void WriteWire(BinaryWriter writer, StuckWire wire)
		{
			writer.Write(wire.Id);
			writer.Write(wire.Token);
			writer.Write(wire.ItemName ?? string.Empty);
			writer.Write(wire.Position.x);
			writer.Write(wire.Position.y);
			writer.Write(wire.Position.z);
			writer.Write(wire.Rotation.x);
			writer.Write(wire.Rotation.y);
			writer.Write(wire.Rotation.z);
			writer.Write(wire.Rotation.w);
			writer.Write(wire.EntityId);
			writer.Write(wire.LocalPosition.x);
			writer.Write(wire.LocalPosition.y);
			writer.Write(wire.LocalPosition.z);
			writer.Write(wire.LocalRotation.x);
			writer.Write(wire.LocalRotation.y);
			writer.Write(wire.LocalRotation.z);
			writer.Write(wire.LocalRotation.w);
			writer.Write(wire.Falling);
			writer.Write(wire.Bone ?? string.Empty);
		}

		private static string ReadText(PooledBinaryReader reader, int max)
		{
			string value = reader.ReadString() ?? string.Empty;
			if (value.Length > max)
			{
				return value.Substring(0, max);
			}

			return value;
		}
	}
}
