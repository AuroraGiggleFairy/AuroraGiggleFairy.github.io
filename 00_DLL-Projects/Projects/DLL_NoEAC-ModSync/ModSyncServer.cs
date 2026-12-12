using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;

namespace ModSync
{
	/// <summary>
	/// Server half. Publishes a manifest of everything in the Mods folder and streams
	/// requested files to clients that have not logged in yet.
	/// </summary>
	public static class ModSyncServer
	{
		private class Transfer
		{
			public ClientInfo Client;
			public List<int> Files = new List<int>();
			public int FilePos;
			public int ChunkIndex;
			public int ChunkCount;
			public FileStream Stream;
			public int ChunksSent;
			public int ChunksAcked;
			public List<ManifestEntry> Source;
		}

		/// <summary>Across all downloaders, per tick. Keeps sending from eating a whole frame.</summary>
		private const int MaxChunksPerTick = 24;

		/// <summary>
		/// Before login the game packs every queued package into a 32,768 byte buffer, then
		/// copies it into a second buffer that already used 8 bytes for a header. Anything
		/// from 32,761 through 32,768 bytes kills the writer thread and drops the client.
		/// </summary>
		private const int PreAuthBatchBytes = 32760;

		/// <summary>Length prefix, package id, and the four ints in front of a payload.</summary>
		private const int PackageOverhead = 32;

		private static double baseBytesPerSecond = 10.0 * 1024 * 1024;
		private static bool capSetByAdmin;
		private static int maxActive = 6;
		private static int maxActiveSetByAdmin;
		private static int windowChunks = ModSyncCommon.MaxChunksInFlight;

		private static double sendTokens;
		private static DateTime lastRefill = DateTime.UtcNow;
		private static DateTime lastQueueNotice = DateTime.MinValue;
		private static int roundRobin;

		private static int playersOnline;
		private static DateTime playersCountedAt = DateTime.MinValue;

		private static readonly List<ManifestEntry> manifest = new List<ManifestEntry>();
		private static ModSyncHashCache hashes;
		private static readonly List<Transfer> transfers = new List<Transfer>();
		private static readonly List<string> excludes = new List<string>();
		private static readonly List<string> ignores = new List<string>();

		private static bool manifestBuilt;
		private static int manifestVersion;

		private static byte[] tooOldManifest;
		private static readonly List<ManifestEntry> selfManifest = new List<ManifestEntry>();
		private static byte[][] selfChunks;
		private static byte[][] selfLegacyChunks;
		private static bool selfBuilt;
		private static string serverVersion = "";
		private static DateTime manifestBuiltAt = DateTime.MinValue;
		private static byte[][] manifestChunks;
		private static bool registered;

		private class PendingManifest
		{
			public ClientInfo Client;
			public int Version;
			public byte[][] Chunks;
			public int Next;
		}

		private static readonly List<PendingManifest> pendingManifests = new List<PendingManifest>();
		private static FieldInfo pendingField;
		private static bool pendingFieldBroken;

		public static void Init(string modPath)
		{
			serverVersion = string.IsNullOrEmpty(modPath)
				? "0.0.0"
				: ModSyncCommon.ReadVersion(Path.Combine(modPath, "ModInfo.xml"));
			ReadServerConfig(modPath);
			ModSyncCommon.Info("TFP_CommandExtensions and Xample_MarkersMod are left out of the client sync.");
			if (!registered)
			{
				registered = true;
				ModEvents.GameUpdate.RegisterHandler(OnGameUpdate);
				// Hash the mods now, while nobody is waiting on it.
				ModEvents.GameStartDone.RegisterHandler(OnGameStartDone);
			}
			ModSyncCommon.Info("Server half ready. Serving mods from " + ModSyncCommon.ServerModsDir);
		}

