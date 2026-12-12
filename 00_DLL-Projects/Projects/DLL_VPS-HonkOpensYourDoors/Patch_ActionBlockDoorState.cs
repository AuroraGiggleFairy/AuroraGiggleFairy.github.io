using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using GameEvent.SequenceActions;
using HarmonyLib;
using Platform;
using UnityEngine;

// Honk Opens Your Doors: opens the nearest door you own when you honk, with a short cooldown.
namespace HonkOpensYourDoors
{
	[HarmonyPatch(typeof(ActionBlockDoorState), "UpdateBlock")]
	internal static class Patch_ActionBlockDoorState_UpdateBlock
	{
		private const string HonkSequenceName = "honk_trader_doors";

		// Same wait vanilla uses between honks (EntityVehicle.UseHorn), but kept per door.
		private const float DoorCooldownSeconds = 1f;

		private static readonly Dictionary<Vector3i, float> LastToggleTime = new Dictionary<Vector3i, float>();

		private static readonly ConditionalWeakTable<ActionBlockDoorState, NearestDoorPick> Picks =
			new ConditionalWeakTable<ActionBlockDoorState, NearestDoorPick>();

		private static readonly FieldInfo MinOffsetField =
			AccessTools.Field(typeof(ActionBaseBlockAction), "minOffset");

		private static readonly FieldInfo MaxOffsetField =
			AccessTools.Field(typeof(ActionBaseBlockAction), "maxOffset");

		private static readonly FieldInfo BlockTagsField =
			AccessTools.Field(typeof(ActionBaseBlockAction), "blockTags");

		private sealed class NearestDoorPick
		{
			public Vector3 Origin;
			public bool HasDoor;
			public Vector3i Pos;
		}

		public static bool Prefix(
			ActionBlockDoorState __instance,
			World world,
			Vector3i currentPos,
			BlockValue blockValue,
			bool ___traderOnly,
			ref BlockChangeInfo __result)
		{
			try
			{
				GameEventActionSequence sequence = __instance.Owner;
				if (sequence == null || sequence.Name != HonkSequenceName || ___traderOnly)
				{
					return true;
				}

				EntityPlayer honker = sequence.Requester ?? (sequence.Target as EntityPlayer);
				if (!IsHonkablePlayerDoor(world, currentPos, blockValue, honker))
				{
					__result = null;
					return false;
				}

				// Only the single nearest qualifying door may toggle.
				NearestDoorPick pick = GetNearestDoor(__instance, sequence, world, honker);
				if (!pick.HasDoor || !SamePos(pick.Pos, currentPos))
				{
					__result = null;
					return false;
				}

				// The nearest door is still in its cooldown: do nothing (do not fall back to another door).
				if (!TryStartCooldown(currentPos))
				{
					__result = null;
					return false;
				}

				return true;
			}
			catch (System.Exception ex)
			{
				Debug.LogError("[HonkOpensYourDoors] UpdateBlock prefix failed: " + ex);
				__result = null;
				return false;
			}
		}

		private static bool SamePos(Vector3i a, Vector3i b)
		{
			return a.x == b.x && a.y == b.y && a.z == b.z;
		}

		private static bool TryStartCooldown(Vector3i pos)
		{
			float now = Time.time;
			if (LastToggleTime.TryGetValue(pos, out float last) && now - last < DoorCooldownSeconds && now >= last)
			{
				return false;
			}

			if (LastToggleTime.Count > 256)
			{
				List<Vector3i> stale = new List<Vector3i>();
				foreach (KeyValuePair<Vector3i, float> entry in LastToggleTime)
				{
					if (now - entry.Value >= DoorCooldownSeconds || now < entry.Value)
					{
						stale.Add(entry.Key);
					}
				}

				for (int i = 0; i < stale.Count; i++)
				{
					LastToggleTime.Remove(stale[i]);
				}
			}

			LastToggleTime[pos] = now;
			return true;
		}

