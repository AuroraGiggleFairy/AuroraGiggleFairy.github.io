using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Why: play mode (click off the F1 console and keep playing) plus one place that decides Escape, F1, wheel, and menu input.

[HarmonyPatch(typeof(GUIWindowConsole), "Update")]
public static class ConsoleClickOff_Update
{
	static void Postfix(GUIWindowConsole __instance)
	{
		ConsoleClickOff.Tick(__instance);
	}

	// Play mode: arrow keys, Page Up/Down, and menu keys (Enter, D-pad, stick) must not reach the console.
	static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
	{
		MethodInfo keyDown = AccessTools.Method(typeof(Input), "GetKeyDown", new[] { typeof(KeyCode) });
		MethodInfo guiGetter = AccessTools.PropertyGetter(typeof(PlayerActionsLocal), "GUIActions");
		MethodInfo keyGate = AccessTools.Method(typeof(ConsoleClickOff), "ConsoleKeyDown");
		MethodInfo guiGate = AccessTools.Method(typeof(ConsoleClickOff), "ConsoleGuiActions");
		int keys = 0;
		int sets = 0;
		foreach (CodeInstruction code in instructions)
		{
			if (code.Calls(keyDown))
			{
				code.opcode = OpCodes.Call;
				code.operand = keyGate;
				keys++;
			}
			else if (guiGetter != null && code.Calls(guiGetter))
			{
				code.opcode = OpCodes.Call;
				code.operand = guiGate;
				sets++;
			}

			yield return code;
		}

		if (ConsoleClickOff.VerboseLog)
		{
			Log.Out("[ConsolePlus] console key gate: " + keys + " keys, " + sets + " menu key sets");
		}
	}
}

// Vanilla closes the console a frame after Escape or F1. ConsolePlus decides that itself in ConsoleClickOff.TickPlay.
[HarmonyPatch(typeof(GUIWindowConsole), "closeLater")]
public static class ConsoleClickOff_CloseLater
{
	static bool Prefix(ref IEnumerator __result)
	{
		__result = ConsoleClickOff.NoClose();
		return false;
	}
}

// Resets the console click-off state when the console closes, so the next open starts clean.
[HarmonyPatch(typeof(GUIWindowConsole), "OnClose")]
public static class ConsoleClickOff_OnClose
{
	static void Postfix(GUIWindowConsole __instance)
	{
		ConsoleClickOff.Reset(__instance);
	}
}

// Tells the game input is not active while the console is clicked off, so the player can move and play.
[HarmonyPatch(typeof(GUIWindowManager), "IsInputActive")]
public static class ConsoleClickOff_InputActive
{
	static void Postfix(GUIWindowManager __instance, ref bool __result)
	{
		ConsoleClickOff.FilterInputActive(__instance, ref __result);
	}
}

// Hides the console from the open-cursor-window check while clicked off, so the mouse cursor goes back to the game.
[HarmonyPatch(typeof(GUIWindowManager), "IsCursorWindowOpen")]
public static class ConsoleClickOff_CursorWindow
{
	static void Postfix(GUIWindowManager __instance, ref bool __result)
	{
		ConsoleClickOff.FilterCursorWindow(__instance, ref __result);
	}
}

// Blocks the pause menu from opening while the console is clicked off, so Escape does not pause the game by mistake.
[HarmonyPatch(typeof(GUIWindowManager), "openInternal")]
public static class ConsoleClickOff_BlockPause
{
	static bool Prefix(GUIWindow _w)
	{
		return !ConsoleClickOff.BlockPauseOpen(_w);
	}
}

// Main menu, play mode only: an open console must not block a menu screen's own Escape/back handling (the game checks GUIWindowConsole.IsOpen there).
// In a loaded world, or while typing, the console still blocks menu keys like vanilla.
[HarmonyPatch(typeof(XUiUtils), "HotkeysAllowedFor")]
public static class ConsoleClickOff_MenuHotkeys
{
	static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
	{
		return ConsolePlayCursor_Swap.ReplaceIsOpen(instructions, AccessTools.Method(typeof(ConsoleClickOff), "BlocksMenuHotkeys"));
	}
}