		private static void ReadServerConfig(string modPath)
		{
			excludes.Clear();
			ignores.Clear();
			if (string.IsNullOrEmpty(modPath))
			{
				return;
			}

			string file = Path.Combine(modPath, "modsync-server.txt");
			if (!File.Exists(file))
			{
				return;
			}

			foreach (string raw in File.ReadAllLines(file))
			{
				string line = raw.Trim();
				if (line.Length == 0 || line.StartsWith("#"))
				{
					continue;
				}

				if (line.StartsWith("Mods/", StringComparison.OrdinalIgnoreCase)
					|| line.StartsWith("Mods\\", StringComparison.OrdinalIgnoreCase))
				{
					AddIgnore(line);
					continue;
				}

				int eq = line.IndexOf('=');
				if (eq < 1)
				{
					continue;
				}

				string key = line.Substring(0, eq).Trim().ToUpperInvariant();
				string val = line.Substring(eq + 1).Trim();
				if (key == "EXCLUDE" && val.Length > 0)
				{
					excludes.Add(val.ToLowerInvariant());
				}
				else if (key == "IGNORE" && val.Length > 0)
				{
					AddIgnore(val);
				}
				else if (key == "MAXMBPERSEC")
				{
					double mb;
					if (double.TryParse(val, out mb) && mb > 0.0)
					{
						baseBytesPerSecond = mb * 1024 * 1024;
						capSetByAdmin = true;
						ModSyncCommon.Info("Mod sending capped at " + mb + " MB/s for all clients together.");
					}
				}
				else if (key == "MAXDOWNLOADERS")
				{
					int n;
					if (int.TryParse(val, out n) && n > 0)
					{
						maxActiveSetByAdmin = n;
						ModSyncCommon.Info("Serving at most " + n + " downloader(s) at a time.");
					}
				}
			}

			if (excludes.Count > 0)
			{
				ModSyncCommon.Info("Excluding " + excludes.Count + " mod folder(s) from sync.");
			}

			if (ignores.Count > 0)
			{
				ModSyncCommon.Info("Ignoring " + ignores.Count + " path(s). Changes there will not block a join.");
			}
		}

		private static void AddIgnore(string raw)
		{
			string error;
			string path = ModSyncCommon.NormalizeIgnorePath(raw, out error);
			if (path == null)
			{
				ModSyncCommon.Warn("Ignore line skipped (" + error + "): " + raw);
				return;
			}

			for (int i = 0; i < ignores.Count; i++)
			{
				if (ignores[i].Equals(path, StringComparison.OrdinalIgnoreCase))
				{
					return;
				}
			}

			ignores.Add(path);
			ModSyncCommon.Info("Ignoring Mods/" + path);
		}

		private static bool IsExcluded(string relPath)
		{
			int slash = relPath.IndexOf('/');
			string folder = (slash > 0 ? relPath.Substring(0, slash) : relPath).ToLowerInvariant();
			if (ModSyncCommon.IsVanillaServerMod(folder))
			{
				return true;
			}

			if (excludes.Count == 0)
			{
				return false;
			}

			return excludes.Contains(folder);
		}

		private static void BuildManifest()
		{
			// Built once. The server loads its mods at startup, so this snapshot is what the
			// server is actually running. Rescanning live would sync clients to files the
			// server has not loaded and make them mismatch instead of match.
			if (manifestBuilt)
			{
				return;
			}

			manifestBuiltAt = DateTime.UtcNow;
			manifestVersion++;

			if (hashes == null)
			{
				hashes = new ModSyncHashCache(ModSyncCommon.ServerHashesPath);
			}

			DateTime started = DateTime.UtcNow;

			manifest.Clear();
			string root = ModSyncCommon.ServerModsDir;
			if (!Directory.Exists(root))
			{
				ModSyncCommon.Warn("No Mods folder at " + root);
				manifestBuilt = true;
				manifestChunks = SliceManifest();
				return;
			}

			long total = 0;
			string[] files = Directory.GetFiles(root, "*", SearchOption.AllDirectories);
			ModSyncCommon.Info("Checking " + files.Length + " mod file(s). The first run after a mod "
				+ "change reads them all, which can take a few minutes on a large pack.");
			for (int i = 0; i < files.Length; i++)
			{
				string full = files[i];
				string rel = ModSyncCommon.NormalizeRel(full.Substring(root.Length));
				if (IsExcluded(rel) || ModSyncCommon.IsIgnoredPath(rel, ignores))
				{
					continue;
				}

				FileInfo fi = new FileInfo(full);
				string hash;
				try
				{
					hash = hashes.Get(full);
				}
				catch (Exception ex)
				{
					ModSyncCommon.Warn("Could not hash " + rel + ": " + ex.Message);
					continue;
				}

				if (hash == null)
				{
					continue;
				}

				manifest.Add(new ManifestEntry { RelPath = rel, Size = fi.Length, Hash = hash });
				total += fi.Length;
			}

			manifestBuilt = true;
			manifestChunks = SliceManifest();
			hashes.Save();
			ChooseProfile(total);
			ModSyncCommon.Info("Manifest built: " + manifest.Count + " files, " + ModSyncCommon.HumanSize(total)
				+ " in " + manifestChunks.Length + " chunk(s), took "
				+ (DateTime.UtcNow - started).TotalSeconds.ToString("0.0") + "s.");
		}

