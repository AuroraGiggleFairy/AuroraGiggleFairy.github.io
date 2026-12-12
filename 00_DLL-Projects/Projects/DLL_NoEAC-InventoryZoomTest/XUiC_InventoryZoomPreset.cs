public class XUiC_InventoryZoomPreset : XUiController
{
    static readonly string[] ButtonIds = { "btnOffsetM4", "btnOffsetM2", "btnOffsetS", "btnOffsetP2", "btnOffsetP4", "btnOffsetP6" };
    static readonly string[] BindingNames = { "invzoom_m4_selected", "invzoom_m2_selected", "invzoom_s_selected", "invzoom_p2_selected", "invzoom_p4_selected", "invzoom_p6_selected" };

    bool buttonHandlersBound;
    readonly XUiC_SimpleButton[] buttons = new XUiC_SimpleButton[6];

    public override void Init()
    {
        base.Init();
        EnsureButtonHandlers();
    }

    public override void OnOpen()
    {
        base.OnOpen();
        EnsureButtonHandlers();
        InventoryZoom.NoteOpened(xui);
        Layout();
        RefreshBindingsSelfAndChildren();
        ApplySelectedState();
    }

    public override bool GetBindingValueInternal(ref string value, string bindingName)
    {
        if (bindingName == "invzoom_standard")
        {
            value = InventoryZoom.StandardText();
            return true;
        }

        for (int i = 0; i < BindingNames.Length; i++)
        {
            if (bindingName == BindingNames[i])
            {
                value = InventoryZoom.Offset == InventoryZoom.Offsets[i] ? "true" : "false";
                return true;
            }
        }

        return base.GetBindingValueInternal(ref value, bindingName);
    }

    void EnsureButtonHandlers()
    {
        if (buttonHandlersBound)
        {
            return;
        }

        int found = 0;
        for (int i = 0; i < ButtonIds.Length; i++)
        {
            int offset = InventoryZoom.Offsets[i];
            XUiC_SimpleButton button = GetChildById(ButtonIds[i]) as XUiC_SimpleButton;
            buttons[i] = button;
            if (button == null)
            {
                continue;
            }

            found++;
            button.OnPressed += delegate (XUiController _sender, int _mouseButton) { Choose(offset); };
        }

        if (found == 0)
        {
            return;
        }

        buttonHandlersBound = true;
        Layout();
        ApplySelectedState();
    }

    void Choose(int offset)
    {
        InventoryZoom.SetOffset(offset, xui);
        Layout();
        RefreshBindingsSelfAndChildren();
        ApplySelectedState();
    }

    void Layout()
    {
        int visible = 0;
        for (int i = 0; i < buttons.Length; i++)
        {
            if (buttons[i] != null && InventoryZoom.IsOffsetAllowed(InventoryZoom.Offsets[i]))
            {
                visible++;
            }
        }

        if (visible == 0)
        {
            return;
        }

        int gap = 8;
        int inset = 16;
        int width = (847 - (inset * 2) - (gap * (visible - 1))) / visible;
        int shown = 0;
        for (int i = 0; i < buttons.Length; i++)
        {
            XUiC_SimpleButton button = buttons[i];
            if (button == null || button.ViewComponent == null)
            {
                continue;
            }

            bool allowed = InventoryZoom.IsOffsetAllowed(InventoryZoom.Offsets[i]);
            button.ViewComponent.IsVisible = allowed;
            if (!allowed)
            {
                continue;
            }

            button.ViewComponent.Position = new Vector2i(inset + (shown * (width + gap)), -56);
            button.ViewComponent.Size = new Vector2i(width, 36);
            button.ViewComponent.SetDirty();
            shown++;
        }
    }

    void ApplySelectedState()
    {
        for (int i = 0; i < buttons.Length; i++)
        {
            SetSelected(buttons[i], InventoryZoom.Offset == InventoryZoom.Offsets[i]);
        }
    }

    static void SetSelected(XUiC_SimpleButton button, bool isSelected)
    {
        if (button != null && button.Button != null)
        {
            button.Button.Selected = isSelected;
        }
    }
}