public static class ConsoleClickOff
{
	enum Esc
	{
		None,
		Menu,
		Console
	}

	// Who owns one physical Escape press. Decided when the key goes down.
	enum EscOwner
	{
		None,
		Menu,
		Console,
		Wait
	}

	// Test log lines (play mode state, Escape/F1 decisions, wheel, key gate). Off so the game log stays quiet.
	public static bool VerboseLog = false;

	static readonly List<RaycastResult> hits = new List<RaycastResult>(16);
	static bool released;
	static bool pendingClose;
	static int escFrame = -1;
	static Esc escDecision;
	static EscOwner escOwner;
	static GUIWindow escModalAtPress;
	static int escReleaseFrame = -1;
	static int escBeginFrame = -1;
	static bool escFired;
	const int EscWaitFrames = 3;
	static CanvasGroup rootGroup;
	static CanvasGroup barGroup;
	static CanvasGroup closeGroup;
	static CanvasGroup logsGroup;
	static float nextStateLog;
	static float nextWheelLog;

	public static IEnumerator NoClose()
	{
		yield break;
	}

	public static void Reset(GUIWindowConsole window)
	{
		released = false;
		pendingClose = false;
		ResetEscape();
		ClearPlayBlock();
		ConsoleFollowZoom.SetPlayLabel(window, false);
		if (window != null)
		{
			// A console closed from play mode kept these off. Turn them back on so it opens with a cursor.
			window.alwaysUsesMouseCursor = true;
			SetLogRaycast(window, true);
		}
	}

	public static bool IsReleased()
	{
		return released;
	}

	static readonly FieldInfo instanceField = AccessTools.Field(typeof(GUIWindowConsole), "instance");

	// The existing console, without creating one.
	static GUIWindowConsole Console()
	{
		return instanceField != null ? instanceField.GetValue(null) as GUIWindowConsole : null;
	}

	static bool ConsoleOpen()
	{
		return LocalPlayerUI.primaryUI != null && GUIWindowConsole.IsOpen();
	}

	// ---- Patched-in gates ----

	public static bool ConsoleKeyDown(KeyCode key)
	{
		return !released && Input.GetKeyDown(key);
	}

	public static PlayerActionsGUI ConsoleGuiActions(PlayerActionsLocal local)
	{
		if (released || local == null)
		{
			return null;
		}

		return local.GUIActions;
	}

	// Typing mode only: the console owns the soft cursor, mouse buttons, and gamepad menu moving.
	public static bool BlocksSoftCursor()
	{
		return ConsoleOpen() && !released;
	}

	// Replaces the vanilla "console is open" check in the menu mouse code.
	public static bool BlockUiPointer()
	{
		if (!ConsoleOpen())
		{
			return false;
		}

		if (released)
		{
			// Play mode: menus get the mouse, except a press on the console's scroll bar, Close, or Open Logs Folder button.
			if (!CursorIsOut())
			{
				return true;
			}

			GUIWindowConsole console = Console();
			return console != null && console.isShowing && PointerOverPlayControls(console);
		}

		// Typing mode: the first click on an open menu switches to play mode and still reaches the menu.
		GUIWindowConsole window = Console();
		if (window != null && window.isShowing && Input.GetMouseButtonDown(0) && AnyMenuOpen() && !PointerOverConsole(window))
		{
			Release(window);
			return false;
		}

		return true;
	}

	// ---- Window manager filters ----

	// Play mode: the console no longer counts as a mouse-cursor window, so the player can move.
	public static void FilterCursorWindow(GUIWindowManager manager, ref bool result)
	{
		if (!result || !released || !ConsoleOpen())
		{
			return;
		}

		result = OtherCursorWindow(manager);
	}

