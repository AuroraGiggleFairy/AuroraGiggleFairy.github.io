using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

[HarmonyPatch(typeof(GUIWindowConsole), "OnOpen")]
public static class SendLogConsoleButtonPatch
{
    static void Postfix(GUIWindowConsole __instance)
    {
        SendLogConsoleButton.Ensure(__instance);
        SendLogNotePrompt.Hide();
    }
}

public static class SendLogConsoleButton
{
    const string ChildName = "AGFSendLogButton";

    public static void Ensure(GUIWindowConsole window)
    {
        if (window == null)
        {
            return;
        }

        GUIWindowConsoleComponents components = Traverse.Create(window).Field("components").GetValue<GUIWindowConsoleComponents>();
        if (components == null || components.openLogsButton == null)
        {
            return;
        }

        Button source = components.openLogsButton;
        Transform parent = source.transform.parent;
        if (parent == null)
        {
            return;
        }

        Transform existing = parent.Find(ChildName);
        if (existing != null)
        {
            return;
        }

        GameObject clone = Object.Instantiate(source.gameObject, parent);
        clone.name = ChildName;
        RectTransform sourceRt = source.transform as RectTransform;
        RectTransform cloneRt = clone.transform as RectTransform;
        if (sourceRt != null && cloneRt != null)
        {
            float gap = sourceRt.rect.height > 1f ? sourceRt.rect.height + 8f : 40f;
            cloneRt.anchoredPosition = sourceRt.anchoredPosition + new Vector2(0f, -gap);
        }

        Text label = clone.GetComponentInChildren<Text>(true);
        if (label != null)
        {
            label.text = Localization.Get("xuiAGFSendLogBtn");
        }

        Button button = clone.GetComponent<Button>();
        if (button != null)
        {
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(delegate
            {
                SendLogNotePrompt.Open(window);
            });
        }
    }
}

public static class SendLogNotePrompt
{
    const string PanelName = "AGFSendLogNotePanel";
    public const int MaxNote = 500;

    static GameObject panel;
    static InputField noteField;
    static InputField commandField;

    public static void Open(GUIWindowConsole window)
    {
        if (SendLogSender.IsSending)
        {
            string unused;
            SendLogSender.TryBeginSend(out unused);
            return;
        }

        if (window == null)
        {
            return;
        }

        GUIWindowConsoleComponents components = Traverse.Create(window).Field("components").GetValue<GUIWindowConsoleComponents>();
        if (components == null || components.openLogsButton == null)
        {
            return;
        }

        commandField = components.commandField;
        if (panel == null)
        {
            Build(components);
        }

        if (panel == null)
        {
            string unused;
            SendLogSender.TryBeginSend(out unused);
            return;
        }

        if (noteField != null)
        {
            noteField.text = "";
            noteField.characterLimit = MaxNote;
        }

        panel.SetActive(true);
        panel.transform.SetAsLastSibling();
        if (commandField != null)
        {
            commandField.interactable = false;
            commandField.DeactivateInputField();
        }

        if (noteField != null)
        {
            noteField.ActivateInputField();
        }
    }

    public static void Hide()
    {
        if (panel != null)
        {
            panel.SetActive(false);
        }

        if (commandField != null)
        {
            commandField.interactable = true;
        }
    }

    static void ConfirmSend()
    {
        string note = noteField != null ? noteField.text : "";
        Hide();
        string unused;
        SendLogSender.TryBeginSend(out unused, note);
    }

