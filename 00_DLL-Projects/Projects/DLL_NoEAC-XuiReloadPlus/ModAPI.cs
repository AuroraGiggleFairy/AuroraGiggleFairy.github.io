using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using UnityEngine;

// XUi Reload Plus: adds options to the xui console command so UI files can be reloaded faster while testing.
public class XuiReloadPlusInit : IModApi
{
	public void InitMod(Mod _modInstance)
	{
		if (_modInstance != null)
		{
			XuiReloadPlusState.OwnModName = _modInstance.Name;
		}

		new Harmony("agf.xuireloadplus").PatchAll();
		Log.Out("[XuiReloadPlus] Loaded. xui reload closes open menus, rescans Localization.csv files and skips mods on the saved ignore list. Use xui ignore add / remove / list / clear to manage it.");
	}
}

static class XuiReloadPlusState
{
	public static bool InSafeReload;
	public static string OwnModName = "AGF-XuiReloadPlus";
	// One-time skip from "xui reload skip <ModName>". Dropped on the next plain xui reload or a new world.
	public static readonly List<string> IgnoredMods = new List<string>();
	public static object IgnoredWorld;
}

// Saved ignore list. One mod name per line, # lines are comments.
// Stored in the game's user data folder (GameIO.GetUserGameDataDir, normally %APPDATA%\7DaysToDie),
// one file per game install so the Steam and Progress installs keep separate lists.
static class XuiReloadPlusIgnoreList
{
	private static List<string> names;
	private static string path;

	public static string FilePath
	{
		get
		{
			if (path == null)
			{
				string dir = null;
				try
				{
					dir = GameIO.GetUserGameDataDir();
				}
				catch (Exception e)
				{
					Log.Warning("[XuiReloadPlus] Could not read the user data folder: " + e.Message);
				}

				if (string.IsNullOrEmpty(dir))
				{
					dir = Application.persistentDataPath;
				}

				string install = "Game";
				try
				{
					string app = GameIO.GetApplicationPath();
					if (!string.IsNullOrEmpty(app))
					{
						install = Path.GetFileName(app.TrimEnd('/', '\\'));
					}
				}
				catch (Exception)
				{
				}

				char[] bad = Path.GetInvalidFileNameChars();
				char[] chars = install.ToCharArray();
				for (int i = 0; i < chars.Length; i++)
				{
					if (Array.IndexOf(bad, chars[i]) >= 0 || chars[i] == ' ')
					{
						chars[i] = '_';
					}
				}

				path = Path.Combine(dir, "XuiReloadPlus_IgnoreList_" + new string(chars) + ".txt");
			}

			return path;
		}
	}

	public static List<string> Names
	{
		get
		{
			if (names == null)
			{
				Load();
			}

			return names;
		}
	}

	private static void Load()
	{
		names = new List<string>();
		try
		{
			if (!File.Exists(FilePath))
			{
				return;
			}

			string[] lines = File.ReadAllLines(FilePath);
			for (int i = 0; i < lines.Length; i++)
			{
				string line = lines[i].Trim();
				if (line.Length == 0 || line.StartsWith("#"))
				{
					continue;
				}

				if (IndexOf(line) < 0)
				{
					names.Add(line);
				}
			}
		}
		catch (Exception e)
		{
			UnityEngine.Debug.LogError("[XuiReloadPlus] Could not read the ignore list at " + FilePath + ": " + e.Message);
		}
	}

	public static bool Save()
	{
		try
		{
			string dir = Path.GetDirectoryName(FilePath);
			if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
			{
				Directory.CreateDirectory(dir);
			}

			List<string> lines = new List<string>();
			lines.Add("# XuiReloadPlus ignore list. Plain xui reload skips these mods.");
			lines.Add("# Manage it in game: xui ignore add / remove / list / clear");
			lines.AddRange(Names);
			string temp = FilePath + ".tmp";
			File.WriteAllLines(temp, lines.ToArray());
			if (File.Exists(FilePath))
			{
				File.Delete(FilePath);
			}

			File.Move(temp, FilePath);
			return true;
		}
		catch (Exception e)
		{
			UnityEngine.Debug.LogError("[XuiReloadPlus] Could not save the ignore list to " + FilePath + ": " + e.Message);
			return false;
		}
	}