		// Looks at the same blocks the honk action looks at and picks the nearest door the honker may use.
		// The result is remembered for this honk, so the scan runs once instead of once per block.
		private static NearestDoorPick GetNearestDoor(
			ActionBlockDoorState action,
			GameEventActionSequence sequence,
			World world,
			EntityPlayer honker)
		{
			Vector3 origin = sequence.TargetPosition.y != 0f
				? sequence.TargetPosition
				: (sequence.Target != null ? sequence.Target.position : Vector3.zero);

			if (Picks.TryGetValue(action, out NearestDoorPick cached) && cached.Origin == origin)
			{
				return cached;
			}

			NearestDoorPick pick = new NearestDoorPick { Origin = origin };

			Vector3i minOffset = ReadOffset(MinOffsetField, action, new Vector3i(-7, 0, -7));
			Vector3i maxOffset = ReadOffset(MaxOffsetField, action, new Vector3i(7, 3, 7));

			string blockTags = BlockTagsField != null ? BlockTagsField.GetValue(action) as string : null;
			FastTags<TagGroup.Global> requiredTags = blockTags != null
				? FastTags<TagGroup.Global>.Parse(blockTags)
				: FastTags<TagGroup.Global>.none;

			IChunk chunk = null;
			float bestDistance = float.MaxValue;

			for (int y = minOffset.y; y <= maxOffset.y; y++)
			{
				for (int z = minOffset.z; z <= maxOffset.z; z++)
				{
					for (int x = minOffset.x; x <= maxOffset.x; x++)
					{
						Vector3i pos = new Vector3i(
							Utils.Fastfloor(origin.x + x),
							Utils.Fastfloor(origin.y + y),
							Utils.Fastfloor(origin.z + z));

						if (pos.y < 0
							|| !world.GetChunkFromWorldPos(pos, ref chunk)
							|| world.GetTraderAreaAt(pos) != null)
						{
							continue;
						}

						BlockValue bv = chunk.GetBlockNoDamage(World.toBlockXZ(pos.x), pos.y, World.toBlockXZ(pos.z));
						if (bv.ischild
							|| bv.isair
							|| bv.Block.shape.IsTerrain()
							|| (blockTags != null && !bv.Block.Tags.Test_AnySet(requiredTags))
							|| !IsHonkablePlayerDoor(world, pos, bv, honker))
						{
							continue;
						}

						float distance = (new Vector3(pos.x + 0.5f, pos.y + 0.5f, pos.z + 0.5f) - origin).sqrMagnitude;
						if (distance < bestDistance)
						{
							bestDistance = distance;
							pick.HasDoor = true;
							pick.Pos = pos;
						}
					}
				}
			}

			Picks.Remove(action);
			Picks.Add(action, pick);
			return pick;
		}

		private static Vector3i ReadOffset(FieldInfo field, object instance, Vector3i fallback)
		{
			if (field != null && field.GetValue(instance) is Vector3i value)
			{
				return value;
			}

			return fallback;
		}

		private static bool IsHonkablePlayerDoor(
			World world,
			Vector3i currentPos,
			BlockValue blockValue,
			EntityPlayer honker)
		{
			if (blockValue.isair || blockValue.Block is BlockPoweredDoor)
			{
				return false;
			}

			TileEntityComposite tileEntity = world.GetTileEntity(currentPos) as TileEntityComposite;
			if (tileEntity == null || !tileEntity.PlayerPlaced)
			{
				return false;
			}

			if (!tileEntity.TryGetSelfOrFeature<TEFeatureDoor>(out _))
			{
				return false;
			}

			if (!tileEntity.TryGetSelfOrFeature<TEFeatureLockable>(out TEFeatureLockable lockable)
				|| !lockable.IsLocked())
			{
				return true;
			}

			return PlayerHasLockAccess(lockable, honker);
		}

		private static bool PlayerHasLockAccess(TEFeatureLockable lockable, EntityPlayer honker)
		{
			if (honker == null)
			{
				return false;
			}

			PlatformUserIdentifierAbs playerId = GameManager.Instance?.persistentPlayers
				?.GetPlayerDataFromEntityID(honker.entityId)?.PrimaryId;
			if (playerId == null)
			{
				return false;
			}

			return lockable.IsUserAllowed(playerId) || lockable.IsOwner(playerId);
		}
	}
}
