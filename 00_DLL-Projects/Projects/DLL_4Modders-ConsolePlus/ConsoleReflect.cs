using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine.UI;

// Game fields the console code reads often. Each one is looked up once here.
// Looking a field up by name on every call (Traverse.Create(x).Field("name")) costs far more than reading it.
public static class ConsoleReflect
{
	static readonly FieldInfo componentsField = AccessTools.Field(typeof(GUIWindowConsole), "components");
	static readonly FieldInfo scrollRectField = AccessTools.Field(typeof(GUIWindowConsole), "scrollRect");
	static readonly FieldInfo displayedLinesField = AccessTools.Field(typeof(GUIWindowConsole), "displayedLines");
	static readonly FieldInfo linesToAddField = AccessTools.Field(typeof(GUIWindowConsole), "linesToAdd");
	static readonly FieldInfo openWindowsField = AccessTools.Field(typeof(GUIWindowManager), "openWindows");
	static readonly FieldInfo topmostWindowField = AccessTools.Field(typeof(GUIWindowManager), "topmostWindow");
	static readonly AccessTools.FieldRef<ScrollRect, bool> draggingRef = MakeDraggingRef();

	static AccessTools.FieldRef<ScrollRect, bool> MakeDraggingRef()
	{
		try
		{
			return AccessTools.FieldRefAccess<ScrollRect, bool>("m_Dragging");
		}
		catch (System.Exception)
		{
			return null;
		}
	}

	public static GUIWindowConsoleComponents Components(GUIWindowConsole window)
	{
		return window != null && componentsField != null ? componentsField.GetValue(window) as GUIWindowConsoleComponents : null;
	}

	public static ScrollRect ScrollRect(GUIWindowConsole window)
	{
		return window != null && scrollRectField != null ? scrollRectField.GetValue(window) as ScrollRect : null;
	}

	public static Queue<Text> DisplayedLines(GUIWindowConsole window)
	{
		return window != null && displayedLinesField != null ? displayedLinesField.GetValue(window) as Queue<Text> : null;
	}

	public static ICollection LinesToAdd(GUIWindowConsole window)
	{
		return window != null && linesToAddField != null ? linesToAddField.GetValue(window) as ICollection : null;
	}

	public static List<GUIWindow> OpenWindows(GUIWindowManager manager)
	{
		return manager != null && openWindowsField != null ? openWindowsField.GetValue(manager) as List<GUIWindow> : null;
	}

	public static GUIWindow TopmostWindow(GUIWindowManager manager)
	{
		return manager != null && topmostWindowField != null ? topmostWindowField.GetValue(manager) as GUIWindow : null;
	}

	// ScrollRect's own "the user is dragging" flag (private in Unity). False when the field is not there.
	public static bool Dragging(ScrollRect sr)
	{
		return sr != null && draggingRef != null && draggingRef(sr);
	}
}