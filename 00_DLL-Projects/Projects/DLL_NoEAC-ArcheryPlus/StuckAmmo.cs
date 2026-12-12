using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using HarmonyLib;
using InControl;
using UnityEngine;

namespace AGFProjects.ArcheryPlus
{
	/// <summary>
	/// Arrows and bolts that stick stay until someone picks them up.
	/// The host keeps the record. Clients only show the mesh.
	/// A stuck mesh pulses from its normal look to magenta and back. The round on the weapon does not.
	/// </summary>
	internal static class StuckAmmo
	{
		private const int RecordCap = 5000;
		private const float SurfaceWait = 2f;
		private const float StickReach = 0.45f;
		private const float FallStep = 0.05f;
		private const float FallSend = 0.15f;
		private const float MeshScan = 0.5f;
		private const int SurfaceLooks = 32;
		private const int SurfaceRays = 8;
		private const int RayMask = -538751005;
		private const int RayHitMask = 80;

		private static readonly Dictionary<int, Record> ById = new Dictionary<int, Record>();
		private static readonly Dictionary<Transform, int> ByTransform = new Dictionary<Transform, int>();
		private static readonly Dictionary<int, int> TokenToTemp = new Dictionary<int, int>();

		private static readonly HashSet<int> PendingPickup = new HashSet<int>();

		private static readonly List<int> JoinIds = new List<int>();

		private static readonly List<float> JoinAt = new List<float>();
		private static readonly List<StuckWire> SendBuffer = new List<StuckWire>();
		private static readonly List<Record> FallingOnes = new List<Record>();
		private static readonly List<Record> EntityOnes = new List<Record>();
		private static readonly List<Record> RestingOnes = new List<Record>();
		private static readonly List<Record> ShownOnes = new List<Record>();
		private static readonly List<Record> UnpulsedOnes = new List<Record>();
		private static readonly Color Magenta = new Color(1f, 0f, 1f, 1f);

		private static Transform holder;
		private static Material pulseMaterial;
		private static bool pulseShaderWarned;
		private static object vanillaProjectiles;
		private static System.Reflection.MethodInfo vanillaRemove;
		private static int nextId;
		private static int nextTemp = -1;
		private static bool ready;
		private static bool dirty;
		private static bool loggedFull;
		private static float fallClock;
		private static float fallSendClock;
		private static float meshClock;
		private static int restingCursor;
		private static float saveClock;
		private const float SaveEvery = 5f;
		private static readonly List<Record> RefreshQueue = new List<Record>();
		private static int refreshCursor;
		private const int RefreshPerFrame = 64;
		private static RaycastHit[] lookHits = new RaycastHit[64];

		private sealed class Record
		{
			public int Id;
			public int Token;
			public string ItemName;
			public Vector3 Position;
			public Quaternion Rotation = Quaternion.identity;
			public int EntityId = -1;
			public Vector3 LocalPosition;
			public Quaternion LocalRotation = Quaternion.identity;
			public bool Falling;
			public string Bone = string.Empty;
			public Vector3 FallVelocity;
			public float FallTime;
			public float VoidCheck = 0.5f;
			public float NextCheck;
			public int Misses;
			public bool SeenSupport;
			public Transform Mesh;
			public bool OwnsHandle;
			public bool SpawnWarned;
			public bool Pulsed;
			public AssetManagement.InstanceHandle<GameObject> Handle;
			public int FallingSlot = -1;
			public int EntitySlot = -1;
			public int RestingSlot = -1;
			public int ShownSlot = -1;
			public int UnpulsedSlot = -1;
			// Cached per arrow so the every-tick loops don't call GetComponent each frame.
			public Transform BodyMesh;
			public Rigidbody Body;
			public Transform PulseMesh;
			public StuckPulse Pulse;
		}

		// Returns the arrow mesh's Rigidbody, looking it up only when the mesh changed or no body was found yet.
		private static Rigidbody CachedBody(Record record, Transform mesh)
		{
			if (mesh == null)
			{
				return null;
			}

			if (record.BodyMesh != mesh || record.Body == null)
			{
				record.BodyMesh = mesh;
				record.Body = mesh.GetComponent<Rigidbody>();
			}

			return record.Body;
		}

		// Returns the arrow mesh's StuckPulse, looking it up only when the mesh changed or no pulse was found yet.
		private static StuckPulse CachedPulse(Record record, Transform mesh)
		{
			if (mesh == null)
			{
				return null;
			}

			if (record.PulseMesh != mesh || record.Pulse == null)
			{
				record.PulseMesh = mesh;
				record.Pulse = mesh.GetComponent<StuckPulse>();
			}

			return record.Pulse;
		}

		private enum Lane
		{
			Falling,
			Entity,
			Resting,
			Shown,
			Unpulsed
		}

		private static List<Record> LaneList(Lane lane)
		{
			switch (lane)
			{
				case Lane.Falling:
					return FallingOnes;
				case Lane.Entity:
					return EntityOnes;
				case Lane.Resting:
					return RestingOnes;
				case Lane.Shown:
					return ShownOnes;
				default:
					return UnpulsedOnes;
			}
		}

		private static int LaneSlot(Record record, Lane lane)
		{
			switch (lane)
			{
				case Lane.Falling:
					return record.FallingSlot;
				case Lane.Entity:
					return record.EntitySlot;
				case Lane.Resting:
					return record.RestingSlot;
				case Lane.Shown:
					return record.ShownSlot;
				default:
					return record.UnpulsedSlot;
			}
		}

		private static void SetLaneSlot(Record record, Lane lane, int slot)
		{
			switch (lane)
			{
				case Lane.Falling:
					record.FallingSlot = slot;
					break;
				case Lane.Entity:
					record.EntitySlot = slot;
					break;
				case Lane.Resting:
					record.RestingSlot = slot;
					break;
				case Lane.Shown:
					record.ShownSlot = slot;
					break;
				default:
					record.UnpulsedSlot = slot;
					break;
			}
		}

		private static void LaneAdd(Record record, Lane lane)
		{
			if (record == null || LaneSlot(record, lane) >= 0)
			{
				return;
			}

			List<Record> list = LaneList(lane);
			SetLaneSlot(record, lane, list.Count);
			list.Add(record);
		}

		private static void LaneDrop(Record record, Lane lane)
		{
			if (record == null)
			{
				return;
			}

			List<Record> list = LaneList(lane);
			int index = LaneSlot(record, lane);
			if (index < 0 || index >= list.Count || list[index] != record)
			{
				SetLaneSlot(record, lane, -1);
				return;
			}

			int last = list.Count - 1;
			Record moved = list[last];
			list[index] = moved;
			SetLaneSlot(moved, lane, index);
			list.RemoveAt(last);
			SetLaneSlot(record, lane, -1);
			if (lane == Lane.Resting && restingCursor > list.Count)
			{
				restingCursor = list.Count;
			}
		}

		private static void Classify(Record record)
		{
			if (record == null)
			{
				return;
			}

			if (!ById.TryGetValue(record.Id, out Record stored) || stored != record)
			{
				LaneDrop(record, Lane.Falling);
				LaneDrop(record, Lane.Entity);
				LaneDrop(record, Lane.Resting);
				return;
			}

			if (record.Falling)
			{
				LaneAdd(record, Lane.Falling);
				LaneDrop(record, Lane.Entity);
				LaneDrop(record, Lane.Resting);
				return;
			}

			if (record.EntityId > 0)
			{
				LaneDrop(record, Lane.Falling);
				LaneAdd(record, Lane.Entity);
				LaneDrop(record, Lane.Resting);
				return;
			}

			LaneDrop(record, Lane.Falling);
			LaneDrop(record, Lane.Entity);
			LaneAdd(record, Lane.Resting);
		}

		private static void SyncMesh(Record record)
		{
			if (record == null)
			{
				return;
			}

			if (record.Mesh != null)
			{
				LaneAdd(record, Lane.Shown);
			}
			else
			{
				LaneDrop(record, Lane.Shown);
			}

			if (!GameManager.IsDedicatedServer && record.Mesh != null && !record.Pulsed)
			{
				LaneAdd(record, Lane.Unpulsed);
			}
			else
			{
				LaneDrop(record, Lane.Unpulsed);
			}
		}

		internal static bool IsTracked(Transform mesh)
		{
			return mesh != null && ByTransform.ContainsKey(mesh);
		}

		internal static bool IsArchery(ProjectileMoveScript shot)
		{
			return shot != null && IsArcheryItem(shot.itemProjectile);
		}

		internal static void Tick()
		{
			World world = GameManager.Instance != null ? GameManager.Instance.World : null;
			if (world == null)
			{
				return;
			}

			float dt = Time.deltaTime;
			if (IsServer())
			{
				EnsureLoaded();
				KeepOnEntities(world);
				StepFalls(world, dt);
				CheckSurfaces(world);
				SendFallingPoses(dt);
				SendDueJoins();
				saveClock += dt;
				if (dirty && saveClock >= SaveEvery)
				{
					saveClock = 0f;
					WriteFile();
				}
			}

			if (!GameManager.IsDedicatedServer)
			{
				meshClock += dt;
				RefreshMeshes(world);
				PlaceMeshes();
				Pulse();
			}
		}

