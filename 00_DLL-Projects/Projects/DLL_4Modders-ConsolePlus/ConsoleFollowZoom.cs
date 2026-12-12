using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

// Console Plus zoom: sets up the zoom and play-label controls after the console opens, after other mods have run.
[HarmonyPatch(typeof(GUIWindowConsole), "OnOpen")]
[HarmonyPriority(Priority.Last)]
public static class ConsoleFollowZoom_OnOpen
{
	static void Postfix(GUIWindowConsole __instance)
	{
		ConsoleFollowZoom.Ensure(__instance);
	}
}

public static class ConsoleFollowZoom
{
	const string FollowName = "AGFConsoleFollow";
	const string ZoomOutName = "AGFConsoleZoomOut";
	const string ZoomInName = "AGFConsoleZoomIn";
	const string ZoomDefaultName = "AGFConsoleZoomDefault";
	const string PresentName = "AGFConsolePresent";
	const float ZoomMin = 0.7f;
	const float ZoomMax = 1.8f;
	const float ZoomStep = 0.15f;
	const float CloseWidth = 50f;
	const float CloseHeight = 30f;
	const float CloseTop = 360f;
	const float BtnHeight = 22f;
	const float InnerGap = 4f;
	const float GroupGap = 18f;
	const float ZoomBtnWidth = 70f;
	const float DefaultWidth = 60f;
	const float PresentWidth = 72f;
	const float SliderWidth = 52f;
	const float SliderHeight = 6f;
	const float OpacityLabelWidth = 64f;
	const float ButtonPad = 4f;
	const float DividerWidth = 2f;
	const float DividerGap = 6f;
	static readonly Color FieldBlack = new Color(0.08f, 0.08f, 0.08f, 1f);
	static readonly Color ButtonFill = new Color(0.22f, 0.22f, 0.22f, 1f);
	static readonly Color ConsoleEdge = new Color(0.28f, 0.28f, 0.28f, 1f);

	static float zoom = 1f;
	static int baseFont;

	public static float CommandRightInset
	{
		get
		{
			return CloseWidth + DividerGap + DividerWidth + DividerGap + PresentWidth + InnerGap + ZoomBtnWidth + InnerGap + DefaultWidth + InnerGap + ZoomBtnWidth + GroupGap + SliderWidth + InnerGap + OpacityLabelWidth + DividerGap + DividerWidth;
		}
	}

	public static void Ensure(GUIWindowConsole window)
	{
		if (window == null)
		{
			return;
		}

		GUIWindowConsoleComponents components = Traverse.Create(window).Field("components").GetValue<GUIWindowConsoleComponents>();
		if (components == null || components.closeButton == null)
		{
			return;
		}

		Button source = components.closeButton;
		Transform parent = source.transform.parent;
		if (parent == null)
		{
			return;
		}

		Transform leftover = parent.Find(FollowName);
		if (leftover != null)
		{
			Object.Destroy(leftover.gameObject);
		}

		DestroyNamed(parent, "AGFConsolePlateClose");
		DestroyNamed(parent, "AGFConsolePlateZoom");
		DestroyNamed(parent, "AGFConsolePlateOpacity");

		ShrinkCommandField(components.commandField);
		SolidCommandField(components.commandField);
		Canvas.ForceUpdateCanvases();
		float rowTop = CloseTop;
		float rowHeight = BtnHeight;
		PlaceButtonWell(parent as RectTransform, components.commandField.transform as RectTransform, out rowTop, out rowHeight);

		EnsureDivider(parent, source, "AGFConsoleCloseDivider", CloseWidth + DividerGap);
		float zoomRight = CloseWidth + DividerGap + DividerWidth + DividerGap;
		float right = zoomRight;
		EnsureChrome(source, parent, PresentName, PresentWidth, right, rowTop, rowHeight, "Present", delegate { JumpPresent(window); });
		right += PresentWidth + InnerGap;
		EnsureChrome(source, parent, ZoomInName, ZoomBtnWidth, right, rowTop, rowHeight, "Zoom +", delegate { ChangeZoom(window, ZoomStep); });
		right += ZoomBtnWidth + InnerGap;
		EnsureChrome(source, parent, ZoomDefaultName, DefaultWidth, right, rowTop, rowHeight, "100%", delegate { ResetZoom(window); });
		right += DefaultWidth + InnerGap;
		EnsureChrome(source, parent, ZoomOutName, ZoomBtnWidth, right, rowTop, rowHeight, "Zoom -", delegate { ChangeZoom(window, -ZoomStep); });
		float opacityRight = right + ZoomBtnWidth + GroupGap;
		EnsureOpacitySlider(source, parent, window, opacityRight, rowTop, rowHeight);
		EnsureChrome(source, parent, "AGFConsoleOpacityLabel", OpacityLabelWidth, opacityRight + SliderWidth + InnerGap, rowTop, rowHeight, "Opacity", null);
		float dividerRight = opacityRight + SliderWidth + InnerGap + OpacityLabelWidth + DividerGap;
		EnsureDivider(parent, source, "AGFConsoleFieldDivider", dividerRight);
		PinTopRight(source.transform as RectTransform, CloseWidth, CloseHeight, 0f, CloseTop);
		TintButton(source.gameObject, false);

		EnsureConsoleBottomLine(components.transform as RectTransform);
		DestroyNamed(parent, PlayLabelName);
		EnsurePlayLabel(source, components.commandField);
		ApplyZoom(window);
		ConsoleClickOff.Reset(window);
	}