	// Play mode: the console no longer counts as typing, so menu hotkeys, Tab, and Escape work like normal.
	public static void FilterInputActive(GUIWindowManager manager, ref bool result)
	{
		if (!result || !released || !ConsoleOpen())
		{
			return;
		}

		result = InputActiveWithoutConsole(manager);
	}

	// Escape that belongs to the console must not also open the pause menu.
	public static bool BlockPauseOpen(GUIWindow window)
	{
		if (window == null || !IsPauseWindow(window))
		{
			return false;
		}

		EscapeDecision();
		return escOwner == EscOwner.Console;
	}

	// ---- The one Escape / F1 path. Called every frame from GameManager.Update. ----

	public static void TickPlay()
	{
		GUIWindowConsole window = Console();
		if (window == null || !window.isShowing)
		{
			pendingClose = false;
			return;
		}

		if (pendingClose)
		{
			// Closed one frame after the key, like vanilla, so the same key press cannot also close a menu.
			pendingClose = false;
			Traverse.Create(window).Method("CloseConsole").GetValue();
			return;
		}

		Esc esc = EscapeDecision();
		if (esc == Esc.Menu)
		{
			Diag("Escape left for open menu", window);
			return;
		}

		if (esc == Esc.Console)
		{
			Diag(released ? "Escape in play mode closes console" : "Escape closes console", window);
			pendingClose = true;
			return;
		}

		if (PlayerActionsGlobal.Instance != null && PlayerActionsGlobal.Instance.Console.WasPressed)
		{
			if (released)
			{
				Capture(window);
				FocusCommand(window);
				Diag("F1 back to typing", window);
			}
			else
			{
				pendingClose = true;
			}

			return;
		}

		if (released)
		{
			DropConsoleSelection(window);
		}

		if (released && Time.unscaledTime >= nextStateLog)
		{
			nextStateLog = Time.unscaledTime + 5f;
			Diag("play mode state", window);
		}
	}

	// Decided once per frame. One physical Escape press has exactly one owner. It is chosen once, when the key first goes down,
	// kept until the key is let go, then forgotten. Extra "down" signals for the same press (the key and the game's Cancel action
	// can report it on different frames) are ignored, and a window that closed on the press cannot hand the same press to the console.
	// Console: closes the console after the key is let go (like vanilla). The open console still blocks the pause menu until then.
	// Menu: a menu screen takes it and the console stays open.
	// Typing mode: always the console.
	// Loaded world, play mode: an Escape-closable window takes it. Nothing open: the console. Any other open window gets a short wait.
	// Main menu, play mode: most screens (Options, Play Game, server browser) are not isEscClosable and read Escape themselves,
	// so any screen other than the root menu gets the same short wait.
	// Wait: if that window closed or changed, it took the press and the console stays. If nothing changed, the console closes.
	static Esc EscapeDecision()
	{
		if (escFrame == Time.frameCount)
		{
			return escDecision;
		}

		escFrame = Time.frameCount;
		escDecision = Esc.None;
		GUIWindowConsole window = Console();
		if (window == null || !window.isShowing)
		{
			ResetEscape();
			return escDecision;
		}

		int now = Time.frameCount;
		bool down;
		bool up;
		EscapeKeys(window, out down, out up);

		// The press is over one frame after the key came up and its decision fired. Forget it so the next press starts fresh.
		if (escOwner != EscOwner.None && escFired && escReleaseFrame >= 0 && now > escReleaseFrame)
		{
			ResetEscape();
		}

		if (escOwner == EscOwner.None)
		{
			if (!down)
			{
				return escDecision;
			}

			BeginEscape();
		}

		if (escReleaseFrame < 0 && (up || (now > escBeginFrame && !EscapeHeld(window))))
		{
			escReleaseFrame = now;
		}

		if (escOwner == EscOwner.Wait)
		{
			if (CurrentModal() != escModalAtPress)
			{
				escOwner = EscOwner.Menu;
			}
			else if (escReleaseFrame >= 0 && now >= escReleaseFrame + EscWaitFrames)
			{
				escOwner = EscOwner.Console;
			}
		}

		if (escOwner == EscOwner.Menu && !escFired)
		{
			escFired = true;
			escDecision = Esc.Menu;
		}
		else if (escOwner == EscOwner.Console && escReleaseFrame >= 0 && !escFired)
		{
			escFired = true;
			escDecision = Esc.Console;
		}

		return escDecision;
	}

