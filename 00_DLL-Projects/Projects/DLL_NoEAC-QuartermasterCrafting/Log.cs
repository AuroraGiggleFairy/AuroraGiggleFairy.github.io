using System;

// Small logging helper for Quartermaster Crafting, so log lines share one prefix.
namespace QuartermasterCrafting
{
	internal static class Log
	{
		public static void Info(string message)
		{
			Console.WriteLine("[QuartermasterCrafting] " + message);
		}

		public static void Error(string message, Exception ex)
		{
			Console.WriteLine("[QuartermasterCrafting] ERROR " + message + " " + ex);
		}
	}
}