	public static int IndexOf(string name)
	{
		List<string> list = names ?? new List<string>();
		for (int i = 0; i < list.Count; i++)
		{
			if (string.Equals(list[i], name, StringComparison.OrdinalIgnoreCase))
			{
				return i;
			}
		}

		return -1;
	}
}

// Adds the XUi Reload Plus options to the xui command's help text.
[HarmonyPatch(typeof(ConsoleCmdXui), "getHelp")]
public static class Patch_ConsoleCmdXui_getHelp
{
	public static void Postfix(ref string __result)
	{
		__result = (__result ?? "") +
			"XuiReloadPlus:\n" +
			"   xui reload - closes menus, rescans Localization.csv, reloads XUi and skips every mod on the saved ignore list\n" +
			"   xui ignore add <ModName> [more names] - add mods to the saved ignore list\n" +
			"   xui ignore remove <ModName> [more names] - remove mods from the saved ignore list\n" +
			"   xui ignore list - show the saved ignore list and where it is saved\n" +
			"   xui ignore clear - empty the saved ignore list\n" +
			"   xui reload skip <ModName> - reload once without this mod (the next plain xui reload brings it back)\n";
	}
}

// Handles the new XUi Reload Plus command options before vanilla, so they work without errors.
[HarmonyPatch(typeof(ConsoleCmdXui), "Execute")]
public static class Patch_ConsoleCmdXui_Execute
{
	public static bool Prefix(List<string> _params)
	{
		if (_params != null && _params.Count > 0 && XuiReloadPlusCmd.Same(_params[0], "ignore"))
		{
			XuiReloadPlusCmd.ExecuteIgnore(_params);
			return false;
		}

		return true;
	}
}

// Replaces the xui reload step with the mod's safer reload.
[HarmonyPatch(typeof(ConsoleCmdXui), "ExecuteReload")]
public static class Patch_ConsoleCmdXui_ExecuteReload
{
	public static bool Prefix(List<string> _params)
	{
		return XuiReloadPlusCmd.ExecuteReload(_params);
	}
}

static class XuiReloadPlusCmd
{
	public static bool ExecuteReload(List<string> _params)
	{
		DropIgnoresFromOldWorld();

		if (_params.Count > 1 && Same(_params[1], "skip"))
		{
			if (_params.Count != 3)
			{
				Output("Use: xui reload skip <ModName>");
				return false;
			}

			IgnoreOnce(new List<string> { _params[2] });
			return false;
		}

		if (_params.Count > 1 && Same(_params[1], "ignore"))
		{
			Output("Use: xui ignore add / remove / list / clear");
			return false;
		}

		if (_params.Count > 3)
		{
			return true;
		}

		int instanceId;
		bool letVanillaReport;
		XUi xui = FindXui(_params, 2, out instanceId, out letVanillaReport);
		if (xui == null)
		{
			return letVanillaReport;
		}

		string requested = "*";
		if (_params.Count > 1)
		{
			requested = _params[1];
		}

		string windowId = requested;
		if (requested != "*")
		{
			windowId = FindWindowId(xui, requested);
			if (windowId == null)
			{
				return true;
			}
		}

		if (requested == "*")
		{
			if (XuiReloadPlusState.IgnoredMods.Count > 0)
			{
				Output("One-time skip ended: " + XuiReloadPlusState.IgnoredMods[0] + " is back.");
			}

			XuiReloadPlusState.IgnoredMods.Clear();
			XuiReloadPlusState.IgnoredWorld = null;
		}

		List<Mod> hidden = SavedListMods(true);
		if (requested != "*" && XuiReloadPlusState.IgnoredMods.Count > 0)
		{
			AddMods(hidden, FindModsByName(XuiReloadPlusState.IgnoredMods, null));
		}

		if (requested == "*" && hidden.Count > 0)
		{
			Output("Skipping " + hidden.Count + " mod(s) on the ignore list:");
			for (int i = 0; i < hidden.Count; i++)
			{
				Output("   " + hidden[i].Name);
			}
		}

		RunReload(xui, requested, windowId, hidden.Count > 0 ? hidden : null);
		return false;
	}

