using System;
using System.Collections.Generic;

/// <summary>
/// Previews on the Video options description side. A click selects that choice. Apply saves it.
/// </summary>
public class XUiC_VideoUiColorLegend : XUiController
{
    const string ButtonPrefix = "btnAgfPick_";
    const string BindingPrefix = "agf_on_";

    readonly List<XUiController> buttons = new List<XUiController>();
    readonly List<string> options = new List<string>();
    bool handlersBound;
    string shown;

    public override void Init()
    {
        base.Init();
        BindButtons();
    }

    public override void OnOpen()
    {
        base.OnOpen();
        BindButtons();
        shown = null;
    }

    public override void OnClose()
    {
        base.OnClose();
        UnbindButtons();
    }

    public override void Update(float dt)
    {
        base.Update(dt);
        string signature = Signature();
        if (string.Equals(signature, shown, StringComparison.Ordinal))
        {
            return;
        }

        shown = signature;
        RefreshBindingsSelfAndChildren();
    }

    public override bool GetBindingValueInternal(ref string value, string bindingName)
    {
        string option;
        string choice;
        if (Split(bindingName, BindingPrefix, out option, out choice))
        {
            value = string.Equals(VideoUiOptions.Selected(this, option), choice, StringComparison.Ordinal) ? "true" : "false";
            return true;
        }

        return base.GetBindingValueInternal(ref value, bindingName);
    }

    void BindButtons()
    {
        if (handlersBound)
        {
            return;
        }

        buttons.Clear();
        options.Clear();
        Walk(this);
        handlersBound = buttons.Count > 0;
    }

    void Walk(XUiController node)
    {
        if (node == null)
        {
            return;
        }

        string id = node.ViewComponent != null ? node.ViewComponent.ID : null;
        string option;
        string choice;
        if (Split(id, ButtonPrefix, out option, out choice))
        {
            node.OnPress -= OnPickPressed;
            node.OnPress += OnPickPressed;
            buttons.Add(node);
            if (!options.Contains(option))
            {
                options.Add(option);
            }
        }

        if (node.Children == null)
        {
            return;
        }

        for (int i = 0; i < node.Children.Count; i++)
        {
            Walk(node.Children[i]);
        }
    }

    void UnbindButtons()
    {
        if (!handlersBound)
        {
            return;
        }

        for (int i = 0; i < buttons.Count; i++)
        {
            if (buttons[i] != null)
            {
                buttons[i].OnPress -= OnPickPressed;
            }
        }

        buttons.Clear();
        options.Clear();
        handlersBound = false;
    }

    void OnPickPressed(XUiController sender, int mouseButton)
    {
        XUiController node = sender;
        while (node != null)
        {
            string id = node.ViewComponent != null ? node.ViewComponent.ID : null;
            string option;
            string choice;
            if (Split(id, ButtonPrefix, out option, out choice))
            {
                VideoUiOptions.Select(this, option, choice);
                shown = null;
                RefreshBindingsSelfAndChildren();
                return;
            }

            node = node.Parent;
        }
    }

    string Signature()
    {
        string signature = string.Empty;
        for (int i = 0; i < options.Count; i++)
        {
            if (i > 0)
            {
                signature += "|";
            }

            signature += VideoUiOptions.Selected(this, options[i]) ?? string.Empty;
        }

        return signature;
    }

    static bool Split(string text, string prefix, out string option, out string choice)
    {
        option = null;
        choice = null;
        if (string.IsNullOrEmpty(text) || !text.StartsWith(prefix, StringComparison.Ordinal))
        {
            return false;
        }

        string rest = text.Substring(prefix.Length);
        int split = rest.IndexOf('_');
        if (split <= 0 || split >= rest.Length - 1)
        {
            return false;
        }

        option = rest.Substring(0, split);
        choice = rest.Substring(split + 1);
        return true;
    }
}