		/// <summary>
		/// Picks how hard to push based on how big the mod set actually is. A 40 MB pack can be
		/// handed to everyone at once and is gone in seconds. A 10 GB pack is served a few
		/// players at a time: three finishing in twenty minutes each beats ten crawling for two
		/// hours, and a queued player costs the server nothing while it waits.
		/// </summary>
		private static void ChooseProfile(long packBytes)
		{
			const long Mb = 1024L * 1024L;
			int autoActive;
			double autoMbPerSec;

			if (packBytes < 512L * Mb)
			{
				autoActive = 12;
				windowChunks = 48;
				autoMbPerSec = 20.0;
			}
			else if (packBytes < 4096L * Mb)
			{
				autoActive = 6;
				windowChunks = 64;
				autoMbPerSec = 15.0;
			}
			else
			{
				autoActive = 3;
				// A longer leash keeps a distant player's connection full between acks.
				windowChunks = 96;
				autoMbPerSec = 10.0;
			}

			maxActive = maxActiveSetByAdmin > 0 ? maxActiveSetByAdmin : autoActive;
			if (!capSetByAdmin)
			{
				baseBytesPerSecond = autoMbPerSec * Mb;
			}

			ModSyncCommon.Info("Mod set is " + ModSyncCommon.HumanSize(packBytes) + ": up to " + maxActive
				+ " downloader(s) at once, " + (baseBytesPerSecond / Mb).ToString("0.#") + " MB/s shared.");
		}

		/// <summary>
		/// People already in the world come first. The more of them there are, the less of the
		/// uplink new arrivals are allowed to take.
		/// </summary>
		private static double LoadFactor()
		{
			DateTime now = DateTime.UtcNow;
			if ((now - playersCountedAt).TotalSeconds >= 1.0)
			{
				playersCountedAt = now;
				playersOnline = 0;
				try
				{
					ConnectionManager cm = SingletonMonoBehaviour<ConnectionManager>.Instance;
					if (cm != null && cm.Clients != null && cm.Clients.List != null)
					{
						System.Collections.ObjectModel.ReadOnlyCollection<ClientInfo> list = cm.Clients.List;
						for (int i = 0; i < list.Count; i++)
						{
							if (list[i] != null && list[i].loginDone)
							{
								playersOnline++;
							}
						}
					}
				}
				catch (Exception)
				{
				}
			}

			if (playersOnline == 0)
			{
				return 1.0;
			}
			if (playersOnline <= 3)
			{
				return 0.75;
			}
			return playersOnline <= 7 ? 0.55 : 0.4;
		}

		/// <summary>
		/// PartyGroupPlus writes its json again after the startup hash, often at the same length.
		/// Read that file again before this client gets the list, so the check matches the bytes that will be sent.
		/// </summary>
		private static void RefreshRewrittenFiles()
		{
			if (manifest == null || hashes == null)
			{
				return;
			}

			for (int i = 0; i < manifest.Count; i++)
			{
				ManifestEntry entry = manifest[i];
				if (!IsRewrittenWhileRunning(entry.RelPath))
				{
					continue;
				}

				string full = Path.Combine(ModSyncCommon.ServerModsDir, entry.RelPath.Replace('/', Path.DirectorySeparatorChar));
				FileInfo fi = new FileInfo(full);
				if (!fi.Exists)
				{
					continue;
				}

				string hash;
				try
				{
					hash = hashes.Get(full);
				}
				catch (Exception ex)
				{
					ModSyncCommon.Warn("Could not refresh " + entry.RelPath + ": " + ex.Message);
					continue;
				}

				if (hash == null || (hash == entry.Hash && fi.Length == entry.Size))
				{
					continue;
				}

				entry.Hash = hash;
				entry.Size = fi.Length;
				manifestChunks = SliceManifest();
				ModSyncCommon.Info("Refreshed " + entry.RelPath + " in the sync list. The mod rewrote it after startup.");
			}
		}

		private static bool IsRewrittenWhileRunning(string relPath)
		{
			return !string.IsNullOrEmpty(relPath)
				&& (relPath.Equals("PartyGroupPlus.json", StringComparison.OrdinalIgnoreCase)
					|| relPath.EndsWith("/PartyGroupPlus.json", StringComparison.OrdinalIgnoreCase));
		}