	const string PlayLabelName = "AGFConsolePlayLabel";
	const string PlayLabelKey = "xuiAGFConsolePlusPlayMode";
	const float PlayLabelPad = 2f;
	const int PlayLabelMinFont = 10;

	// Play mode note that covers the command field, so it is clear that is where you type after F1.
	// Shown only in play mode. Never takes clicks. Text comes from Config/Localization.csv.
	static void EnsurePlayLabel(Button source, InputField field)
	{
		if (field == null)
		{
			return;
		}

		Transform existing = field.transform.Find(PlayLabelName);
		GameObject go;
		Text text;
		if (existing != null)
		{
			go = existing.gameObject;
			text = go.GetComponentInChildren<Text>(true);
		}
		else
		{
			go = new GameObject(PlayLabelName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
			go.transform.SetParent(field.transform, false);
			text = null;
			// Copy the Close button's text so the label uses the same game font.
			Text sourceText = source != null ? source.GetComponentInChildren<Text>(true) : null;
			if (sourceText != null)
			{
				GameObject textGo = Object.Instantiate(sourceText.gameObject, go.transform, false);
				textGo.name = "Text";
				textGo.SetActive(true);
				RectTransform trt = textGo.transform as RectTransform;
				trt.anchorMin = Vector2.zero;
				trt.anchorMax = Vector2.one;
				trt.pivot = new Vector2(0.5f, 0.5f);
				trt.offsetMin = new Vector2(6f, 0f);
				trt.offsetMax = new Vector2(-6f, 0f);
				text = textGo.GetComponent<Text>();
			}
		}

		// Fill the command field, just inside its edge, and hide what is under it.
		RectTransform rt = go.transform as RectTransform;
		rt.anchorMin = Vector2.zero;
		rt.anchorMax = Vector2.one;
		rt.pivot = new Vector2(0.5f, 0.5f);
		rt.offsetMin = new Vector2(PlayLabelPad, PlayLabelPad);
		rt.offsetMax = new Vector2(-PlayLabelPad, -PlayLabelPad);

		Image bg = go.GetComponent<Image>();
		bg.color = FieldBlack;
		bg.raycastTarget = false;

		if (text != null)
		{
			text.text = Localization.Get(PlayLabelKey);
			text.color = new Color(0.95f, 0.85f, 0.45f, 1f);
			text.raycastTarget = false;
		}

		go.transform.SetAsLastSibling();
		SizePlayLabel(field);
		go.SetActive(false);
	}

	// Same size as the command text (follows zoom), but never taller than the field.
	static void SizePlayLabel(InputField field)
	{
		Transform label = field != null ? field.transform.Find(PlayLabelName) : null;
		Text text = label != null ? label.GetComponentInChildren<Text>(true) : null;
		if (text == null)
		{
			return;
		}

		int size = field.textComponent != null && field.textComponent.fontSize > 0 ? field.textComponent.fontSize : ScaledFont();
		RectTransform frt = field.transform as RectTransform;
		float height = frt != null ? frt.rect.height : 0f;
		if (height > 8f)
		{
			size = Mathf.Min(size, Mathf.FloorToInt(height - PlayLabelPad * 2f - 4f));
		}

		// Text area: full box height, so two short lines fit when the text is long.
		RectTransform trt = text.transform as RectTransform;
		if (trt != null)
		{
			trt.offsetMin = new Vector2(6f, 0f);
			trt.offsetMax = new Vector2(-6f, 0f);
		}

		// Long translations: wrap to a second line and shrink to fit, but never below a readable size.
		size = Mathf.Max(PlayLabelMinFont, size);
		WrapText(text);
		text.resizeTextForBestFit = true;
		text.resizeTextMinSize = PlayLabelMinFont;
		text.resizeTextMaxSize = size;
		text.fontSize = size;
	}

	// Turn on word wrap and clip below the box. Set by name: the wrap types live in a game
	// assembly this project does not reference (0 = Wrap for horizontal, 0 = Truncate for vertical).
	static void WrapText(Text text)
	{
		SetEnumProperty(text, "horizontalOverflow", 0);
		SetEnumProperty(text, "verticalOverflow", 0);
	}

	static void SetEnumProperty(object target, string name, int value)
	{
		System.Reflection.PropertyInfo prop = target.GetType().GetProperty(name);
		if (prop != null && prop.CanWrite && prop.PropertyType.IsEnum)
		{
			prop.SetValue(target, System.Enum.ToObject(prop.PropertyType, value), null);
		}
	}

	static InputField CommandField(GUIWindowConsole window)
	{
		GUIWindowConsoleComponents components = window != null ? Traverse.Create(window).Field("components").GetValue<GUIWindowConsoleComponents>() : null;
		return components != null ? components.commandField : null;
	}

	public static void SetPlayLabel(GUIWindowConsole window, bool show)
	{
		InputField field = CommandField(window);
		Transform label = field != null ? field.transform.Find(PlayLabelName) : null;
		if (label == null)
		{
			return;
		}

		if (show)
		{
			SizePlayLabel(field);
			label.SetAsLastSibling();
		}

		if (label.gameObject.activeSelf != show)
		{
			label.gameObject.SetActive(show);
		}
	}

	static void DestroyNamed(Transform parent, string name)
	{
		Transform existing = parent != null ? parent.Find(name) : null;
		if (existing != null)
		{
			Object.Destroy(existing.gameObject);
		}
	}

	static void ChangeZoom(GUIWindowConsole window, float delta)
	{
		zoom = Mathf.Clamp(zoom + delta, ZoomMin, ZoomMax);
		ApplyZoomKeepingView(window);
	}

	static void ResetZoom(GUIWindowConsole window)
	{
		zoom = 1f;
		ApplyZoomKeepingView(window);
	}

	static void JumpPresent(GUIWindowConsole window)
	{
		ConsoleScrollLock.Unpin();
		ScrollRect sr = Traverse.Create(window).Field("scrollRect").GetValue<ScrollRect>();
		if (sr != null)
		{
			sr.verticalNormalizedPosition = 0f;
		}
	}

	static void ApplyZoomKeepingView(GUIWindowConsole window)
	{
		ScrollRect sr = Traverse.Create(window).Field("scrollRect").GetValue<ScrollRect>();
		bool atEnd = sr != null && sr.verticalNormalizedPosition < 0.02f;
		Text topLine = ConsoleScrollLock.FindTopVisibleLine(window);
		ApplyZoom(window);
		ConsoleScrollLock.MarkLayoutDirty();
		Canvas.ForceUpdateCanvases();
		ConsoleScrollLock.SuppressRestore();
		if (atEnd)
		{
			if (sr != null)
			{
				sr.verticalNormalizedPosition = 0f;
			}

			return;
		}

		ConsoleScrollLock.ScrollLineToTop(sr, topLine);
		ConsoleScrollLock.PinLine(topLine);
	}

	static void SolidCommandField(InputField field)
	{
		if (field == null)
		{
			return;
		}

		Image img = field.GetComponent<Image>();
		if (img != null)
		{
			img.color = FieldBlack;
		}

		Outline outline = field.GetComponent<Outline>();
		if (outline != null)
		{
			Object.Destroy(outline);
		}

		Transform fillT = field.transform.Find("AGFCommandFill");
		if (fillT != null)
		{
			Object.Destroy(fillT.gameObject);
		}
	}

	static void PlaceButtonWell(RectTransform parent, RectTransform field, out float buttonTop, out float buttonHeight)
	{
		buttonTop = CloseTop;
		buttonHeight = BtnHeight;
		if (parent == null || field == null)
		{
			return;
		}

		Vector3[] fieldCorners = new Vector3[4];
		Vector3[] parentCorners = new Vector3[4];
		field.GetWorldCorners(fieldCorners);
		parent.GetWorldCorners(parentCorners);
		float parentTop = parent.InverseTransformPoint(parentCorners[1]).y;
		float parentRight = parent.InverseTransformPoint(parentCorners[2]).x;
		float fieldTop = parent.InverseTransformPoint(fieldCorners[1]).y;
		float fieldBottom = parent.InverseTransformPoint(fieldCorners[0]).y;
		float fieldRight = parent.InverseTransformPoint(fieldCorners[2]).x;
		float wellHeight = fieldTop - fieldBottom;
		float wellWidth = parentRight - fieldRight;
		if (wellHeight < 8f)
		{
			wellHeight = BtnHeight + ButtonPad * 2f;
		}

		if (wellWidth < 8f)
		{
			wellWidth = CommandRightInset;
		}

		float downFromTop = parentTop - fieldTop;
		Transform existing = parent.Find("AGFConsoleButtonWell");
		GameObject go;
		if (existing != null)
		{
			go = existing.gameObject;
		}
		else
		{
			go = new GameObject("AGFConsoleButtonWell", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
			go.transform.SetParent(parent, false);
		}

		Image img = go.GetComponent<Image>();
		img.color = FieldBlack;
		img.raycastTarget = false;
		Sprite sprite = field.GetComponent<Image>() != null ? field.GetComponent<Image>().sprite : null;
		if (sprite != null)
		{
			img.sprite = sprite;
			img.type = Image.Type.Sliced;
		}

		PinTopRight(go.transform as RectTransform, wellWidth, wellHeight, 0f, downFromTop);
		go.transform.SetAsFirstSibling();
		buttonHeight = Mathf.Max(16f, wellHeight - ButtonPad * 2f);
		buttonTop = downFromTop + (wellHeight - buttonHeight) * 0.5f;
	}

	static void EnsureConsoleBottomLine(RectTransform console)
	{
		if (console == null)
		{
			return;
		}

		Transform existing = console.Find("AGFConsoleBottomLine");
		GameObject go;
		if (existing != null)
		{
			go = existing.gameObject;
		}
		else
		{
			go = new GameObject("AGFConsoleBottomLine", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
			go.transform.SetParent(console, false);
		}

		Image img = go.GetComponent<Image>();
		img.color = ConsoleEdge;
		img.raycastTarget = false;
		RectTransform rt = go.transform as RectTransform;
		rt.anchorMin = new Vector2(0f, 0f);
		rt.anchorMax = new Vector2(1f, 0f);
		rt.pivot = new Vector2(0.5f, 0f);
		rt.sizeDelta = new Vector2(0f, 2f);
		rt.anchoredPosition = Vector2.zero;
		go.transform.SetAsLastSibling();
	}

	static void ShrinkCommandField(InputField field)
	{
		RectTransform rt = field != null ? field.transform as RectTransform : null;
		if (rt == null)
		{
			return;
		}

		Vector2 min = rt.offsetMin;
		min.x = 0f;
		rt.offsetMin = min;
		Vector2 max = rt.offsetMax;
		max.x = -CommandRightInset;
		rt.offsetMax = max;
	}

	static void ApplyZoom(GUIWindowConsole window)
	{
		GUIWindowConsoleComponents components = Traverse.Create(window).Field("components").GetValue<GUIWindowConsoleComponents>();
		if (components == null)
		{
			return;
		}

		Text prefabText = null;
		if (components.consoleLinePrefab != null)
		{
			prefabText = components.consoleLinePrefab.GetComponent<Text>();
			if (prefabText == null)
			{
				prefabText = components.consoleLinePrefab.GetComponentInChildren<Text>(true);
			}
		}

		if (prefabText != null)
		{
			if (baseFont <= 0)
			{
				baseFont = prefabText.fontSize > 0 ? prefabText.fontSize : 14;
			}

			prefabText.fontSize = ScaledFont();
		}

		int size = ScaledFont();
		SetFont(Traverse.Create(window).Field("displayedLines").GetValue<Queue<Text>>(), size);
		SetFont(Traverse.Create(window).Field("linePool").GetValue<Stack<Text>>(), size);
		if (components.commandField != null && components.commandField.textComponent != null)
		{
			components.commandField.textComponent.fontSize = size;
		}

		SizePlayLabel(components.commandField);
	}

	static int ScaledFont()
	{
		int source = baseFont > 0 ? baseFont : 14;
		return Mathf.Clamp(Mathf.RoundToInt(source * zoom), 8, 48);
	}

	static void SetFont(IEnumerable<Text> texts, int size)
	{
		if (texts == null)
		{
			return;
		}

		Text[] copy;
		try
		{
			copy = new List<Text>(texts).ToArray();
		}
		catch (System.InvalidOperationException)
		{
			return;
		}

		for (int i = 0; i < copy.Length; i++)
		{
			if (copy[i] != null)
			{
				copy[i].fontSize = size;
			}
		}
	}

	const string SliderName = "AGFConsoleOpacitySlider";

	static void EnsureOpacitySlider(Button source, Transform parent, GUIWindowConsole window, float right, float rowTop, float rowHeight)
	{
		Transform existing = parent.Find(SliderName);
		if (existing != null)
		{
			existing.name = SliderName + "_old";
			Object.Destroy(existing.gameObject);
			existing = null;
		}

		GameObject go;
		if (existing != null)
		{
			go = existing.gameObject;
		}
		else
		{
			Sprite sprite = null;
			Image srcImg = source.GetComponent<Image>();
			if (srcImg != null)
			{
				sprite = srcImg.sprite;
			}

			go = new GameObject(SliderName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
			go.transform.SetParent(parent, false);
			Image track = go.GetComponent<Image>();
			track.sprite = sprite;
			track.color = new Color(0.38f, 0.38f, 0.38f, 1f);
			track.type = srcImg != null ? srcImg.type : Image.Type.Sliced;

			GameObject fillArea = new GameObject("Fill Area", typeof(RectTransform));
			fillArea.transform.SetParent(go.transform, false);
			RectTransform fillAreaRt = fillArea.transform as RectTransform;
			fillAreaRt.anchorMin = new Vector2(0f, 0.15f);
			fillAreaRt.anchorMax = new Vector2(1f, 0.85f);
			fillAreaRt.offsetMin = Vector2.zero;
			fillAreaRt.offsetMax = Vector2.zero;

			GameObject fillGo = new GameObject("Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
			fillGo.transform.SetParent(fillArea.transform, false);
			Image fill = fillGo.GetComponent<Image>();
			fill.sprite = sprite;
			fill.color = new Color(0.62f, 0.62f, 0.62f, 1f);
			fill.type = track.type;
			RectTransform fillRt = fillGo.transform as RectTransform;
			fillRt.anchorMin = Vector2.zero;
			fillRt.anchorMax = Vector2.one;
			fillRt.offsetMin = Vector2.zero;
			fillRt.offsetMax = Vector2.zero;

			GameObject handleGo = new GameObject("Handle", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
			handleGo.transform.SetParent(go.transform, false);
			Image handle = handleGo.GetComponent<Image>();
			handle.sprite = sprite;
			handle.color = new Color(0.82f, 0.82f, 0.82f, 1f);
			handle.type = track.type;
			RectTransform handleRt = handleGo.transform as RectTransform;
			handleRt.anchorMin = new Vector2(0f, 0.5f);
			handleRt.anchorMax = new Vector2(0f, 0.5f);
			handleRt.pivot = new Vector2(0.5f, 0.5f);
			handleRt.sizeDelta = new Vector2(5f, 10f);

			Slider slider = go.AddComponent<Slider>();
			slider.minValue = 0.15f;
			slider.maxValue = 1f;
			slider.wholeNumbers = false;
			slider.fillRect = fillRt;
			slider.handleRect = handleRt;
			slider.targetGraphic = handle;
			slider.direction = Slider.Direction.LeftToRight;
			slider.navigation = Navigation.defaultNavigation;
			Navigation none = new Navigation();
			none.mode = Navigation.Mode.None;
			slider.navigation = none;
			slider.onValueChanged.AddListener(delegate(float v)
			{
				ConsolePlusConfig.Opacity = Mathf.Clamp(v, 0.15f, 1f);
				ConsolePlusConfig.ApplyLive(window);
				ConsolePlusConfig.Save();
			});
		}

		Slider live = go.GetComponent<Slider>();
		if (live != null)
		{
			live.SetValueWithoutNotify(ConsolePlusConfig.Opacity);
		}

		float top = rowTop + (rowHeight - SliderHeight) * 0.5f;
		PinTopRight(go.transform as RectTransform, SliderWidth, SliderHeight, right, top);
		MakeOpaque(go);
		ConsolePlusConfig.ApplyLive(window);
	}

	static void EnsureDivider(Transform parent, Button source, string name, float right)
	{
		Transform existing = parent.Find(name);
		GameObject go;
		if (existing != null)
		{
			go = existing.gameObject;
		}
		else
		{
			go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
			go.transform.SetParent(parent, false);
		}

		Image img = go.GetComponent<Image>();
		img.color = new Color(0.55f, 0.55f, 0.55f, 1f);
		img.raycastTarget = false;
		Sprite sprite = source != null && source.GetComponent<Image>() != null ? source.GetComponent<Image>().sprite : null;
		if (sprite != null)
		{
			img.sprite = sprite;
			img.type = Image.Type.Sliced;
		}

		PinTopRight(go.transform as RectTransform, DividerWidth, CloseHeight, right, CloseTop);
	}

	static Button EnsureChrome(Button source, Transform parent, string name, float width, float right, float top, float height, string label, UnityEngine.Events.UnityAction click)
	{
		Transform existing = parent.Find(name);
		RectTransform rt;
		Button button;
		GameObject go;
		if (existing != null)
		{
			go = existing.gameObject;
			rt = existing as RectTransform;
			button = existing.GetComponent<Button>();
		}
		else
		{
			go = Object.Instantiate(source.gameObject, parent);
			go.name = name;
			rt = go.transform as RectTransform;
			button = go.GetComponent<Button>();
			if (button != null)
			{
				button.onClick.RemoveAllListeners();
				if (click != null)
				{
					button.onClick.AddListener(click);
				}
				else
				{
					Object.Destroy(button);
					button = null;
				}
			}
		}

		PinTopRight(rt, width, height, right, top);
		TintButton(go, click == null);
		if (click == null && button != null)
		{
			Object.Destroy(button);
			button = null;
		}
		Text text = go.GetComponentInChildren<Text>(true);
		if (text != null)
		{
			text.text = label;
		}

		return button;
	}

	static void TintButton(GameObject go, bool labelOnly)
	{
		Image img = go != null ? go.GetComponent<Image>() : null;
		if (img == null)
		{
			return;
		}

		img.color = labelOnly ? new Color(0f, 0f, 0f, 0f) : ButtonFill;
	}

	static void MakeOpaque(GameObject go)
	{
		if (go == null)
		{
			return;
		}

		Image[] images = go.GetComponentsInChildren<Image>(true);
		for (int i = 0; i < images.Length; i++)
		{
			Color c = images[i].color;
			c.a = 1f;
			images[i].color = c;
		}
	}

	static void PinTopRight(RectTransform rt, float width, float height, float right, float top)
	{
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
