using System.Collections.Generic;
using HarmonyLib;

namespace AGF.Compat.SevenDaysToAutomate
{
	public static class Patch_HordeCompass
	{
		const string TrackerBuff = "buffZAlert";
		const string TrackerCVar = "agfVet";
		const string PlayerIcon = "ui_game_symbol_players";

		static readonly List<NavObject> Swapped = new List<NavObject>();
		static readonly List<string> PreviousIcons = new List<string>();

		public static void Before(EntityPlayerLocal localPlayer)
		{
			Swapped.Clear();
			PreviousIcons.Clear();
			if (!TrackerOn(localPlayer) || localPlayer.Waypoints == null || localPlayer.Waypoints.Collection == null)
				return;

			List<Waypoint> pins = localPlayer.Waypoints.Collection.list;
			for (int i = 0; i < pins.Count; i++)
			{
				Waypoint waypoint = pins[i];
				NavObject nav = waypoint != null ? waypoint.navObject : null;
				if (!IsHordePin(waypoint) || nav == null || nav.NavObjectClass == null || !nav.NavObjectClass.UseOverrideIcon)
					continue;

				if (nav.OverrideSpriteName == PlayerIcon)
					continue;

				PreviousIcons.Add(nav.OverrideSpriteName);
				nav.OverrideSpriteName = PlayerIcon;
				Swapped.Add(nav);
			}
		}

		public static void After()
		{
			for (int i = 0; i < Swapped.Count; i++)
				Swapped[i].OverrideSpriteName = PreviousIcons[i];
			Swapped.Clear();
			PreviousIcons.Clear();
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