	static void BeginEscape()
	{
		escBeginFrame = Time.frameCount;
		escReleaseFrame = -1;
		escFired = false;
		escModalAtPress = CurrentModal();
		if (!released)
		{
			escOwner = EscOwner.Console;
		}
		else if (WorldIsLoaded())
		{
			if (ModalTakesEscape())
			{
				escOwner = EscOwner.Menu;
			}
			else
			{
				escOwner = escModalAtPress != null ? EscOwner.Wait : EscOwner.Console;
			}
		}
		else
		{
			escOwner = escModalAtPress != null && escModalAtPress.Id != XUiC_MainMenu.ID ? EscOwner.Wait : EscOwner.Console;
		}
	}

	static void ResetEscape()
	{
		escOwner = EscOwner.None;
		escModalAtPress = null;
		escBeginFrame = -1;
		escReleaseFrame = -1;
		escFired = false;
	}
	// ---- Mouse ----

	// True when a left click reaches the UI (typing mode, or play mode with the mouse cursor out).
	public static bool UiTakesClick(GUIWindowConsole window)
	{
		if (window == null || !window.isShowing)
		{
			return false;
		}

		return !released || CursorIsOut();
	}

	public static void Tick(GUIWindowConsole window)
	{
		if (window == null || !window.isShowing || released || !Input.GetMouseButtonDown(0))
		{
			return;
		}

		// Typing mode: a click off the console switches to play mode. Only F1 brings typing back.
		if (!PointerOverConsole(window))
		{
			Release(window);
		}
	}

	public static bool CursorIsOut()
	{
		GameManager game = GameManager.Instance;
		if (game == null)
		{
			return false;
		}

		if (game.bCursorVisibleOverride && game.bCursorVisibleOverrideState)
		{
			return true;
		}

		return game.isAnyCursorWindowOpen();
	}

	// Typing mode takes the wheel (unless the mouse is over a menu behind it). Play mode: the wheel always goes to the toolbelt.
	public static bool ShouldTakeWheel(GUIWindowConsole window)
	{
		if (window == null || !window.isShowing)
		{
			return false;
		}

		if (released)
		{
			NoteWheelDecision(window);
			return false;
		}

		if (AnyMenuOpen() && !PointerOverConsole(window) && !PointerOverScroll(window))
		{
			return false;
		}

		return true;
	}

	static void NoteWheelDecision(GUIWindowConsole window)
	{
		if (!VerboseLog || Time.unscaledTime < nextWheelLog)
		{
			return;
		}

		nextWheelLog = Time.unscaledTime + 1f;
		Log.Out("[ConsolePlus] play mode wheel: to toolbelt, overLog=" + PointerOverScroll(window) + " cursorOut=" + CursorIsOut());
	}

	// ---- Mode switches ----

	static void Release(GUIWindowConsole window)
	{
		released = true;
		window.isInputActive = false;
		window.alwaysUsesMouseCursor = false;
		if (window.windowManager != null && window.bActionSetEnabled)
		{
			window.windowManager.DisableWindowActionSet(window);
		}

		GUIWindowConsoleComponents components = ConsoleReflect.Components(window);
		if (components != null && components.commandField != null)
		{
			components.commandField.DeactivateInputField();
		}

		if (EventSystem.current != null)
		{
			EventSystem.current.SetSelectedGameObject(null);
		}

		SetLogRaycast(window, false);
		SetPlayBlock(window, true);
		ConsoleFollowZoom.SetPlayLabel(window, true);
		Diag("play mode on", window);
	}

