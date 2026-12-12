using HarmonyLib;
using UnityEngine;

namespace AGFProjects.ArcheryPlus
{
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

	[HarmonyPatch(typeof(ProjectileMoveScript), "OnDestroy")]
	internal static class Patch_StuckAmmoDestroy
	{
		private static void Prefix(ProjectileMoveScript __instance)
		{
			StuckAmmo.UnbindDying(__instance);
		}
	}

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

	[HarmonyPatch(typeof(GameManager), nameof(GameManager.Update))]
	internal static class Patch_StuckAmmoTick
	{
		private static void Postfix()
		{
			StuckAmmo.Tick();
		}
	}

	[HarmonyPatch(typeof(GameManager), nameof(GameManager.StartGame))]
	internal static class Patch_StuckAmmoStart
	{
		private static void Postfix()
		{
			StuckAmmo.WorldStarting();
		}
	}

	[HarmonyPatch(typeof(GameManager), nameof(GameManager.SaveAndCleanupWorld))]
	internal static class Patch_StuckAmmoStop
	{
		private static void Prefix()
		{
			StuckAmmo.WorldStopping();
		}
	}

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
