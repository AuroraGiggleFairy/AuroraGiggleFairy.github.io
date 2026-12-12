using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace ModSync
{
	/// <summary>
	/// Finds the Steam install of 7 Days to Die and reads the game version stored in it.
	/// The running game already knows its own version. Steam's copy is a different file.
	/// </summary>
	public static class GameInstall
	{
		private const int AppId = 251570;

		public static bool IsToolCopy(string gameDir)
		{
			if (string.IsNullOrEmpty(gameDir))
			{
				return false;
			}

			if (!File.Exists(Path.Combine(gameDir, "ModSync", "ModSync-Managed.txt"))
				&& !File.Exists(Path.Combine(gameDir, "ModSync-Managed.txt")))
			{
				return false;
			}

			string name = Path.GetFileName(Full(gameDir));
			return name.StartsWith("7 Days to Die - ", StringComparison.OrdinalIgnoreCase);
		}

		public static bool SameFolder(string a, string b)
		{
			if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b))
			{
				return false;
			}

			return string.Equals(Full(a), Full(b), StringComparison.OrdinalIgnoreCase);
		}

		public static bool IsWindows()
		{
			// Mono reports Linux and Mac as Unix (4), MacOSX (6), or 128.
			int platform = (int)Environment.OSVersion.Platform;
			return platform != 4 && platform != 6 && platform != 128;
		}

		public static bool IsMac()
		{
			if (IsWindows())
			{
				return false;
			}

			if ((int)Environment.OSVersion.Platform == 6)
			{
				return true;
			}

			return Directory.Exists("/System/Library/CoreServices");
		}

		public static bool IsSteamOs()
		{
			if (IsWindows() || IsMac())
			{
				return false;
			}

			try
			{
				if (!File.Exists("/etc/os-release"))
				{
					return false;
				}

				string text = File.ReadAllText("/etc/os-release");
				return text.IndexOf("ID=steamos", StringComparison.OrdinalIgnoreCase) >= 0;
			}
			catch (Exception)
			{
				return false;
			}
		}

		public static bool SteamEngineOk(string steamDir)
		{
			if (!IsWindows())
			{
				return UnixEngineOk(steamDir);
			}

			if (string.IsNullOrEmpty(steamDir))
			{
				return false;
			}

			string[] need = new string[]
			{
				Path.Combine(steamDir, "MonoBleedingEdge", "EmbedRuntime", "mono-2.0-bdwgc.dll"),
				Path.Combine(steamDir, "UnityPlayer.dll"),
				Path.Combine(steamDir, "7DaysToDie_Data", "Managed", "Assembly-CSharp.dll")
			};
			for (int i = 0; i < need.Length; i++)
			{
				if (!File.Exists(need[i]))
				{
					return false;
				}
			}

			return true;
		}

		/// <summary>Steam's 7 Days to Die folder, or null when it is not installed.</summary>
		public static string FindSteamGame()
		{
			if (!IsWindows())
			{
				return FindUnixSteamGame();
			}

			try
			{
				List<string> libs = SteamLibraries();
				for (int i = 0; i < libs.Count; i++)
				{
					string manifest = Path.Combine(libs[i], "steamapps", "appmanifest_" + AppId + ".acf");
					if (!File.Exists(manifest))
					{
						continue;
					}

					string text = File.ReadAllText(manifest);
					Match install = Regex.Match(text, "\"installdir\"\\s*\"([^\"]+)\"");
					if (!install.Success)
					{
						continue;
					}

					string game = Path.Combine(libs[i], "steamapps", "common", install.Groups[1].Value);
					if (File.Exists(Path.Combine(game, "7DaysToDie.exe")))
					{
						return Full(game);
					}
				}

				string[] names = new string[] { "7 Days To Die", "7 Days to Die" };
				for (int i = 0; i < libs.Count; i++)
				{
					for (int n = 0; n < names.Length; n++)
					{
						string game = Path.Combine(libs[i], "steamapps", "common", names[n]);
						if (File.Exists(Path.Combine(game, "7DaysToDie.exe")))
						{
							return Full(game);
						}
					}
				}
			}
			catch (Exception)
			{
			}

			return null;
		}

		private static string FindUnixSteamGame()
		{
			try
			{
				List<string> libs = UnixSteamLibraries();
				for (int i = 0; i < libs.Count; i++)
				{
					string manifest = Path.Combine(libs[i], "steamapps", "appmanifest_" + AppId + ".acf");
					if (!File.Exists(manifest))
					{
						continue;
					}

					string text = File.ReadAllText(manifest);
					Match install = Regex.Match(text, "\"installdir\"\\s*\"([^\"]+)\"");
					if (!install.Success)
					{
						continue;
					}

					string game = Path.Combine(libs[i], "steamapps", "common", install.Groups[1].Value);
					if (UnixGameHere(game))
					{
						return Full(game);
					}
				}

				string[] names = new string[] { "7 Days To Die", "7 Days to Die" };
				for (int i = 0; i < libs.Count; i++)
				{
					for (int n = 0; n < names.Length; n++)
					{
						string game = Path.Combine(libs[i], "steamapps", "common", names[n]);
						if (UnixGameHere(game))
						{
							return Full(game);
						}
					}
				}
			}
			catch (Exception)
			{
			}

			return null;
		}

		private static bool UnixEngineOk(string steamDir)
		{
			if (string.IsNullOrEmpty(steamDir))
			{
				return false;
			}

			if (IsMac())
			{
				string managed = Path.Combine(steamDir, "7DaysToDie.app", "Contents", "Resources", "Data", "Managed", "Assembly-CSharp.dll");
				string macos = Path.Combine(steamDir, "7DaysToDie.app", "Contents", "MacOS");
				return File.Exists(managed) && Directory.Exists(macos);
			}

			bool windowsBuild = File.Exists(Path.Combine(steamDir, "7DaysToDie.exe"))
				&& File.Exists(Path.Combine(steamDir, "UnityPlayer.dll"))
				&& File.Exists(Path.Combine(steamDir, "MonoBleedingEdge", "EmbedRuntime", "mono-2.0-bdwgc.dll"))
				&& File.Exists(Path.Combine(steamDir, "7DaysToDie_Data", "Managed", "Assembly-CSharp.dll"));
			if (windowsBuild)
			{
				return true;
			}

			bool native = File.Exists(Path.Combine(steamDir, "7DaysToDie.x86_64"))
				|| File.Exists(Path.Combine(steamDir, "7DaysToDie.x86"));
			return native
				&& File.Exists(Path.Combine(steamDir, "UnityPlayer.so"))
				&& File.Exists(Path.Combine(steamDir, "7DaysToDie_Data", "Managed", "Assembly-CSharp.dll"));
		}

		private static bool UnixGameHere(string game)
		{
			if (IsMac())
			{
				return Directory.Exists(Path.Combine(game, "7DaysToDie.app"));
			}

			return File.Exists(Path.Combine(game, "7DaysToDie.x86_64"))
				|| File.Exists(Path.Combine(game, "7DaysToDie.x86"))
				|| File.Exists(Path.Combine(game, "7DaysToDie.exe"));
		}

		private static List<string> UnixSteamLibraries()
		{
			List<string> libs = new List<string>();
			List<string> roots = UnixSteamRoots();
			for (int i = 0; i < roots.Count; i++)
			{
				AddUnix(libs, roots[i]);
				ReadUnixLibrary(libs, Path.Combine(roots[i], "steamapps", "libraryfolders.vdf"), "\"path\"\\s*\"([^\"]+)\"");
				ReadUnixLibrary(libs, Path.Combine(roots[i], "config", "config.vdf"), "\"BaseInstallFolder_\\d+\"\\s*\"([^\"]+)\"");
			}

			return libs;
		}

		private static List<string> UnixSteamRoots()
		{
			List<string> roots = new List<string>();
			string home = Environment.GetEnvironmentVariable("HOME");
			if (string.IsNullOrEmpty(home))
			{
				home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
			}

			if (IsMac())
			{
				AddUnix(roots, Path.Combine(home, "Library", "Application Support", "Steam"));
				return roots;
			}

			if (IsSteamOs())
			{
				AddUnix(roots, "/home/deck/.local/share/Steam");
				AddUnix(roots, "/home/deck/.steam/steam");
			}

			AddUnix(roots, Path.Combine(home, ".steam", "steam"));
			AddUnix(roots, Path.Combine(home, ".steam", "root"));
			AddUnix(roots, Path.Combine(home, ".local", "share", "Steam"));
			AddUnix(roots, Path.Combine(home, ".var", "app", "com.valvesoftware.Steam", ".local", "share", "Steam"));
			AddUnix(roots, Path.Combine(home, ".var", "app", "com.valvesoftware.Steam", "data", "Steam"));
			return roots;
		}

		private static void ReadUnixLibrary(List<string> libs, string file, string pattern)
		{
			if (!File.Exists(file))
			{
				return;
			}

			string text;
			try
			{
				text = File.ReadAllText(file);
			}
			catch (Exception)
			{
				return;
			}

			MatchCollection matches = Regex.Matches(text, pattern);
			for (int i = 0; i < matches.Count; i++)
			{
				string path = matches[i].Groups[1].Value.Replace("\\\\", "/").Replace("\\", "/");
				AddUnix(libs, path);
			}
		}

		private static void AddUnix(List<string> list, string path)
		{
			if (string.IsNullOrEmpty(path))
			{
				return;
			}

			path = path.Trim().TrimEnd('/', '\\');
			if (path.Length == 0 || !Directory.Exists(path))
			{
				return;
			}

			try
			{
				path = Full(path);
			}
			catch (Exception)
			{
				return;
			}

			for (int i = 0; i < list.Count; i++)
			{
				if (string.Equals(list[i], path, StringComparison.Ordinal))
				{
					return;
				}
			}

			list.Add(path);
		}

		/// <summary>
		/// Release, major, minor, and build from that install's Assembly-CSharp.
		/// Same numbers EqualsMinor uses. Release 0 is Alpha and 1 is V.
		/// </summary>
		public static bool TryReadVersion(string gameDir, out int release, out int major, out int minor, out int build)
		{
			release = 0;
			major = 0;
			minor = 0;
			build = 0;
			try
			{
				string dll = Path.Combine(gameDir, "7DaysToDie_Data", "Managed", "Assembly-CSharp.dll");
				if (!File.Exists(dll))
				{
					dll = Path.Combine(gameDir, "7DaysToDie.app", "Contents", "Resources", "Data", "Managed", "Assembly-CSharp.dll");
				}

				if (!File.Exists(dll))
				{
					return false;
				}

				return TryReadVersionDll(File.ReadAllBytes(dll), out release, out major, out minor, out build);
			}
			catch (Exception)
			{
				return false;
			}
		}

		private static string Full(string path)
		{
			return Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
		}

		private static List<string> SteamLibraries()
		{
			List<string> libs = new List<string>();
			List<string> roots = new List<string>();
			AddRoot(roots, Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string);
			AddRoot(roots, Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath", null) as string);
			AddRoot(roots, Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Valve\Steam", "InstallPath", null) as string);
			AddRoot(roots, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam"));
			AddRoot(roots, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Steam"));
			AddRoot(roots, @"C:\Steam");

			for (int i = 0; i < roots.Count; i++)
			{
				AddRoot(libs, roots[i]);
				ReadLibraryFile(libs, Path.Combine(roots[i], "steamapps", "libraryfolders.vdf"),
					new string[] { "\"path\"\\s*\"([^\"]+)\"", "\"\\d+\"\\s*\"([A-Za-z]:[^\"]+)\"" });
				ReadLibraryFile(libs, Path.Combine(roots[i], "config", "config.vdf"),
					new string[] { "\"BaseInstallFolder_\\d+\"\\s*\"([^\"]+)\"" });
			}

			return libs;
		}

		private static void ReadLibraryFile(List<string> libs, string file, string[] patterns)
		{
			if (!File.Exists(file))
			{
				return;
			}

			string text;
			try
			{
				text = File.ReadAllText(file);
			}
			catch (Exception)
			{
				return;
			}

			for (int p = 0; p < patterns.Length; p++)
			{
				MatchCollection matches = Regex.Matches(text, patterns[p]);
				for (int i = 0; i < matches.Count; i++)
				{
					AddRoot(libs, matches[i].Groups[1].Value.Replace("\\\\", "\\"));
				}
			}
		}

		private static void AddRoot(List<string> list, string path)
		{
			if (string.IsNullOrEmpty(path))
			{
				return;
			}

			path = path.Replace('/', '\\').Trim().TrimEnd('\\');
			if (path.Length == 0 || !Directory.Exists(path))
			{
				return;
			}

			path = Full(path);
			for (int i = 0; i < list.Count; i++)
			{
				if (string.Equals(list[i], path, StringComparison.OrdinalIgnoreCase))
				{
					return;
				}
			}

			list.Add(path);
		}

		private static bool TryReadVersionDll(byte[] data, out int release, out int major, out int minor, out int build)
		{
			release = 0;
			major = 0;
			minor = 0;
			build = 0;

			int pe = BitConverter.ToInt32(data, 0x3C);
			int optSize = BitConverter.ToUInt16(data, pe + 20);
			int sectionStart = pe + 24 + optSize;
			int sectionCount = BitConverter.ToUInt16(data, pe + 6);
			ushort magic = BitConverter.ToUInt16(data, pe + 24);
			int dataDir = pe + 24 + (magic == 0x20B ? 112 : 96);
			int cliRva = BitConverter.ToInt32(data, dataDir + 14 * 8);
			int cli = RvaToOffset(data, sectionStart, sectionCount, cliRva);
			int metaRva = BitConverter.ToInt32(data, cli + 8);
			int meta = RvaToOffset(data, sectionStart, sectionCount, metaRva);

			int verLen = BitConverter.ToInt32(data, meta + 12);
			int p = meta + 16 + ((verLen + 3) & ~3);
			int streamCount = BitConverter.ToUInt16(data, p + 2);
			p += 4;
			int stringsOff = -1;
			int tablesOff = -1;
			for (int s = 0; s < streamCount; s++)
			{
				int off = BitConverter.ToInt32(data, p);
				p += 8;
				int nameAt = p;
				while (data[p] != 0)
				{
					p++;
				}

				string name = System.Text.Encoding.UTF8.GetString(data, nameAt, p - nameAt);
				p++;
				p = (p + 3) & ~3;
				if (name == "#Strings")
				{
					stringsOff = meta + off;
				}
				else if (name == "#~")
				{
					tablesOff = meta + off;
				}
			}

			if (stringsOff < 0 || tablesOff < 0)
			{
				return false;
			}

			byte heapSizes = data[tablesOff + 6];
			int strIdx = (heapSizes & 0x01) != 0 ? 4 : 2;
			int guidIdx = (heapSizes & 0x02) != 0 ? 4 : 2;
			int blobIdx = (heapSizes & 0x04) != 0 ? 4 : 2;
			ulong valid = BitConverter.ToUInt64(data, tablesOff + 8);
			int[] rows = new int[64];
			int rowPos = tablesOff + 24;
			for (int t = 0; t < 64; t++)
			{
				if ((valid & (1UL << t)) != 0)
				{
					rows[t] = BitConverter.ToInt32(data, rowPos);
					rowPos += 4;
				}
			}

			int pos = rowPos;
			int typeDefAt = -1;
			int methodAt = -1;
			for (int t = 0; t <= 6; t++)
			{
				if ((valid & (1UL << t)) == 0)
				{
					continue;
				}

				if (t == 2)
				{
					typeDefAt = pos;
				}
				else if (t == 6)
				{
					methodAt = pos;
				}

				pos += RowSize(t, rows, strIdx, guidIdx, blobIdx) * rows[t];
			}

			if (typeDefAt < 0 || methodAt < 0)
			{
				return false;
			}

			int typeRow = RowSize(2, rows, strIdx, guidIdx, blobIdx);
			int methodRow = RowSize(6, rows, strIdx, guidIdx, blobIdx);
			int methodIdx = IndexSize(rows[6]);
			for (int i = 0; i < rows[2]; i++)
			{
				int at = typeDefAt + i * typeRow;
				string typeName = HeapString(data, stringsOff, ReadIdx(data, at + 4, strIdx));
				if (typeName != "Constants")
				{
					continue;
				}

				int start = ReadIdx(data, at + typeRow - methodIdx, methodIdx);
				int end;
				if (i + 1 < rows[2])
				{
					int nextAt = typeDefAt + (i + 1) * typeRow;
					end = ReadIdx(data, nextAt + typeRow - methodIdx, methodIdx);
				}
				else
				{
					end = rows[6] + 1;
				}

				for (int m = start; m < end; m++)
				{
					int mat = methodAt + (m - 1) * methodRow;
					string methodName = HeapString(data, stringsOff, ReadIdx(data, mat + 8, strIdx));
					if (methodName != ".cctor")
					{
						continue;
					}

					int rva = BitConverter.ToInt32(data, mat);
					if (TryReadCctor(data, sectionStart, sectionCount, stringsOff, typeDefAt, typeRow, methodAt, methodRow, strIdx, rows, rva, out release, out major, out minor, out build))
					{
						return true;
					}
				}
			}

			return false;
		}

		private static bool TryReadCctor(byte[] data, int sectionStart, int sectionCount, int stringsOff, int typeDefAt, int typeRow, int methodAt, int methodRow, int strIdx, int[] rows, int rva, out int release, out int major, out int minor, out int build)
		{
			release = 0;
			major = 0;
			minor = 0;
			build = 0;
			int off = RvaToOffset(data, sectionStart, sectionCount, rva);
			int codeOff;
			int codeLen;
			ushort header = BitConverter.ToUInt16(data, off);
			if ((header & 0x3) == 2)
			{
				codeLen = data[off] >> 2;
				codeOff = off + 1;
			}
			else if ((header & 0x3) == 3)
			{
				codeLen = BitConverter.ToInt32(data, off + 4);
				codeOff = off + ((header >> 12) * 4);
			}
			else
			{
				return false;
			}

			int[] vals = new int[4];
			int n = 0;
			int i = 0;
			while (i < codeLen)
			{
				byte op = data[codeOff + i];
				if (op == 0x45)
				{
					return false;
				}

				if (op == 0xFE)
				{
					if (i + 1 >= codeLen)
					{
						return false;
					}

					int extra = FeOperandLength(data[codeOff + i + 1]);
					if (extra < 0)
					{
						return false;
					}

					n = 0;
					i += 2 + extra;
					continue;
				}

				int arg = OperandLength(op);
				if (arg < 0)
				{
					return false;
				}

				bool isInt = false;
				int val = 0;
				if (op >= 0x15 && op <= 0x1E)
				{
					isInt = true;
					val = op == 0x15 ? -1 : op - 0x16;
				}
				else if (op == 0x1F)
				{
					isInt = true;
					val = (sbyte)data[codeOff + i + 1];
				}
				else if (op == 0x20)
				{
					isInt = true;
					val = BitConverter.ToInt32(data, codeOff + i + 1);
				}

				if (op == 0x73)
				{
					int token = BitConverter.ToInt32(data, codeOff + i + 1);
					if (IsVersionCtor(data, stringsOff, methodAt, methodRow, strIdx, rows, token, typeDefAt, typeRow) && n == 4)
					{
						release = vals[0];
						major = vals[1];
						minor = vals[2];
						build = vals[3];
						return true;
					}

					n = 0;
				}
				else if (isInt)
				{
					if (n < 4)
					{
						vals[n++] = val;
					}
					else
					{
						vals[0] = vals[1];
						vals[1] = vals[2];
						vals[2] = vals[3];
						vals[3] = val;
					}
				}
				else
				{
					n = 0;
				}

				i += 1 + arg;
			}

			return false;
		}

		private static bool IsVersionCtor(byte[] data, int stringsOff, int methodAt, int methodRow, int strIdx, int[] rows, int token, int typeDefAt, int typeRow)
		{
			int table = (token >> 24) & 0xFF;
			int row = token & 0x00FFFFFF;
			if (table != 0x06 || row < 1 || row > rows[6])
			{
				return false;
			}

			int mat = methodAt + (row - 1) * methodRow;
			string methodName = HeapString(data, stringsOff, ReadIdx(data, mat + 8, strIdx));
			if (methodName != ".ctor")
			{
				return false;
			}

			string parent = "";
			int methodIdx = IndexSize(rows[6]);
			for (int i = 0; i < rows[2]; i++)
			{
				int at = typeDefAt + i * typeRow;
				int start = ReadIdx(data, at + typeRow - methodIdx, methodIdx);
				if (start > row)
				{
					break;
				}

				parent = HeapString(data, stringsOff, ReadIdx(data, at + 4, strIdx));
			}

			return parent == "VersionInformation";
		}

		private static int FeOperandLength(byte op)
		{
			if (op <= 0x05 || op == 0x11 || op == 0x13 || op == 0x14 || op == 0x17 || op == 0x18 || op == 0x1A || op == 0x1D)
			{
				return 0;
			}

			if (op == 0x12)
			{
				return 1;
			}

			if (op == 0x09 || op == 0x0A || op == 0x0B || op == 0x0C || op == 0x0D || op == 0x0E)
			{
				return 2;
			}

			if (op == 0x06 || op == 0x07 || op == 0x15 || op == 0x16 || op == 0x1C)
			{
				return 4;
			}

			return -1;
		}

		private static int OperandLength(byte op)
		{
			if (op >= 0x00 && op <= 0x0D)
			{
				return 0;
			}

			if (op >= 0x0E && op <= 0x13)
			{
				return 1;
			}

			if (op >= 0x14 && op <= 0x1E)
			{
				return 0;
			}

			if (op == 0x1F)
			{
				return 1;
			}

			if (op == 0x20 || op == 0x22 || op == 0x27 || op == 0x28 || op == 0x29)
			{
				return 4;
			}

			if (op == 0x21 || op == 0x23)
			{
				return 8;
			}

			if (op == 0x25 || op == 0x26 || op == 0x2A)
			{
				return 0;
			}

			if (op >= 0x2B && op <= 0x37)
			{
				return 1;
			}

			if (op >= 0x38 && op <= 0x44)
			{
				return 4;
			}

			if (op >= 0x46 && op <= 0x6E)
			{
				return 0;
			}

			if (op >= 0x6F && op <= 0x75)
			{
				return 4;
			}

			if (op == 0x76 || op == 0x7A)
			{
				return 0;
			}

			if (op >= 0x79 && op <= 0x81 && op != 0x7A)
			{
				return 4;
			}

			if (op >= 0x82 && op <= 0x8B)
			{
				return 0;
			}

			if (op == 0x8C || op == 0x8D || op == 0x8F)
			{
				return 4;
			}

			if (op == 0x8E || (op >= 0x90 && op <= 0xA2))
			{
				return 0;
			}

			if (op == 0xA3 || op == 0xA4 || op == 0xA5 || op == 0xC2 || op == 0xC6 || op == 0xD0)
			{
				return 4;
			}

			if (op == 0xC3)
			{
				return 0;
			}

			return -1;
		}

		private static int RowSize(int table, int[] rows, int strIdx, int guidIdx, int blobIdx)
		{
			if (table == 0)
			{
				return 2 + strIdx + guidIdx * 3;
			}

			if (table == 1)
			{
				return Coded(rows, 2, new int[] { 0, 26, 35, 1 }) + strIdx + strIdx;
			}

			if (table == 2)
			{
				return 4 + strIdx + strIdx + Coded(rows, 2, new int[] { 2, 1, 27 }) + IndexSize(rows[4]) + IndexSize(rows[6]);
			}

			if (table == 3)
			{
				return IndexSize(rows[4]);
			}

			if (table == 4)
			{
				return 2 + strIdx + blobIdx;
			}

			if (table == 5)
			{
				return IndexSize(rows[6]);
			}

			if (table == 6)
			{
				return 4 + 2 + 2 + strIdx + blobIdx + IndexSize(rows[8]);
			}

			return 0;
		}

		private static int Coded(int[] rows, int tagBits, int[] tables)
		{
			int max = 0;
			for (int i = 0; i < tables.Length; i++)
			{
				if (rows[tables[i]] > max)
				{
					max = rows[tables[i]];
				}
			}

			return max >= (1 << (16 - tagBits)) ? 4 : 2;
		}

		private static int IndexSize(int count)
		{
			return count >= 65536 ? 4 : 2;
		}

		private static int ReadIdx(byte[] data, int at, int size)
		{
			if (size == 4)
			{
				return BitConverter.ToInt32(data, at);
			}

			return BitConverter.ToUInt16(data, at);
		}

		private static string HeapString(byte[] data, int heap, int index)
		{
			int end = heap + index;
			while (end < data.Length && data[end] != 0)
			{
				end++;
			}

			return System.Text.Encoding.UTF8.GetString(data, heap + index, end - (heap + index));
		}

		private static int RvaToOffset(byte[] data, int sectionStart, int sectionCount, int rva)
		{
			for (int i = 0; i < sectionCount; i++)
			{
				int at = sectionStart + i * 40;
				int virtualSize = BitConverter.ToInt32(data, at + 8);
				int virtualAddr = BitConverter.ToInt32(data, at + 12);
				int rawSize = BitConverter.ToInt32(data, at + 16);
				int raw = BitConverter.ToInt32(data, at + 20);
				int span = virtualSize > rawSize ? virtualSize : rawSize;
				if (rva >= virtualAddr && rva < virtualAddr + span)
				{
					return raw + (rva - virtualAddr);
				}
			}

			throw new InvalidDataException("RVA");
		}
	}
}
