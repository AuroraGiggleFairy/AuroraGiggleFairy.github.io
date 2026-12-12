using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace AGFProjects.ShowAmmoFix
{
	/// <summary>
	/// Vanilla loaded-ammo fix, shipped as ShowAmmoFix.dll. The game spawns the
	/// loaded bolt or arrow as its own mesh, and another player can take a loaded
	/// crossbow bolt. Remove this DLL if the game corrects that. Other archery
	/// features stay in ArcheryPlus.dll.
	/// The mesh is shown on each client. The collect block also runs on the server.
	/// </summary>
	internal static class LoadedAmmo
	{
		private const string JointName = "ProjectileJoint";

		internal static bool IsProjectileWeapon(ItemActionLauncher launcher)
		{
			return launcher is ItemActionCatapult || MagazineHasCrossbow(launcher);
		}

		internal static void EnsureProjectile(ItemActionLauncher launcher, ItemActionData action)
		{
			if (GameManager.IsDedicatedServer)
			{
				return;
			}

			ItemActionLauncher.ItemActionDataLauncher data = action as ItemActionLauncher.ItemActionDataLauncher;
			ItemValue item = action?.invData?.itemValue;
			if (data == null || item == null || data.projectileTs == null)
			{
				return;
			}

			List<Transform> projectiles = data.projectileTs;
			for (int i = projectiles.Count - 1; i >= 0; i--)
			{
				if (projectiles[i] == null)
				{
					projectiles.RemoveAt(i);
				}
			}

			if (projectiles.Count == 0 && item.Meta <= 0)
			{
				return;
			}

			Transform model = data.invData != null ? data.invData.model : null;
			Transform joint = ProjectileJoint(data);
			for (int i = 0; i < projectiles.Count; i++)
			{
				Place(projectiles[i], joint, model);
			}

			if (projectiles.Count > 0 || item.Meta <= 0 || joint == null)
			{
				return;
			}

			Transform shot = launcher.instantiateProjectile(action);
			if (shot != null)
			{
				projectiles.Add(shot);
			}
		}

		internal static void EnsureHeld(ItemInventoryData held)
		{
			if (GameManager.IsDedicatedServer || held == null || held.item == null || held.actionData == null)
			{
				return;
			}

			ItemAction[] actions = held.item.Actions;
			if (actions == null)
			{
				return;
			}

			int count = actions.Length;
			if (held.actionData.Count < count)
			{
				count = held.actionData.Count;
			}

			for (int i = 0; i < count; i++)
			{
				ItemActionLauncher launcher = actions[i] as ItemActionLauncher;
				if (launcher != null && IsProjectileWeapon(launcher))
				{
					EnsureProjectile(launcher, held.actionData[i]);
				}
			}
		}

		internal static void Place(Transform projectile, Transform joint, Transform model)
		{
			if (projectile == null || joint == null)
			{
				return;
			}

			if (projectile.parent != joint)
			{
				projectile.SetParent(joint, false);
				projectile.localPosition = Vector3.zero;
				projectile.localRotation = Quaternion.identity;
				projectile.localScale = Vector3.one;
			}

			if (!projectile.gameObject.activeSelf)
			{
				projectile.gameObject.SetActive(true);
			}

			int layer = VisibleLayer(model, projectile);
			if (layer == 0)
			{
				layer = joint.gameObject.layer;
			}

			if (layer != 0 && projectile.gameObject.layer != layer)
			{
				Utils.SetLayerRecursively(projectile.gameObject, layer);
			}
		}

		internal static Transform ProjectileJoint(ItemActionLauncher.ItemActionDataLauncher data)
		{
			Transform model = data.invData != null ? data.invData.model : null;
			Transform joint = data.projectileJointT;
			if (joint != null && model != null && joint.IsChildOf(model))
			{
				return joint;
			}

			joint = FindNamed(model, JointName);
			data.projectileJointT = joint;
			return joint;
		}

		private static Transform FindNamed(Transform root, string name)
		{
			if (root == null)
			{
				return null;
			}

			Transform[] children = root.GetComponentsInChildren<Transform>(true);
			for (int i = 0; i < children.Length; i++)
			{
				Transform child = children[i];
				if (child != null && child.name == name)
				{
					return child;
				}
			}

			return null;
		}

		private static int VisibleLayer(Transform model, Transform projectile)
		{
			if (model == null)
			{
				return 0;
			}

			MeshRenderer[] renderers = model.GetComponentsInChildren<MeshRenderer>(true);
			for (int i = 0; i < renderers.Length; i++)
			{
				MeshRenderer renderer = renderers[i];
				if (renderer == null || renderer.gameObject.layer == 0)
				{
					continue;
				}

				if (projectile != null && (renderer.transform == projectile || renderer.transform.IsChildOf(projectile)))
				{
					continue;
				}

				return renderer.gameObject.layer;
			}

			return 0;
		}

		private static bool MagazineHasCrossbow(ItemActionLauncher launcher)
		{
			string[] names = launcher != null ? launcher.MagazineItemNames : null;
			if (names == null)
			{
				return false;
			}

			for (int i = 0; i < names.Length; i++)
			{
				if (HasCrossbow(names[i]))
				{
					return true;
				}
			}

			return false;
		}

		private static bool HasCrossbow(string name)
		{
			return !string.IsNullOrEmpty(name) && name.IndexOf("Crossbow", System.StringComparison.OrdinalIgnoreCase) >= 0;
		}

		internal static bool IsLoadedCrossbowBolt(ProjectileMoveScript shot)
		{
			if (shot == null || shot.state == ProjectileMoveScript.State.Sticky)
			{
				return false;
			}

			ItemValue projectile = shot.itemValueProjectile;
			if (projectile == null)
			{
				return false;
			}

			ItemClass item = ItemClass.GetForId(projectile.type);
			return item != null && HasCrossbow(item.Name);
		}
	}

	/// <summary>
	/// The loaded bolt is a projectile on the weapon. Collecting it takes that mesh.
	/// A bolt stuck in the world is sticky and can still be picked up.
	/// </summary>
	[HarmonyPatch(typeof(ProjectileMoveScript), nameof(ProjectileMoveScript.TryCollect))]
	internal static class Patch_LoadedAmmoNoTake
	{
		private static bool Prefix(ProjectileMoveScript __instance, ref bool __result)
		{
			if (!LoadedAmmo.IsLoadedCrossbowBolt(__instance))
			{
				return true;
			}

			__result = false;
			return false;
		}
	}

	[HarmonyPatch(typeof(ItemActionLauncher), nameof(ItemActionLauncher.instantiateProjectile))]
	internal static class Patch_LoadedAmmoPlace
	{
		private static void Postfix(ItemActionLauncher __instance, ItemActionData _actionData, Transform __result)
		{
			if (GameManager.IsDedicatedServer || __result == null || !LoadedAmmo.IsProjectileWeapon(__instance))
			{
				return;
			}

			ItemActionLauncher.ItemActionDataLauncher data = _actionData as ItemActionLauncher.ItemActionDataLauncher;
			if (data == null)
			{
				return;
			}

			Transform model = data.invData != null ? data.invData.model : null;
			LoadedAmmo.Place(__result, LoadedAmmo.ProjectileJoint(data), model);
		}
	}

	[HarmonyPatch(typeof(ItemInventoryData), nameof(ItemInventoryData.SeatModel))]
	internal static class Patch_LoadedAmmoSeat
	{
		private static void Postfix(ItemInventoryData __instance)
		{
			LoadedAmmo.EnsureHeld(__instance);
		}
	}

	[HarmonyPatch(typeof(EntityAlive), nameof(EntityAlive.OnAvatarRebuilt))]
	internal static class Patch_LoadedAmmoAvatar
	{
		private static void Postfix(EntityAlive __instance)
		{
			if (__instance == null || __instance.inventory == null)
			{
				return;
			}

			LoadedAmmo.EnsureHeld(__instance.inventory.holdingItemData);
		}
	}

	[HarmonyPatch(typeof(ItemActionRanged), nameof(ItemActionRanged.OnHoldingUpdate))]
	internal static class Patch_LoadedAmmoShow
	{
		private static void Postfix(ItemActionRanged __instance, ItemActionData _actionData)
		{
			ItemActionLauncher launcher = __instance as ItemActionLauncher;
			if (launcher == null || !LoadedAmmo.IsProjectileWeapon(launcher))
			{
				return;
			}

			LoadedAmmo.EnsureProjectile(launcher, _actionData);
		}
	}
}