	// Loaded mods on the saved list (never this mod). Optionally warns about names that are not loaded.
	private static List<Mod> SavedListMods(bool warn)
	{
		List<string> unknown = new List<string>();
		List<Mod> mods = FindModsByName(XuiReloadPlusIgnoreList.Names, unknown);
		for (int i = mods.Count - 1; i >= 0; i--)
		{
			if (Same(mods[i].Name, XuiReloadPlusState.OwnModName))
			{
				mods.RemoveAt(i);
			}
		}

		if (warn && unknown.Count > 0)
		{
			Output("Warning: on the ignore list but not loaded (nothing to skip):");
			for (int i = 0; i < unknown.Count; i++)
			{
				Output("   " + unknown[i]);
			}
		}

		return mods;
	}

	private static void AddMods(List<Mod> into, List<Mod> more)
	{
		for (int i = 0; i < more.Count; i++)
		{
			if (!into.Contains(more[i]))
			{
				into.Add(more[i]);
			}
		}
	}

	private static string ModNames(List<Mod> mods)
	{
		List<string> list = new List<string>();
		for (int i = 0; i < mods.Count; i++)
		{
			list.Add(mods[i].Name);
		}

		return string.Join(", ", list);
	}

	public static void ExecuteIgnore(List<string> _params)
	{
		string sub = _params.Count > 1 ? _params[1] : "list";
		List<string> args = _params.Count > 2 ? _params.GetRange(2, _params.Count - 2) : new List<string>();

		if (Same(sub, "list"))
		{
			IgnoreList();
		}
		else if (Same(sub, "add"))
		{
			IgnoreAdd(args);
		}
		else if (Same(sub, "remove"))
		{
			IgnoreRemove(args);
		}
		else if (Same(sub, "clear"))
		{
			IgnoreClear();
		}
		else
		{
			Output("Use: xui ignore add / remove / list / clear. For a one-time skip use: xui reload skip <ModName>");
		}
	}

	private static void IgnoreList()
	{
		PrintList();
		if (XuiReloadPlusState.IgnoredMods.Count > 0)
		{
			Output("Also skipped one time right now (the next plain xui reload brings it back):");
			for (int i = 0; i < XuiReloadPlusState.IgnoredMods.Count; i++)
			{
				Output("   " + XuiReloadPlusState.IgnoredMods[i]);
			}
		}

		Output("Saved in: " + XuiReloadPlusIgnoreList.FilePath);
	}

	// Header line, then one mod per row.
	private static void PrintList()
	{
		List<string> names = XuiReloadPlusIgnoreList.Names;
		if (names.Count == 0)
		{
			Output("Ignore list: empty. Add mods with: xui ignore add <ModName> [more names]");
			return;
		}

		Output("Ignore list (" + names.Count + " mod" + (names.Count == 1 ? "" : "s") + ", plain xui reload skips these):");
		for (int i = 0; i < names.Count; i++)
		{
			bool loaded = FindModsByName(new List<string> { names[i] }, null).Count > 0;
			Output("   " + names[i] + (loaded ? "" : " (not loaded)"));
		}
	}

