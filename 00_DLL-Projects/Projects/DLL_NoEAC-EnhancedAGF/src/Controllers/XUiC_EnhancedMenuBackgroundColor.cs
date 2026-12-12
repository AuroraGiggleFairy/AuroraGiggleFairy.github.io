public class XUiC_EnhancedMenuBackgroundColor : XUiController
{
    private static readonly string[] ButtonIds =
    {
        "btnMenuBgNone",
        "btnMenuBgRed",
        "btnMenuBgGreen",
        "btnMenuBgTeal",
        "btnMenuBgBlue",
        "btnMenuBgPurple",
        "btnMenuBgDark",
        "btnMenuBgPink",
        "btnMenuBgCopper",
        "btnMenuBgCyan"
    };

    private static readonly string[] SelectedBindings =
    {
        "menu_bg_none_selected",
        "menu_bg_red_selected",
        "menu_bg_green_selected",
        "menu_bg_teal_selected",
        "menu_bg_blue_selected",
        "menu_bg_purple_selected",
        "menu_bg_dark_selected",
        "menu_bg_pink_selected",
        "menu_bg_copper_selected",
        "menu_bg_cyan_selected"
    };

    private readonly XUiController[] buttons = new XUiController[MenuBackgroundColor.Count];
    private bool pendingRefresh;
    private bool buttonHandlersBound;
    private int cachedIndex = MenuBackgroundColor.DefaultIndex;

    public override void Init()
    {
        base.Init();
        LockOpacity(this);
        EnsureButtonHandlers();
        pendingRefresh = true;
    }

    public override void OnOpen()
    {
        base.OnOpen();
        LockOpacity(this);
        EnsureButtonHandlers();
        cachedIndex = MenuBackgroundColor.Current;
        pendingRefresh = true;
        MenuBackgroundColor.ApplyToLoadedUi();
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

        pendingRefresh = false;
        cachedIndex = MenuBackgroundColor.Current;
        RefreshBindingsSelfAndChildren();
    }

    public override bool GetBindingValueInternal(ref string value, string bindingName)
    {
        if (string.IsNullOrEmpty(bindingName))
        {
            return base.GetBindingValueInternal(ref value, bindingName);
        }

        for (int i = 0; i < SelectedBindings.Length; i++)
        {
            if (string.Equals(bindingName, SelectedBindings[i], System.StringComparison.OrdinalIgnoreCase))
            {
                value = cachedIndex == i ? "true" : "false";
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
            buttons[i] = GetChildById(ButtonIds[i]);
            if (buttons[i] == null)
            {
                continue;
            }

            buttons[i].OnPress -= OnColorPressed;
            buttons[i].OnPress += OnColorPressed;
            anyBound = true;
        }

        if (!anyBound)
        {
            return;
        }

        buttonHandlersBound = true;
    }

    private void OnColorPressed(XUiController sender, int mouseButton)
    {
        for (int i = 0; i < buttons.Length; i++)
        {
            XUiController node = sender;
            while (node != null)
            {
                if (node == buttons[i])
                {
                    MenuBackgroundColor.Set(i);
                    cachedIndex = i;
                    pendingRefresh = true;
                    return;
                }

                node = node.Parent;
            }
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
                buttons[i].OnPress -= OnColorPressed;
            }

            buttons[i] = null;
        }

        buttonHandlersBound = false;
    }

    private static void LockOpacity(XUiController node)
    {
        if (node == null)
        {
            return;
        }

        XUiV_ImageBased image = node.ViewComponent as XUiV_ImageBased;
        if (image != null)
        {
            image.GlobalOpacityModifier = 0f;
        }

        if (node.Children == null)
        {
            return;
        }

        for (int i = 0; i < node.Children.Count; i++)
        {
            LockOpacity(node.Children[i]);
        }
    }
}
