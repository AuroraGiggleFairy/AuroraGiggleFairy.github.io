using System;
using System.Collections.Generic;
using HarmonyLib;

// Drones Plus drone commands: adds dock and rename to the drone's interact menu.
namespace DronesPlus
{
	// Drone interact menu patches.
	[HarmonyPatch]
	public static class Patch_EntityDrone
	{
		// Adds the Drones Plus commands to the drone's interact menu.
		[HarmonyPatch(typeof(EntityDrone), "InitLocalActivationCommands")]
		[HarmonyPostfix]
		public static void Postfix_InitLocalActivationCommands(Action<EntityActivationCommand> _addCallback)
		{
			if (_addCallback == null)
			{
				return;
			}

			_addCallback(new EntityActivationCommand(DroneDock.CommandDock, "player"));
			_addCallback(new EntityActivationCommand(DroneDock.CommandUndock, "run"));
		}

		// Puts the Drones Plus commands in the right order in the menu.
		[HarmonyPatch(typeof(EntityDrone), "ReorderActivationCommands")]
		[HarmonyPostfix]
		public static void Postfix_ReorderActivationCommands(List<EntityActivationCommand> _commands)
		{
			if (_commands == null)
			{
				return;
			}

			Entity.MoveActivationCommandAfter(_commands, DroneDock.CommandDock, "drone_command_follow");
			Entity.MoveActivationCommandAfter(_commands, DroneDock.CommandUndock, DroneDock.CommandDock);
		}

		// Turns the Drones Plus commands on or off based on who is looking at the drone.
		[HarmonyPatch(typeof(Entity), nameof(Entity.UpdateActivationCommands))]
		[HarmonyPostfix]
		public static void Postfix_UpdateActivationCommands(Entity __instance, EntityPlayerLocal _playerFocusing)
		{
			if (!(__instance is EntityDrone drone))
			{
				return;
			}

			EntityActivationCommand[] commands = drone.GetActivationCommands();
			if (commands == null)
			{
				return;
			}

			bool allowed = _playerFocusing != null
				&& !drone.IsDead()
				&& drone.belongsToPlayerId(_playerFocusing.entityId)
				&& drone.GetState() != EntityDrone.State.Shutdown;
			bool docked = DroneDock.IsDocked(_playerFocusing);
			for (int i = 0; i < commands.Length; i++)
			{
				string id = commands[i].commandId;
				if (id != DroneDock.CommandDock && id != DroneDock.CommandUndock)
				{
					continue;
				}

				EntityActivationCommand command = commands[i];
				command.enabled = allowed && (id == DroneDock.CommandDock ? !docked : docked);
				commands[i] = command;
			}
		}

		// Runs a Drones Plus command when the player picks it.
		[HarmonyPatch(typeof(EntityDrone), "OnEntityActivated")]
		[HarmonyPostfix]
		public static void Postfix_OnEntityActivated(EntityDrone __instance, EntityActivationCommand _command, EntityPlayerLocal _playerFocusing)
		{
			if (string.IsNullOrEmpty(_command.commandId))
			{
				return;
			}

			if (_command.commandId.EqualsCaseInsensitive(DroneDock.CommandDock))
			{
				DroneDock.Dock(_playerFocusing, __instance);
			}
			else if (_command.commandId.EqualsCaseInsensitive(DroneDock.CommandUndock))
			{
				DroneDock.Undock(_playerFocusing);
			}
		}

		// Follow/Idle prefixes: block vanilla follow/idle while docked, and snap.
		// OnUpdateEntity postfix: snap after the rest of the update; this is also
		// the only hook that runs in other states and on clients (those never run
		// the prefixes). Both are kept on purpose.
		[HarmonyPatch(typeof(EntityDrone), "followState")]
		[HarmonyPrefix]
		public static bool Prefix_followState(EntityDrone __instance)
		{
			return !DroneDock.TickDocked(__instance);
		}

		// Skips the drone's idle behavior while it is docked, so it stays put.
		[HarmonyPatch(typeof(EntityDrone), "idleState")]
		[HarmonyPrefix]
		public static bool Prefix_idleState(EntityDrone __instance)
		{
			return !DroneDock.TickDocked(__instance);
		}

		// Keeps a docked drone parked each update.
		[HarmonyPatch(typeof(EntityDrone), nameof(EntityDrone.OnUpdateEntity))]
		[HarmonyPostfix]
		public static void Postfix_OnUpdateEntity(EntityDrone __instance)
		{
			DroneDock.TickDocked(__instance);
		}

		// Clears the dock when the drone goes into sentry mode.
		[HarmonyPatch(typeof(EntityDrone), nameof(EntityDrone.SentryMode))]
		[HarmonyPostfix]
		public static void Postfix_SentryMode(EntityDrone __instance)
		{
			if (__instance.Owner is EntityPlayer player)
			{
				DroneDock.ClearDocked(player);
			}
		}

		// Clears the dock when the drone is picked up.
		[HarmonyPatch(typeof(EntityDrone), "pickup")]
		[HarmonyPostfix]
		public static void Postfix_pickup(EntityDrone __instance)
		{
			if (__instance.Owner is EntityPlayer player)
			{
				DroneDock.ClearDocked(player);
			}
		}
	}
}