	private static void IgnoreAdd(List<string> args)
	{
		if (args.Count == 0)
		{
			Output("Use: xui ignore add <ModName> [more names]");
			return;
		}

		List<string> names = XuiReloadPlusIgnoreList.Names;
		List<string> added = new List<string>();
		List<string> already = new List<string>();
		List<string> notLoaded = new List<string>();
		for (int i = 0; i < args.Count; i++)
		{
			string name = args[i] == null ? "" : args[i].Trim();
			if (name.Length == 0)
			{
				continue;
			}

			List<Mod> match = FindModsByName(new List<string> { name }, null);
			if (match.Count > 0)
			{
				name = match[0].Name;
				if (Same(name, XuiReloadPlusState.OwnModName))
				{
					Output("Cannot ignore " + name + " (this mod). Not added.");
					continue;
				}
			}
			else
			{
				notLoaded.Add(name);
			}

			if (XuiReloadPlusIgnoreList.IndexOf(name) >= 0)
			{
				already.Add(name);
				continue;
			}

			names.Add(name);
			added.Add(name);
		}

		if (notLoaded.Count > 0)
		{
			Output("Warning: not a loaded mod: " + string.Join(", ", notLoaded) + ". Check the spelling. It stays on the list and is skipped once it is loaded.");
			Output("Loaded mods: " + string.Join(", ", LoadedModNames()));
		}

		if (already.Count > 0)
		{
			Output("Already on the ignore list: " + string.Join(", ", already) + ".");
		}

		if (added.Count == 0)
		{
			Output("Nothing was added.");
			return;
		}

		if (XuiReloadPlusIgnoreList.Save())
		{
			Output("Added: " + string.Join(", ", added) + ". Type xui reload to apply it.");
		}
		else
		{
			Output("Added for this session: " + string.Join(", ", added) + ", but the list could not be saved to " + XuiReloadPlusIgnoreList.FilePath + ". Type xui reload to apply it.");
		}

		PrintList();
	}

	private static void IgnoreRemove(List<string> args)
	{
		if (args.Count == 0)
		{
			Output("Use: xui ignore remove <ModName> [more names]");
			return;
		}

		List<string> names = XuiReloadPlusIgnoreList.Names;
		List<string> removed = new List<string>();
		List<string> missing = new List<string>();
		for (int i = 0; i < args.Count; i++)
		{
			string name = args[i] == null ? "" : args[i].Trim();
			if (name.Length == 0)
			{
				continue;
			}

			int index = XuiReloadPlusIgnoreList.IndexOf(name);
			if (index < 0)
			{
				missing.Add(name);
				continue;
			}

			removed.Add(names[index]);
			names.RemoveAt(index);
		}

		if (missing.Count > 0)
		{
			Output("Not on the ignore list: " + string.Join(", ", missing) + ".");
		}

		if (removed.Count == 0)
		{
			Output("Nothing was removed.");
			return;
		}

		XuiReloadPlusIgnoreList.Save();
		Output("Removed: " + string.Join(", ", removed) + ". Type xui reload to bring them back.");
		PrintList();
	}

	private static void IgnoreClear()
	{
		List<string> names = XuiReloadPlusIgnoreList.Names;
		if (names.Count == 0)
		{
			Output("The ignore list is already empty.");
			return;
		}

		string was = string.Join(", ", names);
		names.Clear();
		XuiReloadPlusIgnoreList.Save();
		Output("Cleared (was: " + was + "). Type xui reload to bring them back.");
		PrintList();
	}

	// One-time skip from "xui reload skip <ModName>": reload now without that mod (plus the saved list).
	private static void IgnoreOnce(List<string> requestedNames)
	{
		List<string> unknown = new List<string>();
		List<Mod> mods = FindModsByName(requestedNames, unknown);
		if (unknown.Count > 0)
		{
			Output("No mod matches that name: " + string.Join(", ", unknown) + " \u2014 check the exact name in its ModInfo file. Nothing was reloaded.");
			Output("Loaded mods: " + string.Join(", ", LoadedModNames()));
			return;
		}

		for (int i = 0; i < mods.Count; i++)
		{
			if (Same(mods[i].Name, XuiReloadPlusState.OwnModName))
			{
				Output("Cannot skip " + mods[i].Name + " (this mod). Nothing was reloaded.");
				return;
			}
		}

		int instanceId;
		bool letVanillaReport;
		XUi xui = FindXui(new List<string> { "reload" }, 2, out instanceId, out letVanillaReport);
		if (xui == null)
		{
			return;
		}

		XuiReloadPlusState.IgnoredMods.Clear();
		for (int i = 0; i < mods.Count; i++)
		{
			XuiReloadPlusState.IgnoredMods.Add(mods[i].Name);
		}

		List<Mod> hidden = SavedListMods(true);
		AddMods(hidden, mods);
		XuiReloadPlusState.IgnoredWorld = GameManager.Instance != null ? GameManager.Instance.World : null;
		if (RunReload(xui, "*", "*", hidden))
		{
			Output("Skipped one time: " + XuiReloadPlusState.IgnoredMods[0] + ". The next plain xui reload brings it back. Use xui ignore add to keep a mod ignored.");
			if (hidden.Count > mods.Count)
			{
				Output("Also skipped (ignore list): " + ModNames(hidden.FindAll(m => !mods.Contains(m))) + ".");
			}
		}
	}