		internal static void OnVanillaStick(ProjectileMoveScript shot)
		{
			if (shot == null || !IsArchery(shot))
			{
				return;
			}

			Transform mesh = shot.transform;
			if (IsTracked(mesh))
			{
				if (IsServer() && ByTransform.TryGetValue(mesh, out int existing) && ById.TryGetValue(existing, out Record record))
				{
					ReadPose(record, mesh);
					record.Falling = false;
					record.Misses = 0;
					Classify(record);
					SaveSoon(true);
					Broadcast(record);
				}

				return;
			}

			if (IsServer() && shot.firingEntity != null && shot.firingEntity.isEntityRemote)
			{
				return;
			}

			if (ById.Count >= RecordCap)
			{
				if (!loggedFull)
				{
					loggedFull = true;
					Log.Warning("[ArcheryPlus] Stuck ammo list is full. Extra arrows are not being kept.");
				}

				return;
			}

			Record created = new Record();
			created.ItemName = shot.itemProjectile.Name;
			ReadPose(created, mesh);
			AttachToHitEntity(created, mesh);
			shot.ProjectileID = -1;
			if (IsServer())
			{
				KeepNew(created, mesh);
			}
			else
			{
				created.Id = nextTemp--;
				created.Token = NewToken();
				ById[created.Id] = created;
				TokenToTemp[created.Token] = created.Id;
				Bind(created, mesh);
				Classify(created);
				SendUpsert(created);
			}

			StickBody(mesh);
		}

		internal static void UnbindDying(ProjectileMoveScript shot)
		{
			if (shot == null || !ByTransform.TryGetValue(shot.transform, out int id))
			{
				return;
			}

			shot.state = ProjectileMoveScript.State.StickyDestroyed;
			shot.ProjectileID = -1;
			shot.firingEntity = null;
			ByTransform.Remove(shot.transform);
			if (ById.TryGetValue(id, out Record record) && record.Mesh == shot.transform)
			{
				DestroyGlow(record);
				record.Mesh = null;
				record.Pulsed = false;
				SyncMesh(record);
			}
		}

		internal static bool TryPickup(ProjectileMoveScript shot, EntityPlayerLocal player)
		{
			if (shot == null || player == null || !ByTransform.TryGetValue(shot.transform, out int id))
			{
				return false;
			}

			if (id <= 0)
			{
				if (ById.TryGetValue(id, out Record pending) && pending.Token != 0)
				{
					PendingPickup.Add(pending.Token);
				}

				return true;
			}

			if (!IsServer())
			{
				Send(NetPackageManager.GetPackage<NetPackageArcheryStuckAmmo>().SetupPickup(id), -1);
				return true;
			}

			if (!ById.TryGetValue(id, out Record record))
			{
				return true;
			}

			if (!Give(player, record.ItemName))
			{
				GameManager.ShowTooltip(player, Localization.Get("xuiInventoryFullForPickup"), string.Empty, "ui_denied");
				return true;
			}

			DropRecord(id, true);
			return true;
		}

		internal static void BlockGone(Vector3i blockPos)
		{
			if (!IsServer())
			{
				return;
			}

			Vector3 center = new Vector3(blockPos.x + 0.5f, blockPos.y + 0.5f, blockPos.z + 0.5f);
			for (int i = RestingOnes.Count - 1; i >= 0; i--)
			{
				Record record = RestingOnes[i];
				if (record == null || record.Falling || record.EntityId > 0)
				{
					continue;
				}

				if ((record.Position - center).sqrMagnitude <= 1.1f)
				{
					StartFall(record);
				}
			}
		}

		internal static void EntityGone(Entity entity)
		{
			if (!IsServer() || entity == null)
			{
				return;
			}

			for (int i = EntityOnes.Count - 1; i >= 0; i--)
			{
				Record record = EntityOnes[i];
				if (record != null && record.EntityId == entity.entityId)
				{
					StartFall(record);
				}
			}
		}

		internal static void WorldStarting()
		{
			if (IsServer())
			{
				EnsureLoaded();
			}
		}

		internal static void WorldStopping()
		{
			if (IsServer())
			{
				WriteFile();
			}

			ClearAll();
		}

		internal static void PlayerJoined(int entityId)
		{
			if (!IsServer() || entityId < 0)
			{
				return;
			}

			float now = Time.time;
			JoinIds.Add(entityId);
			JoinAt.Add(now + 1f);
			JoinIds.Add(entityId);
			JoinAt.Add(now + 3f);
		}

		private static void SendDueJoins()
		{
			float now = Time.time;
			for (int i = JoinIds.Count - 1; i >= 0; i--)
			{
				if (JoinAt[i] > now)
				{
					continue;
				}

				int entityId = JoinIds[i];
				JoinIds.RemoveAt(i);
				JoinAt.RemoveAt(i);
				Send(NetPackageManager.GetPackage<NetPackageArcheryStuckAmmo>().SetupSnapshot(AllWires()), entityId);
			}
		}

		internal static void Receive(byte action, int id, string itemName, Vector3 position, Quaternion rotation, List<StuckWire> wires, int sender)
		{
			if (action == NetPackageArcheryStuckAmmo.Pickup || (action == NetPackageArcheryStuckAmmo.Upsert && HasNew(wires)))
			{
				if (!IsServer())
				{
					return;
				}

				if (action == NetPackageArcheryStuckAmmo.Pickup)
				{
					ServerPickup(id, sender);
				}
				else
				{
					ServerNew(wires);
				}

				return;
			}

			if (IsServer())
			{
				return;
			}

			if (action == NetPackageArcheryStuckAmmo.Snapshot)
			{
				ReplaceFrom(wires);
			}
			else if (action == NetPackageArcheryStuckAmmo.Upsert)
			{
				ApplyUpserts(wires);
			}
			else if (action == NetPackageArcheryStuckAmmo.Remove)
			{
				DropRecord(id, false);
			}
			else if (action == NetPackageArcheryStuckAmmo.Grant)
			{
				Grant(itemName, position, rotation);
			}
		}

		private static void KeepNew(Record record, Transform existing)
		{
			EnsureLoaded();
			if (ById.Count >= RecordCap)
			{
				ReleaseMesh(record, false);
				if (!loggedFull)
				{
					loggedFull = true;
					Log.Warning("[ArcheryPlus] Stuck ammo list is full. Extra arrows are not being kept.");
				}

				return;
			}

			record.Id = ++nextId;
			record.Token = 0;
			record.NextCheck = Time.time + SurfaceWait;
			ById[record.Id] = record;
			Classify(record);
			if (existing != null)
			{
				Bind(record, existing);
			}

			SaveSoon(true);
			Broadcast(record);
			ShowNow(record);
		}

		private static void ServerNew(List<StuckWire> wires)
		{
			EnsureLoaded();
			if (wires == null)
			{
				return;
			}

			for (int i = 0; i < wires.Count; i++)
			{
				StuckWire wire = wires[i];
				if (wire == null || wire.Id > 0 || !IsArcheryName(wire.ItemName) || AlreadyKept(wire.ItemName, wire.Position))
				{
					continue;
				}

				if (ById.Count >= RecordCap)
				{
					if (!loggedFull)
					{
						loggedFull = true;
						Log.Warning("[ArcheryPlus] Stuck ammo list is full. Extra arrows are not being kept.");
					}

					return;
				}

				Record record = FromWire(wire);
				record.Id = ++nextId;
				record.Token = wire.Token;
				record.NextCheck = Time.time + SurfaceWait;
				ById[record.Id] = record;
				Classify(record);
				SaveSoon(true);
				Broadcast(record);
				ShowNow(record);
			}
		}

		private static void ServerPickup(int id, int sender)
		{
			if (!ById.TryGetValue(id, out Record record))
			{
				return;
			}

			string name = record.ItemName;
			Vector3 position = record.Position;
			Quaternion rotation = record.Rotation;
			DropRecord(id, true);
			if (sender >= 0)
			{
				Send(NetPackageManager.GetPackage<NetPackageArcheryStuckAmmo>().SetupGrant(name, position, rotation), sender);
			}
		}

		private static void Grant(string itemName, Vector3 position, Quaternion rotation)
		{
			EntityPlayerLocal player = GameManager.Instance != null && GameManager.Instance.World != null
				? GameManager.Instance.World.GetPrimaryPlayer()
				: null;
			if (player == null)
			{
				return;
			}

			if (Give(player, itemName))
			{
				return;
			}

			GameManager.ShowTooltip(player, Localization.Get("xuiInventoryFullForPickup"), string.Empty, "ui_denied");
			StuckWire wire = new StuckWire();
			wire.ItemName = itemName ?? string.Empty;
			wire.Position = position;
			wire.Rotation = rotation;
			SendBuffer.Clear();
			SendBuffer.Add(wire);
			Send(NetPackageManager.GetPackage<NetPackageArcheryStuckAmmo>().SetupUpsert(SendBuffer), -1);
		}

		private static void ReplaceFrom(List<StuckWire> wires)
		{
			HashSet<int> keep = new HashSet<int>();
			if (wires != null)
			{
				for (int i = 0; i < wires.Count; i++)
				{
					if (wires[i] != null && wires[i].Id > 0)
					{
						keep.Add(wires[i].Id);
					}
				}
			}

			List<int> ids = new List<int>(ById.Keys);
			for (int i = 0; i < ids.Count; i++)
			{
				if (ids[i] > 0 && !keep.Contains(ids[i]))
				{
					DropRecord(ids[i], false);
				}
			}

			ApplyUpserts(wires);
		}

