using System;

public class XUiC_EnhancedScreamerAlerts : XUiController
{
    public static XUiC_EnhancedScreamerAlerts Instance { get; private set; }
    public override void Init()
    {
        base.Init();
        Instance = this;
        ScreamerAlertEnhancedState.Changed -= Refresh;
        ScreamerAlertEnhancedState.Changed += Refresh;
    }
    public override void Cleanup()
    {
        ScreamerAlertEnhancedState.Changed -= Refresh;
        if (Instance == this)
            Instance = null;
        base.Cleanup();
    }
    public override void Update(float dt)
    {
        base.Update(dt);
        SetVisible();
    }
    public override bool GetBindingValueInternal(ref string value, string name)
    {
        string scout = ScreamerAlertEnhancedState.ScoutText();
        string horde = ScreamerAlertEnhancedState.HordeText();
        if (name == "screameralert") { value = scout; return true; }
        if (name == "screamerhordealert") { value = horde; return true; }
        if (name == "screameralertOn") { value = (!string.IsNullOrEmpty(scout)).ToString().ToLowerInvariant(); return true; }
        if (name == "screamerhordealertOn") { value = (!string.IsNullOrEmpty(horde)).ToString().ToLowerInvariant(); return true; }
        if (name == "screameralertsvisible") { value = (!string.IsNullOrEmpty(scout) || !string.IsNullOrEmpty(horde)).ToString().ToLowerInvariant(); return true; }
        return base.GetBindingValueInternal(ref value, name);
    }
    private void Refresh()
    {
        try
        {
            if (!CanTouchHud())
                return;
            RefreshBindingsSelfAndChildren();
            SetVisible();
        }
        catch
        {
        }
    }
    private void SetVisible()
    {
        try
        {
            if (!CanTouchHud())
                return;
            ViewComponent.IsVisible = HasAlertText();
        }
        catch
        {
        }
    }
    private bool CanTouchHud()
    {
        try
        {
            if (ViewComponent == null || xui == null)
                return false;
            return xui.playerUI != null;
        }
        catch
        {
            return false;
        }
    }
    private static bool HasAlertText()
    {
        return !string.IsNullOrEmpty(ScreamerAlertEnhancedState.ScoutText())
            || !string.IsNullOrEmpty(ScreamerAlertEnhancedState.HordeText());
    }
}