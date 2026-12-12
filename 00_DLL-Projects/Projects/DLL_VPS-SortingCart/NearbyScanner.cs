using System.Collections.Generic;
using UnityEngine;

// Finds chests near the cart or inside land claims.
namespace SortingCart
{
	internal static class NearbyScanner
	{
		private const int YMin = 0;
		private const int YMax = 253;

		public static bool TryGetBounds(Vector3i origin, out Vector3i min, out Vector3i max, out List<Vector3i> containingClaims)
		{
			min = max = default;
			containingClaims = new List<Vector3i>();
			World world = GameManager.Instance?.World;
			if (world == null || !world.GetWorldExtent(out Vector3i worldMin, out Vector3i worldMax))
			{
				return false;
			}

			int radius = GetLandClaimRadius();
			CollectContainingClaims(origin, radius, containingClaims);
			if (containingClaims.Count == 0)
			{
				min.x = origin.x - radius;
				max.x = origin.x + radius;
				min.z = origin.z - radius;
				max.z = origin.z + radius;
			}
			else
			{
				min.x = int.MaxValue;
				max.x = int.MinValue;
				min.z = int.MaxValue;
				max.z = int.MinValue;
				foreach (Vector3i lcb in containingClaims)
				{
					min.x = Mathf.Min(min.x, lcb.x - radius);
					max.x = Mathf.Max(max.x, lcb.x + radius);
					min.z = Mathf.Min(min.z, lcb.z - radius);
					max.z = Mathf.Max(max.z, lcb.z + radius);
				}
			}

			min.y = YMin;
			max.y = YMax;
			min.x = Mathf.Max(min.x, worldMin.x);
			max.x = Mathf.Min(max.x, worldMax.x);
			min.y = Mathf.Max(min.y, worldMin.y, YMin);
			max.y = Mathf.Min(max.y, worldMax.y, YMax);
			min.z = Mathf.Max(min.z, worldMin.z);
			max.z = Mathf.Min(max.z, worldMax.z);
			return min.x <= max.x && min.y <= max.y && min.z <= max.z;
		}

		public static bool CollectChunk(World world, int cx, int cz, Vector3i origin, Vector3i min, Vector3i max, List<Vector3i> containingClaims, EntityPlayer player, List<ChestTarget> results, out bool sawCart)
		{
			sawCart = false;
			if (world == null || results == null || !(world.GetChunkFromWorldPos(cx << 4, 128, cz << 4) is Chunk chunk))
			{
				return false;
			}

			DictionaryList<Vector3i, TileEntity> tes = chunk.GetTileEntities();
			if (tes?.dict == null)
			{
				return false;
			}

			int radius = GetLandClaimRadius();
			PlatformUserIdentifierAbs playerId = StorageUtil.GetPlayerId(player);
			foreach (KeyValuePair<Vector3i, TileEntity> kvp in tes.dict)
			{
				TileEntity te = kvp.Value;
				if (te == null)
				{
					continue;
				}

				Vector3i pos = te.ToWorldPos();
				if (!InBounds(pos, min, max))
				{
					continue;
				}

				if (containingClaims != null && containingClaims.Count > 0 && !InAnyClaim(pos, containingClaims, radius))
				{
					continue;
				}

				if (StorageUtil.IsSortingCart(te.blockValue.Block))
				{
					if (!StorageUtil.TryAsLock(te, out ILockable lockable) || StorageUtil.CanPlayerOpenLock(lockable, playerId))
					{
						sawCart = true;
					}

					continue;
				}

				if (!StorageUtil.TryAsContainer(te, out StorageBox storage)
					|| !StorageUtil.IsSortablePlayerChest(te, storage)
					|| StorageUtil.IsInUse(te))
				{
					continue;
				}

				results.Add(new ChestTarget
				{
					TileEntity = te,
					Storage = storage,
					Pos = pos,
					Distance = Chebyshev(origin, pos)
				});
			}

			return true;
		}

		public static int Distance(Vector3i a, Vector3i b)
		{
			return Chebyshev(a, b);
		}

		public static bool InBounds(Vector3i pos, Vector3i min, Vector3i max)
		{
			return pos.x >= min.x && pos.x <= max.x
				&& pos.y >= min.y && pos.y <= max.y
				&& pos.z >= min.z && pos.z <= max.z;
		}

		private static int Chebyshev(Vector3i a, Vector3i b)
		{
			int dx = a.x > b.x ? a.x - b.x : b.x - a.x;
			int dy = a.y > b.y ? a.y - b.y : b.y - a.y;
			int dz = a.z > b.z ? a.z - b.z : b.z - a.z;
			int m = dx > dy ? dx : dy;
			return m > dz ? m : dz;
		}