		private static bool AlreadyKept(string itemName, Vector3 position)
		{
			foreach (KeyValuePair<int, Record> pair in ById)
			{
				Record record = pair.Value;
				if (record == null || record.Id <= 0 || record.ItemName == null)
				{
					continue;
				}

				if (!string.Equals(record.ItemName, itemName, StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}

				if ((record.Position - position).sqrMagnitude <= 1f)
				{
					return true;
				}
			}

			return false;
		}

		private static void ApplyUpserts(List<StuckWire> wires)
		{
			if (wires == null)
			{
				return;
			}

			for (int i = 0; i < wires.Count; i++)
			{
				StuckWire wire = wires[i];
				if (wire == null || wire.Id <= 0)
				{
					continue;
				}

				if (wire.Token != 0 && TokenToTemp.TryGetValue(wire.Token, out int temp) && ById.TryGetValue(temp, out Record pending))
				{
					TokenToTemp.Remove(wire.Token);
					ById.Remove(temp);
					Classify(pending);
					pending.Id = wire.Id;
					CopyWire(pending, wire);
					ById[pending.Id] = pending;
					Classify(pending);
					if (pending.Mesh != null)
					{
						ByTransform[pending.Mesh] = pending.Id;
					}

					FixParent(pending);
					SnapRest(pending);
					if (PendingPickup.Remove(wire.Token))
					{
						Send(NetPackageManager.GetPackage<NetPackageArcheryStuckAmmo>().SetupPickup(pending.Id), -1);
					}

					continue;
				}

				if (!ById.TryGetValue(wire.Id, out Record record))
				{
					record = FromWire(wire);
					ById[record.Id] = record;
					Classify(record);
				}
				else
				{
					CopyWire(record, wire);
					Classify(record);
				}

				FixParent(record);
				SnapRest(record);
				ShowNow(record);
			}
		}

		private static void ShowNow(Record record)
		{
			if (GameManager.IsDedicatedServer || record == null || record.Mesh != null)
			{
				return;
			}

			World world = GameManager.Instance != null ? GameManager.Instance.World : null;
			if (world != null && ShouldShow(world, record))
			{
				Spawn(record, world);
			}
		}

		private static void StickBody(Transform mesh)
		{
			if (mesh == null)
			{
				return;
			}

			if (mesh.GetComponentInParent<Entity>() != null)
			{
				HoldInEntity(mesh);
				return;
			}

			EnsureGrab(mesh, 13);
			if (!IsServer())
			{
				return;
			}

			Rigidbody body = mesh.GetComponent<Rigidbody>();
			if (body == null)
			{
				body = mesh.gameObject.AddComponent<Rigidbody>();
			}

			body.useGravity = false;
			body.isKinematic = true;
			body.interpolation = RigidbodyInterpolation.Interpolate;
			body.detectCollisions = true;
			SetGrabActive(mesh, true);
			body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
		}

		private static void HoldInEntity(Transform mesh)
		{
			if (!HasGrab(mesh))
			{
				ProjectileMoveScript shot = mesh.GetComponent<ProjectileMoveScript>();
				ItemClass item = shot != null ? shot.itemProjectile : null;
				if (item != null)
				{
					PreparePickup(mesh, item, 14);
				}
			}

			QuietPhysics(mesh);
		}

		private static void EnsureGrab(Transform mesh, int layer)
		{
			if (mesh == null || HasGrab(mesh))
			{
				SetGrabActive(mesh, true);
				return;
			}

			ProjectileMoveScript shot = mesh.GetComponent<ProjectileMoveScript>();
			ItemClass item = shot != null ? shot.itemProjectile : null;
			if (item == null)
			{
				return;
			}

			PreparePickup(mesh, item, layer);
			SetGrabActive(mesh, true);
		}

		private static void QuietPhysics(Transform mesh)
		{
			Collider[] colliders = mesh.GetComponentsInChildren<Collider>(true);
			for (int i = 0; i < colliders.Length; i++)
			{
				Collider collider = colliders[i];
				if (collider == null)
				{
					continue;
				}

				CapsuleCollider capsule = collider as CapsuleCollider;
				bool grab = IsGrab(capsule);
				collider.isTrigger = grab;
				collider.enabled = grab;
			}

			Rigidbody body = mesh.GetComponent<Rigidbody>();
			if (body == null)
			{
				return;
			}

			body.velocity = Vector3.zero;
			body.angularVelocity = Vector3.zero;
			body.useGravity = false;
			body.isKinematic = true;
			body.interpolation = RigidbodyInterpolation.None;
			body.detectCollisions = false;
			UnityEngine.Object.Destroy(body);
		}

		private static void DropBody(Record record)
		{
			if (record == null || record.Mesh == null)
			{
				return;
			}

			Transform mesh = record.Mesh;
			mesh.SetParent(Holder(), true);
			mesh.gameObject.SetActive(true);
			ItemClass item = ItemClass.GetItemClass(record.ItemName, false);
			if (item != null)
			{
				PreparePickup(mesh, item, 13);
			}

			if (!IsServer())
			{
				return;
			}

			Rigidbody body = mesh.GetComponent<Rigidbody>();
			if (body == null)
			{
				body = mesh.gameObject.AddComponent<Rigidbody>();
			}

			SetBodyActive(mesh, true);
			SetGrabActive(mesh, true);
			body.detectCollisions = true;
			body.isKinematic = false;
			body.useGravity = true;
			body.angularDrag = 2f;
			body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
			body.velocity = Vector3.zero;
			body.angularVelocity = Vector3.zero;
			body.WakeUp();
		}

		private static void StartFall(Record record)
		{
			if (record == null || record.Falling)
			{
				return;
			}

			World world = GameManager.Instance != null ? GameManager.Instance.World : null;
			if (record.EntityId > 0 && world != null)
			{
				Entity entity = world.GetEntity(record.EntityId);
				if (entity != null)
				{
					Vector3 shifted = entity.transform.TransformPoint(record.LocalPosition);
					record.Position = shifted + Origin.position;
					record.Rotation = entity.transform.rotation * record.LocalRotation;
				}
			}

			record.EntityId = -1;
			record.Bone = string.Empty;
			record.Falling = true;
			record.FallTime = 0f;
			record.FallVelocity = Vector3.zero;
			if (record.Mesh == null && world != null && !GameManager.IsDedicatedServer)
			{
				Spawn(record, world);
			}
			else
			{
				DropBody(record);
			}

			SaveSoon(true);
			Broadcast(record);
			Classify(record);
		}

		private static void StepFalls(World world, float dt)
		{
			fallClock += dt;
			if (fallClock < FallStep)
			{
				return;
			}

			float step = fallClock > 0.1f ? 0.1f : fallClock;
			fallClock = 0f;
			if (FallingOnes.Count == 0)
			{
				return;
			}

			for (int i = FallingOnes.Count - 1; i >= 0; i--)
			{
				Record record = FallingOnes[i];
				if (record == null || !record.Falling)
				{
					if (record != null)
					{
						LaneDrop(record, Lane.Falling);
					}

					continue;
				}

				if (!ChunkLoaded(world, record.Position))
				{
					continue;
				}

				Transform mesh = record.Mesh;
				Rigidbody body = CachedBody(record, mesh);
				if (body != null && !body.isKinematic)
				{
					record.Position = mesh.position + Origin.position;
					record.Rotation = mesh.rotation;
					record.FallVelocity = body.velocity;
				}

				record.FallTime += step;
				if (record.Position.y < 2f)
				{
					if (Rescue(world, record, mesh, body))
					{
						continue;
					}

					if (record.Position.y < 0.5f && ColumnLoaded(world, record.Position))
					{
						DropRecord(record.Id, true);
						continue;
					}
				}

				if (body == null || body.isKinematic || record.FallTime < 0.35f)
				{
					continue;
				}

				if (!RayHit(world, record.Position, Vector3.down, 0.15f, out Vector3 _, out string _))
				{
					continue;
				}

				if (Voxel.voxelRayHitInfo.fmcHit.blockFace != BlockFace.Top)
				{
					continue;
				}

				body.angularVelocity = Vector3.zero;
				if (body.velocity.sqrMagnitude > 0.25f)
				{
					continue;
				}

				record.Position = mesh.position + Origin.position;
				record.Rotation = mesh.rotation;
				record.Falling = false;
				record.FallVelocity = Vector3.zero;
				Classify(record);
				SetGrabActive(mesh, true);
				SaveSoon(true);
				Broadcast(record);
			}
		}

		private static void CheckSurfaces(World world)
		{
			int count = RestingOnes.Count;
			if (count == 0)
			{
				restingCursor = 0;
				return;
			}

			int looks = 0;
			int rays = 0;
			while (looks < SurfaceLooks && rays < SurfaceRays && RestingOnes.Count > 0)
			{
				if (restingCursor >= RestingOnes.Count)
				{
					restingCursor = 0;
				}

				Record record = RestingOnes[restingCursor];
				restingCursor++;
				looks++;
				if (record == null || record.Falling || record.EntityId > 0)
				{
					if (record != null)
					{
						Classify(record);
					}

					continue;
				}

				if (Time.time < record.NextCheck)
				{
					continue;
				}

				record.NextCheck = Time.time + SurfaceWait;
				rays++;
				if (!ChunkLoaded(world, record.Position))
				{
					continue;
				}

				if (LiftCovered(world, record))
				{
					continue;
				}

				Rigidbody looseBody = CachedBody(record, record.Mesh);
				if (looseBody != null && !looseBody.isKinematic && looseBody.useGravity && (looseBody.velocity.sqrMagnitude > 0.05f || looseBody.angularVelocity.sqrMagnitude > 0.05f))
				{
					record.Falling = true;
					record.FallTime = 0f;
					Classify(record);
					continue;
				}

				if (Supported(world, record))
				{
					record.Misses = 0;
					record.SeenSupport = true;
				}
				else if (record.SeenSupport)
				{
					record.Misses++;
					if (record.Misses >= 2)
					{
						StartFall(record);
					}
				}
			}
		}

		// Shows or parks a slice of the records each frame so no frame walks the whole list.
		private static void RefreshMeshes(World world)
		{
			if (refreshCursor >= RefreshQueue.Count)
			{
				if (meshClock < MeshScan)
				{
					return;
				}

				meshClock = 0f;
				RefreshQueue.Clear();
				RefreshQueue.AddRange(ById.Values);
				refreshCursor = 0;
			}

			int end = Math.Min(refreshCursor + RefreshPerFrame, RefreshQueue.Count);
			for (; refreshCursor < end; refreshCursor++)
			{
				Record record = RefreshQueue[refreshCursor];
				if (record == null || !ById.TryGetValue(record.Id, out Record live) || live != record)
				{
					continue;
				}

				bool show = ShouldShow(world, record);
				if (!show && record.Mesh != null)
				{
					Park(record.Mesh);
				}
				else if (show && record.Mesh == null)
				{
					Spawn(record, world);
				}
				else if (show && record.Mesh != null && !record.Mesh.gameObject.activeSelf)
				{
					record.Mesh.gameObject.SetActive(true);
					FixParent(record);
					SnapRest(record);
				}
			}
		}

		// Moves only falling arrows on a client. Resting arrows are placed once by Spawn and SnapRest.
		private static void PlaceMeshes()
		{
			if (IsServer())
			{
				return;
			}

			for (int i = 0; i < FallingOnes.Count; i++)
			{
				Record record = FallingOnes[i];
				if (record == null || record.Mesh == null || !record.Falling)
				{
					continue;
				}

				Rigidbody body = CachedBody(record, record.Mesh);
				if (body != null && !body.isKinematic)
				{
					continue;
				}

				Vector3 target = record.Position - Origin.position;
				record.Mesh.position = Vector3.Lerp(record.Mesh.position, target, 1f - Mathf.Exp(-10f * Time.deltaTime));
				record.Mesh.rotation = record.Rotation;
			}
		}

		// Puts a resting world arrow at its record pose once, when the record or its mesh changes.
		private static void SnapRest(Record record)
		{
			if (record == null || record.Mesh == null || record.Falling || record.EntityId > 0)
			{
				return;
			}

			Rigidbody body = record.Mesh.GetComponent<Rigidbody>();
			if (body != null && !body.isKinematic)
			{
				return;
			}

			record.Mesh.position = record.Position - Origin.position;
			record.Mesh.rotation = record.Rotation;
		}

		private static void Pulse()
		{
			Material material = PulseMaterial();
			if (material == null)
			{
				return;
			}

			float alpha = 0.5f + 0.5f * Mathf.Sin(Time.time * 1.7f);
			Color color = Magenta;
			color.a = alpha;
			material.color = color;
			if (material.HasProperty("_Color"))
			{
				material.SetColor("_Color", color);
			}

			for (int i = UnpulsedOnes.Count - 1; i >= 0; i--)
			{
				Record record = UnpulsedOnes[i];
				Transform mesh = record != null ? record.Mesh : null;
				if (mesh != null && mesh.gameObject.activeInHierarchy)
				{
					StuckPulse.Attach(mesh);
					record.Pulsed = CachedPulse(record, mesh) != null;
				}

				if (record == null || record.Pulsed || record.Mesh == null)
				{
					if (record != null)
					{
						LaneDrop(record, Lane.Unpulsed);
					}
				}
			}
		}

		private static void Spawn(Record record, World world)
		{
			ItemClass item = ItemClass.GetItemClass(record.ItemName, false);
			if (item == null)
			{
				return;
			}

			Transform parent = Holder();
			bool onEntity = false;
			if (record.EntityId > 0)
			{
				Entity entity = world.GetEntity(record.EntityId);
				if (entity == null)
				{
					return;
				}

				parent = FindBone(entity.transform, record.Bone);
				onEntity = true;
			}

			ItemValue value = new ItemValue(item.Id);
			AssetManagement.InstanceHandle<GameObject> handle = item.CloneModel(value, null, BlockShape.MeshPurpose.World);
			GameObject spawned = handle.Instance;
			if (spawned == null)
			{
				handle.Release();
				spawned = item.CreateModelInstance(value, null, BlockShape.MeshPurpose.World);
			}

			if (spawned == null)
			{
				if (!record.SpawnWarned)
				{
					record.SpawnWarned = true;
					Log.Warning("[ArcheryPlus] Could not show stuck " + record.ItemName + ".");
				}

				return;
			}

			Transform mesh = spawned.transform;
			record.Handle = handle;
			record.OwnsHandle = false;

			mesh.gameObject.name = "StuckArcheryAmmo";
			mesh.SetParent(parent, false);
			mesh.localScale = Vector3.one * 0.75f;
			if (onEntity)
			{
				mesh.localPosition = record.LocalPosition;
				mesh.localRotation = record.LocalRotation;
			}
			else
			{
				mesh.position = record.Position - Origin.position;
				mesh.rotation = record.Rotation;
			}

			mesh.gameObject.SetActive(true);
			AttachScript(mesh, item, value, handle);
			PreparePickup(mesh, item, onEntity ? 14 : 13);
			Bind(record, mesh);
			if (record.Position.y < 2f)
			{
				record.Falling = true;
				DropBody(record);
			}
			else if (!record.Falling)
			{
				StickBody(mesh);
			}
			else
			{
				DropBody(record);
			}

			Classify(record);
		}

		private static void AttachScript(Transform mesh, ItemClass item, ItemValue value, AssetManagement.InstanceHandle<GameObject> handle)
		{
			ProjectileMoveScript shot = mesh.gameObject.GetComponent<ProjectileMoveScript>();
			if (shot == null)
			{
				shot = mesh.gameObject.AddComponent<ProjectileMoveScript>();
			}

			shot.itemProjectile = item;
			shot.itemValueProjectile = value;
			shot.itemActionProjectile = ItemAction(item);
			shot.ProjectileID = -1;
			shot.firingEntity = null;
			shot.assetHandle = handle;
			shot.state = ProjectileMoveScript.State.Sticky;
		}

		private static ItemActionProjectile ItemAction(ItemClass item)
		{
			if (item == null || item.Actions == null)
			{
				return null;
			}

			for (int i = 0; i < item.Actions.Length; i++)
			{
				ItemActionProjectile projectile = item.Actions[i] as ItemActionProjectile;
				if (projectile != null)
				{
					return projectile;
				}
			}

			return null;
		}

		private const float GrabRadius = 0.2f;
		private const int LookMask = 90112;

		private static void PreparePickup(Transform mesh, ItemClass item, int layer)
		{
			Collider[] colliders = mesh.GetComponentsInChildren<Collider>(true);
			bool rootHasCollider = false;
			for (int i = 0; i < colliders.Length; i++)
			{
				if (colliders[i] != null && colliders[i].transform == mesh)
				{
					rootHasCollider = true;
				}
			}

			CapsuleCollider body = null;
			if (!rootHasCollider)
			{
				for (int i = 0; i < colliders.Length; i++)
				{
					if (colliders[i] != null)
					{
						colliders[i].enabled = false;
					}
				}

				body = mesh.gameObject.AddComponent<CapsuleCollider>();
				body.direction = item.StickyColliderUp >= 0 ? item.StickyColliderUp : 2;
				body.radius = item.StickyColliderRadius > 0f ? item.StickyColliderRadius : 0.05f;
				body.height = item.StickyColliderLength > 0f ? item.StickyColliderLength : 0.6f;
				MeshFilter filter = mesh.GetComponentInChildren<MeshFilter>();
				if (filter != null && filter.sharedMesh != null)
				{
					Bounds bounds = filter.sharedMesh.bounds;
					body.center = mesh.InverseTransformPoint(filter.transform.TransformPoint(bounds.center));
				}
			}
			else
			{
				body = mesh.GetComponent<CapsuleCollider>();
			}

			AddGrabVolume(mesh, item, body);
			mesh.gameObject.tag = "Item";
			Utils.SetLayerRecursively(mesh.gameObject, layer);
		}

		private static void AddGrabVolume(Transform mesh, ItemClass item, CapsuleCollider body)
		{
			CapsuleCollider[] capsules = mesh.GetComponentsInChildren<CapsuleCollider>(true);
			for (int i = 0; i < capsules.Length; i++)
			{
				if (capsules[i] != null && capsules[i] != body && IsGrab(capsules[i]))
				{
					return;
				}
			}

			int direction = body != null ? body.direction : (item != null && item.StickyColliderUp >= 0 ? item.StickyColliderUp : 2);
			float height = body != null ? body.height : (item != null && item.StickyColliderLength > 0f ? item.StickyColliderLength : 0.6f);
			float bodyRadius = body != null ? body.radius : (item != null && item.StickyColliderRadius > 0f ? item.StickyColliderRadius : 0.05f);
			Vector3 center = body != null ? body.center : Vector3.zero;
			float radius = Mathf.Max(bodyRadius, GrabRadius);
			float limit = height * 0.5f - 0.001f;
			if (limit > 0.02f && radius > limit)
			{
				radius = limit;
			}

			GameObject grabObject = mesh.gameObject;
			CapsuleCollider grab = grabObject.AddComponent<CapsuleCollider>();
			grab.direction = direction;
			grab.height = height;
			grab.center = center;
			grab.radius = radius;
			grab.isTrigger = true;
		}

		private static bool IsGrab(CapsuleCollider capsule)
		{
			return capsule != null && capsule.radius >= GrabRadius - 0.001f;
		}

		private static bool OwnedGrab(Transform mesh)
		{
			Transform walk = mesh;
			while (walk != null)
			{
				if (IsTracked(walk))
				{
					return true;
				}

				walk = walk.parent;
			}

			return false;
		}

		private static bool Rescue(World world, Record record, Transform mesh, Rigidbody body)
		{
			if (record == null || mesh == null || world == null)
			{
				return false;
			}

			Vector3 from = new Vector3(record.Position.x, 250f, record.Position.z);
			if (!RayHit(world, from, Vector3.down, 250f, out Vector3 hit, out string tag))
			{
				return false;
			}

			if (!GameUtils.IsBlockOrTerrain(tag) || Voxel.voxelRayHitInfo.fmcHit.blockFace != BlockFace.Top)
			{
				return false;
			}

			if (hit.y <= record.Position.y + 0.5f)
			{
				return false;
			}

			Vector3 parked = new Vector3(record.Position.x, hit.y + 1.25f, record.Position.z);
			mesh.position = parked - Origin.position;
			record.Position = parked;
			record.Falling = true;
			record.FallTime = 0f;
			record.FallVelocity = Vector3.zero;
			if (body != null)
			{
				body.velocity = Vector3.zero;
				body.angularVelocity = Vector3.zero;
				body.useGravity = true;
				body.isKinematic = false;
				body.WakeUp();
			}

			SetGrabActive(mesh, true);
			SaveSoon(true);
			Broadcast(record);
			return true;
		}

		private static void SetGrabActive(Transform mesh, bool active)
		{
			if (mesh == null)
			{
				return;
			}

			CapsuleCollider[] capsules = mesh.GetComponentsInChildren<CapsuleCollider>(true);
			for (int i = 0; i < capsules.Length; i++)
			{
				CapsuleCollider capsule = capsules[i];
				if (IsGrab(capsule))
				{
					capsule.enabled = active;
					capsule.isTrigger = true;
				}
			}
		}

		private static bool HasGrab(Transform mesh)
		{
			CapsuleCollider[] capsules = mesh.GetComponentsInChildren<CapsuleCollider>(true);
			for (int i = 0; i < capsules.Length; i++)
			{
				if (IsGrab(capsules[i]))
				{
					return true;
				}
			}

			return false;
		}

		private static void SetBodyActive(Transform mesh, bool active)
		{
			if (mesh == null)
			{
				return;
			}

			CapsuleCollider[] capsules = mesh.GetComponentsInChildren<CapsuleCollider>(true);
			for (int i = 0; i < capsules.Length; i++)
			{
				CapsuleCollider capsule = capsules[i];
				if (capsule != null && capsule.radius < GrabRadius - 0.001f)
				{
					capsule.isTrigger = false;
					capsule.enabled = active;
				}
			}
		}

		// Says if an arrow stuck in an entity is near enough to grab, so physics only syncs when it matters.
		private static bool EntityMeshNear(EntityPlayerLocal player)
		{
			Vector3 eye = player.GetLookRay().origin - Origin.position;
			float reach = Constants.cCollectItemDistance + 2f;
			float reachSq = reach * reach;
			for (int i = 0; i < EntityOnes.Count; i++)
			{
				Record record = EntityOnes[i];
				if (record == null || record.Falling || record.Mesh == null || !record.Mesh.gameObject.activeInHierarchy)
				{
					continue;
				}

				if ((record.Mesh.position - eye).sqrMagnitude <= reachSq)
				{
					return true;
				}
			}

			return false;
		}

		internal static void WidenLook(EntityPlayerLocal player, WorldRayHitInfo worldHit, ref bool itemHit, ref RaycastHit itemRay)
		{
			if (player == null || GameManager.IsDedicatedServer)
			{
				return;
			}

			if (!Physics.autoSyncTransforms && EntityMeshNear(player))
			{
				Physics.SyncTransforms();
			}

			if (!TryBestGrab(player, worldHit, itemHit, itemHit ? itemRay.distance : float.MaxValue, out RaycastHit best))
			{
				return;
			}

			itemHit = true;
			itemRay = best;
		}

		internal static bool HoldPickupLoaded()
		{
			return ModManager.GetMod("AGF-HoldPickup") != null;
		}

		private static int lastHoldId;

		internal static void HoldSweep(EntityPlayerLocal player, PlayerActionsLocal input, bool itemHit, RaycastHit itemRay, WorldRayHitInfo worldHit)
		{
			if (player == null || GameManager.IsDedicatedServer)
			{
				return;
			}

			if (HoldPickupLoaded())
			{
				return;
			}

			if (!InteractDown(input))
			{
				lastHoldId = 0;
				return;
			}

			if (InteractStarted(input))
			{
				return;
			}

			if (player.windowManager != null && (player.windowManager.IsInputActive() || player.windowManager.IsFullHUDDisabled()))
			{
				return;
			}

			ProjectileMoveScript shot = itemHit ? TrackedShot(itemRay.collider) : null;
			if (shot == null && TryBestGrab(player, worldHit, itemHit, itemHit ? itemRay.distance : float.MaxValue, out RaycastHit grab))
			{
				shot = TrackedShot(grab.collider);
			}

			if (shot == null || !ByTransform.TryGetValue(shot.transform, out int id) || id <= 0 || id == lastHoldId)
			{
				return;
			}

			lastHoldId = id;
			TryPickup(shot, player);
		}

		private static bool InteractDown(PlayerActionsLocal input)
		{
			return ActionDown(input, true);
		}

		private static bool InteractStarted(PlayerActionsLocal input)
		{
			return ActionDown(input, false);
		}

		private static bool ActionDown(PlayerActionsLocal input, bool held)
		{
			if (input == null)
			{
				return false;
			}

			if (Down(input.Activate, held))
			{
				return true;
			}

			if (input.VehicleActions != null && Down(input.VehicleActions.Activate, held))
			{
				return true;
			}

			return input.PermanentActions != null && Down(input.PermanentActions.Activate, held);
		}

		private static bool Down(PlayerAction action, bool held)
		{
			if (action == null)
			{
				return false;
			}

			return held ? action.IsPressed : action.WasPressed;
		}

		private static ProjectileMoveScript TrackedShot(Collider collider)
		{
			if (collider == null)
			{
				return null;
			}

			ProjectileMoveScript shot = collider.GetComponent<ProjectileMoveScript>();
			if (shot == null)
			{
				shot = collider.GetComponentInParent<ProjectileMoveScript>();
			}

			if (shot == null || !IsTracked(shot.transform))
			{
				return null;
			}

			return shot;
		}

		private static bool TryBestGrab(EntityPlayerLocal player, WorldRayHitInfo worldHit, bool itemHit, float itemDistance, out RaycastHit best)
		{
			best = default(RaycastHit);
			Ray ray = player.GetLookRay();
			ray.origin += ray.direction.normalized * 0.1f;
			ray.origin -= Origin.position;
			int count = Physics.RaycastNonAlloc(ray, lookHits, Constants.cCollectItemDistance, LookMask, QueryTriggerInteraction.Collide);
			if (count == lookHits.Length && lookHits.Length < 256)
			{
				lookHits = new RaycastHit[lookHits.Length * 2];
				count = Physics.RaycastNonAlloc(ray, lookHits, Constants.cCollectItemDistance, LookMask, QueryTriggerInteraction.Collide);
			}

			float bestDistance = float.MaxValue;
			bool found = false;
			for (int i = 0; i < count; i++)
			{
				CapsuleCollider capsule = lookHits[i].collider as CapsuleCollider;
				if (capsule == null || !IsGrab(capsule) || !OwnedGrab(capsule.transform))
				{
					continue;
				}

				if (lookHits[i].distance < bestDistance)
				{
					best = lookHits[i];
					bestDistance = lookHits[i].distance;
					found = true;
				}
			}

			if (!found || (itemHit && itemDistance <= bestDistance))
			{
				return false;
			}

			float score = bestDistance;
			if (worldHit != null && worldHit.bHitValid && GameUtils.IsBlockOrTerrain(worldHit.tag))
			{
				score -= 1.2f;
				if (score < 0f)
				{
					score = 0.1f;
				}

				if (score * score > worldHit.hit.distanceSq)
				{
					return false;
				}
			}

			return true;
		}

		private static void Bind(Record record, Transform mesh)
		{
			if (record == null || mesh == null)
			{
				return;
			}

			record.Mesh = mesh;
			ByTransform[mesh] = record.Id;
			if (!GameManager.IsDedicatedServer)
			{
				StuckPulse.Attach(record.Mesh);
				record.Pulsed = record.Mesh.GetComponent<StuckPulse>() != null;
			}

			SyncMesh(record);
		}

		internal static void Park(Transform mesh)
		{
			if (mesh == null || !ByTransform.TryGetValue(mesh, out int id) || !ById.TryGetValue(id, out Record record))
			{
				return;
			}

			if (!mesh.gameObject.activeSelf && mesh.parent == Holder())
			{
				return;
			}

			ReadPose(record, mesh);
			Classify(record);
			mesh.SetParent(Holder(), true);
			mesh.gameObject.SetActive(false);
		}

		internal static void ForgetVanilla(int id)
		{
			try
			{
				if (vanillaRemove == null)
				{
					System.Reflection.FieldInfo field = AccessTools.Field(typeof(ProjectileManager), "projectiles");
					vanillaProjectiles = field != null ? field.GetValue(null) : null;
					if (vanillaProjectiles == null)
					{
						return;
					}

					vanillaRemove = vanillaProjectiles.GetType().GetMethod("Remove", new System.Type[] { typeof(int) });
				}

				if (vanillaRemove != null && vanillaProjectiles != null)
				{
					vanillaRemove.Invoke(vanillaProjectiles, new object[] { id });
				}
			}
			catch (System.Exception ex)
			{
				Log.Warning("[ArcheryPlus] Could not keep a stuck bolt in an unloaded chunk: " + ex.Message);
			}
		}

		private static void FixParent(Record record)
		{
			if (record.Mesh == null)
			{
				return;
			}

			if (record.Falling || record.EntityId <= 0)
			{
				record.Mesh.SetParent(Holder(), true);
				return;
			}

			World world = GameManager.Instance != null ? GameManager.Instance.World : null;
			Entity entity = world != null ? world.GetEntity(record.EntityId) : null;
			if (entity == null)
			{
				return;
			}

			record.Mesh.SetParent(FindBone(entity.transform, record.Bone), false);
			record.Mesh.localPosition = record.LocalPosition;
			record.Mesh.localRotation = record.LocalRotation;
		}

		private static void ReleaseMesh(Record record, bool destroy)
		{
			Transform mesh = record.Mesh;
			record.Mesh = null;
			record.Pulsed = false;
			SyncMesh(record);
			DestroyGlow(record);
			if (mesh == null)
			{
				return;
			}

			ByTransform.Remove(mesh);
			if (!destroy)
			{
				return;
			}

			ProjectileMoveScript shot = mesh.GetComponent<ProjectileMoveScript>();
			if (shot != null)
			{
				shot.state = ProjectileMoveScript.State.StickyDestroyed;
				shot.ProjectileID = -1;
				shot.firingEntity = null;
			}

			if (record.OwnsHandle)
			{
				GameObject owned = record.Handle.Instance;
				record.Handle.Release();
				record.OwnsHandle = false;
				if (owned != null)
				{
					UnityEngine.Object.Destroy(owned);
				}

				return;
			}

			UnityEngine.Object.Destroy(mesh.gameObject);
		}

		internal static Material PulseMaterial()
		{
			if (pulseMaterial != null)
			{
				return pulseMaterial;
			}

			Shader shader = Shader.Find("Sprites/Default")
				?? Shader.Find("UI/Default")
				?? Shader.Find("Legacy Shaders/Transparent/Diffuse")
				?? Shader.Find("Game/UI/Sleeper");
			Material sleeper = shader != null ? null : Resources.Load<Material>("Materials/SleeperVolumeFrame");
			if (shader == null && sleeper == null)
			{
				if (!pulseShaderWarned)
				{
					pulseShaderWarned = true;
					Log.Warning("[ArcheryPlus] No shader for the stuck-ammo pulse.");
				}

				return null;
			}

			pulseMaterial = sleeper != null ? UnityEngine.Object.Instantiate(sleeper) : new Material(shader);
			pulseMaterial.mainTexture = Texture2D.whiteTexture;
			pulseMaterial.color = new Color(1f, 0f, 1f, 0f);
			if (pulseMaterial.HasProperty("_Color"))
			{
				pulseMaterial.SetColor("_Color", pulseMaterial.color);
			}

			Log.Out("[ArcheryPlus] Stuck ammo pulse shader: " + pulseMaterial.shader.name);

			pulseMaterial.SetInt("_Cull", 0);
			pulseMaterial.SetInt("_ZWrite", 0);
			pulseMaterial.SetInt("_ZTest", 4);
			pulseMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
			pulseMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
			pulseMaterial.SetOverrideTag("RenderType", "Transparent");
			pulseMaterial.renderQueue = 3000;
			return pulseMaterial;
		}

		private static void DestroyGlow(Record record)
		{
			if (record.Mesh != null)
			{
				StuckPulse.Clear(record.Mesh);
			}
		}

		private static void DropRecord(int id, bool tellClients)
		{
			if (!ById.TryGetValue(id, out Record record))
			{
				return;
			}

			ReleaseMesh(record, true);
			ById.Remove(id);
			Classify(record);
			if (IsServer())
			{
				SaveSoon(true);
				if (tellClients)
				{
					Send(NetPackageManager.GetPackage<NetPackageArcheryStuckAmmo>().SetupRemove(id), -1);
				}
			}
		}

		private static void ReadPose(Record record, Transform mesh)
		{
			record.Position = mesh.position + Origin.position;
			record.Rotation = mesh.rotation;
			record.EntityId = -1;
			record.Bone = string.Empty;
			Entity entity = mesh.GetComponentInParent<Entity>();
			if (entity == null || mesh.parent == null)
			{
				return;
			}

			record.EntityId = entity.entityId;
			record.Bone = BonePath(entity.transform, mesh.parent);
			record.LocalPosition = mesh.localPosition;
			record.LocalRotation = mesh.localRotation;
		}

		private static void AttachToHitEntity(Record record, Transform mesh)
		{
			if (record == null || mesh == null || record.EntityId > 0)
			{
				return;
			}

			Entity entity = HitEntity();
			if (entity == null)
			{
				return;
			}

			if (mesh.parent == null || !mesh.IsChildOf(entity.transform))
			{
				mesh.SetParent(entity.transform, true);
			}

			record.EntityId = entity.entityId;
			record.Bone = BonePath(entity.transform, mesh.parent);
			record.LocalPosition = mesh.localPosition;
			record.LocalRotation = mesh.localRotation;
			record.Position = mesh.position + Origin.position;
			record.Rotation = mesh.rotation;
		}

		private static Entity HitEntity()
		{
			string tag = Voxel.voxelRayHitInfo.tag;
			if (string.IsNullOrEmpty(tag) || !tag.StartsWith("E_"))
			{
				return null;
			}

			Entity found = ItemActionAttack.FindHitEntity(Voxel.voxelRayHitInfo);
			if (found != null)
			{
				return found;
			}

			string idText = tag.Substring(2);
			int split = idText.IndexOf('_');
			if (split >= 0)
			{
				idText = idText.Substring(0, split);
			}

			if (!int.TryParse(idText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id))
			{
				return null;
			}

			World world = GameManager.Instance != null ? GameManager.Instance.World : null;
			return world != null ? world.GetEntity(id) : null;
		}

		private static void KeepOnEntities(World world)
		{
			for (int i = 0; i < EntityOnes.Count; i++)
			{
				Record record = EntityOnes[i];
				if (record == null || record.Falling || record.EntityId <= 0)
				{
					continue;
				}

				Entity entity = world.GetEntity(record.EntityId);
				if (entity == null || record.Mesh == null)
				{
					continue;
				}

				if (!record.Mesh.IsChildOf(entity.transform))
				{
					FixParent(record);
				}
			}
		}

		private static bool Embedded(World world, Record record)
		{
			Vector3 into = record.Rotation * Vector3.forward;
			if (into.sqrMagnitude < 0.001f)
			{
				return false;
			}

			into.Normalize();
			if (!RayHit(world, record.Position - into * 0.05f, into, StickReach, out Vector3 _, out string _))
			{
				return false;
			}

			if (Voxel.voxelRayHitInfo.fmcHit.blockFace == BlockFace.Top)
			{
				return false;
			}

			return true;
		}

		private static bool LiftCovered(World world, Record record)
		{
			const float reach = 1.25f;
			Vector3 from = record.Position + Vector3.up * reach;
			if (!RayHit(world, from, Vector3.down, reach, out Vector3 hit, out string tag))
			{
				return false;
			}

			if (!GameUtils.IsBlockOrTerrain(tag) || Voxel.voxelRayHitInfo.fmcHit.blockFace != BlockFace.Top)
			{
				return false;
			}

			if (hit.y <= record.Position.y + 0.35f)
			{
				return false;
			}

			record.Position = new Vector3(record.Position.x, hit.y + 0.15f, record.Position.z);
			if (record.Mesh != null)
			{
				record.Mesh.position = record.Position - Origin.position;
			}

			SaveSoon(true);
			Broadcast(record);
			return true;
		}

		private static bool Supported(World world, Record record)
		{
			if (RayHit(world, record.Position + Vector3.up * 0.25f, Vector3.down, 0.6f, out Vector3 _, out string _))
			{
				return true;
			}

			Vector3 into = record.Rotation * Vector3.forward;
			if (into.sqrMagnitude < 0.001f)
			{
				return false;
			}

			into.Normalize();
			return RayHit(world, record.Position - into * 0.05f, into, StickReach, out Vector3 _, out string _);
		}

		private static bool ShouldShow(World world, Record record)
		{
			if (record.EntityId > 0 && !record.Falling)
			{
				return world.GetEntity(record.EntityId) != null;
			}

			return ChunkLoaded(world, record.Position);
		}

		private static bool ChunkLoaded(World world, Vector3 position)
		{
			return world != null && world.IsChunkAreaLoaded(Mathf.CeilToInt(position.x), Mathf.CeilToInt(position.y), Mathf.CeilToInt(position.z));
		}

		private static bool ColumnLoaded(World world, Vector3 position)
		{
			int top = Mathf.CeilToInt(position.y);
			for (int y = top; y >= 0; y -= 16)
			{
				if (!world.IsChunkAreaLoaded(Mathf.CeilToInt(position.x), y, Mathf.CeilToInt(position.z)))
				{
					return false;
				}
			}

			return world.IsChunkAreaLoaded(Mathf.CeilToInt(position.x), 1, Mathf.CeilToInt(position.z));
		}

		private static bool RayHit(World world, Vector3 start, Vector3 direction, float distance, out Vector3 hit, out string tag)
		{
			hit = start;
			tag = string.Empty;
			if (world == null || distance <= 0.01f || direction.sqrMagnitude < 0.001f)
			{
				return false;
			}

			try
			{
				Ray ray = new Ray(start, direction.normalized);
				if (!Voxel.Raycast(world, ray, distance, RayMask, RayHitMask, 0.05f))
				{
					return false;
				}

				tag = Voxel.voxelRayHitInfo.tag;
				if (string.IsNullOrEmpty(tag) || (!GameUtils.IsBlockOrTerrain(tag) && !tag.StartsWith("E_")))
				{
					return false;
				}

				hit = Voxel.voxelRayHitInfo.hit.pos;
				return true;
			}
			catch
			{
				return false;
			}
		}

		private static void SendFallingPoses(float dt)
		{
			if (!HasClients())
			{
				return;
			}

			fallSendClock += dt;
			if (fallSendClock < FallSend)
			{
				return;
			}

			fallSendClock = 0f;
			if (FallingOnes.Count == 0)
			{
				return;
			}

			SendBuffer.Clear();
			for (int i = 0; i < FallingOnes.Count; i++)
			{
				Record record = FallingOnes[i];
				if (record != null && record.Falling)
				{
					SendBuffer.Add(ToWire(record));
				}
			}

			if (SendBuffer.Count > 0)
			{
				Send(NetPackageManager.GetPackage<NetPackageArcheryStuckAmmo>().SetupUpsert(SendBuffer), -1);
			}
		}

		private static void Broadcast(Record record)
		{
			if (!HasClients() || record == null || record.Id <= 0)
			{
				return;
			}

			SendBuffer.Clear();
			SendBuffer.Add(ToWire(record));
			Send(NetPackageManager.GetPackage<NetPackageArcheryStuckAmmo>().SetupUpsert(SendBuffer), -1);
		}

		private static void SendUpsert(Record record)
		{
			StuckWire wire = ToWire(record);
			if (wire.Id < 0)
			{
				wire.Id = 0;
			}

			SendBuffer.Clear();
			SendBuffer.Add(wire);
			Send(NetPackageManager.GetPackage<NetPackageArcheryStuckAmmo>().SetupUpsert(SendBuffer), -1);
		}

		private static void Send(NetPackageArcheryStuckAmmo package, int onlyEntity)
		{
			ConnectionManager manager = SingletonMonoBehaviour<ConnectionManager>.Instance;
			if (manager == null || package == null)
			{
				return;
			}

			if (!manager.IsServer)
			{
				manager.SendToServer(package);
				return;
			}

			if (onlyEntity >= 0)
			{
				manager.SendPackage(package, false, onlyEntity);
			}
			else if (HasClients())
			{
				manager.SendPackage(package);
			}
		}

		private static bool Give(EntityPlayerLocal player, string itemName)
		{
			ItemClass item = ItemClass.GetItemClass(itemName, false);
			if (item == null || player == null || player.PlayerUI == null || player.PlayerUI.xui == null)
			{
				return false;
			}

			ItemStack stack = new ItemStack(new ItemValue(item.Id), 1);
			return player.PlayerUI.xui.PlayerInventory.AddItem(stack);
		}

		private static bool IsArcheryItem(ItemClass item)
		{
			if (item == null || !item.IsSticky || string.IsNullOrEmpty(item.Name))
			{
				return false;
			}

			return item.Name.IndexOf("Arrow", StringComparison.OrdinalIgnoreCase) >= 0
				|| item.Name.IndexOf("Bolt", StringComparison.OrdinalIgnoreCase) >= 0;
		}

		private static bool IsArcheryName(string name)
		{
			return IsArcheryItem(ItemClass.GetItemClass(name, false));
		}

		private static bool IsSavedAmmo(string name)
		{
			if (string.IsNullOrEmpty(name))
			{
				return false;
			}

			if (name.IndexOf("Arrow", StringComparison.OrdinalIgnoreCase) >= 0
				|| name.IndexOf("Bolt", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				return true;
			}

			return IsArcheryName(name);
		}

		private static bool IsServer()
		{
			ConnectionManager manager = SingletonMonoBehaviour<ConnectionManager>.Instance;
			return manager != null && manager.IsServer;
		}

		private static bool HasClients()
		{
			ConnectionManager manager = SingletonMonoBehaviour<ConnectionManager>.Instance;
			return manager != null && manager.IsServer && manager.Clients != null && manager.Clients.List != null && manager.Clients.List.Count > 0;
		}

		private static bool HasNew(List<StuckWire> wires)
		{
			if (wires == null)
			{
				return false;
			}

			for (int i = 0; i < wires.Count; i++)
			{
				if (wires[i] != null && wires[i].Id <= 0)
				{
					return true;
				}
			}

			return false;
		}

		private static int NewToken()
		{
			int token = UnityEngine.Random.Range(1, int.MaxValue);
			while (TokenToTemp.ContainsKey(token))
			{
				token = UnityEngine.Random.Range(1, int.MaxValue);
			}

			return token;
		}

		private static Transform Holder()
		{
			if (holder != null)
			{
				return holder;
			}

			GameObject box = new GameObject("ArcheryStuckAmmo");
			holder = box.transform;
			Origin.Add(holder, 0);
			return holder;
		}

		private static string BonePath(Transform root, Transform bone)
		{
			if (root == null || bone == null || bone == root)
			{
				return string.Empty;
			}

			List<int> indexes = new List<int>();
			Transform walk = bone;
			int guard = 0;
			while (walk != null && walk != root && guard < 32)
			{
				if (walk.parent == null)
				{
					return string.Empty;
				}

				indexes.Add(walk.GetSiblingIndex());
				walk = walk.parent;
				guard++;
			}

			if (walk != root)
			{
				return string.Empty;
			}

			indexes.Reverse();
			return string.Join(".", indexes);
		}

		private static Transform FindBone(Transform root, string path)
		{
			if (root == null || string.IsNullOrEmpty(path))
			{
				return root;
			}

			string[] parts = path.Split('.');
			Transform walk = root;
			for (int i = 0; i < parts.Length; i++)
			{
				if (!int.TryParse(parts[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out int index))
				{
					return root;
				}

				if (index < 0 || index >= walk.childCount)
				{
					return root;
				}

				walk = walk.GetChild(index);
			}

			return walk;
		}

		private static void CopyWire(Record record, StuckWire wire)
		{
			record.ItemName = wire.ItemName ?? string.Empty;
			record.Position = wire.Position;
			record.Rotation = wire.Rotation;
			record.EntityId = wire.EntityId;
			record.LocalPosition = wire.LocalPosition;
			record.LocalRotation = wire.LocalRotation;
			record.Falling = wire.Falling;
			record.Bone = wire.Bone ?? string.Empty;
			record.Token = 0;
		}

		private static Record FromWire(StuckWire wire)
		{
			Record record = new Record();
			record.Id = wire.Id;
			record.Token = wire.Token;
			CopyWire(record, wire);
			record.Token = wire.Token;
			record.NextCheck = Time.time + SurfaceWait;
			return record;
		}

		private static StuckWire ToWire(Record record)
		{
			return new StuckWire
			{
				Id = record.Id,
				Token = record.Token,
				ItemName = record.ItemName ?? string.Empty,
				Position = record.Position,
				Rotation = record.Rotation,
				EntityId = record.EntityId,
				LocalPosition = record.LocalPosition,
				LocalRotation = record.LocalRotation,
				Falling = record.Falling,
				Bone = record.Bone ?? string.Empty
			};
		}

		private static List<StuckWire> AllWires()
		{
			List<StuckWire> list = new List<StuckWire>(ById.Count);
			foreach (KeyValuePair<int, Record> pair in ById)
			{
				if (pair.Key > 0)
				{
					list.Add(ToWire(pair.Value));
				}
			}

			return list;
		}

		private static void EnsureLoaded()
		{
			if (ready || !SaveFolderReady())
			{
				return;
			}

			string path = SavePath();
			ready = true;
			ReadFile(path);
			Log.Out("[ArcheryPlus] Stuck ammo loaded. " + ById.Count + " kept.");
		}

		private static bool SaveFolderReady()
		{
			if (GameManager.Instance == null || GameManager.Instance.World == null)
			{
				return false;
			}

			string path = SavePath();
			if (string.IsNullOrEmpty(path))
			{
				return false;
			}

			string dir = Path.GetDirectoryName(path);
			if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
			{
				return false;
			}

			return File.Exists(Path.Combine(dir, "main.ttw")) || Directory.Exists(Path.Combine(dir, "Region"));
		}

		private static void SaveSoon(bool now)
		{
			dirty = true; // Tick writes every SaveEvery seconds, and WorldStopping writes on world close.
		}

		private static void ReadFile(string path)
		{
			if (!File.Exists(path))
			{
				return;
			}

			string[] lines;
			try
			{
				lines = File.ReadAllLines(path);
			}
			catch (Exception ex)
			{
				Log.Warning("[ArcheryPlus] Could not read stuck ammo: " + ex.Message);
				return;
			}

			if (lines.Length == 0 || lines[0] != "v1")
			{
				return;
			}

			for (int i = 1; i < lines.Length; i++)
			{
				Record record = Parse(lines[i]);
				if (record == null || !IsSavedAmmo(record.ItemName))
				{
					continue;
				}

				ById[record.Id] = record;
				Classify(record);
				if (record.Id > nextId)
				{
					nextId = record.Id;
				}
			}
		}

		private static void WriteFile()
		{
			if (!ready || !dirty)
			{
				return;
			}

			string path = SavePath();
			if (string.IsNullOrEmpty(path))
			{
				return;
			}

			try
			{
				List<string> lines = new List<string>(ById.Count + 1);
				lines.Add("v1");
				foreach (KeyValuePair<int, Record> pair in ById)
				{
					if (pair.Key > 0)
					{
						lines.Add(Format(pair.Value));
					}
				}

				File.WriteAllLines(path, lines);
				dirty = false;
			}
			catch (Exception ex)
			{
				Log.Warning("[ArcheryPlus] Could not save stuck ammo: " + ex.Message);
			}
		}

		private static string SavePath()
		{
			try
			{
				string dir = GameIO.GetSaveGameDir();
				if (string.IsNullOrEmpty(dir))
				{
					return null;
				}

				return Path.Combine(dir, "ArcheryAmmoPlus-Stuck.txt");
			}
			catch
			{
				return null;
			}
		}

		private static string Format(Record record)
		{
			CultureInfo culture = CultureInfo.InvariantCulture;
			return string.Join("|", new string[]
			{
				record.Id.ToString(culture),
				record.ItemName ?? string.Empty,
				Num(record.Position.x),
				Num(record.Position.y),
				Num(record.Position.z),
				Num(record.Rotation.x),
				Num(record.Rotation.y),
				Num(record.Rotation.z),
				Num(record.Rotation.w),
				record.EntityId.ToString(culture),
				Num(record.LocalPosition.x),
				Num(record.LocalPosition.y),
				Num(record.LocalPosition.z),
				Num(record.LocalRotation.x),
				Num(record.LocalRotation.y),
				Num(record.LocalRotation.z),
				Num(record.LocalRotation.w),
				record.Falling ? "1" : "0",
				record.Bone ?? string.Empty
			});
		}

		private static string Num(float value)
		{
			return value.ToString("R", CultureInfo.InvariantCulture);
		}

		private static Record Parse(string line)
		{
			if (string.IsNullOrEmpty(line))
			{
				return null;
			}

			string[] parts = line.Split('|');
			if (parts.Length < 19)
			{
				return null;
			}

			try
			{
				Record record = new Record();
				record.Id = int.Parse(parts[0], CultureInfo.InvariantCulture);
				record.ItemName = parts[1];
				record.Position = new Vector3(Float(parts[2]), Float(parts[3]), Float(parts[4]));
				record.Rotation = new Quaternion(Float(parts[5]), Float(parts[6]), Float(parts[7]), Float(parts[8]));
				record.EntityId = int.Parse(parts[9], CultureInfo.InvariantCulture);
				record.LocalPosition = new Vector3(Float(parts[10]), Float(parts[11]), Float(parts[12]));
				record.LocalRotation = new Quaternion(Float(parts[13]), Float(parts[14]), Float(parts[15]), Float(parts[16]));
				record.Falling = parts[17] == "1";
				record.Bone = parts[18];
				record.NextCheck = Time.time + SurfaceWait;
				if (record.Id <= 0)
				{
					return null;
				}

				return record;
			}
			catch
			{
				return null;
			}
		}

		private static float Float(string text)
		{
			return float.Parse(text, CultureInfo.InvariantCulture);
		}

		private static void ClearAll()
		{
			List<int> ids = new List<int>(ById.Keys);
			for (int i = 0; i < ids.Count; i++)
			{
				if (ById.TryGetValue(ids[i], out Record record))
				{
					ReleaseMesh(record, true);
				}
			}

			ById.Clear();
			ByTransform.Clear();
			TokenToTemp.Clear();
			PendingPickup.Clear();
			FallingOnes.Clear();
			EntityOnes.Clear();
			RestingOnes.Clear();
			ShownOnes.Clear();
			UnpulsedOnes.Clear();
			restingCursor = 0;
			RefreshQueue.Clear();
			refreshCursor = 0;
			saveClock = 0f;
			JoinIds.Clear();
			JoinAt.Clear();
			nextId = 0;
			nextTemp = -1;
			ready = false;
			dirty = false;
			loggedFull = false;
			if (holder != null)
			{
				Origin.Remove(holder);
				UnityEngine.Object.Destroy(holder.gameObject);
			holder = null;
		}
	}

	/// <summary>
	/// Draws the stuck ammo's own mesh in magenta over the normal mesh.
	/// Alpha runs from clear to solid so the bolt pulses, then returns to normal.
	/// </summary>
	internal sealed class StuckPulse : MonoBehaviour
	{
		private const string OverlayName = "StuckPulse";

		private bool built;

		internal static void Attach(Transform mesh)
		{
			if (mesh == null || mesh.GetComponent<StuckPulse>() != null)
			{
				return;
			}

			if (StuckAmmo.PulseMaterial() == null)
			{
				return;
			}

			mesh.gameObject.AddComponent<StuckPulse>();
		}

		internal static void Clear(Transform mesh)
		{
			if (mesh == null)
			{
				return;
			}

			StuckPulse pulse = mesh.GetComponent<StuckPulse>();
			if (pulse != null)
			{
				UnityEngine.Object.Destroy(pulse);
			}

			Transform[] children = mesh.GetComponentsInChildren<Transform>(true);
			for (int i = 0; i < children.Length; i++)
			{
				Transform child = children[i];
				if (child != null && child.name == OverlayName)
				{
					UnityEngine.Object.Destroy(child.gameObject);
				}
			}
		}

		private void Awake()
		{
			if (built)
			{
				return;
			}

			built = true;
			Material material = StuckAmmo.PulseMaterial();
			if (material == null)
			{
				return;
			}

			MeshRenderer[] sources = GetComponentsInChildren<MeshRenderer>(true);
			for (int i = 0; i < sources.Length; i++)
			{
				MeshRenderer source = sources[i];
				if (source == null || source.gameObject.name == OverlayName)
				{
					continue;
				}

				MeshFilter filter = source.GetComponent<MeshFilter>();
				if (filter == null || filter.sharedMesh == null)
				{
					continue;
				}

				GameObject overlay = new GameObject(OverlayName);
				overlay.layer = source.gameObject.layer;
				Transform pulse = overlay.transform;
				pulse.SetParent(source.transform, false);
				pulse.localPosition = Vector3.zero;
				pulse.localRotation = Quaternion.identity;
				pulse.localScale = Vector3.one;

				MeshFilter copy = overlay.AddComponent<MeshFilter>();
				copy.sharedMesh = filter.sharedMesh;

				MeshRenderer renderer = overlay.AddComponent<MeshRenderer>();
				renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
				renderer.receiveShadows = false;
				renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
				renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
				int subMeshes = filter.sharedMesh.subMeshCount;
				if (subMeshes < 1)
				{
					subMeshes = 1;
				}

				Material[] materials = new Material[subMeshes];
				for (int sub = 0; sub < materials.Length; sub++)
				{
					materials[sub] = material;
				}

				renderer.sharedMaterials = materials;
				renderer.enabled = true;
			}
		}
	}
}
}
