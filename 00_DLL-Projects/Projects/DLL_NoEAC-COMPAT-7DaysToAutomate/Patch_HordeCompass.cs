using System.Collections.Generic;
using HarmonyLib;

namespace AGF.Compat.SevenDaysToAutomate
{
	public static class Patch_HordeCompass
	{
		const string TrackerBuff = "buffZAlert";
		const string TrackerCVar = "agfVet";

		static readonly List<NavObject> Hidden = new List<NavObject>();
		static readonly List<bool> PreviousHidden = new List<bool>();

		public static void Before(EntityPlayerLocal localPlayer)
		{
			Hidden.Clear();
			PreviousHidden.Clear();
			if (!TrackerOn(localPlayer) || localPlayer.Waypoints == null || localPlayer.Waypoints.Collection == null)
				return;

			List<Waypoint> pins = localPlayer.Waypoints.Collection.list;
			for (int i = 0; i < pins.Count; i++)
			{
				Waypoint waypoint = pins[i];
				NavObject nav = waypoint != null ? waypoint.navObject : null;
				if (!IsHordePin(waypoint) || nav == null)
					continue;

				PreviousHidden.Add(nav.hiddenOnCompass);
				nav.hiddenOnCompass = true;
				Hidden.Add(nav);
			}
		}

		public static void After()
		{
			for (int i = 0; i < Hidden.Count; i++)
				Hidden[i].hiddenOnCompass = PreviousHidden[i];
			Hidden.Clear();
			PreviousHidden.Clear();
		}

		static bool TrackerOn(EntityPlayerLocal player)
		{
			if (player?.Buffs == null)
				return false;
			if (player.Buffs.HasBuff(TrackerBuff))
				return true;
			return player.Buffs.GetCustomVar(TrackerCVar) >= 1f;
		}

		static bool IsHordePin(Waypoint waypoint)
		{
			string name = waypoint?.GetType().Name;
			return name == "HordeMarkWaypoint" || name == "HiveMarkWaypoint";
		}
	}
}