using System;
using System.Collections.Generic;
using System.Reflection;

// Links Sorting Cart to Quartermaster Crafting when both are loaded.
namespace SortingCart
{
	internal static class QuartermasterLink
	{
		private delegate void EnsureDel(EntityPlayer player, Vector3i origin);
		private delegate bool CopyDel(EntityPlayer player, Vector3i origin, List<TileEntity> dest);

		private static bool looked;
		private static bool present;
		private static EnsureDel ensure;
		private static CopyDel copy;

		public static bool Present
		{
			get
			{
				Resolve();
				return present;
			}
		}

		public static void Ensure(EntityPlayer player, Vector3i origin)
		{
			Resolve();
			ensure?.Invoke(player, origin);
		}

		public static bool TryCopy(EntityPlayer player, Vector3i origin, List<TileEntity> dest)
		{
			Resolve();
			if (copy == null)
			{
				return false;
			}

			return copy(player, origin, dest);
		}

		private static void Resolve()
		{
			if (looked)
			{
				return;
			}

			looked = true;
			Type api = null;
			Assembly[] loaded = AppDomain.CurrentDomain.GetAssemblies();
			for (int i = 0; i < loaded.Length; i++)
			{
				api = loaded[i].GetType("QuartermasterCrafting.QuartermasterApi");
				if (api != null)
				{
					break;
				}
			}

			if (api == null)
			{
				return;
			}

			MethodInfo ensureMethod = api.GetMethod("EnsureScan", BindingFlags.Public | BindingFlags.Static);
			MethodInfo copyMethod = api.GetMethod("TryCopyStorageTiles", BindingFlags.Public | BindingFlags.Static);
			if (ensureMethod == null || copyMethod == null)
			{
				return;
			}

			ensure = (EnsureDel)Delegate.CreateDelegate(typeof(EnsureDel), ensureMethod);
			copy = (CopyDel)Delegate.CreateDelegate(typeof(CopyDel), copyMethod);
			present = true;
		}
	}
}
