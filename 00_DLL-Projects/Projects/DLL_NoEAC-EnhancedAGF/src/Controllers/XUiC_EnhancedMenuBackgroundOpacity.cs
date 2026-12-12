using System;

public class XUiC_EnhancedMenuBackgroundOpacity : XUiController
{
    private static readonly string[] ButtonIds =
    {
        "btnMenuOpacityDefault",
        "btnMenuOpacityMedium",
        "btnMenuOpacityHigh",
        "btnMenuOpacityFull"
    };

    private static readonly string[] SelectedBindings =
    {
        "menu_opacity_default_selected",
        "menu_opacity_medium_selected",
        "menu_opacity_high_selected",
        "menu_opacity_full_selected"
    };

    private readonly XUiC_SimpleButton[] buttons = new XUiC_SimpleButton[MenuBackgroundColor.OpacityCount];
    private bool pendingRefresh;
    private bool buttonHandlersBound;
    private int cachedStep;

    public override void Init()
    {
        base.Init();
        EnsureButtonHandlers();
        pendingRefresh = true;
    }

    public override void OnOpen()
    {
        base.OnOpen();
        EnsureButtonHandlers();
        cachedStep = MenuBackgroundColor.Opacity;
        pendingRefresh = true;
    }

    public override void OnClose()
    {
        base.OnClose();
        RemoveButtonHandlers();
    }

    public override void Update(float dt)
    {
        base.Update(dt);
        if (!pendingRefresh)
        {
            return;
        }

        EnsureButtonHandlers();
        if (!ButtonsReady())
        {
            return;
        }

        pendingRefresh = false;
        cachedStep = MenuBackgroundColor.Opacity;
        RefreshBindingsSelfAndChildren();
        ApplySelectedState();
    }

    public override bool GetBindingValueInternal(ref string value, string bindingName)
    {
        if (string.IsNullOrEmpty(bindingName))
        {
            return base.GetBindingValueInternal(ref value, bindingName);
        }

        for (int i = 0; i < SelectedBindings.Length; i++)
        {
            if (string.Equals(bindingName, SelectedBindings[i], StringComparison.OrdinalIgnoreCase))
            {
                value = cachedStep == i ? "true" : "false";
                return true;
            }
        }

        return base.GetBindingValueInternal(ref value, bindingName);
    }

    private void EnsureButtonHandlers()
    {
        if (buttonHandlersBound)
        {
            return;
        }

        bool anyBound = false;
        for (int i = 0; i < ButtonIds.Length; i++)
        {
            buttons[i] = GetChildById(ButtonIds[i]) as XUiC_SimpleButton;
            if (buttons[i] == null)
            {
                continue;
            }

            buttons[i].OnPressed -= OnOpacityPressed;
            buttons[i].OnPressed += OnOpacityPressed;
            anyBound = true;
        }

        if (!anyBound)
        {
            return;
        }

        buttonHandlersBound = true;
    }

    private void OnOpacityPressed(XUiController sender, int mouseButton)
    {
        for (int i = 0; i < buttons.Length; i++)
        {
            if (buttons[i] != sender)
            {
                continue;
            }

            MenuBackgroundColor.SetOpacity(i);
            cachedStep = i;
            pendingRefresh = true;
            ApplySelectedState();
            return;
        }
    }

    private void RemoveButtonHandlers()
    {
        if (!buttonHandlersBound)
        {
            return;
        }

        for (int i = 0; i < buttons.Length; i++)
        {
            if (buttons[i] != null)
            {
                buttons[i].OnPressed -= OnOpacityPressed;
            }

            buttons[i] = null;
        }

        buttonHandlersBound = false;
    }

    private bool ButtonsReady()
    {
        for (int i = 0; i < buttons.Length; i++)
        {
            if (buttons[i] == null || buttons[i].Button == null)
            {
                return false;
            }
        }

        return true;
    }

    private void ApplySelectedState()
    {
        for (int i = 0; i < buttons.Length; i++)
        {
            SetButtonSelected(buttons[i], cachedStep == i);
        }
    }

    private static void SetButtonSelected(XUiC_SimpleButton button, bool isSelected)
    {
        if (button?.Button != null)
        {
            button.Button.Selected = isSelected;
        }
    }
}
