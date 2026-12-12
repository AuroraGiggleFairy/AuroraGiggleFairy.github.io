using System.Diagnostics;

namespace QuartermasterCrafting
{
	// Temporary open timing. Search the client log for [AGF-Open].
	internal static class OpenTrace
	{
		// Off in normal play so the timing lines don't spam the log. Set to true only while testing.
		private static bool Enabled => false;

		internal static long Now()
		{
			return Stopwatch.GetTimestamp();
		}

		internal static void Slow(string name, long start)
		{
			if (!Enabled)
			{
				return;
			}

			long ms = (Stopwatch.GetTimestamp() - start) * 1000L / Stopwatch.Frequency;
			if (ms < 15)
			{
				return;
			}

			UnityEngine.Debug.Log("[AGF-Open] " + ms + "ms " + name);
		}

		private static int frame = -1;
		private static int calls;
		private static long ticks;
		private static int loggedBucket;

		internal static void AddFrame(string name, long start)
		{
			if (!Enabled)
			{
				return;
			}

			int now = UnityEngine.Time.frameCount;
			if (now != frame)
			{
				frame = now;
				calls = 0;
				ticks = 0;
				loggedBucket = -1;
			}

			calls++;
			ticks += Stopwatch.GetTimestamp() - start;
			long ms = ticks * 1000L / Stopwatch.Frequency;
			int bucket = (int)(ms / 50);
			if (ms < 15 || bucket <= loggedBucket)
			{
				return;
			}

			loggedBucket = bucket;
			UnityEngine.Debug.Log("[AGF-Open] " + ms + "ms " + name + " calls=" + calls);
		}
	}
}
