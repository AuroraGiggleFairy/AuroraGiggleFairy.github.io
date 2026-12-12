using System.Reflection;
using HarmonyLib;
using UnityEngine;

// Drones Plus docking: parks a drone at its dock and keeps it there until it is called back.
namespace DronesPlus
{
	public static partial class DroneDock
	{
		public const string BuffName = "buffAGFDroneDocked";
		public const string CommandDock = "drone_command_dock";
		public const string CommandUndock = "drone_command_undock";

		const float BehindDistance = 0.8f;
		const float AboveChest = 0.625f;
		const float VehicleBehind = 1.175f;
		const float VehicleAbove = 1.375f;
		const float SnapLerp = 0.55f;

		static readonly MethodInfo SetNoClip = AccessTools.Method(typeof(EntityDrone), "setNoClip");
		static readonly MethodInfo RotateTo = AccessTools.Method(typeof(EntityDrone), "rotateTo");
		static readonly object[] SetNoClipTrue = { true };
		static readonly object[] RotateToArgs = new object[1];

		public static bool IsDocked(EntityPlayer player)
		{
			return player?.Buffs != null && player.Buffs.HasBuff(BuffName);
		}

		public static void Dock(EntityPlayer player, EntityDrone drone = null)
		{
			if (player == null)
			{
				return;
			}

			drone = drone ?? FindOwnedDrone(player);
			if (drone == null)
			{
				return;
			}

			if (drone.OrderState == EntityDrone.Orders.Stay)
			{
				drone.FollowMode();
			}

			SetNoClip?.Invoke(drone, SetNoClipTrue);
			drone.clearCurrentPath();
			drone.motion = Vector3.zero;
			if (player.Buffs != null && !player.Buffs.HasBuff(BuffName))
			{
				player.Buffs.AddBuff(BuffName);
			}
		}

		public static void Undock(EntityPlayer player)
		{
			ClearDocked(player);
		}

		public static void ClearDocked(EntityPlayer player)
		{
			if (player?.Buffs != null && player.Buffs.HasBuff(BuffName))
			{
				player.Buffs.RemoveBuff(BuffName);
			}
		}

		public static bool TickDocked(EntityDrone drone)
		{
			EntityAlive owner = drone?.Owner;
			if (owner == null)
			{
				return false;
			}

			EntityPlayer player = owner as EntityPlayer;
			if (player == null || !IsDocked(player) || drone.IsDead())
			{
				return false;
			}

			EntityDrone.State state = drone.GetState();
			if (state == EntityDrone.State.Heal || state == EntityDrone.State.Attack || state == EntityDrone.State.Shutdown)
			{
				return true;
			}

			if (TalkingTo(player, drone))
			{
				SetNoClip?.Invoke(drone, SetNoClipTrue);
				drone.clearCurrentPath();
				drone.motion = Vector3.zero;
				return true;
			}

			SetNoClip?.Invoke(drone, SetNoClipTrue);
			drone.clearCurrentPath();
			drone.motion = Vector3.zero;
			Vector3 target = GetDockPosition(owner);
			Vector3 next = Vector3.Lerp(drone.position, target, SnapLerp);
			if ((next - target).sqrMagnitude < 0.0009f)
			{
				next = target;
			}

			drone.SetPosition(next);
			Vector3 look = owner.getChestPosition() - drone.position;
			look.y = 0f;
			if (look.sqrMagnitude > 0.001f)
			{
				RotateToArgs[0] = look.normalized;
				RotateTo?.Invoke(drone, RotateToArgs);
			}

			return true;
		}

		static Vector3 GetDockPosition(EntityAlive owner)
		{
			Entity vehicle = owner.AttachedToEntity;
			if (vehicle != null)
			{
				Vector3 fwd = vehicle.transform.forward;
				fwd.y = 0f;
				if (fwd.sqrMagnitude < 0.001f)
				{
					fwd = Vector3.forward;
				}
				else
				{
					fwd.Normalize();
				}

				return vehicle.position - fwd * VehicleBehind + Vector3.up * VehicleAbove;
			}

			Vector3 chest = owner.getChestPosition();
			Vector3 back = owner.GetLookVector();
			back.y = 0f;
			if (back.sqrMagnitude < 0.001f)
			{
				back = Vector3.forward;
			}
			else
			{
				back.Normalize();
			}

			return chest - back * BehindDistance + Vector3.up * AboveChest;
		}

		static bool TalkingTo(EntityPlayer player, EntityDrone drone)
		{
			if (!(player is EntityPlayerLocal local) || drone == null)
			{
				return false;
			}

			LocalPlayerUI ui = LocalPlayerUI.GetUIForPlayer(local);
			if (ui?.windowManager == null || !ui.windowManager.IsWindowOpen("dialog"))
			{
				return false;
			}

			return ui.xui?.Dialog?.Respondent == drone;
		}
	}
}