		private static int GetLandClaimRadius()
		{
			int size = GameStats.GetInt(EnumGameStats.LandClaimSize);
			if (size < 1)
			{
				size = GamePrefs.GetInt(EnumGamePrefs.LandClaimSize);
			}

			if (size < 1)
			{
				size = 1;
			}

			int radius = (size % 2 == 1 ? size - 1 : size) / 2;
			return radius < 1 ? 1 : radius;
		}

		private static void CollectContainingClaims(Vector3i sourcePos, int radius, List<Vector3i> claims)
		{
			PersistentPlayerList players = GameManager.Instance?.persistentPlayers;
			World world = GameManager.Instance?.World;
			if (players?.Players == null || world == null)
			{
				return;
			}

			foreach (KeyValuePair<PlatformUserIdentifierAbs, PersistentPlayerData> kvp in players.Players)
			{
				if (kvp.Value == null || !world.IsLandProtectionValidForPlayer(kvp.Value))
				{
					continue;
				}

				var blocks = kvp.Value.GetLandProtectionBlocks();
				if (blocks == null)
				{
					continue;
				}

				foreach (Vector3i pos in blocks)
				{
					if (InClaim(sourcePos, pos, radius))
					{
						claims.Add(pos);
					}
				}
			}
		}

		private static bool InAnyClaim(Vector3i pos, List<Vector3i> claims, int radius)
		{
			foreach (Vector3i lcb in claims)
			{
				if (InClaim(pos, lcb, radius))
				{
					return true;
				}
			}

			return false;
		}

		private static bool InClaim(Vector3i pos, Vector3i lcb, int radius)
		{
			return pos.x >= lcb.x - radius
				&& pos.x <= lcb.x + radius
				&& pos.z >= lcb.z - radius
				&& pos.z <= lcb.z + radius;
		}

		public static bool IsPlayerAllowedInClaim(PersistentPlayerData claimOwner, PersistentPlayerData playerData, EntityPlayer player)
		{
			if (claimOwner == null || playerData == null)
			{
				return false;
			}

			if (claimOwner.PrimaryId != null && claimOwner.PrimaryId.Equals(playerData.PrimaryId))
			{
				return true;
			}

			if (claimOwner.IsAlly(playerData))
			{
				return true;
			}

			if (player != null && player.Party != null && player.Party.ContainsMember(claimOwner.EntityId))
			{
				return true;
			}

			return false;
		}

		public static void CollectPlayerAccessibleClaims(Vector3i sourcePos, int radius, EntityPlayer player, List<Vector3i> claims)
		{
			PersistentPlayerList players = GameManager.Instance?.persistentPlayers;
			World world = GameManager.Instance?.World;
			if (players?.Players == null || world == null || player == null)
			{
				return;
			}

			PersistentPlayerData playerData = players.GetPlayerDataFromEntityID(player.entityId);
			if (playerData == null)
			{
				return;
			}

			foreach (KeyValuePair<PlatformUserIdentifierAbs, PersistentPlayerData> kvp in players.Players)
			{
				PersistentPlayerData owner = kvp.Value;
				if (owner == null || !world.IsLandProtectionValidForPlayer(owner))
				{
					continue;
				}

				if (!IsPlayerAllowedInClaim(owner, playerData, player))
				{
					continue;
				}

				var blocks = owner.GetLandProtectionBlocks();
				if (blocks == null)
				{
					continue;
				}

				foreach (Vector3i pos in blocks)
				{
					if (InClaim(sourcePos, pos, radius))
					{
						claims.Add(pos);
					}
				}
			}

			if (claims.Count == 0)
			{
				CollectClaimsFromWorldBlocks(world, sourcePos, radius, player, playerData, claims);
			}

			if (claims.Count == 0 && world.IsMyLandProtectedBlock(sourcePos, playerData))
			{
				claims.Add(sourcePos);
			}
		}

		private static void CollectClaimsFromWorldBlocks(World world, Vector3i sourcePos, int radius, EntityPlayer player, PersistentPlayerData playerData, List<Vector3i> claims)
		{
			if (world == null || claims == null || playerData == null)
			{
				return;
			}

			PersistentPlayerList players = GameManager.Instance?.persistentPlayers;
			int minX = sourcePos.x - radius;
			int maxX = sourcePos.x + radius;
			int minZ = sourcePos.z - radius;
			int maxZ = sourcePos.z + radius;
			int minCx = minX >> 4;
			int maxCx = maxX >> 4;
			int minCz = minZ >> 4;
			int maxCz = maxZ >> 4;
			for (int cx = minCx; cx <= maxCx; cx++)
			{
				for (int cz = minCz; cz <= maxCz; cz++)
				{
					if (!(world.GetChunkFromWorldPos(cx << 4, 128, cz << 4) is Chunk chunk))
					{
						continue;
					}

					List<Vector3i> indexed = null;
					try
					{
						indexed = chunk.IndexedBlocks != null ? chunk.IndexedBlocks["lpblock"] : null;
					}
					catch
					{
						indexed = null;
					}

					if (indexed == null)
					{
						continue;
					}

					Vector3i chunkWorld = chunk.GetWorldPos();
					for (int i = 0; i < indexed.Count; i++)
					{
						Vector3i worldPos = indexed[i] + chunkWorld;
						if (!InClaim(sourcePos, worldPos, radius))
						{
							continue;
						}

						TileEntity te = world.GetTileEntity(worldPos);
						TEFeatureLandClaim landClaim = te?.GetSelfOrFeature<TEFeatureLandClaim>();
						if (landClaim == null || !landClaim.IsPrimary())
						{
							continue;
						}

						PersistentPlayerData owner = players?.GetLandProtectionBlockOwner(worldPos);
						if (owner != null && IsPlayerAllowedInClaim(owner, playerData, player))
						{
							claims.Add(worldPos);
							continue;
						}

						if (owner == null && world.IsMyLandProtectedBlock(sourcePos, playerData))
						{
							claims.Add(worldPos);
						}
					}
				}
			}
		}