	static void Capture(GUIWindowConsole window)
	{
		released = false;
		window.isInputActive = true;
		window.alwaysUsesMouseCursor = true;
		if (window.windowManager != null && !window.bActionSetEnabled)
		{
			window.windowManager.EnableWindowActionSet(window);
		}

		SetLogRaycast(window, true);
		SetPlayBlock(window, false);
		ConsoleFollowZoom.SetPlayLabel(window, false);
	}

	// Play mode: the mouse passes through the console, except the scroll bar, Close, and Open Logs Folder buttons.
	static void SetPlayBlock(GUIWindowConsole window, bool on)
	{
		if (!on)
		{
			ClearPlayBlock();
			return;
		}

		GUIWindowConsoleComponents components = ConsoleReflect.Components(window);
		if (components == null)
		{
			return;
		}

		rootGroup = components.GetComponent<CanvasGroup>();
		if (rootGroup == null)
		{
			rootGroup = components.gameObject.AddComponent<CanvasGroup>();
		}

		rootGroup.blocksRaycasts = false;

		Scrollbar bar = ConsoleScrollLock.GetBar(window);
		if (bar != null)
		{
			barGroup = bar.GetComponent<CanvasGroup>();
			if (barGroup == null)
			{
				barGroup = bar.gameObject.AddComponent<CanvasGroup>();
			}

			barGroup.ignoreParentGroups = true;
			barGroup.blocksRaycasts = true;
			barGroup.interactable = true;
		}

		if (components.closeButton != null)
		{
			closeGroup = components.closeButton.GetComponent<CanvasGroup>();
			if (closeGroup == null)
			{
				closeGroup = components.closeButton.gameObject.AddComponent<CanvasGroup>();
			}

			closeGroup.ignoreParentGroups = true;
			closeGroup.blocksRaycasts = true;
			closeGroup.interactable = true;
		}

		if (components.openLogsButton != null)
		{
			logsGroup = components.openLogsButton.GetComponent<CanvasGroup>();
			if (logsGroup == null)
			{
				logsGroup = components.openLogsButton.gameObject.AddComponent<CanvasGroup>();
			}

			logsGroup.ignoreParentGroups = true;
			logsGroup.blocksRaycasts = true;
			logsGroup.interactable = true;
		}
	}

	static void ClearPlayBlock()
	{
		if (rootGroup != null)
		{
			rootGroup.blocksRaycasts = true;
		}

		if (barGroup != null)
		{
			barGroup.ignoreParentGroups = false;
		}

		if (closeGroup != null)
		{
			closeGroup.ignoreParentGroups = false;
		}

		if (logsGroup != null)
		{
			logsGroup.ignoreParentGroups = false;
		}
	}

	static void FocusCommand(GUIWindowConsole window)
	{
		GUIWindowConsoleComponents components = ConsoleReflect.Components(window);
		if (components == null || components.commandField == null)
		{
			return;
		}

		components.commandField.Select();
		components.commandField.ActivateInputField();
	}

	// ---- Checks across every game window list (menu UI and player UI) ----

	static List<GUIWindow> OpenWindows(GUIWindowManager manager)
	{
		return ConsoleReflect.OpenWindows(manager);
	}

	static bool AnyModalOpen()
	{
		IList<LocalPlayerUI> uis = LocalPlayerUI.PlayerUIs;
		for (int i = 0; i < uis.Count; i++)
		{
			GUIWindowManager manager = uis[i] != null ? uis[i].windowManager : null;
			GUIWindow modal = manager != null ? manager.GetModalWindow() : null;
			if (modal != null && !(modal is GUIWindowConsole))
			{
				return true;
			}
		}

		return false;
	}

