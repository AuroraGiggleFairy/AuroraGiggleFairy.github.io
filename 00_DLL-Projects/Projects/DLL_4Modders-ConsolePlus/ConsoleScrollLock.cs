using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

// Console Plus scroll lock: keeps the console view still while you read older lines, and unpins it when you type or close.
[HarmonyPatch(typeof(GUIWindowConsole), "Update")]
public static class ConsoleScrollLock_Update
{
	static void Prefix(GUIWindowConsole __instance, out Vector2 __state)
	{
		ConsoleScrollLock.PrepareFrame(__instance);
		__state = ConsoleScrollLock.Capture(__instance);
	}

	static void Postfix(GUIWindowConsole __instance, Vector2 __state)
	{
		ConsoleScrollLock.Restore(__instance, __state);
	}
}

// Unpins the scroll lock when a command is entered, so you see its reply.
[HarmonyPatch(typeof(GUIWindowConsole), "EnterCommand")]
public static class ConsoleScrollLock_Enter
{
	static void Prefix(string _command)
	{
		if (!string.IsNullOrEmpty(_command))
		{
			ConsoleScrollLock.Unpin();
		}
	}
}

// Unpins the scroll lock when the console closes, so it opens at the newest line next time.
[HarmonyPatch(typeof(GUIWindowConsole), "OnClose")]
public static class ConsoleScrollLock_Close
{
	static void Postfix()
	{
		ConsoleScrollLock.Unpin();
	}
}

// A line was added to the log, so the layout needs one rebuild the next time the pinned line is held.
[HarmonyPatch(typeof(GUIWindowConsole), "AddDisplayedLine")]
public static class ConsoleScrollLock_LineAdded
{
	static void Postfix()
	{
		ConsoleScrollLock.MarkLayoutDirty();
	}
}
public static class ConsoleScrollLock
{
	// Vanilla ScrollRect wheel step: 100 content units per notch (scrollSensitivity 100).
	const float WheelStep = 100f;

	static bool pinned;
	static Text pinnedLine;
	static string pinnedText;
	static bool barDrag;
	static bool barEnded;
	static bool wheelThisFrame;
	static float wheelDelta;

	public static void Unpin()
	{
		pinned = false;
		pinnedLine = null;
		pinnedText = null;
	}

	public static void PinLine(Text line)
	{
		if (line == null)
		{
			return;
		}

		Pin(line);
	}

	// The scroll bar is its own control, so ScrollRect never reports it as a drag.
	// Track a left-button press that starts on the scroll bar until the button is let go.
	static void TrackBar(GUIWindowConsole window)
	{
		barEnded = false;
		if (barDrag)
		{
			if (!Input.GetMouseButton(0))
			{
				barDrag = false;
				barEnded = true;
			}

			return;
		}

		if (Input.GetMouseButtonDown(0) && ConsoleClickOff.UiTakesClick(window) && PointerOverBar(window))
		{
			barDrag = true;
		}
	}

	public static Scrollbar GetBar(GUIWindowConsole window)
	{
		ScrollRect sr = GetScroll(window);
		if (sr == null)
		{
			return null;
		}

		if (sr.verticalScrollbar != null)
		{
			return sr.verticalScrollbar;
		}

		GUIWindowConsoleComponents components = ConsoleReflect.Components(window);
		return components != null ? components.GetComponentInChildren<Scrollbar>(true) : null;
	}

	static bool PointerOverBar(GUIWindowConsole window)
	{
		Scrollbar bar = GetBar(window);
		RectTransform rt = bar != null ? bar.transform as RectTransform : null;
		if (rt == null || !bar.isActiveAndEnabled)
		{
			return false;
		}

		Canvas canvas = rt.GetComponentInParent<Canvas>();
		Camera cam = null;
		if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay)
		{
			cam = canvas.worldCamera;
		}

