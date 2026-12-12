using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

// Console Plus command colors: marks where a typed command and its reply start, so each gets its own color.
[HarmonyPatch(typeof(GUIWindowConsole), "EnterCommand")]
public static class ConsoleCommandColors_Enter
{
	static void Prefix()
	{
		ConsoleCommandColors.BeginCommand();
	}

	static void Postfix()
	{
		ConsoleCommandColors.EndCommand();
	}
}

// Marks the start of reply lines added by a command, so they get the reply color.
[HarmonyPatch(typeof(GUIWindowConsole), "AddLines")]
public static class ConsoleCommandColors_AddLines
{
	static void Prefix()
	{
		ConsoleCommandColors.BeginReply();
	}

	static void Postfix()
	{
		ConsoleCommandColors.EndReply();
	}
}

// Colors lines as they are queued for the console, so queued replies keep the right color.
[HarmonyPatch(typeof(GUIWindowConsole), "internalAddLine")]
public static class ConsoleCommandColors_Queue
{
	static void Prefix(GUIWindowConsole __instance, out int __state)
	{
		ICollection lines = ConsoleReflect.LinesToAdd(__instance);
		__state = lines != null ? lines.Count : 0;
	}

	static void Postfix(GUIWindowConsole __instance, int __state)
	{
		ConsoleCommandColors.TrackQueued(__instance, __state);
	}
}

// Colors each line when it is shown, using a snapshot taken before vanilla adds it.
[HarmonyPatch(typeof(GUIWindowConsole), "AddDisplayedLine")]
public static class ConsoleCommandColors_Show
{
	static void Prefix(GUIWindowConsole __instance, out Text[] __state)
	{
		__state = ConsoleCommandColors.Snapshot(__instance);
	}

	static void Postfix(GUIWindowConsole __instance, Text[] __state)
	{
		ConsoleCommandColors.ColorAdded(__instance, __state);
	}
}

public static class ConsoleCommandColors
{
	static readonly Color Cyan = new Color(0.38f, 0.86f, 1f, 1f);
	static readonly Color Orchid = new Color(1f, 0.64f, 0.9f, 1f);
	static readonly Queue<Color?> pending = new Queue<Color?>();
	static readonly object locker = new object();
	static int commandDepth;
	static int replyDepth;

	public static void BeginCommand()
	{
		commandDepth++;
	}

	public static void EndCommand()
	{
		if (commandDepth > 0)
		{
			commandDepth--;
		}
	}

	public static void BeginReply()
	{
		replyDepth++;
	}

	public static void EndReply()
	{
		if (replyDepth > 0)
		{
			replyDepth--;
		}
	}

	public static void TrackQueued(GUIWindowConsole window, int countBefore)
	{
		ICollection lines = ConsoleReflect.LinesToAdd(window);
		int countAfter = lines != null ? lines.Count : 0;
		int dropped = countBefore + 1 - countAfter;
		if (dropped < 0)
		{
			dropped = 0;
		}

		lock (locker)
		{
			for (int i = 0; i < dropped; i++)
			{
				if (pending.Count > 0)
				{
					pending.Dequeue();
				}
			}

			pending.Enqueue(Current());
		}
	}

	public static Text[] Snapshot(GUIWindowConsole window)
	{
		Queue<Text> displayed = ConsoleReflect.DisplayedLines(window);
		if (displayed == null || displayed.Count == 0)
		{
			return System.Array.Empty<Text>();
		}

		try
		{
			return displayed.ToArray();
		}
		catch (System.InvalidOperationException)
		{
			return System.Array.Empty<Text>();
		}
	}

	public static void ColorAdded(GUIWindowConsole window, Text[] before)
	{
		Color? tint;
		lock (locker)
		{
			if (pending.Count == 0)
			{
				return;
			}

			tint = pending.Dequeue();
		}

		if (!tint.HasValue)
		{
			return;
		}

		Text[] now = Snapshot(window);
		int start = NewFragmentStart(before, now);
		for (int i = start; i < now.Length; i++)
		{
			if (now[i] != null)
			{
				now[i].supportRichText = false;
				now[i].color = tint.Value;
			}
		}
	}

	static int NewFragmentStart(Text[] before, Text[] now)
	{
		if (before == null || before.Length == 0 || now.Length > before.Length)
		{
			return before != null && now.Length > before.Length ? before.Length : 0;
		}

		int limit = before.Length < now.Length ? before.Length : now.Length;
		for (int shift = 0; shift <= limit; shift++)
		{
			bool match = true;
			for (int i = 0; i < now.Length - shift; i++)
			{
				if (now[i] != before[i + shift])
				{
					match = false;
					break;
				}
			}

			if (match)
			{
				return now.Length - shift;
			}
		}

		return now.Length;
	}

	static Color? Current()
	{
		if (replyDepth > 0)
		{
			return Orchid;
		}

		if (commandDepth > 0)
		{
			return Cyan;
		}

		return null;
	}
}