		private static byte[][] SliceManifest()
		{
			byte[] packed = ModSyncCommon.SerializeManifest(manifest, ignores);
			int count = Math.Max(1, (packed.Length + ModSyncCommon.ChunkSize - 1) / ModSyncCommon.ChunkSize);
			byte[][] chunks = new byte[count][];
			for (int i = 0; i < count; i++)
			{
				int offset = i * ModSyncCommon.ChunkSize;
				int len = Math.Min(ModSyncCommon.ChunkSize, packed.Length - offset);
				byte[] slice = new byte[len];
				Array.Copy(packed, offset, slice, 0, len);
				chunks[i] = slice;
			}
			return chunks;
		}

		/// <summary>
		/// One file the old client does not have, so it opens a transfer at once. The request
		/// is then failed before any bytes are sent, which is the box that client already shows.
		/// </summary>
		private static void SendTooOldManifest(ClientInfo client)
		{
			if (tooOldManifest == null)
			{
				List<ManifestEntry> entries = new List<ManifestEntry>();
				entries.Add(new ManifestEntry
				{
					RelPath = "ZZZ-ModSyncUpdate/notice.txt",
					Size = 1,
					Hash = "00000000000000000000000000000000"
				});
				tooOldManifest = ModSyncCommon.SerializeManifest(entries);
			}

			EnqueueManifest(client, ModSyncCommon.TooOldManifestVersion, new byte[][] { tooOldManifest });
		}

		/// <summary>Files of the ModSync folder this server loaded. Built once, with the mod list.</summary>
		private static bool EnsureSelfManifest()
		{
			if (selfBuilt)
			{
				return selfManifest.Count > 0;
			}

			selfBuilt = true;
			selfManifest.Clear();
			if (ModSyncCommon.OwnModFolder.Length == 0)
			{
				return false;
			}

			string root = Path.Combine(ModSyncCommon.ServerModsDir, ModSyncCommon.OwnModFolder);
			if (!Directory.Exists(root))
			{
				return false;
			}

			if (hashes == null)
			{
				hashes = new ModSyncHashCache(ModSyncCommon.ServerHashesPath);
			}

			string modsRoot = ModSyncCommon.ServerModsDir;
			string[] files = Directory.GetFiles(root, "*", SearchOption.AllDirectories);
			for (int i = 0; i < files.Length; i++)
			{
				string hash;
				try
				{
					hash = hashes.Get(files[i]);
				}
				catch (Exception)
				{
					continue;
				}

				if (hash == null)
				{
					continue;
				}

				FileInfo fi = new FileInfo(files[i]);
				string rel = ModSyncCommon.NormalizeRel(files[i].Substring(modsRoot.Length));
				selfManifest.Add(new ManifestEntry { RelPath = rel, Size = fi.Length, Hash = hash });
			}

			selfChunks = SlicePacked(ModSyncCommon.SerializeManifest(selfManifest));
			List<ManifestEntry> legacy = new List<ManifestEntry>(selfManifest.Count);
			for (int i = 0; i < selfManifest.Count; i++)
			{
				ManifestEntry entry = selfManifest[i];
				legacy.Add(new ManifestEntry
				{
					RelPath = LegacyModSyncPath(entry.RelPath),
					Size = entry.Size,
					Hash = entry.Hash
				});
			}

			selfLegacyChunks = SlicePacked(ModSyncCommon.SerializeManifest(legacy));
			hashes.Save();
			return selfManifest.Count > 0;
		}

		/// <summary>
		/// Folder name the 0.1.7 installer recognizes and that sorts ahead of
		/// AGF-V3-ADMIN-ModSync-v0.1.7, so the next launch loads this copy.
		/// </summary>
		private static string LegacyModSyncPath(string rel)
		{
			int slash = rel.IndexOf('/');
			if (slash < 0)
			{
				return "AGF-ModSync/" + rel;
			}

			return "AGF-ModSync" + rel.Substring(slash);
		}

		private static void SendSelfManifest(ClientInfo client)
		{
			EnqueueManifest(client, ModSyncCommon.SelfUpdateManifestVersion, selfChunks);
		}

		private static byte[][] SlicePacked(byte[] packed)
		{
			int count = Math.Max(1, (packed.Length + ModSyncCommon.ChunkSize - 1) / ModSyncCommon.ChunkSize);
			byte[][] chunks = new byte[count][];
			for (int i = 0; i < count; i++)
			{
				int offset = i * ModSyncCommon.ChunkSize;
				int len = Math.Min(ModSyncCommon.ChunkSize, packed.Length - offset);
				byte[] slice = new byte[len];
				Array.Copy(packed, offset, slice, 0, len);
				chunks[i] = slice;
			}

			return chunks;
		}