	static bool WorldIsLoaded()
	{
		GameManager game = GameManager.Instance;
		return game != null && game.World != null;
	}

	// Play mode yields Escape only to a modal that the game itself will close with Escape.
	static bool ModalTakesEscape()
	{
		IList<LocalPlayerUI> uis = LocalPlayerUI.PlayerUIs;
		for (int i = 0; i < uis.Count; i++)
		{
			GUIWindowManager manager = uis[i] != null ? uis[i].windowManager : null;
			GUIWindow modal = manager != null ? manager.GetModalWindow() : null;
			if (modal != null && !(modal is GUIWindowConsole) && modal.isEscClosable)
			{
				return true;
			}
		}

		return false;
	}

	// Replaces GUIWindowConsole.IsOpen() inside XUiUtils.HotkeysAllowedFor. Only the main menu in play mode (no world loaded, clicked off the console) lets menu keys through.
	public static bool BlocksMenuHotkeys()
	{
		if (!GUIWindowConsole.IsOpen())
		{
			return false;
		}

		return !(released && !WorldIsLoaded());
	}

	// The open modal window that is not the console, if any.
	static GUIWindow CurrentModal()
	{
		IList<LocalPlayerUI> uis = LocalPlayerUI.PlayerUIs;
		for (int i = 0; i < uis.Count; i++)
		{
			GUIWindowManager manager = uis[i] != null ? uis[i].windowManager : null;
			GUIWindow modal = manager != null ? manager.GetModalWindow() : null;
			if (modal != null && !(modal is GUIWindowConsole))
			{
				return modal;
			}
		}

		return null;
	}

	// A menu is open anywhere: a modal window, or another window that shows the mouse cursor.
	static bool AnyMenuOpen()
	{
		if (AnyModalOpen())
		{
			return true;
		}

		IList<LocalPlayerUI> uis = LocalPlayerUI.PlayerUIs;
		for (int i = 0; i < uis.Count; i++)
		{
			if (uis[i] != null && OtherCursorWindow(uis[i].windowManager))
			{
				return true;
			}
		}

		return false;
	}

	static bool OtherCursorWindow(GUIWindowManager manager)
	{
		List<GUIWindow> open = OpenWindows(manager);
		if (open == null)
		{
			return false;
		}

		for (int i = 0; i < open.Count; i++)
		{
			GUIWindow window = open[i];
			if (window != null && window.isShowing && !(window is GUIWindowConsole) && window.alwaysUsesMouseCursor)
			{
				return true;
			}
		}

		return false;
	}

	// Vanilla IsInputActive without its "console is open" part.
	static bool InputActiveWithoutConsole(GUIWindowManager manager)
	{
		Component ngui = NguiSelection();
		if (ngui != null && ngui.gameObject.activeInHierarchy)
		{
			return true;
		}

		GUIWindow top = ConsoleReflect.TopmostWindow(manager);
		if (top != null && !(top is GUIWindowConsole) && top.isInputActive)
		{
			return true;
		}

		EventSystem es = EventSystem.current;
		GameObject selected = es != null ? es.currentSelectedGameObject : null;
		if (selected == null)
		{
			return false;
		}

		// What is selected rarely changes from one call to the next, so its input component is looked up only when it does.
		if (selected != inputSelected)
		{
			inputSelected = selected;
			inputField = selected.GetComponent<InputField>();
			tmpInput = inputField == null ? selected.GetComponent("TMP_InputField") : null;
			tmpFocused = tmpInput != null ? tmpInput.GetType().GetProperty("isFocused") : null;
		}

		if (inputField != null)
		{
			return inputField.isFocused && !IsCommandField(inputField);
		}

		return tmpFocused != null && (bool)tmpFocused.GetValue(tmpInput, null);
	}

