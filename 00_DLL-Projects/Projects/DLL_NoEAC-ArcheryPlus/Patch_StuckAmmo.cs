using HarmonyLib;
using UnityEngine;

// Archery Plus stuck ammo: keeps arrows and bolts stuck where they land so they can be picked up later.
namespace AGFProjects.ArcheryPlus
{
	// Stops a tracked stuck arrow from running its flight physics each frame.
	[HarmonyPatch(typeof(ProjectileMoveScript), "FixedUpdate")]
	internal static class Patch_StuckAmmoIdle
	{
		private static bool Prefix(ProjectileMoveScript __instance)
		{
			if (__instance == null)
			{
				return true;
			}

			if (StuckAmmo.IsTracked(__instance.transform))
			{
				return false;
			}

			if (__instance.state == ProjectileMoveScript.State.Sticky && StuckAmmo.IsArchery(__instance))
			{
				StuckAmmo.OnVanillaStick(__instance);
			}

			return !StuckAmmo.IsTracked(__instance.transform);
		}
	}

	// Starts tracking an arrow once it lands as a pickup item.
	[HarmonyPatch(typeof(ProjectileManager), nameof(ProjectileManager.AddProjectileItem))]
	internal static class Patch_StuckAmmoStick
	{
		private static void Postfix(Transform _transform)
		{
			if (_transform == null)
			{
				return;
			}

			ProjectileMoveScript shot = _transform.GetComponent<ProjectileMoveScript>();
			StuckAmmo.OnVanillaStick(shot);
		}
	}

	// Keeps a tracked stuck arrow from being removed by vanilla cleanup.
	[HarmonyPatch(typeof(ProjectileManager), nameof(ProjectileManager.RemoveProjectile))]
	internal static class Patch_StuckAmmoKeep
	{
		private static bool Prefix(int _id, bool revive)
		{
			if (revive)
			{
				return true;
			}

			Transform mesh = ProjectileManager.GetProjectile(_id);
			if (mesh == null || !StuckAmmo.IsTracked(mesh))
			{
				return true;
			}

			StuckAmmo.Park(mesh);
			StuckAmmo.ForgetVanilla(_id);
			return false;
		}
	}

	// Unbinds a stuck arrow from its script when the script is destroyed, so no stale links stay behind.
	[HarmonyPatch(typeof(ProjectileMoveScript), "OnDestroy")]
	internal static class Patch_StuckAmmoDestroy
	{
		private static void Prefix(ProjectileMoveScript __instance)
		{
			StuckAmmo.UnbindDying(__instance);
		}
	}

	// Handles picking up a tracked stuck arrow, so the player gets it back.
	[HarmonyPatch(typeof(ProjectileMoveScript), nameof(ProjectileMoveScript.TryCollect))]
	internal static class Patch_StuckAmmoCollect
	{
		private static bool Prefix(ProjectileMoveScript __instance, EntityPlayerLocal _player, ref bool __result)
		{
			if (!StuckAmmo.IsTracked(__instance != null ? __instance.transform : null))
			{
				return true;
			}

			__result = false;
			StuckAmmo.TryPickup(__instance, _player);
			return false;
		}
	}

	// Lets arrows stuck in a body drop when that body unloads.
	[HarmonyPatch(typeof(ProjectileMoveScript), nameof(ProjectileMoveScript.OnEntityUnloaded))]
	internal static class Patch_StuckAmmoBody
	{
		private static void Postfix(Entity _entity, EnumRemoveEntityReason _reason)
		{
			if (_entity == null || _reason == EnumRemoveEntityReason.Unloaded)
			{
				return;
			}

			StuckAmmo.EntityGone(_entity);
		}
	}

	// Drops stuck arrows when the block they are in is removed.
	[HarmonyPatch(typeof(Block), nameof(Block.OnBlockRemoved))]
	internal static class Patch_StuckAmmoBlock
	{
		private static void Postfix(Vector3i _blockPos, BlockValue _blockValue)
		{
			if (_blockValue.ischild)
			{
				return;
			}

			StuckAmmo.BlockGone(_blockPos);
		}
	}

	// Runs the stuck ammo update once per game frame.
	[HarmonyPatch(typeof(GameManager), nameof(GameManager.Update))]
	internal static class Patch_StuckAmmoTick
	{
		private static void Postfix()
		{
			StuckAmmo.Tick();
		}
	}

	// Loads saved stuck arrows when a world starts.
	[HarmonyPatch(typeof(GameManager), nameof(GameManager.StartGame))]
	internal static class Patch_StuckAmmoStart
	{
		private static void Postfix()
		{
			StuckAmmo.WorldStarting();
		}
	}

	// Saves stuck arrows and cleans up when the world stops.
	[HarmonyPatch(typeof(GameManager), nameof(GameManager.SaveAndCleanupWorld))]
	internal static class Patch_StuckAmmoStop
	{
		private static void Prefix()
		{
			StuckAmmo.WorldStopping();
		}
	}

	// Widens the look check so small stuck arrows are easier to aim at and pick up.
	[HarmonyPatch(typeof(PlayerMoveController), nameof(PlayerMoveController.HandleInteraction))]
	internal static class Patch_StuckAmmoLook
	{
		private static void Prefix(PlayerMoveController __instance, WorldRayHitInfo _hitInfo, ref bool _bItemHit, ref RaycastHit _raycastHitItems)
		{
			if (__instance == null)
			{
				return;
			}

			StuckAmmo.WidenLook(__instance.entityPlayerLocal, _hitInfo, ref _bItemHit, ref _raycastHitItems);
			StuckAmmo.HoldSweep(__instance.entityPlayerLocal, __instance.playerInput, _bItemHit, _raycastHitItems, _hitInfo);
		}
	}

	// Sends the stuck arrow list to a player who joins, so they see the same arrows.
	[HarmonyPatch(typeof(GameManager), nameof(GameManager.PlayerSpawnedInWorld))]
	internal static class Patch_StuckAmmoJoin
	{
		private static void Postfix(ClientInfo _cInfo, int _entityId)
		{
			int entityId = _entityId;
			if (entityId < 0 && _cInfo != null)
			{
				entityId = _cInfo.entityId;
			}

			if (_cInfo != null)
			{
				StuckAmmo.PlayerJoined(entityId);
			}
		}
	}
}