		/// <summary>Drop the cached manifest so the next client picks up mod changes.</summary>
		public static void Invalidate()
		{
			manifestBuilt = false;
			selfBuilt = false;
		}

		public static void OnHello(ClientInfo client, int protocol, string clientVersion)
		{
			if (client == null)
			{
				return;
			}

			if (protocol < ModSyncCommon.Protocol)
			{
				ModSyncCommon.Info("Client " + Describe(client)
					+ " cannot update its ModSync. Stopping the join.");
				SendTooOldManifest(client);
				return;
			}

			// 0.1.8 and newer can replace every ModSync folder, including the one that loaded.
			// Older than that only replaces a folder named AGF-ModSync, and the game loads
			// the older versioned folder first, so that folder stays forever. Send those
			// clients this copy under AGF-ModSync. It sorts first, so the next launch is
			// this version, and that launch then removes the leftover folders.
			if (serverVersion != "0.0.0"
				&& ModSyncCommon.CompareVersions(clientVersion, serverVersion) < 0)
			{
				if (!EnsureSelfManifest())
				{
					ModSyncCommon.Warn("Could not read this server's ModSync files. Stopping the join.");
					SendTooOldManifest(client);
					return;
				}

				if (ModSyncCommon.CompareVersions(clientVersion, "0.1.8") >= 0)
				{
					ModSyncCommon.Info("Client " + Describe(client) + " has ModSync " + clientVersion
						+ ". Sending " + serverVersion + ".");
					SendSelfManifest(client);
					return;
				}

				ModSyncCommon.Info("Client " + Describe(client) + " has ModSync " + clientVersion
					+ ". Sending it as AGF-ModSync so this version loads first.");
				EnqueueManifest(client, ModSyncCommon.SelfUpdateManifestVersion, selfLegacyChunks);
				return;
			}

			BuildManifest();
			RefreshRewrittenFiles();
			ModSyncCommon.Info("Client " + Describe(client) + " asked for the mod manifest (protocol " + protocol + ").");
			EnqueueManifest(client, manifestVersion, manifestChunks);
		}

		public static void OnRequest(ClientInfo client, int version, int[] indices)
		{
			if (client == null || indices == null)
			{
				return;
			}

			if (version == ModSyncCommon.TooOldManifestVersion)
			{
				client.SendPackage(NetPackageManager.GetPackage<NetPackageModSyncDone>()
					.Setup(false, ModSyncCommon.TooOldMessage));
				return;
			}

			if (version == ModSyncCommon.SelfUpdateManifestVersion)
			{
				if (!EnsureSelfManifest())
				{
					client.SendPackage(NetPackageManager.GetPackage<NetPackageModSyncDone>()
						.Setup(false, ModSyncCommon.TooOldMessage));
					return;
				}

				StartTransfer(client, indices, selfManifest);
				return;
			}

			// The mod list was rebuilt after this client read it, so its indices no longer line up.
			if (version != manifestVersion)
			{
				ModSyncCommon.Info("Mod list changed while " + Describe(client) + " was comparing. Asking it to recheck.");
				client.SendPackage(NetPackageManager.GetPackage<NetPackageModSyncDone>()
					.Setup(false, ModSyncCommon.ManifestChangedMessage));
				return;
			}

			StartTransfer(client, indices, manifest);
		}

		private static void StartTransfer(ClientInfo client, int[] indices, List<ManifestEntry> source)
		{
			Abort(client);

			if (indices.Length == 0)
			{
				client.SendPackage(NetPackageManager.GetPackage<NetPackageModSyncDone>().Setup(true, "Nothing to send"));
				return;
			}

			Transfer t = new Transfer { Client = client, Source = source };
			long bytes = 0;
			for (int i = 0; i < indices.Length; i++)
			{
				int idx = indices[i];
				if (source != null && idx >= 0 && idx < source.Count)
				{
					t.Files.Add(idx);
					bytes += source[idx].Size;
				}
			}

			if (t.Files.Count == 0)
			{
				client.SendPackage(NetPackageManager.GetPackage<NetPackageModSyncDone>().Setup(true, "Nothing to send"));
				return;
			}

			transfers.Add(t);

			int place = transfers.Count - maxActive;
			if (place > 0)
			{
				ModSyncCommon.Info("Queued " + Describe(client) + " at place " + place + " for "
					+ ModSyncCommon.HumanSize(bytes) + ".");
				client.SendPackage(NetPackageManager.GetPackage<NetPackageModSyncWait>().Setup(place, place));
				return;
			}

			ModSyncCommon.Info("Sending " + t.Files.Count + " file(s), " + ModSyncCommon.HumanSize(bytes)
				+ " to " + Describe(client));
		}