	static GameObject inputSelected;
	static InputField inputField;
	static Component tmpInput;
	static PropertyInfo tmpFocused;
	static MemberInfo nguiSelection;
	static bool nguiLooked;

	// NGUI's focused text box (UIInput.selection). NGUI lives in another game assembly, so read it by name.
	static Component NguiSelection()
	{
		if (!nguiLooked)
		{
			nguiLooked = true;
			System.Type type = AccessTools.TypeByName("UIInput");
			if (type != null)
			{
				nguiSelection = (MemberInfo)AccessTools.Field(type, "selection") ?? AccessTools.Property(type, "selection");
			}
		}

		FieldInfo f = nguiSelection as FieldInfo;
		if (f != null)
		{
			return f.GetValue(null) as Component;
		}

		PropertyInfo p = nguiSelection as PropertyInfo;
		return p != null ? p.GetValue(null, null) as Component : null;
	}

	static bool IsCommandField(InputField field)
	{
		GUIWindowConsole window = Console();
		GUIWindowConsoleComponents components = window != null ? ConsoleReflect.Components(window) : null;
		return components != null && field == components.commandField;
	}

	static bool IsPauseWindow(GUIWindow window)
	{
		return window.Id == "ingameMenu" || window.Id == XUiC_InGameMenuWindow.ID;
	}

	// Escape key (or Cancel button) going down, and coming back up, this frame.
	static void EscapeKeys(GUIWindowConsole window, out bool down, out bool up)
	{
		down = Input.GetKeyDown(KeyCode.Escape);
		up = Input.GetKeyUp(KeyCode.Escape);
		if (window == null || window.playerUI == null || window.playerUI.playerInput == null || window.playerUI.playerInput.PermanentActions == null)
		{
			return;
		}

		InControl.PlayerAction cancel = window.playerUI.playerInput.PermanentActions.Cancel;
		if (cancel != null)
		{
			down |= cancel.WasPressed;
			up |= cancel.WasReleased;
		}
	}

	// Escape key (or Cancel button) is still held. Backs up the key-up signal so a press can never stay open.
	static bool EscapeHeld(GUIWindowConsole window)
	{
		if (Input.GetKey(KeyCode.Escape))
		{
			return true;
		}

		if (window == null || window.playerUI == null || window.playerUI.playerInput == null || window.playerUI.playerInput.PermanentActions == null)
		{
			return false;
		}

		InControl.PlayerAction cancel = window.playerUI.playerInput.PermanentActions.Cancel;
		return cancel != null && cancel.IsPressed;
	}

	static bool PointerOverConsole(GUIWindowConsole window)
	{
		EventSystem es = EventSystem.current;
		GUIWindowConsoleComponents components = ConsoleReflect.Components(window);
		if (es == null || components == null)
		{
			return false;
		}

		PointerEventData data = new PointerEventData(es);
		data.position = Input.mousePosition;
		hits.Clear();
		es.RaycastAll(data, hits);
		Transform root = components.transform;
		for (int i = 0; i < hits.Count; i++)
		{
			Transform t = hits[i].gameObject.transform;
			if (t == root || t.IsChildOf(root))
			{
				return true;
			}
		}

		return false;
	}

	// Play mode: a click on the bar, Close, or Open Logs Folder button selects it, and arrow keys could then move the
	// selection into the command field and bring the typing cursor back. Keep nothing selected.
	static void DropConsoleSelection(GUIWindowConsole window)
	{
		EventSystem es = EventSystem.current;
		GameObject selected = es != null ? es.currentSelectedGameObject : null;
		GUIWindowConsoleComponents components = selected != null ? ConsoleReflect.Components(window) : null;
		if (components == null || !selected.transform.IsChildOf(components.transform))
		{
			return;
		}

		if (components.commandField != null && components.commandField.isFocused)
		{
			components.commandField.DeactivateInputField();
		}

		es.SetSelectedGameObject(null);
	}