	private static bool RunReload(XUi xui, string requested, string windowId, List<Mod> hidden)
	{
		bool ok = false;
		XuiReloadPlusState.InSafeReload = true;
		try
		{
			LocalPlayerUI playerUI = xui.playerUI;
			GUIWindowManager manager = playerUI.windowManager;
			List<string> closed = requested == "*"
				? CloseMenus(xui, manager)
				: CloseNamed(xui, manager, windowId);
			ClearCursor(playerUI);
			ReleasePauseIfMenuClosed(manager);

			WithModsHidden(hidden, delegate
			{
				string locResult;
				try
				{
					locResult = ReloadLocalization();
				}
				catch (Exception e)
				{
					UnityEngine.Debug.LogError("[XuiReloadPlus] Localization reload failed.");
					UnityEngine.Debug.LogException(e);
					locResult = "Localization reload failed: " + e.Message;
				}

				if (requested == "*")
				{
					ClearQueued(manager);
					XUi.Reload(playerUI);
					BindFreshXui(playerUI);
					ClearQueued(manager);
					Output(JoinClosed(closed));
					Output(locResult);
					Output("XUi windows reloaded.");
					ok = true;
				}
				else if (XUi.ReloadWindow(playerUI, windowId))
				{
					Output(JoinClosed(closed));
					Output(locResult);
					Output("XUi window group \"" + windowId + "\" reloaded.");
					ok = true;
				}
				else
				{
					Output("XUi window group \"" + requested + "\" not found or failed to load.");
				}
			});

			if (hidden != null && hidden.Count > 0 && requested != "*")
			{
				Output("Reloaded without: " + string.Join(", ", HiddenNames(hidden)) + ".");
			}
		}
		catch (Exception e)
		{
			UnityEngine.Debug.LogError("[XuiReloadPlus] xui reload failed.");
			UnityEngine.Debug.LogException(e);
			Output("xui reload failed: " + e.Message);
			ok = false;
		}
		finally
		{
			XuiReloadPlusState.InSafeReload = false;
		}

		return ok;
	}

	private static void WithModsHidden(List<Mod> hidden, Action action)
	{
		if (hidden == null || hidden.Count == 0)
		{
			action();
			return;
		}

		DictionaryList<string, Mod> loaded = GetLoadedModsStore();
		if (loaded == null)
		{
			throw new InvalidOperationException("Could not reach the game's loaded mods list, so no mod was ignored.");
		}

		List<KeyValuePair<int, Mod>> removed = new List<KeyValuePair<int, Mod>>();
		try
		{
			for (int i = loaded.list.Count - 1; i >= 0; i--)
			{
				Mod mod = loaded.list[i];
				if (mod != null && hidden.Contains(mod))
				{
					removed.Add(new KeyValuePair<int, Mod>(i, mod));
				}
			}

			for (int i = 0; i < removed.Count; i++)
			{
				loaded.list.RemoveAt(removed[i].Key);
				loaded.dict.Remove(removed[i].Value.Name);
			}

			action();
		}
		finally
		{
			for (int i = removed.Count - 1; i >= 0; i--)
			{
				int index = removed[i].Key;
				Mod mod = removed[i].Value;
				if (index > loaded.list.Count)
				{
					index = loaded.list.Count;
				}

				if (!loaded.list.Contains(mod))
				{
					loaded.list.Insert(index, mod);
				}

				loaded.dict[mod.Name] = mod;
			}
		}
	}

