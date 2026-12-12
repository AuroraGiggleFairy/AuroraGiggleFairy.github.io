using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

// Console Plus fix for 16:10 screens: pins the F1 console window to the top right when it opens, so it fits on those screens.
[HarmonyPatch(typeof(GUIWindowConsole), "OnOpen")]
[HarmonyPriority(Priority.First)]
public static class Console1610Fix_OnOpen
{
	static void Postfix(GUIWindowConsole __instance)
	{
		Console1610Fix.Apply(__instance);
	}
}

public static class Console1610Fix
{
	const float AspectMin = 1.59f;
	const float AspectMax = 1.61f;

	public static void Apply(GUIWindowConsole window)
	{
		if (window == null || !IsSixteenTen())
		{
			return;
		}

		GUIWindowConsoleComponents components = Traverse.Create(window).Field("components").GetValue<GUIWindowConsoleComponents>();
		if (components == null)
		{
			return;
		}

		if (components.GetComponent<Console1610FixApplied>() != null)
		{
			return;
		}

		PinTopRight(components.openLogsButton, 150f, 30f, 50f, 10f);
		PinTopRight(components.closeButton, 50f, 30f, 0f, 360f);
		components.gameObject.AddComponent<Console1610FixApplied>();
	}

	static bool IsSixteenTen()
	{
		int w = Screen.width;
		int h = Screen.height;
		if (h <= 0 || w <= 0)
		{
			return false;
		}

		int key = 1000 * w / h;
		if (key == 1600)
		{
			return true;
		}

		float aspect = (float)w / h;
		return aspect >= AspectMin && aspect <= AspectMax;
	}

	static void PinTopRight(Button button, float width, float height, float right, float top)
	{
		RectTransform rt = button != null ? button.transform as RectTransform : null;
		if (rt == null)
		{
			return;
		}

		rt.anchorMin = new Vector2(1f, 1f);
		rt.anchorMax = new Vector2(1f, 1f);
		rt.pivot = new Vector2(1f, 1f);
		rt.sizeDelta = new Vector2(width, height);
		rt.anchoredPosition = new Vector2(-right, -top);
	}
}

public class Console1610FixApplied : MonoBehaviour
{
}