		public static void OnAck(ClientInfo client, int received)
		{
			Transfer t = Find(client);
			if (t != null)
			{
				t.ChunksAcked = received;
			}
		}

		private static Transfer Find(ClientInfo client)
		{
			for (int i = 0; i < transfers.Count; i++)
			{
				if (transfers[i].Client == client)
				{
					return transfers[i];
				}
			}
			return null;
		}

		private static void Abort(ClientInfo client)
		{
			Transfer t = Find(client);
			if (t == null)
			{
				return;
			}
			CloseStream(t);
			transfers.Remove(t);
		}

		private static void CloseStream(Transfer t)
		{
			if (t.Stream != null)
			{
				try
				{
					t.Stream.Dispose();
				}
				catch (Exception)
				{
				}
				t.Stream = null;
			}
		}

		private static string Describe(ClientInfo client)
		{
			try
			{
				return client.ip ?? "client";
			}
			catch (Exception)
			{
				return "client";
			}
		}

		private static void OnGameStartDone(ref ModEvents.SGameStartDoneData _)
		{
			if (SingletonMonoBehaviour<ConnectionManager>.Instance != null
				&& SingletonMonoBehaviour<ConnectionManager>.Instance.IsServer)
			{
				BuildManifest();
			}
		}

		/// <summary>
		/// Refills the shared send allowance. Paced by elapsed time rather than per tick so the
		/// cap means the same thing whatever frame rate the server runs at.
		/// </summary>
		private static void RefillTokens()
		{
			DateTime now = DateTime.UtcNow;
			double elapsed = (now - lastRefill).TotalSeconds;
			lastRefill = now;

			if (elapsed <= 0.0)
			{
				return;
			}

			double budget = baseBytesPerSecond * LoadFactor();
			sendTokens += elapsed * budget;
			if (sendTokens > budget)
			{
				sendTokens = budget;
			}
		}

		private static void OnGameUpdate(ref ModEvents.SGameUpdateData _)
		{
			PumpManifests();

			if (transfers.Count == 0)
			{
				lastRefill = DateTime.UtcNow;
				return;
			}

			// Drop anyone who left first, queued or not, so a slot is never held by a dead connection.
			for (int i = transfers.Count - 1; i >= 0; i--)
			{
				if (Gone(transfers[i]))
				{
					CloseStream(transfers[i]);
					transfers.RemoveAt(i);
				}
			}

			if (transfers.Count == 0)
			{
				lastRefill = DateTime.UtcNow;
				return;
			}

			RefillTokens();

			// Only the front of the queue is served. The rest wait their turn.
			int active = Math.Min(maxActive, transfers.Count);
			int share = Math.Max(1, MaxChunksPerTick / active);

			// Rotate the order so the same client is not always first at the allowance.
			roundRobin = (roundRobin + 1) % active;

			List<Transfer> finished = new List<Transfer>();
			for (int n = 0; n < active; n++)
			{
				Transfer t = transfers[(n + roundRobin) % active];
				try
				{
					if (!Pump(t, share))
					{
						finished.Add(t);
					}
				}
				catch (Exception ex)
				{
					ModSyncCommon.Error("Transfer failed: " + ex);
					finished.Add(t);
					try
					{
						t.Client.SendPackage(NetPackageManager.GetPackage<NetPackageModSyncDone>()
							.Setup(false, "Server error: " + ex.Message));
					}
					catch (Exception)
					{
					}
				}
			}

			for (int n = 0; n < finished.Count; n++)
			{
				CloseStream(finished[n]);
				transfers.Remove(finished[n]);
			}

			NotifyQueued();
		}

		private static bool Gone(Transfer t)
		{
			try
			{
				return t.Client == null || t.Client.netConnection == null
					|| t.Client.netConnection[0] == null || t.Client.netConnection[0].IsDisconnected();
			}
			catch (Exception)
			{
				return true;
			}
		}