	private static DictionaryList<string, Mod> GetLoadedModsStore()
	{
		var field = AccessTools.Field(typeof(ModManager), "loadedMods");
		if (field == null)
		{
			return null;
		}

		return field.GetValue(null) as DictionaryList<string, Mod>;
	}

	private static List<Mod> FindModsByName(List<string> names, List<string> unknown)
	{
		List<Mod> found = new List<Mod>();
		List<Mod> mods = ModManager.GetLoadedMods();
		for (int n = 0; n < names.Count; n++)
		{
			string name = names[n] == null ? "" : names[n].Trim();
			if (name.Length == 0)
			{
				continue;
			}

			Mod match = null;
			for (int i = 0; i < mods.Count; i++)
			{
				if (mods[i] != null && Same(mods[i].Name, name))
				{
					match = mods[i];
					break;
				}
			}

			if (match == null)
			{
				if (unknown != null)
				{
					unknown.Add(name);
				}
			}
			else if (!found.Contains(match))
			{
				found.Add(match);
			}
		}

		return found;
	}

	private static List<string> LoadedModNames()
	{
		List<string> names = new List<string>();
		List<Mod> mods = ModManager.GetLoadedMods();
		for (int i = 0; i < mods.Count; i++)
		{
			if (mods[i] != null)
			{
				names.Add(mods[i].Name);
			}
		}

		names.Sort(StringComparer.OrdinalIgnoreCase);
		return names;
	}

	private static void DropIgnoresFromOldWorld()
	{
		if (XuiReloadPlusState.IgnoredMods.Count == 0)
		{
			return;
		}

		object world = GameManager.Instance != null ? GameManager.Instance.World : null;
		if (!ReferenceEquals(world, XuiReloadPlusState.IgnoredWorld))
		{
			XuiReloadPlusState.IgnoredMods.Clear();
			XuiReloadPlusState.IgnoredWorld = null;
		}
	}

	private static XUi FindXui(List<string> _params, int index, out int instanceId, out bool letVanillaReport)
	{
		instanceId = -1;
		letVanillaReport = true;
		XUi[] array = UnityEngine.Object.FindObjectsByType<XUi>(FindObjectsSortMode.None);
		if (array == null || array.Length == 0)
		{
			letVanillaReport = false;
			Output("No XUi is loaded.");
			return null;
		}

		Array.Sort(array, (XUi a, XUi b) => string.Compare(
			a.playerUI.windowManager.gameObject.name,
			b.playerUI.windowManager.gameObject.name,
			StringComparison.Ordinal));
		instanceId = array.Length - 1;
		if (_params.Count > index)
		{
			if (!StringParsers.TryParseSInt32(_params[index], out instanceId))
			{
				return null;
			}
			if (instanceId < 0 || instanceId >= array.Length)
			{
				return null;
			}
		}

		return array[instanceId];
	}

	private static string FindWindowId(XUi xui, string name)
	{
		if (xui.WindowGroups == null)
		{
			return null;
		}

		for (int i = 0; i < xui.WindowGroups.Count; i++)
		{
			XUiWindowGroup group = xui.WindowGroups[i];
			if (group != null && Same(group.Id, name))
			{
				return group.Id;
			}
		}

		return null;
	}

	private static List<string> CloseMenus(XUi xui, GUIWindowManager manager)
	{
		List<string> closed = new List<string>();
		List<GUIWindow> open = new List<GUIWindow>(manager.openWindows);
		for (int i = open.Count - 1; i >= 0; i--)
		{
			XUiWindowGroup group = open[i] as XUiWindowGroup;
			if (group == null || group.xui != xui)
			{
				continue;
			}

			SafeClose(manager, group, closed);
		}

		CloseQueued(xui, manager, null, closed);
		DropClosed(manager);
		return closed;
	}

