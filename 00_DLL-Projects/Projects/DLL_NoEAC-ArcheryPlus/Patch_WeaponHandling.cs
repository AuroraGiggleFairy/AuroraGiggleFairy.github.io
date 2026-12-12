using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace AGFProjects.ArcheryPlus
{
	/// <summary>
	/// Bows keep a held attack through the nock and start the next draw when that nock ends.
	/// A crossbow waits for the player to reload.
	/// </summary>
	internal static class WeaponHandling
	{
		private static readonly FieldInfo SoundDrawField = AccessTools.Field(typeof(ItemActionCatapult), "soundDraw");

		internal static bool AttackHeld(EntityPlayerLocal player)
		{
			if (player == null || player.isEntityRemote || player.IsDead())
			{
				return false;
			}

			PlayerMoveController controller = PlayerMoveController.Instance;
			if (controller == null || !controller.bAllowPlayerInput)
			{
				return false;
			}

			if (player.CancellingInventoryActions || (player.inventory != null && player.inventory.IsHandSwitching()))
			{
				return false;
			}

			PlayerActionsLocal input = player.playerInput;
			return input != null && input.Primary != null && input.Primary.IsPressed;
		}

		internal static void BeginDraw(ItemActionCatapult action, ItemActionCatapult.ItemActionDataCatapult data)
		{
			if (action == null || data == null || data.m_bActivated || data.invData == null)
			{
				return;
			}

			EntityAlive holder = data.invData.holdingEntity;
			if (holder == null)
			{
				return;
			}

			data.m_bActivated = true;
			data.m_ActivateTime = Time.time;
			holder.SpecialAttack = true;
			string sound = SoundDrawField != null ? SoundDrawField.GetValue(action) as string : null;
			if (!string.IsNullOrEmpty(sound))
			{
				holder.PlayOneShot(sound);
			}

			EntityPlayerLocal player = holder as EntityPlayerLocal;
			if (player != null)
			{
				player.StartTPCameraLockTimer();
			}
		}
	}

	// Keeps the bow drawn while the fire button is held through the nock.
	[HarmonyPatch(typeof(ItemActionCatapult), nameof(ItemActionCatapult.OnHoldingUpdate))]
	internal static class Patch_BowHoldDraw
	{
		private static void Postfix(ItemActionCatapult __instance, ItemActionData _actionData)
		{
			HoldThroughNock(__instance, _actionData);
		}

		internal static void PatchSubclasses(Harmony harmony)
		{
			HarmonyMethod hold = new HarmonyMethod(typeof(Patch_BowHoldDraw), nameof(Postfix));
			HarmonyMethod release = new HarmonyMethod(typeof(Patch_BowHoldRelease), nameof(Patch_BowHoldRelease.Prefix));
			try
			{
				foreach (Type type in AccessTools.AllTypes())
				{
					if (type == null || type == typeof(ItemActionCatapult) || !typeof(ItemActionCatapult).IsAssignableFrom(type))
					{
						continue;
					}

					MethodInfo update = Declared(type, "OnHoldingUpdate", typeof(ItemActionData));
					if (update != null)
					{
						harmony.Patch(update, postfix: hold);
					}

					MethodInfo execute = Declared(type, "ExecuteAction", typeof(ItemActionData), typeof(bool));
					if (execute != null)
					{
						harmony.Patch(execute, prefix: release);
					}
				}
			}
			catch (Exception ex)
			{
				Log.Warning("[ArcheryPlus] Modded bow hold patch was not fully applied: " + ex.Message);
			}
		}

		private static void HoldThroughNock(ItemActionCatapult action, ItemActionData actionData)
		{
			ItemActionCatapult.ItemActionDataCatapult data = actionData as ItemActionCatapult.ItemActionDataCatapult;
			EntityPlayerLocal player = data != null && data.invData != null ? data.invData.holdingEntity as EntityPlayerLocal : null;
			if (data == null || data.m_bActivated || player == null)
			{
				return;
			}

			if (ItemActionRanged.Reloading(data) || !WeaponHandling.AttackHeld(player))
			{
				return;
			}

			if (!action.InfiniteAmmo && data.invData.itemValue.Meta <= 0 && !action.HasInfiniteAmmo(data))
			{
				return;
			}

			WeaponHandling.BeginDraw(action, data);
		}

		private static MethodInfo Declared(Type type, string name, params Type[] parameters)
		{
			return type.GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly, null, parameters, null);
		}
	}

	// Handles letting go of a held bow draw, so the shot fires the right way.
	[HarmonyPatch(typeof(ItemActionCatapult), nameof(ItemActionCatapult.ExecuteAction))]
	internal static class Patch_BowHoldRelease
	{
		internal static void Prefix(ItemActionData _actionData, bool _bReleased)
		{
			if (!_bReleased)
			{
				return;
			}

			ItemActionCatapult.ItemActionDataCatapult data = _actionData as ItemActionCatapult.ItemActionDataCatapult;
			if (data == null || !data.m_bActivated || ItemActionRanged.Reloading(data))
			{
				return;
			}

			if (Time.time - data.m_LastShotTime < data.Delay)
			{
				data.m_LastShotTime = Time.time - data.Delay - 0.05f;
			}
		}
	}

	/// <summary>
	/// The compound crossbow keeps its own string and bolt on the weapon animator.
	/// The shared weapon animator only moves the hands and leaves the bolt off.
	/// </summary>
	internal static class CompoundCrossbow
	{
		private static readonly int ReloadState = Animator.StringToHash("AdvancedCompoundCrossbowReload");

		internal static bool IsHeld(EntityAlive entity)
		{
			ItemClass item = entity != null && entity.inventory != null ? entity.inventory.holdingItem : null;
			if (item == null)
			{
				return false;
			}

			if (item.HoldType == 69)
			{
				return true;
			}

			return !string.IsNullOrEmpty(item.Name) && item.Name.IndexOf("CompoundCrossbow", StringComparison.OrdinalIgnoreCase) >= 0;
		}

		internal static void KeepHold(Animator anim, RuntimeAnimatorController original)
		{
			if (anim == null || original == null || anim.runtimeAnimatorController == original)
			{
				return;
			}

			RuntimeAnimatorController swapped = anim.runtimeAnimatorController;
			anim.runtimeAnimatorController = original;
			bool originalHas = anim.HasState(0, ReloadState);
			anim.runtimeAnimatorController = swapped;
			if (originalHas && !anim.HasState(0, ReloadState))
			{
				anim.runtimeAnimatorController = original;
			}
		}

		internal static void PlayReload(Transform model, EntityAlive entity)
		{
			Animator anim = model != null ? model.GetComponent<Animator>() : null;
			if (anim == null || !anim.HasState(0, ReloadState))
			{
				return;
			}

			if (entity != null && !entity.isEntityRemote && entity.emodel != null && entity.emodel.avatarController != null)
			{
				entity.emodel.avatarController.CancelEvent("WeaponFire");
			}

			anim.CrossFade(ReloadState, 0.05f, 0, 0f);
		}
	}

	// Sets the compound crossbow hold pose when it goes in the right hand.
	[HarmonyPatch(typeof(AvatarMultiBodyController), nameof(AvatarMultiBodyController.SetInRightHand))]
	internal static class Patch_CompoundCrossbowHold
	{
		private static void Prefix(Transform _transform, ref RuntimeAnimatorController __state)
		{
			Animator anim = _transform != null ? _transform.GetComponent<Animator>() : null;
			__state = anim != null ? anim.runtimeAnimatorController : null;
		}

		private static void Postfix(AvatarMultiBodyController __instance, Transform _transform, RuntimeAnimatorController __state)
		{
			if (!CompoundCrossbow.IsHeld(__instance != null ? __instance.Entity : null))
			{
				return;
			}

			Animator anim = _transform != null ? _transform.GetComponent<Animator>() : null;
			CompoundCrossbow.KeepHold(anim, __state);
		}
	}

	// Fixes the compound crossbow animation after a reload.
	[HarmonyPatch(typeof(ItemActionLauncher), nameof(ItemActionLauncher.ReloadGun))]
	internal static class Patch_CompoundCrossbowReload
	{
		private static void Postfix(ItemActionData _actionData)
		{
			EntityAlive entity = _actionData != null && _actionData.invData != null ? _actionData.invData.holdingEntity : null;
			if (entity == null || entity.isEntityRemote || !CompoundCrossbow.IsHeld(entity))
			{
				return;
			}

			CompoundCrossbow.PlayReload(_actionData.invData.model, entity);
		}
	}
}
