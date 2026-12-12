using HarmonyLib;

// Drones Plus name display: shows the custom drone name instead of the default name.
namespace DronesPlus
{
	// Uses the drone's custom name wherever the game shows its name.
	[HarmonyPatch(typeof(Entity), "get_LocalizedEntityName")]
	public static class Patch_LocalizedName
	{
		public static void Postfix(Entity __instance, ref string __result)
		{
			if (__instance is EntityDrone drone && DroneItemName.HasCustomName(drone))
			{
				__result = drone.EntityName;
			}
		}
	}
}