	private static List<string> CloseNamed(XUi xui, GUIWindowManager manager, string windowId)
	{
		List<string> closed = new List<string>();
		List<GUIWindow> open = new List<GUIWindow>(manager.openWindows);
		for (int i = open.Count - 1; i >= 0; i--)
		{
			GUIWindow window = open[i];
			if (window != null && Same(window.Id, windowId))
			{
				SafeClose(manager, window, closed);
			}
		}

		CloseQueued(xui, manager, windowId, closed);
		DropClosed(manager);
		return closed;
	}

	private static void CloseQueued(XUi xui, GUIWindowManager manager, string onlyId, List<string> closed)
	{
		List<GUIWindow> queued = GetQueued(manager);
		if (queued == null)
		{
			return;
		}

		List<GUIWindow> copy = new List<GUIWindow>(queued);
		for (int i = copy.Count - 1; i >= 0; i--)
		{
			XUiWindowGroup group = copy[i] as XUiWindowGroup;
			if (group == null || group.xui != xui)
			{
				continue;
			}

			if (onlyId != null && !Same(group.Id, onlyId))
			{
				continue;
			}

			SafeClose(manager, group, closed);
		}
	}

	private static void SafeClose(GUIWindowManager manager, GUIWindow window, List<string> closed)
	{
		if (window == null)
		{
			return;
		}

		bool queued = IsQueued(manager, window);
		if (!window.isShowing && !queued)
		{
			return;
		}

		try
		{
			manager.Close(window);
		}
		catch (Exception e)
		{
			UnityEngine.Debug.LogError("[XuiReloadPlus] Failed to close '" + window.Id + "'.");
			UnityEngine.Debug.LogException(e);
		}

		closed.Add(window.Id);
	}

	private static void DropClosed(GUIWindowManager manager)
	{
		for (int i = manager.openWindows.Count - 1; i >= 0; i--)
		{
			GUIWindow window = manager.openWindows[i];
			if (window == null || !window.isShowing)
			{
				manager.openWindows.RemoveAt(i);
			}
		}
	}

	private static void ClearQueued(GUIWindowManager manager)
	{
		List<GUIWindow> queued = GetQueued(manager);
		if (queued != null)
		{
			queued.Clear();
		}
	}

	private static List<GUIWindow> GetQueued(GUIWindowManager manager)
	{
		var field = AccessTools.Field(typeof(GUIWindowManager), "windowsToOpen");
		if (field == null)
		{
			return null;
		}

		return field.GetValue(manager) as List<GUIWindow>;
	}

	private static bool IsQueued(GUIWindowManager manager, GUIWindow window)
	{
		List<GUIWindow> queued = GetQueued(manager);
		return queued != null && queued.Contains(window);
	}

	private static void ClearCursor(LocalPlayerUI playerUI)
	{
		CursorControllerAbs cursor = playerUI.CursorController;
		if (cursor == null)
		{
			return;
		}

		try
		{
			if (cursor.navigationTarget != null && cursor.navigationTarget.Controller != null)
			{
				cursor.navigationTarget.Controller.Hovered(false);
			}

			cursor.SetNavigationTarget(null);
			cursor.SetNavigationLockView(null);
		}
		catch (Exception e)
		{
			UnityEngine.Debug.LogError("[XuiReloadPlus] Failed to clear the UI cursor.");
			UnityEngine.Debug.LogException(e);
		}
	}

	private static void ReleasePauseIfMenuClosed(GUIWindowManager manager)
	{
		if (!XUi.InGameMenuOpen || GameManager.Instance == null)
		{
			return;
		}

		string menuId = XUiC_InGameMenuWindow.ID;
		if (string.IsNullOrEmpty(menuId))
		{
			menuId = "ingameMenu";
		}

		if (manager.IsWindowOpen(menuId))
		{
			return;
		}

		try
		{
			GameManager.Instance.Pause(false);
		}
		catch (Exception e)
		{
			UnityEngine.Debug.LogException(e);
		}

		XUi.InGameMenuOpen = false;
	}

