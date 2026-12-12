using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace SortingCart
{
	// Empty and full are two meshes for one block. The block id stays put, so the
	// tile entity, owner, and lock are never rebuilt.
	[HarmonyPatch]
	internal static class CartVisual
	{
		private const string Mark = "AGFCart:";

		private static readonly object Gate = new object();
		private static readonly HashSet<Vector3i> Pending = new HashSet<Vector3i>();
		private static readonly Dictionary<Vector3i, int> Misses = new Dictionary<Vector3i, int>();
		private static Dictionary<string, ModelPair> ByModel;
		private static bool MapReady;
		private static bool LoggedVisualError;

		internal static void Tick()
		{
			if (GameManager.IsDedicatedServer)
			{
				return;
			}

			Vector3i pos;
			lock (Gate)
			{
				if (Pending.Count == 0)
				{
					return;
				}

				using (HashSet<Vector3i>.Enumerator pending = Pending.GetEnumerator())
				{
					if (!pending.MoveNext())
					{
						return;
					}

					pos = pending.Current;
				}

				Pending.Remove(pos);
			}

			if (!RefreshAt(pos))
			{
				Retry(pos);
			}
		}

		internal static void Refresh(TileEntity tile)
		{
			if (GameManager.IsDedicatedServer || tile == null)
			{
				return;
			}

			try
			{
				if (ThreadManager.IsMainThread() && !RefreshNow(tile))
				{
					Queue(tile);
				}
			}
			catch (Exception ex)
			{
				if (!LoggedVisualError)
				{
					LoggedVisualError = true;
					Log.Error("Cart model refresh failed", ex);
				}
			}
		}

		// Refreshes the cart look after its block is activated.
		[HarmonyPatch(typeof(Block), nameof(Block.OnBlockEntityTransformAfterActivated))]
		[HarmonyPostfix]
		public static void AfterBlockActivated(Block __instance, Vector3i _blockPos)
		{
			if (GameManager.IsDedicatedServer || !StorageUtil.IsSortingCart(__instance))
			{
				return;
			}

			QueuePos(_blockPos);
		}

		// Queues a cart look refresh when its storage changes.
		[HarmonyPatch(typeof(TileEntity), nameof(TileEntity.SetModified))]
		[HarmonyPostfix]
		public static void AfterModified(TileEntity __instance)
		{
			Queue(__instance);
		}

		// Chunk load calls the 3-argument read, often off the main thread.
		// The 2-argument read used by a later container sync calls that same method.
		[HarmonyPatch(typeof(TileEntityComposite), "read", typeof(PooledBinaryReader), typeof(StreamModeRead), typeof(int[]))]
		[HarmonyPostfix]
		public static void AfterRead(TileEntityComposite __instance)
		{
			Queue(__instance);
		}

		// Saves cart look info before chunk transforms are removed.
		[HarmonyPatch(typeof(Chunk), nameof(Chunk.RemoveBlockEntityTransforms))]
		[HarmonyPrefix]
		public static void BeforeTransformsRemoved(Chunk __instance)
		{
			if (GameManager.IsDedicatedServer || __instance?.blockEntityStubs?.list == null)
			{
				return;
			}

			List<BlockEntityData> stubs = __instance.blockEntityStubs.list;
			for (int i = 0; i < stubs.Count; i++)
			{
				BlockEntityData bed = stubs[i];
				if (bed?.transform == null || !StorageUtil.IsSortingCart(bed.blockValue.Block))
				{
					continue;
				}

				ReleaseExtra(FindExtra(bed.transform));
				SetRootRenderers(bed.transform, null, true);
			}
		}

		private static void Queue(TileEntity tile)
		{
			if (GameManager.IsDedicatedServer || tile == null || tile.chunk == null || !StorageUtil.IsSortingCart(tile.blockValue.Block))
			{
				return;
			}

			QueuePos(tile.ToWorldPos());
		}

		private static void QueuePos(Vector3i pos)
		{
			lock (Gate)
			{
				Misses.Remove(pos);
				Pending.Add(pos);
			}
		}

		private static void Retry(Vector3i pos)
		{
			lock (Gate)
			{
				Misses.TryGetValue(pos, out int misses);
				misses++;
				if (misses > 120)
				{
					Misses.Remove(pos);
					return;
				}

				Misses[pos] = misses;
				Pending.Add(pos);
			}
		}

		private static bool RefreshAt(Vector3i pos)
		{
			try
			{
				World world = GameManager.Instance?.World;
				return RefreshNow(world?.GetTileEntity(pos));
			}
			catch (Exception ex)
			{
				if (!LoggedVisualError)
				{
					LoggedVisualError = true;
					Log.Error("Cart model refresh failed", ex);
				}

				return true;
			}
		}

		// False means the mesh or the items were not ready, so the caller tries again.
		private static bool RefreshNow(TileEntity tile)
		{
			if (tile == null)
			{
				return false;
			}

			BlockValue blockValue = tile.blockValue;
			Block block = blockValue.Block;
			if (!StorageUtil.IsSortingCart(block) || !(block.shape is BlockShapeModelEntity shape))
			{
				return true;
			}

			if (!StorageUtil.TryAsContainer(tile, out StorageBox box))
			{
				return false;
			}

			if (!TryDesired(shape.modelName, box.IsEmpty(), out string desired))
			{
				return false;
			}

			World world = GameManager.Instance?.World;
			if (world == null)
			{
				return false;
			}

			Vector3i pos = tile.ToWorldPos();
			Chunk chunk = world.GetChunkFromWorldPos(pos) as Chunk;
			BlockEntityData bed = chunk?.GetBlockEntity(pos);
			if (bed == null || !bed.bHasTransform || bed.transform == null)
			{
				return false;
			}

			if (!RestoreRoot(chunk, bed, block, blockValue, shape))
			{
				return false;
			}

			if (MeshMatches(bed.transform, shape.modelName, desired))
			{
				return true;
			}

			return ApplyLook(bed, block, blockValue, shape.modelName, desired);
		}

		// Refreshes the cart look when the block starts rendering.
		[HarmonyPatch(typeof(Chunk), "SetBlockEntityRendering")]
		[HarmonyPostfix]
		public static void AfterRendering(BlockEntityData _bed)
		{
			if (GameManager.IsDedicatedServer || _bed?.transform == null || !StorageUtil.IsSortingCart(_bed.blockValue.Block))
			{
				return;
			}

			Transform extra = FindExtra(_bed.transform);
			if (extra != null)
			{
				DisableColliders(extra);
				SetColliders(_bed.transform, extra, true);
				SetRootRenderers(_bed.transform, extra, false);
			}
		}

		// The chunk keeps the placed mesh. Full is an extra model under it.
		// Replacing the chunk's own mesh is what made the cart vanish.
		private static bool ApplyLook(BlockEntityData bed, Block block, BlockValue blockValue, string authored, string desired)
		{
			Transform root = bed.transform;
			if (root == null)
			{
				return false;
			}

			bool showFull = desired != authored;
			Transform extra = FindExtra(root);
			if (!showFull)
			{
				ReleaseExtra(extra);

				SetRootRenderers(root, null, true);
				Tint(bed, block, blockValue);
				return true;
			}

			if (extra == null)
			{
				if (GameObjectPool.Instance == null)
				{
					return false;
				}

				Color unused;
				GameObject next = GameObjectPool.Instance.GetObjectForType(desired, out unused);
				if (next == null)
				{
					return false;
				}

				extra = next.transform;
				extra.SetParent(root, false);
				extra.localScale = Vector3.one;
				extra.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
				extra.name = Mark + desired;
				SetLayer(next, root.gameObject.layer);
				DisableColliders(extra);
				next.SetActive(true);
			}

			DisableColliders(extra);
			SetColliders(root, extra, true);
			SetRootRenderers(root, extra, false);
			Tint(bed, block, blockValue);
			return true;
		}

		private static bool RestoreRoot(Chunk chunk, BlockEntityData bed, Block block, BlockValue blockValue, BlockShapeModelEntity shape)
		{
			Transform current = bed.transform;
			if (current == null || GameObjectPool.Instance == null)
			{
				return false;
			}

			if (!current.name.StartsWith(Mark, StringComparison.Ordinal))
			{
				return true;
			}

			Transform parent = current.parent;
			Color unused;
			GameObject next = GameObjectPool.Instance.GetObjectForType(shape.modelName, out unused);
			if (next == null || parent == null)
			{
				return false;
			}

			Quaternion rotation = shape.GetRotation(blockValue);
			Vector3 offset = shape.GetRotatedOffset(block, rotation);
			offset.x += 0.5f;
			offset.z += 0.5f;
			Vector3 chunkOrigin = new Vector3(chunk.X * 16f, 0f, chunk.Z * 16f);
			Vector3 localPos = bed.pos.ToVector3() + offset - chunkOrigin;

			current.gameObject.SetActive(false);
			GameObjectPool.Instance.PoolObject(current.gameObject);

			Transform transform = next.transform;
			transform.SetParent(parent, false);
			transform.localScale = Vector3.one;
			transform.SetLocalPositionAndRotation(localPos, rotation);
			transform.gameObject.SetActive(true);
			bed.transform = transform;
			bed.bHasTransform = true;
			bed.bRenderingOn = true;
			return true;
		}

		private static bool MeshMatches(Transform root, string authored, string desired)
		{
			if (root == null)
			{
				return false;
			}

			bool showFull = desired != authored;
			Transform extra = FindExtra(root);
			if (showFull)
			{
				return extra != null && extra.gameObject.activeSelf && !AnyRootRendererEnabled(root, extra);
			}

			return extra == null;
		}

		private static bool AnyRootRendererEnabled(Transform root, Transform extra)
		{
			Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
			for (int i = 0; i < renderers.Length; i++)
			{
				if (extra != null && renderers[i].transform.IsChildOf(extra))
				{
					continue;
				}

				if (renderers[i].enabled)
				{
					return true;
				}
			}

			return false;
		}

		private static void ReleaseExtra(Transform extra)
		{
			if (extra == null)
			{
				return;
			}

			string name = extra.name;
			if (name.StartsWith(Mark, StringComparison.Ordinal))
			{
				extra.name = name.Substring(Mark.Length);
			}

			extra.SetParent(null, false);
			extra.gameObject.SetActive(false);
			if (GameObjectPool.Instance != null)
			{
				GameObjectPool.Instance.PoolObject(extra.gameObject);
			}
		}

		private static Transform FindExtra(Transform root)
		{
			for (int i = 0; i < root.childCount; i++)
			{
				Transform child = root.GetChild(i);
				if (child.name.StartsWith(Mark, StringComparison.Ordinal))
				{
					return child;
				}
			}

			return null;
		}

		private static void DisableColliders(Transform root)
		{
			if (root == null)
			{
				return;
			}

			Collider[] colliders = root.GetComponentsInChildren<Collider>(true);
			for (int i = 0; i < colliders.Length; i++)
			{
				colliders[i].enabled = false;
			}
		}

		private static void SetColliders(Transform root, Transform extra, bool enabled)
		{
			Collider[] colliders = root.GetComponentsInChildren<Collider>(true);
			for (int i = 0; i < colliders.Length; i++)
			{
				if (extra != null && colliders[i].transform.IsChildOf(extra))
				{
					colliders[i].enabled = false;
					continue;
				}

				colliders[i].enabled = enabled;
			}
		}

		private static void SetRootRenderers(Transform root, Transform extra, bool enabled)
		{
			Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
			for (int i = 0; i < renderers.Length; i++)
			{
				if (extra != null && renderers[i].transform.IsChildOf(extra))
				{
					renderers[i].enabled = true;
					continue;
				}

				renderers[i].enabled = enabled;
			}
		}

		private static void Tint(BlockEntityData bed, Block block, BlockValue blockValue)
		{
			if (block.tintColor.a > 0f)
			{
				bed.SetMaterialColor("_Color", block.tintColor);
			}
			else if (block.defaultTintColor.a > 0f)
			{
				bed.SetMaterialColor("_Color", block.defaultTintColor);
			}

			if (block.MaxDamage > 0)
			{
				int damage = (int)(10f * blockValue.damage) / block.MaxDamage;
				bed.SetMaterialValue("_Damage", damage);
			}
		}

		private static void SetLayer(GameObject obj, int layer)
		{
			Transform[] parts = obj.GetComponentsInChildren<Transform>(true);
			for (int i = 0; i < parts.Length; i++)
			{
				parts[i].gameObject.layer = layer;
			}
		}

		private static bool TryDesired(string authored, bool empty, out string desired)
		{
			desired = null;
			EnsureMap();
			if (ByModel == null || string.IsNullOrEmpty(authored) || !ByModel.TryGetValue(authored, out ModelPair pair))
			{
				return false;
			}

			desired = empty ? pair.Empty : pair.Full;
			return !string.IsNullOrEmpty(desired);
		}

		private static void EnsureMap()
		{
			if (MapReady)
			{
				return;
			}

			Block[] blocks = Block.list;
			if (blocks == null)
			{
				return;
			}

			var byFamily = new Dictionary<string, ModelPair>(StringComparer.Ordinal);
			ByModel = new Dictionary<string, ModelPair>(StringComparer.Ordinal);
			for (int i = 0; i < blocks.Length; i++)
			{
				Block block = blocks[i];
				if (!StorageUtil.IsSortingCart(block) || !(block.shape is BlockShapeModelEntity shape))
				{
					continue;
				}

				string blockName = block.GetBlockName();
				if (string.IsNullOrEmpty(blockName) || string.IsNullOrEmpty(shape.modelName))
				{
					continue;
				}

				bool full = blockName.EndsWith("Full", StringComparison.Ordinal);
				string family = full ? blockName.Substring(0, blockName.Length - 4) : blockName;
				if (family.Length == 0)
				{
					continue;
				}

				if (!byFamily.TryGetValue(family, out ModelPair pair))
				{
					pair = new ModelPair();
					byFamily.Add(family, pair);
				}

				if (full)
				{
					pair.Full = shape.modelName;
				}
				else
				{
					pair.Empty = shape.modelName;
				}
			}

			foreach (ModelPair pair in byFamily.Values)
			{
				if (string.IsNullOrEmpty(pair.Empty) || string.IsNullOrEmpty(pair.Full) || pair.Empty == pair.Full)
				{
					continue;
				}

				ByModel[pair.Empty] = pair;
				ByModel[pair.Full] = pair;
			}

			if (ByModel.Count == 0)
			{
				ByModel = null;
				return;
			}

			MapReady = true;
		}

		private sealed class ModelPair
		{
			public string Empty;
			public string Full;
		}
	}
}
