using System;
using System.Reflection;
using Platform;

// Checks whether a player may use a crafting station's storage.
namespace QuartermasterCrafting
{
	internal static class StationAccess
	{
		private static MethodInfo tryAdapter;
		private static MethodInfo isDenied;
		private static bool looked;

		public static bool Denied(EntityPlayer player, Vector3i pos)
		{
			if (player == null)
			{
				return false;
			}

			Bind();
			if (tryAdapter == null || isDenied == null)
			{
				return false;
			}

			World world = GameManager.Instance?.World;
			if (world == null)
			{
				return false;
			}

			object[] args = { world, 0, pos, null, null, false };
			object found = tryAdapter.Invoke(null, args);
			if (!(found is bool ok) || !ok || args[4] == null)
			{
				return false;
			}

			PlatformUserIdentifierAbs userId = GameManager.Instance?.persistentPlayers?.GetPlayerDataFromEntityID(player.entityId)?.PrimaryId;
			object denied = isDenied.Invoke(null, new object[] { world, args[4], userId, player.entityId });
			return denied is bool blocked && blocked;
		}

		private static void Bind()
		{
			if (looked)
			{
				return;
			}

			looked = true;
			Type helpers = null;
			foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
			{
				if (!string.Equals(assembly.GetName().Name, "LockableStations", StringComparison.Ordinal))
				{
					continue;
				}

				helpers = assembly.GetType("LockableWorkstations.LockableWorkstationHelpers");
				if (helpers != null)
				{
					break;
				}
			}

			if (helpers == null)
			{
				return;
			}

			foreach (MethodInfo method in helpers.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
			{
				ParameterInfo[] parameters = method.GetParameters();
				if (method.Name == "TryGetAdapter" && parameters.Length == 6 && tryAdapter == null)
				{
					tryAdapter = method;
				}

				if (method.Name == "IsAccessDenied"
					&& parameters.Length == 4
					&& parameters[0].ParameterType == typeof(WorldBase)
					&& parameters[2].ParameterType == typeof(PlatformUserIdentifierAbs)
					&& parameters[3].ParameterType == typeof(int))
				{
					isDenied = method;
				}
			}

			if (tryAdapter == null || isDenied == null)
			{
				tryAdapter = null;
				isDenied = null;
			}
		}
	}
}
