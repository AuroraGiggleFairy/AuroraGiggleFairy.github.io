using System;
using System.IO;
using HarmonyLib;

// Drones Plus drone name sync: sends the custom drone name with the drone's network data.
namespace DronesPlus
{
	// Drone name sync patches.
	[HarmonyPatch]
	public static class Patch_DroneName
	{
		const ushort NameMagic = 0xA6F1;

		// Adds the custom name to the drone's sync data, so other players see it.
		[HarmonyPatch(typeof(EntityDrone), nameof(EntityDrone.WriteSyncData))]
		[HarmonyPostfix]
		public static void Postfix_WriteSyncData(EntityDrone __instance, PooledBinaryWriter _bw)
		{
			BinaryWriter writer = _bw;
			writer.Write(NameMagic);
			string name = DroneItemName.HasCustomName(__instance) ? __instance.EntityName : string.Empty;
			writer.Write(name ?? string.Empty);
		}

		// Reads the custom name from the drone's sync data.
		[HarmonyPatch(typeof(EntityDrone), nameof(EntityDrone.ReadSyncData))]
		[HarmonyPostfix]
		public static void Postfix_ReadSyncData(EntityDrone __instance, PooledBinaryReader _br)
		{
			Stream stream = _br?.BaseStream;
			if (stream == null || !stream.CanSeek || stream.Length - stream.Position < 2)
			{
				return;
			}

			long start = stream.Position;
			try
			{
				if (_br.ReadUInt16() != NameMagic)
				{
					stream.Position = start;
					return;
				}

				string name = _br.ReadString() ?? string.Empty;
				if (string.IsNullOrEmpty(name))
				{
					if (DroneItemName.HasCustomName(__instance))
					{
						__instance.SetEntityName(DroneItemName.GetClassName(__instance));
					}

					DroneItemName.WriteToItem(__instance);
					return;
				}

				__instance.SetEntityName(name);
				if (__instance.NavObject != null)
				{
					__instance.NavObject.name = name;
				}

				DroneItemName.WriteToItem(__instance);
			}
			catch (Exception e)
			{
				Log.Warning($"{ModAPI.LogPrefix} Drone name was not read. {e.Message}");
				if (stream.CanSeek)
				{
					stream.Position = start;
				}
			}
		}

		// Shows the custom drone name on its map marker.
		[HarmonyPatch(typeof(EntityDrone), "HandleNavObject")]
		[HarmonyPostfix]
		public static void Postfix_HandleNavObject(EntityDrone __instance)
		{
			if (__instance?.NavObject != null && DroneItemName.HasCustomName(__instance))
			{
				__instance.NavObject.name = __instance.EntityName;
			}
		}
	}
}
