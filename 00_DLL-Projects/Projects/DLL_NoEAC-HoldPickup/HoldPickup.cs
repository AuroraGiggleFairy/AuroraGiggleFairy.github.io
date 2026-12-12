using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

// Hold Pickup: hold the interact key to pick up items one after another without tapping.
namespace AGFProjects.HoldPickup
{
	// Checks for a held interact key after each look update, so pickups keep going.
	[HarmonyPatch(typeof(PlayerMoveController), nameof(PlayerMoveController.HandleInteraction))]
	internal static class Patch_HoldPickup
	{
		private static void Postfix(PlayerMoveController __instance, WorldRayHitInfo _hitInfo, bool _activate)
		{
			HoldPickup.AfterLook(__instance, _hitInfo, _activate);
		}
	}

	internal static class HoldPickup
	{
		private const string ArcheryMod = "AGF-ArcheryPlus";

		private static readonly HashSet<string> seen = new HashSet<string>();

		private static readonly FieldInfo radialRequested = AccessTools.Field(typeof(XUiC_Radial), "isOpenRequested");

		private static bool menuLatch;

		internal static void AfterLook(PlayerMoveController controller, WorldRayHitInfo hit, bool activate)
		{
			if (controller == null || GameManager.IsDedicatedServer)
			{
				return;
			}

			EntityPlayerLocal player = controller.entityPlayerLocal;
			if (player == null || !player.IsAlive())
			{
				return;
			}

			if (!Held(controller.playerInput))
			{
				seen.Clear();
				menuLatch = false;
				return;
			}

			if (MenuOpen(player))
			{
				menuLatch = true;
			}

			if (activate)
			{
				if (!menuLatch)
				{
					Remember(player, hit);
				}

				return;
			}

			if (menuLatch || player.AttachedToEntity != null)
			{
				return;
			}

			if (player.TPCameraCheckResult == eTPCameraCheckResult.LineOfSightCheckFailed)
			{
				return;
			}

			Take(player, hit);
		}

		private static void Remember(EntityPlayerLocal player, WorldRayHitInfo hit)
		{
			if (!TryTarget(player, hit, out string key, out _, out _, out _))
			{
				return;
			}

			seen.Add(key);
		}

		private static void Take(EntityPlayerLocal player, WorldRayHitInfo hit)
		{
			if (!TryTarget(player, hit, out string key, out EntityItem item, out ProjectileMoveScript shot, out ThrownWeaponMoveScript thrown))
			{
				return;
			}

			if (!seen.Add(key))
			{
				return;
			}

			if (item != null)
			{
				EntityActivationCommand command;
				if (TrySingleTake(item, player, out command))
				{
					item.ActivateEntityCommand(command, player);
				}

				return;
			}

			if (shot != null)
			{
				shot.TryCollect(player);
				return;
			}

			if (thrown != null)
			{
				thrown.TryCollect(player);
			}
		}

		private static bool TryTarget(EntityPlayerLocal player, WorldRayHitInfo hit, out string key, out EntityItem item, out ProjectileMoveScript shot, out ThrownWeaponMoveScript thrown)
		{
			key = null;
			item = null;
			shot = null;
			thrown = null;
			if (hit == null || !hit.bHitValid || hit.tag == null || !hit.tag.Equals("Item") || hit.transform == null)
			{
				return false;
			}

			float limit = Constants.cCollectItemDistance;
			if (hit.hit.distanceSq >= limit * limit)
			{
				return false;
			}

			if (hit.hitCollider != null && hit.hitCollider.TryGetComponent<EntityCollisionRules>(out EntityCollisionRules rules) && !rules.IsInteractable)
			{
				return false;
			}

			item = FindItem(hit.transform);
			if (item != null)
			{
				if (!TrySingleTake(item, player, out _))
				{
					return false;
				}

				key = "e:" + item.entityId;
				return true;
			}

			shot = hit.transform.GetComponentInChildren<ProjectileMoveScript>();
			if (shot != null)
			{
				if (!ProjectileReady(shot))
				{
					return false;
				}

				key = "p:" + shot.GetInstanceID();
				return true;
			}

			thrown = hit.transform.GetComponentInChildren<ThrownWeaponMoveScript>();
			if (thrown == null || thrown.itemWeapon == null || !thrown.itemWeapon.IsSticky)
			{
				return false;
			}

			key = "t:" + thrown.GetInstanceID();
			return true;
		}

		private static bool TrySingleTake(EntityItem item, EntityPlayerLocal player, out EntityActivationCommand command)
		{
			command = default(EntityActivationCommand);
			item.UpdateActivationCommands(player);
			EntityActivationCommand[] commands = item.GetActivationCommands();
			if (commands == null)
			{
				return false;
			}

			int enabled = 0;
			for (int i = 0; i < commands.Length; i++)
			{
				if (!commands[i].enabled)
				{
					continue;
				}

				enabled++;
				if (enabled > 1)
				{
					return false;
				}

				command = commands[i];
			}

			return enabled == 1 && command.commandId != null && command.commandId.EqualsCaseInsensitive("take");
		}

		private static EntityItem FindItem(Transform transform)
		{
			EntityItem item = transform.GetComponent<EntityItem>();
			if (item != null)
			{
				return item;
			}

			RootTransformRefEntity root = transform.GetComponent<RootTransformRefEntity>();
			if (root != null && root.RootTransform != null)
			{
				return root.RootTransform.GetComponent<EntityItem>();
			}

			return null;
		}

		private static bool ProjectileReady(ProjectileMoveScript shot)
		{
			if (ModManager.GetMod(ArcheryMod) != null)
			{
				return true;
			}

			return shot.itemProjectile != null && shot.itemProjectile.IsSticky;
		}

		private static bool MenuOpen(EntityPlayerLocal player)
		{
			LocalPlayerUI ui = player.PlayerUI;
			if (ui != null && ui.windowManager != null && (ui.windowManager.IsInputActive() || ui.windowManager.IsFullHUDDisabled()))
			{
				return true;
			}

			if (ui == null || ui.xui == null || ui.xui.RadialWindow == null || radialRequested == null)
			{
				return false;
			}

			object value = radialRequested.GetValue(ui.xui.RadialWindow);
			return value is bool armed && armed;
		}

		private static bool Held(PlayerActionsLocal input)
		{
			if (input == null)
			{
				return false;
			}

			if (input.Activate != null && input.Activate.IsPressed)
			{
				return true;
			}

			if (input.VehicleActions != null && input.VehicleActions.Activate != null && input.VehicleActions.Activate.IsPressed)
			{
				return true;
			}

			return input.PermanentActions != null && input.PermanentActions.Activate != null && input.PermanentActions.Activate.IsPressed;
		}
	}
}