	private static string ReloadLocalization()
	{
		if (!Localization.ReloadBaseLocalization())
		{
			return "Vanilla Localization.csv failed to reload. Mod files were not reapplied.";
		}

		int modFiles = 0;
		List<Mod> mods = ModManager.GetLoadedMods();
		for (int i = 0; i < mods.Count; i++)
		{
			Mod mod = mods[i];
			string folder = mod.Path + "/Config";
			if (!SdDirectory.Exists(folder))
			{
				continue;
			}

			if (SdFile.Exists(folder + "/Localization.csv"))
			{
				modFiles++;
			}

			try
			{
				Localization.LoadPatchDictionaries(mod.Name, folder, false);
			}
			catch (Exception e)
			{
				UnityEngine.Debug.LogError("[XuiReloadPlus] Failed loading localization from mod: '" + mod.Name + "'");
				UnityEngine.Debug.LogException(e);
			}
		}

		Localization.WriteCsv();
		string result = "Localization reloaded. Vanilla file plus " + modFiles + " mod file(s), " + Localization.TotalKeys + " keys.";
		ConnectionManager connection = SingletonMonoBehaviour<ConnectionManager>.Instance;
		if (connection != null && connection.IsClient && !connection.IsServer)
		{
			result += " This client reloaded its own files. A remote server does not resend its localization.";
		}

		return result;
	}

	private static void BindFreshXui(LocalPlayerUI playerUI)
	{
		try
		{
			XUi fresh = playerUI.xui;
			if (fresh == null)
			{
				fresh = playerUI.GetComponentInChildren<XUi>(true);
			}

			if (fresh != null)
			{
				fresh.SetDataConnections();
			}
		}
		catch (Exception e)
		{
			UnityEngine.Debug.LogException(e);
		}
	}

	private static List<string> HiddenNames(List<Mod> hidden)
	{
		List<string> list = new List<string>();
		for (int i = 0; i < hidden.Count; i++)
		{
			list.Add(hidden[i].Name);
		}

		return list;
	}

	private static string JoinClosed(List<string> closed)
	{
		if (closed.Count == 0)
		{
			return "No menus were open.";
		}

		return "Closed " + string.Join(", ", closed) + ".";
	}

	public static bool Same(string a, string b)
	{
		return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
	}

	private static void Output(string message)
	{
		if (SingletonMonoBehaviour<SdtdConsole>.Instance != null)
		{
			SingletonMonoBehaviour<SdtdConsole>.Instance.Output(message);
		}

		Log.Out("[XuiReloadPlus] " + message);
	}
}

// Catches errors when a window group is cleaned up during a reload, so one bad window doesn't stop the reload.
[HarmonyPatch(typeof(XUiWindowGroup), nameof(XUiWindowGroup.Cleanup))]
public static class Patch_XUiWindowGroup_Cleanup
{
	public static Exception Finalizer(XUiWindowGroup __instance, Exception __exception)
	{
		if (!XuiReloadPlusState.InSafeReload || __exception == null)
		{
			return __exception;
		}

		UnityEngine.Debug.LogError("[XuiReloadPlus] Window '" + (__instance != null ? __instance.Id : "?") + "' failed during reload cleanup.");
		UnityEngine.Debug.LogException(__exception);
		return null;
	}
}

// Catches errors when a window is removed during a reload, so the reload can finish.
[HarmonyPatch(typeof(GUIWindowManager), nameof(GUIWindowManager.Remove))]
public static class Patch_GUIWindowManager_Remove
{
	public static Exception Finalizer(GUIWindow _w, Exception __exception)
	{
		if (!XuiReloadPlusState.InSafeReload || __exception == null)
		{
			return __exception;
		}

		UnityEngine.Debug.LogError("[XuiReloadPlus] Removing window '" + (_w != null ? _w.Id : "?") + "' failed during reload.");
		UnityEngine.Debug.LogException(__exception);
		return null;
	}
}