		/// <summary>Keeps waiting players told where they are in line instead of staring at nothing.</summary>
		private static void NotifyQueued()
		{
			int active = Math.Min(maxActive, transfers.Count);
			int waiting = transfers.Count - active;
			if (waiting <= 0)
			{
				return;
			}

			DateTime now = DateTime.UtcNow;
			if ((now - lastQueueNotice).TotalSeconds < 3.0)
			{
				return;
			}
			lastQueueNotice = now;

			for (int i = active; i < transfers.Count; i++)
			{
				try
				{
					transfers[i].Client.SendPackage(NetPackageManager.GetPackage<NetPackageModSyncWait>()
						.Setup(i - active + 1, waiting));
				}
				catch (Exception)
				{
				}
			}
		}

		private static void RefuseChangedFile(Transfer t, string relPath)
		{
			string shown = "Mods\\" + (relPath ?? string.Empty).Replace('/', '\\');
			string message = "A mod file changed after the server started:\n\n  " + shown
				+ "\n\nNothing was changed. Restart the server, then log in again.";
			ModSyncCommon.Warn("Refusing to send " + relPath + " because it no longer matches the startup list.");
			try
			{
				t.Client.SendPackage(NetPackageManager.GetPackage<NetPackageModSyncDone>()
					.Setup(false, message));
			}
			catch (Exception)
			{
			}
		}

		/// <summary>Sends up to this client's share of chunks. Returns false when the transfer is finished.</summary>
		private static bool Pump(Transfer t, int maxChunks)
		{
			int budget = maxChunks;
			int batch = 0;
			byte[] buffer = new byte[ModSyncCommon.ChunkSize];

			bool oneAtATime = QueuedPackages(t.Client) < 0;
			if (!oneAtATime && QueueBusy(t.Client) && !DrainQueue(t.Client))
			{
				return true;
			}

			while (budget > 0 && sendTokens >= ModSyncCommon.ChunkSize
				&& t.ChunksSent - t.ChunksAcked < windowChunks)
			{
				if (t.Stream == null)
				{
					if (t.FilePos >= t.Files.Count)
					{
						if (!FitsBatch(64, ref batch, oneAtATime))
						{
							if (oneAtATime || !DrainQueue(t.Client))
							{
								return true;
							}
							batch = 0;
							if (!FitsBatch(64, ref batch, false))
							{
								return true;
							}
						}

						t.Client.SendPackage(NetPackageManager.GetPackage<NetPackageModSyncDone>()
							.Setup(true, "All files sent"));
						FlushQueue(t.Client);
						ModSyncCommon.Info("Finished sending to " + Describe(t.Client));
						return false;
					}

					List<ManifestEntry> source = t.Source ?? manifest;
					ManifestEntry entry = source[t.Files[t.FilePos]];
					string full = Path.Combine(ModSyncCommon.ServerModsDir, entry.RelPath.Replace('/', Path.DirectorySeparatorChar));
					FileInfo live = new FileInfo(full);
					if (!live.Exists || live.Length != entry.Size)
					{
						// The list is the mods loaded at startup. Sending the file that is on
						// disk now would hand the client different bytes under the old hash.
						RefuseChangedFile(t, entry.RelPath);
						return false;
					}

					t.Stream = new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
					t.ChunkIndex = 0;
					t.ChunkCount = (int)Math.Max(1, (t.Stream.Length + ModSyncCommon.ChunkSize - 1) / ModSyncCommon.ChunkSize);
				}

				long mark = t.Stream.Position;
				int read = t.Stream.Read(buffer, 0, buffer.Length);
				if (!FitsBatch(read, ref batch, oneAtATime))
				{
					t.Stream.Position = mark;
					if (oneAtATime || !DrainQueue(t.Client))
					{
						return true;
					}
					batch = 0;
					if (!FitsBatch(read, ref batch, false))
					{
						return true;
					}
					t.Stream.Position = mark + read;
				}

				byte[] payload;
				if (read == buffer.Length)
				{
					payload = (byte[])buffer.Clone();
				}
				else
				{
					payload = new byte[read];
					Array.Copy(buffer, payload, read);
				}

				t.Client.SendPackage(NetPackageManager.GetPackage<NetPackageModSyncData>()
					.Setup(t.Files[t.FilePos], t.ChunkIndex, t.ChunkCount, payload));

				t.ChunkIndex++;
				t.ChunksSent++;
				budget--;
				sendTokens -= payload.Length;

				if (t.ChunkIndex >= t.ChunkCount || read == 0)
				{
					CloseStream(t);
					t.FilePos++;
				}
			}

			if (batch > 0)
			{
				FlushQueue(t.Client);
			}

			return true;
		}