		return RectTransformUtility.RectangleContainsScreenPoint(rt, Input.mousePosition, cam);
	}

	static bool AdoptBar(GUIWindowConsole window)
	{
		if (!barDrag && !barEnded)
		{
			return false;
		}

		suspendHold = barDrag;
		ScrollRect sr = GetScroll(window);
		if (sr == null)
		{
			return true;
		}

		if (sr.verticalNormalizedPosition <= 0.001f)
		{
			Unpin();
			return true;
		}

		Pin(FindTopVisibleLine(window));
		sr.velocity = Vector2.zero;
		return true;
	}

	// The game's own wheel handling is always off (sensitivity 0), so ScrollRect never moves the view on its own.
	// When the console owns the wheel (typing mode; play mode leaves it to the toolbelt), record this frame's notches.
	// ApplyWheel then moves the view itself and pins the new spot in the same frame.
	public static void PrepareFrame(GUIWindowConsole window)
	{
		TrackBar(window);
		wheelThisFrame = false;
		wheelDelta = 0f;
		ScrollRect sr = GetScroll(window);
		if (sr != null)
		{
			sr.scrollSensitivity = 0f;
		}

		// The mouse and menu checks run only on a frame where the wheel actually moved.
		float y = Input.mouseScrollDelta.y;
		if (Mathf.Abs(y) >= 0.01f && ConsoleClickOff.ShouldTakeWheel(window))
		{
			wheelThisFrame = true;
			wheelDelta = y;
		}
	}

	public static Vector2 Capture(GUIWindowConsole window)
	{
		ScrollRect sr = GetScroll(window);
		if (sr == null || sr.content == null)
		{
			return Vector2.positiveInfinity;
		}

		if (UserIsScrolling() || barDrag)
		{
			return Vector2.positiveInfinity;
		}

		if (!pinned && sr.verticalNormalizedPosition < 0.1f)
		{
			return Vector2.positiveInfinity;
		}

		return sr.content.anchoredPosition;
	}

	static int suppressRestore;
	static bool suspendHold;
	static bool lateHooked;
	static GUIWindowConsole holdWindow;

	public static void SuppressRestore()
	{
		suppressRestore = 4;
	}

	public static void Restore(GUIWindowConsole window, Vector2 saved)
	{
		holdWindow = window;
		EnsureLate();
		if (suppressRestore > 0)
		{
			suppressRestore--;
			return;
		}

		if (ApplyWheel(window))
		{
			return;
		}

		if (AdoptPage(window))
		{
			return;
		}

		if (AdoptBar(window))
		{
			return;
		}

		if (AdoptDrag(window))
		{
			return;
		}

		if (pinned)
		{
			HoldPinned(window);
			return;
		}

		if (float.IsPositiveInfinity(saved.x))
		{
			return;
		}

		ScrollRect sr = GetScroll(window);
		if (sr == null || sr.content == null)
		{
			return;
		}

		if (UserIsScrolling())
		{
			return;
		}

		sr.content.anchoredPosition = saved;
	}

	// Moves the view by the wheel the way vanilla ScrollRect does (-notches x 100 units, clamped, no glide),
	// then pins the new top line (or unpins at the bottom) in this same frame, before the hold can run again.
	// wheelThisFrame stays true for the whole move so the late hold cannot put the old pinned line back.
	static bool ApplyWheel(GUIWindowConsole window)
	{
		if (!wheelThisFrame)
		{
			return false;
		}

		float delta = wheelDelta;
		wheelDelta = 0f;
		ScrollRect sr = GetScroll(window);
		if (sr == null || sr.content == null || Mathf.Abs(delta) < 0.01f)
		{
			return true;
		}

		Rebuild();
		sr.content.anchoredPosition += new Vector2(0f, -delta * WheelStep);
		bool atBottom = ClampContent(sr);
		sr.velocity = Vector2.zero;

		if (atBottom)
		{
			Unpin();
		}
		else
		{
			Pin(FindTopVisibleLine(window));
		}

		return true;
	}

	// Keeps the log inside its view after a manual move, by moving the content itself.
	// The ScrollRect's own scroll position is only refreshed late in the frame, so writing it here would undo the move.
	// Returns true when the content ends at the bottom (or is too short to scroll).
	static bool ClampContent(ScrollRect sr)
	{
		RectTransform view = ViewportOf(sr);
		if (view == null || sr.content == null)
		{
			return false;
		}

		float scale = sr.content.lossyScale.y;
		if (scale <= 0.0001f)
		{
			return false;
		}

		float viewTop = WorldY(view, view.rect.yMax);
		float viewBot = WorldY(view, view.rect.yMin);
		float contentTop = WorldY(sr.content, sr.content.rect.yMax);
		float contentBot = WorldY(sr.content, sr.content.rect.yMin);
		if (contentTop - contentBot <= viewTop - viewBot)
		{
			return true;
		}

		float fix = 0f;
		if (contentTop < viewTop)
		{
			fix = viewTop - contentTop;
		}
		else if (contentBot > viewBot)
		{
			fix = viewBot - contentBot;
		}

		if (fix != 0f)
		{
			sr.content.anchoredPosition += new Vector2(0f, fix / scale);
		}

		return Mathf.Abs(contentBot + fix - viewBot) < scale * 0.5f;
	}
	static bool layoutDirty = true;
	static Vector2 lastViewSize;

	// The log's layout may have changed (a line was added, the zoom changed, the view was resized).
	public static void MarkLayoutDirty()
	{
		layoutDirty = true;
	}

	static void Rebuild()
	{
		layoutDirty = false;
		Canvas.ForceUpdateCanvases();
	}

	static void RebuildIfDirty()
	{
		if (layoutDirty)
		{
			Rebuild();
		}
	}

	static void NoteViewSize(ScrollRect sr)
	{
		RectTransform view = ViewportOf(sr);
		if (view == null)
		{
			return;
		}

		Vector2 size = view.rect.size;
		if (size != lastViewSize)
		{
			lastViewSize = size;
			layoutDirty = true;
		}
	}
	static void Pin(Text line)
	{
		pinned = line != null;
		pinnedLine = line;
		pinnedText = line != null ? line.text : null;
	}

	static bool PinAlive()
	{
		return pinned && pinnedLine != null && pinnedLine.isActiveAndEnabled && pinnedLine.text == pinnedText;
	}

	static void HoldPinned(GUIWindowConsole window)
	{
		if (!PinAlive())
		{
			Unpin();
			return;
		}

		ScrollRect sr = GetScroll(window);
		if (sr == null || sr.content == null)
		{
			return;
		}

		// Rebuild the layout only when it can have changed (a new log line, a zoom, a resized view), and only once.
		// Otherwise this is just a position fix. LateHold repeats that fix right before the canvas is drawn.
		NoteViewSize(sr);
		RebuildIfDirty();
		ScrollLineToTop(sr, pinnedLine, false);
		sr.velocity = Vector2.zero;
	}

	static bool AdoptPage(GUIWindowConsole window)
	{
		// Play mode ignores Page Up/Down (the console's own page keys are gated too).
		if (ConsoleClickOff.IsReleased() || (!Input.GetKeyDown(KeyCode.PageUp) && !Input.GetKeyDown(KeyCode.PageDown)))
		{
			return false;
		}

		ScrollRect sr = GetScroll(window);
		if (sr == null)
		{
			return true;
		}

		if (sr.verticalNormalizedPosition <= 0.001f)
		{
			Unpin();
			return true;
		}

		Pin(FindTopVisibleLine(window));
		sr.velocity = Vector2.zero;
		return true;
	}

	static void EnsureLate()
	{
		if (lateHooked)
		{
			return;
		}

		lateHooked = true;
		Canvas.willRenderCanvases += LateHold;
	}

	static void LateHold()
	{
		if (suppressRestore > 0 || suspendHold || barDrag || wheelThisFrame || holdWindow == null || !holdWindow.isShowing || !PinAlive())
		{
			return;
		}

		if (UserIsScrolling())
		{
			return;
		}

		ScrollRect sr = GetScroll(holdWindow);
		if (sr == null || sr.content == null)
		{
			return;
		}

		ScrollLineToTop(sr, pinnedLine, false);
		sr.velocity = Vector2.zero;
	}

	static bool AdoptDrag(GUIWindowConsole window)
	{
		ScrollRect sr = GetScroll(window);
		if (sr == null || !Dragging(sr))
		{
			suspendHold = false;
			return false;
		}

		suspendHold = true;

		if (sr.verticalNormalizedPosition <= 0.001f)
		{
			Unpin();
			return true;
		}

		Pin(FindTopVisibleLine(window));
		return true;
	}

	static bool Dragging(ScrollRect sr)
	{
		return ConsoleReflect.Dragging(sr);
	}

	static bool UserIsScrolling()
	{
		if (Input.GetKey(KeyCode.PageUp) || Input.GetKey(KeyCode.PageDown))
		{
			return true;
		}

		return Input.mouseScrollDelta.y != 0f;
	}

	public static Text FindTopVisibleLine(GUIWindowConsole window)
	{
		ScrollRect sr = GetScroll(window);
		RectTransform view = ViewportOf(sr);
		if (view == null)
		{
			return null;
		}

		Queue<Text> lines = ConsoleReflect.DisplayedLines(window);
		if (lines == null)
		{
			return null;
		}

		RebuildIfDirty();
		float viewTop = WorldY(view, view.rect.yMax);
		float viewBot = WorldY(view, view.rect.yMin);
		Text best = null;
		float bestTop = float.NegativeInfinity;
		try
		{
			foreach (Text text in lines)
			{
				if (text == null || !text.gameObject.activeInHierarchy)
				{
					continue;
				}

				RectTransform rt = text.rectTransform;
				float lineTop;
				float lineBot;
				LineWorldY(rt, text, out lineTop, out lineBot);
				if (lineBot < viewTop && lineTop > viewBot && lineTop > bestTop)
				{
					bestTop = lineTop;
					best = text;
				}
			}
		}
		catch (System.InvalidOperationException)
		{
			return null;
		}

		return best;
	}
	public static void ScrollLineToTop(ScrollRect sr, Text line, bool rebuild = true)
	{
		RectTransform view = ViewportOf(sr);
		if (view == null || sr.content == null || line == null)
		{
			return;
		}

		if (rebuild)
		{
			Canvas.ForceUpdateCanvases();
		}
		float viewTop = WorldY(view, view.rect.yMax);
		float lineTop;
		float lineBot;
		LineWorldY(line.rectTransform, line, out lineTop, out lineBot);
		float dy = viewTop - lineTop;
		float scale = sr.content.lossyScale.y;
		if (scale > 0.0001f)
		{
			sr.content.anchoredPosition += new Vector2(0f, dy / scale);
		}
	}

	static RectTransform ViewportOf(ScrollRect sr)
	{
		if (sr == null)
		{
			return null;
		}

		if (sr.viewport != null)
		{
			return sr.viewport;
		}

		return sr.transform as RectTransform;
	}

	static float WorldY(RectTransform rt, float localY)
	{
		return rt.TransformPoint(new Vector3(0f, localY, 0f)).y;
	}

	static void LineWorldY(RectTransform rt, Text text, out float lineTop, out float lineBot)
	{
		float h = text != null ? text.preferredHeight : rt.rect.height;
		if (h < 1f)
		{
			h = Mathf.Max(rt.rect.height, 8f);
		}

		if (rt.rect.height > h * 2f + 4f)
		{
			float topLocal = rt.rect.yMax;
			lineTop = WorldY(rt, topLocal);
			lineBot = WorldY(rt, topLocal - h);
			return;
		}

		lineTop = WorldY(rt, rt.rect.yMax);
		lineBot = WorldY(rt, rt.rect.yMin);
	}

	static ScrollRect GetScroll(GUIWindowConsole window)
	{
		if (window == null)
		{
			return null;
		}

		return ConsoleReflect.ScrollRect(window);
	}
}
