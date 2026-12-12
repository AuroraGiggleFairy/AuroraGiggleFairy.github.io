using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

// Why: in play mode the game's own cursor, menu mouse, and gamepad menu code must stop treating the open console as "typing".

[HarmonyPatch(typeof(GameManager), "Update")]
public static class ConsolePlayCursor_Tick
{
	static void Postfix()
	{
		ConsoleClickOff.TickPlay();
	}
}

// Lets the soft cursor keep working while the console is open in play mode.
[HarmonyPatch(typeof(SoftCursor), "Update")]
public static class ConsolePlayCursor_SoftCursor
{
	static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
	{
		return ConsolePlayCursor_Swap.ReplaceIsOpen(instructions, AccessTools.Method(typeof(ConsoleClickOff), "BlocksSoftCursor"));
	}

	static void Postfix()
	{
		if (!GUIWindowConsole.IsOpen() || !ConsoleClickOff.IsReleased() || !ConsoleClickOff.CursorIsOut())
		{
			return;
		}

		SoftCursor.SetCursorVisible(true);
	}
}

// Lets mouse clicks reach the game while the console is open in play mode.
[HarmonyPatch(typeof(CursorControllerAbs), "GetMouseButtonDown")]
public static class ConsolePlayCursor_MouseDown
{
	static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
	{
		return ConsolePlayCursor_Swap.ReplaceIsOpen(instructions, AccessTools.Method(typeof(ConsoleClickOff), "BlockUiPointer"));
	}
}

// Lets held mouse buttons reach the game while the console is open in play mode.
[HarmonyPatch(typeof(CursorControllerAbs), "GetMouseButton")]
public static class ConsolePlayCursor_Mouse
{
	static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
	{
		return ConsolePlayCursor_Swap.ReplaceIsOpen(instructions, AccessTools.Method(typeof(ConsoleClickOff), "BlockUiPointer"));
	}
}

// Gamepad menu moving: blocked only while typing, not in play mode.
[HarmonyPatch(typeof(LocalPlayerUI), "Update")]
public static class ConsolePlayCursor_GamepadNav
{
	static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
	{
		return ConsolePlayCursor_Swap.ReplaceIsOpen(instructions, AccessTools.Method(typeof(ConsoleClickOff), "BlocksSoftCursor"));
	}
}

public static class ConsolePlayCursor_Swap
{
	public static IEnumerable<CodeInstruction> ReplaceIsOpen(IEnumerable<CodeInstruction> instructions, MethodInfo replacement)
	{
		MethodInfo isOpen = AccessTools.Method(typeof(GUIWindowConsole), "IsOpen");
		foreach (CodeInstruction code in instructions)
		{
			if (code.Calls(isOpen))
			{
				code.operand = replacement;
			}

			yield return code;
		}
	}
}