		private static void EnqueueManifest(ClientInfo client, int version, byte[][] chunks)
		{
			if (client == null || chunks == null || chunks.Length == 0)
			{
				return;
			}

			for (int i = pendingManifests.Count - 1; i >= 0; i--)
			{
				if (pendingManifests[i].Client == client)
				{
					pendingManifests.RemoveAt(i);
				}
			}

			pendingManifests.Add(new PendingManifest
			{
				Client = client,
				Version = version,
				Chunks = chunks,
				Next = 0
			});
			PumpManifests();
		}

		private static void PumpManifests()
		{
			for (int i = pendingManifests.Count - 1; i >= 0; i--)
			{
				PendingManifest item = pendingManifests[i];
				if (ClientGone(item.Client))
				{
					pendingManifests.RemoveAt(i);
					continue;
				}

				int batch = 0;
				bool oneAtATime = QueuedPackages(item.Client) < 0;
				if (!oneAtATime && QueueBusy(item.Client) && !DrainQueue(item.Client))
				{
					continue;
				}

				while (item.Next < item.Chunks.Length)
				{
					byte[] chunk = item.Chunks[item.Next];
					int length = chunk == null ? 0 : chunk.Length;
					if (!FitsBatch(length, ref batch, oneAtATime))
					{
						if (oneAtATime || !DrainQueue(item.Client))
						{
							break;
						}
						batch = 0;
						if (!FitsBatch(length, ref batch, false))
						{
							break;
						}
					}

					item.Client.SendPackage(NetPackageManager.GetPackage<NetPackageModSyncManifest>()
						.Setup(item.Version, item.Next, item.Chunks.Length, chunk));
					item.Next++;
				}

				if (batch > 0)
				{
					FlushQueue(item.Client);
				}

				if (item.Next >= item.Chunks.Length)
				{
					pendingManifests.RemoveAt(i);
				}
			}
		}

		/// <summary>Bytes this payload will take once the game frames it.</summary>
		private static bool FitsBatch(int payloadLength, ref int batch, bool oneAtATime)
		{
			if (oneAtATime && batch > 0)
			{
				return false;
			}

			int wire = PackageOverhead + (payloadLength > 0 ? payloadLength : 0);
			if (wire > PreAuthBatchBytes || batch + wire > PreAuthBatchBytes)
			{
				return false;
			}

			batch += wire;
			return true;
		}

		private static FieldInfo FindPendingField(Type type)
		{
			const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
			while (type != null && type != typeof(object))
			{
				FieldInfo field = type.GetField("writerListPending", flags);
				if (field != null)
				{
					return field;
				}

				type = type.BaseType;
			}

			return null;
		}

		private static bool QueueBusy(ClientInfo client)
		{
			int queued = QueuedPackages(client);
			return queued != 0;
		}

		private static int QueuedPackages(ClientInfo client)
		{
			try
			{
				object conn = client != null && client.netConnection != null ? client.netConnection[0] : null;
				if (conn == null)
				{
					return 0;
				}

				if (pendingField == null && !pendingFieldBroken)
				{
					pendingField = FindPendingField(conn.GetType());
					if (pendingField == null)
					{
						pendingFieldBroken = true;
						ModSyncCommon.Warn("Could not see the pre-login send queue. Sending one piece at a time.");
					}
				}

				if (pendingField == null)
				{
					return -1;
				}

				object list = pendingField.GetValue(conn);
				if (list == null)
				{
					return 0;
				}

				PropertyInfo count = list.GetType().GetProperty("Count");
				return (int)count.GetValue(list, null);
			}
			catch (Exception)
			{
				return -1;
			}
		}

		private static void FlushQueue(ClientInfo client)
		{
			try
			{
				if (client != null && client.netConnection != null && client.netConnection[0] != null)
				{
					client.netConnection[0].FlushSendQueue();
				}
			}
			catch (Exception)
			{
			}
		}

		/// <summary>Waits until this client's queued packages have been handed to the socket writer.</summary>
		private static bool DrainQueue(ClientInfo client)
		{
			FlushQueue(client);
			if (QueuedPackages(client) < 0)
			{
				return false;
			}

			DateTime start = DateTime.UtcNow;
			while (QueuedPackages(client) > 0)
			{
				if (ClientGone(client) || (DateTime.UtcNow - start).TotalMilliseconds > 40)
				{
					return false;
				}

				Thread.Sleep(1);
			}

			return true;
		}

		private static bool ClientGone(ClientInfo client)
		{
			try
			{
				return client == null || client.netConnection == null
					|| client.netConnection[0] == null || client.netConnection[0].IsDisconnected();
			}
			catch (Exception)
			{
				return true;
			}
		}
	}
}