		public static bool TryGetPlayerClaimBounds(Vector3i origin, EntityPlayer player, out Vector3i min, out Vector3i max, out List<Vector3i> claims)
		{
			min = max = default;
			claims = new List<Vector3i>();
			World world = GameManager.Instance?.World;
			if (world == null || !world.GetWorldExtent(out Vector3i worldMin, out Vector3i worldMax) || player == null)
			{
				return false;
			}

			int radius = GetLandClaimRadius();
			CollectPlayerAccessibleClaims(origin, radius, player, claims);
			if (claims.Count == 0)
			{
				return false;
			}

			min.x = int.MaxValue;
			max.x = int.MinValue;
			min.z = int.MaxValue;
			max.z = int.MinValue;
			foreach (Vector3i lcb in claims)
			{
				min.x = Mathf.Min(min.x, lcb.x - radius);
				max.x = Mathf.Max(max.x, lcb.x + radius);
				min.z = Mathf.Min(min.z, lcb.z - radius);
				max.z = Mathf.Max(max.z, lcb.z + radius);
			}

			min.y = YMin;
			max.y = YMax;
			min.x = Mathf.Max(min.x, worldMin.x);
			max.x = Mathf.Min(max.x, worldMax.x);
			min.y = Mathf.Max(min.y, worldMin.y, YMin);
			max.y = Mathf.Min(max.y, worldMax.y, YMax);
			min.z = Mathf.Max(min.z, worldMin.z);
			max.z = Mathf.Min(max.z, worldMax.z);
			return min.x <= max.x && min.y <= max.y && min.z <= max.z;
		}

		public static bool HasAccessibleSortingCart(World world, Vector3i origin, EntityPlayer player, List<Vector3i> claims, out Vector3i cartPos)
		{
			cartPos = Vector3i.zero;
			if (world == null || claims == null || claims.Count == 0 || player == null)
			{
				return false;
			}

			int radius = GetLandClaimRadius();
			PlatformUserIdentifierAbs playerId = StorageUtil.GetPlayerId(player);

			int minX = int.MaxValue, maxX = int.MinValue;
			int minZ = int.MaxValue, maxZ = int.MinValue;
			foreach (Vector3i lcb in claims)
			{
				minX = Mathf.Min(minX, lcb.x - radius);
				maxX = Mathf.Max(maxX, lcb.x + radius);
				minZ = Mathf.Min(minZ, lcb.z - radius);
				maxZ = Mathf.Max(maxZ, lcb.z + radius);
			}

			int minCx = minX >> 4;
			int maxCx = maxX >> 4;
			int minCz = minZ >> 4;
			int maxCz = maxZ >> 4;

			for (int cx = minCx; cx <= maxCx; cx++)
			{
				for (int cz = minCz; cz <= maxCz; cz++)
				{
					if (!(world.GetChunkFromWorldPos(cx << 4, 128, cz << 4) is Chunk chunk))
					{
						continue;
					}

					DictionaryList<Vector3i, TileEntity> tes = chunk.GetTileEntities();
					if (tes?.dict == null)
					{
						continue;
					}

					foreach (KeyValuePair<Vector3i, TileEntity> kvp in tes.dict)
					{
						TileEntity te = kvp.Value;
						if (te == null)
						{
							continue;
						}

						Vector3i pos = te.ToWorldPos();
						if (!InAnyClaim(pos, claims, radius))
						{
							continue;
						}

						if (!StorageUtil.IsSortingCart(te.blockValue.Block))
						{
							continue;
						}

						if (StorageUtil.TryAsLock(te, out ILockable lockable)
							&& !StorageUtil.CanPlayerOpenLock(lockable, playerId))
						{
							continue;
						}

						cartPos = pos;
						return true;
					}
				}
			}

			return false;
		}

		internal struct ChestTarget
		{
			public TileEntity TileEntity;
			public StorageBox Storage;
			public Vector3i Pos;
			public int Distance;
		}
	}
}