	static bool PointerOverPlayControls(GUIWindowConsole window)
	{
		Scrollbar bar = ConsoleScrollLock.GetBar(window);
		if (bar != null && bar.isActiveAndEnabled && PointerOver(bar.transform as RectTransform))
		{
			return true;
		}

		GUIWindowConsoleComponents components = ConsoleReflect.Components(window);
		Button close = components != null ? components.closeButton : null;
		if (close != null && close.isActiveAndEnabled && PointerOver(close.transform as RectTransform))
		{
			return true;
		}

		Button logs = components != null ? components.openLogsButton : null;
		return logs != null && logs.isActiveAndEnabled && PointerOver(logs.transform as RectTransform);
	}

	static bool PointerOver(RectTransform rt)
	{
		if (rt == null)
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

	static bool PointerOverScroll(GUIWindowConsole window)
	{
		ScrollRect sr = ConsoleReflect.ScrollRect(window);
		RectTransform view = sr != null && sr.viewport != null ? sr.viewport : sr != null ? sr.transform as RectTransform : null;
		if (view == null)
		{
			return false;
		}

		Canvas canvas = view.GetComponentInParent<Canvas>();
		Camera cam = null;
		if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay)
		{
			cam = canvas.worldCamera;
		}

		return RectTransformUtility.RectangleContainsScreenPoint(view, Input.mousePosition, cam);
	}

	static void SetLogRaycast(GUIWindowConsole window, bool on)
	{
		ScrollRect sr = ConsoleReflect.ScrollRect(window);
		if (sr == null)
		{
			return;
		}

		Graphic[] graphics = sr.GetComponentsInChildren<Graphic>(true);
		for (int i = 0; i < graphics.Length; i++)
		{
			if (graphics[i] == null || graphics[i].GetComponentInParent<Scrollbar>() != null)
			{
				continue;
			}

			graphics[i].raycastTarget = on;
		}
	}

	// Test log line. Only written when VerboseLog is on.
	static void Diag(string what, GUIWindowConsole window)
	{
		if (!VerboseLog)
		{
			return;
		}

		try
		{
			LocalPlayerUI ui = window != null ? window.playerUI : null;
			PlayerActionsLocal local = ui != null ? ui.playerInput : null;
			ActionSetManager sets = ui != null ? ui.ActionSetManager : null;
			string top = sets == null || sets.Empty ? "none" : sets.Top.GetType().Name;
			string wins = "";
			IList<LocalPlayerUI> uis = LocalPlayerUI.PlayerUIs;
			for (int u = 0; u < uis.Count; u++)
			{
				List<GUIWindow> open = uis[u] != null ? OpenWindows(uis[u].windowManager) : null;
				if (open == null)
				{
					continue;
				}

				for (int i = 0; i < open.Count; i++)
				{
					GUIWindow w = open[i];
					if (w != null && (w.isModal || w.alwaysUsesMouseCursor || w.bActionSetEnabled || w.isInputActive))
					{
						wins += u + ":" + w.Id + "(m" + (w.isModal ? 1 : 0) + " c" + (w.alwaysUsesMouseCursor ? 1 : 0) + " a" + (w.bActionSetEnabled ? 1 : 0) + " i" + (w.isInputActive ? 1 : 0) + " s" + (w.isShowing ? 1 : 0) + ") ";
					}
				}
			}

			Log.Out("[ConsolePlus] " + what + ": released=" + released + " menuOpen=" + AnyMenuOpen() + " modalOpen=" + AnyModalOpen()
				+ " cursorOut=" + CursorIsOut()
				+ " playerKeys=" + (local != null && local.Enabled) + " topKeys=" + top
				+ " lock=" + Cursor.lockState + " windows=" + wins);
		}
		catch (System.Exception ex)
		{
			Log.Out("[ConsolePlus] diag failed: " + ex.Message);
		}
	}
}
