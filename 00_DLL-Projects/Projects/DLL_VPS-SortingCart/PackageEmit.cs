namespace SortingCart
{
	// These package types stay off knownPackageTypes. The server sends that list to every
	// client before login, and a client that does not know a name is kicked.
	internal static class PackageEmit
	{
		internal static void Prepare(params System.Type[] packageTypes)
		{
			_ = packageTypes;
		}

		internal static T Take<T>() where T : NetPackage
		{
			return null;
		}
	}
}
