using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine.UI;

// Console Plus line cap: raises the console's line limit in both places vanilla checks it, so more history is kept.
[HarmonyPatch(typeof(GUIWindowConsole), "AddDisplayedLine")]
public static class ConsoleLineCap_Displayed
{
	static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
	{
		return ConsoleLineCap.ReplaceCap(instructions, "AddDisplayedLine");
	}
}

// Raises the line limit for queued console lines too, so both limits match.
[HarmonyPatch(typeof(GUIWindowConsole), "internalAddLine")]
public static class ConsoleLineCap_Queued
{
	static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
	{
		return ConsoleLineCap.ReplaceCap(instructions, "internalAddLine");
	}
}

public static class ConsoleLineCap
{
	public const int Cap = 1000;
	static bool loggedPatch;

	public static IEnumerable<CodeInstruction> ReplaceCap(IEnumerable<CodeInstruction> instructions, string method)
	{
		int hits = 0;
		foreach (CodeInstruction code in instructions)
		{
			if ((code.opcode == OpCodes.Ldc_I4 || code.opcode == OpCodes.Ldc_I4_S) && code.operand != null && System.Convert.ToInt32(code.operand) == 300)
			{
				code.opcode = OpCodes.Ldc_I4;
				code.operand = Cap;
				hits++;
			}

			yield return code;
		}

		if (hits == 0)
		{
			Log.Warning("[ConsolePlus] F1 line cap patch found no 300 line cap in " + method + ". The console keeps the vanilla cap there.");
		}
		else if (!loggedPatch)
		{
			// The one startup line.
			loggedPatch = true;
			Log.Out("[ConsolePlus] Loaded. F1 console keeps up to " + Cap + " lines.");
		}
		else if (ConsoleClickOff.VerboseLog)
		{
			Log.Out("[ConsolePlus] F1 line cap patch: " + method + " replaced " + hits + " x 300 with " + Cap);
		}
	}
}
