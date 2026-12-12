using System;
using System.Collections.Generic;

// Checks for Multi Look Storage, so Sorting Cart works with it.
namespace SortingCart
{
	internal static class MultiLookCompat
	{
		private static bool ready;
		private static bool active;

		internal static bool Active
		{
			get
			{
				if (active)
				{
					return true;
				}

				active = ModNamed("AGF-MultiLookStorage") || ModNameContains("MultiLookStorage");
				if (active && !ready)
				{
					ready = true;
					Log.Info("Multi-Look Storage linked; open player crates stay sortable.");
				}

				return active;
			}
		}

		private static bool ModNamed(string name)
		{
			List<Mod> mods = ModManager.GetLoadedMods();
			if (mods == null)
			{
				return false;
			}

			for (int i = 0; i < mods.Count; i++)
			{
				if (string.Equals(mods[i]?.Name, name, StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
			}

			return false;
		}

		private static bool ModNameContains(string token)
		{
			List<Mod> mods = ModManager.GetLoadedMods();
			if (mods == null || string.IsNullOrEmpty(token))
			{
				return false;
			}

			for (int i = 0; i < mods.Count; i++)
			{
				string name = mods[i]?.Name;
				if (!string.IsNullOrEmpty(name) && name.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0)
				{
					return true;
				}
			}

			return false;
		}
	}
}