    static void Build(GUIWindowConsoleComponents components)
    {
        Button sourceBtn = components.openLogsButton;
        Transform canvas = sourceBtn.transform.root;
        if (canvas == null)
        {
            canvas = sourceBtn.transform.parent;
        }

        Transform existing = canvas.Find(PanelName);
        if (existing != null)
        {
            Object.Destroy(existing.gameObject);
        }

        panel = new GameObject(PanelName, typeof(RectTransform));
        panel.transform.SetParent(canvas, false);
        RectTransform panelRt = panel.transform as RectTransform;
        panelRt.anchorMin = new Vector2(0.5f, 0.5f);
        panelRt.anchorMax = new Vector2(0.5f, 0.5f);
        panelRt.pivot = new Vector2(0.5f, 0.5f);
        panelRt.sizeDelta = new Vector2(640f, 360f);
        panelRt.anchoredPosition = Vector2.zero;

        Image bg = panel.AddComponent<Image>();
        Image srcImg = sourceBtn.GetComponent<Image>();
        if (srcImg != null && srcImg.sprite != null)
        {
            bg.sprite = srcImg.sprite;
            bg.type = srcImg.type;
        }

        bg.color = new Color(0.08f, 0.08f, 0.08f, 0.96f);

        Text srcLabel = sourceBtn.GetComponentInChildren<Text>(true);
        AddLabel(panelRt, srcLabel, Localization.Get("xuiAGFSendLogNoteHint"), new Vector2(16f, -16f), new Vector2(608f, 36f));

        InputField sourceField = components.commandField;
        if (sourceField != null)
        {
            GameObject noteGo = Object.Instantiate(sourceField.gameObject, panelRt);
            noteGo.name = "AGFSendLogNote";
            RectTransform noteRt = noteGo.transform as RectTransform;
            noteRt.anchorMin = new Vector2(0f, 1f);
            noteRt.anchorMax = new Vector2(1f, 1f);
            noteRt.pivot = new Vector2(0.5f, 1f);
            noteRt.anchoredPosition = new Vector2(0f, -58f);
            noteRt.sizeDelta = new Vector2(-32f, 220f);
            foreach (RectTransform child in noteRt)
            {
                child.anchorMin = Vector2.zero;
                child.anchorMax = Vector2.one;
                child.offsetMin = new Vector2(10f, 8f);
                child.offsetMax = new Vector2(-10f, -8f);
            }

            noteField = noteGo.GetComponent<InputField>();
            if (noteField != null)
            {
                noteField.onSubmit.RemoveAllListeners();
                noteField.onEndEdit.RemoveAllListeners();
                noteField.characterLimit = MaxNote;
                noteField.lineType = InputField.LineType.MultiLineNewline;
                noteField.text = "";
                Text body = noteField.textComponent;
                if (body != null)
                {
                    body.horizontalOverflow = HorizontalWrapMode.Wrap;
                    body.verticalOverflow = VerticalWrapMode.Truncate;
                    body.alignment = TextAnchor.UpperLeft;
                }

                Text placeholder = noteField.placeholder as Text;
                if (placeholder != null)
                {
                    placeholder.text = Localization.Get("xuiAGFSendLogNotePlaceholder");
                    placeholder.horizontalOverflow = HorizontalWrapMode.Wrap;
                    placeholder.alignment = TextAnchor.UpperLeft;
                }
            }
        }

        float btnW = 180f;
        float btnH = 36f;
        RectTransform srcRt = sourceBtn.transform as RectTransform;
        if (srcRt != null)
        {
            if (srcRt.rect.width > 1f)
            {
                btnW = Mathf.Min(200f, srcRt.rect.width);
            }

            if (srcRt.rect.height > 1f)
            {
                btnH = srcRt.rect.height;
            }
        }

        AddPanelButton(sourceBtn, panelRt, "AGFSendLogConfirm", Localization.Get("xuiAGFSendLogBtn"), new Vector2(-98f, 16f), btnW, btnH, ConfirmSend);
        AddPanelButton(sourceBtn, panelRt, "AGFSendLogCancel", CancelCaption(), new Vector2(98f, 16f), btnW, btnH, Hide);
    }

    static string CancelCaption()
    {
        string text = Localization.Get("xuiCancel");
        if (string.IsNullOrEmpty(text) || text == "xuiCancel")
        {
            return "Cancel";
        }

        return text;
    }

    static void AddLabel(RectTransform parent, Text style, string text, Vector2 pos, Vector2 size)
    {
        if (style == null)
        {
            return;
        }

        GameObject go = Object.Instantiate(style.gameObject, parent);
        go.name = "AGFSendLogHint";
        RectTransform rt = go.transform as RectTransform;
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        Text label = go.GetComponent<Text>();
        if (label != null)
        {
            label.text = text;
        }
    }

    static void AddPanelButton(Button source, RectTransform parent, string name, string caption, Vector2 pos, float width, float height, UnityEngine.Events.UnityAction click)
    {
        GameObject go = Object.Instantiate(source.gameObject, parent);
        go.name = name;
        RectTransform rt = go.transform as RectTransform;
        rt.anchorMin = new Vector2(0.5f, 0f);
        rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.sizeDelta = new Vector2(width, height);
        rt.anchoredPosition = pos;
        Text label = go.GetComponentInChildren<Text>(true);
        if (label != null)
        {
            label.text = caption;
        }

        Button button = go.GetComponent<Button>();
        if (button != null)
        {
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(click);
        }
    }
}
