using StatControllers;
using UnityEngine;

/// <summary>
/// Which kill counts show beside the left stat bars. Each one is its own switch.
/// </summary>
public static class KillHud
{
    private const string PlayerKey = "AGF.EnhancedAGF.KillHudPlayer";
    private const string ZombieKey = "AGF.EnhancedAGF.KillHudZombie";
    private const string DeathKey = "AGF.EnhancedAGF.KillHudDeath";

    public static bool PlayerOn
    {
        get { return PlayerPrefs.GetInt(PlayerKey, 1) != 0; }
    }

    public static bool ZombieOn
    {
        get { return PlayerPrefs.GetInt(ZombieKey, 1) != 0; }
    }

    public static bool DeathOn
    {
        get { return PlayerPrefs.GetInt(DeathKey, 1) != 0; }
    }

    public static void TogglePlayer()
    {
        Set(PlayerKey, !PlayerOn);
    }

    public static void ToggleZombie()
    {
        Set(ZombieKey, !ZombieOn);
    }

    public static void ToggleDeath()
    {
        Set(DeathKey, !DeathOn);
    }

    public static void SetPlayer(bool on)
    {
        Set(PlayerKey, on);
    }

    public static void SetZombie(bool on)
    {
        Set(ZombieKey, on);
    }

    public static void SetDeath(bool on)
    {
        Set(DeathKey, on);
    }

    private static void Set(string key, bool on)
    {
        PlayerPrefs.SetInt(key, on ? 1 : 0);
        PlayerPrefs.Save();
    }
}

public class KillHudVisible : Binding
{
    private readonly int which;

    public KillHudVisible(int value, string name, int which) : base(value, name)
    {
        this.which = which;
    }

    public override string GetCurrentValue(EntityPlayer player)
    {
        bool on = which == 0 ? KillHud.PlayerOn : which == 1 ? KillHud.ZombieOn : KillHud.DeathOn;
        return on ? "true" : "false";
    }
}

public class BmKillCount : Binding
{
    public BmKillCount(int value, string name) : base(value, name)
    {
    }

    public override string GetCurrentValue(EntityPlayer player)
    {
        return BmKillHud.Count(player);
    }
}

public class BmKillRecord : Binding
{
    public BmKillRecord(int value, string name) : base(value, name)
    {
    }

    public override string GetCurrentValue(EntityPlayer player)
    {
        return BmKillHud.Record(player);
    }
}

public class BmKillOn : Binding
{
    public BmKillOn(int value, string name) : base(value, name)
    {
    }

    public override string GetCurrentValue(EntityPlayer player)
    {
        return BmKillHud.On(player) ? "true" : "false";
    }
}

public static class BmKillHud
{
    public const string OnCvar = ".agfBmOn";
    public const string CountCvar = ".agfBmKills";
    public const string RecordCvar = ".agfBmRecord";

    public static bool On(EntityPlayer player)
    {
        return player?.Buffs != null && player.Buffs.GetCustomVar(OnCvar) >= 1f;
    }

    public static string Count(EntityPlayer player)
    {
        if (player?.Buffs == null)
        {
            return "0";
        }

        return ((int)player.Buffs.GetCustomVar(CountCvar)).ToString();
    }

    public static string Record(EntityPlayer player)
    {
        if (player?.Buffs == null)
        {
            return "0";
        }

        return ((int)player.Buffs.GetCustomVar(RecordCvar)).ToString();
    }
}

public class XUiC_KillHudOptions : XUiController
{
    private XUiC_SimpleButton btnPlayer;
    private XUiC_SimpleButton btnZombie;
    private XUiC_SimpleButton btnDeath;
    private bool pendingRefresh;
    private bool buttonHandlersBound;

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
        if (btnPlayer == null || btnPlayer.Button == null || btnZombie == null || btnZombie.Button == null || btnDeath == null || btnDeath.Button == null)
        {
            return;
        }

        pendingRefresh = false;
        RefreshBindingsSelfAndChildren();
        ApplySelectedState();
    }

    public override bool GetBindingValueInternal(ref string value, string bindingName)
    {
        if (string.IsNullOrEmpty(bindingName))
        {
            return base.GetBindingValueInternal(ref value, bindingName);
        }

        switch (bindingName.ToLowerInvariant())
        {
            case "kill_player_selected":
                value = KillHud.PlayerOn ? "true" : "false";
                return true;
            case "kill_zombie_selected":
                value = KillHud.ZombieOn ? "true" : "false";
                return true;
            case "kill_death_selected":
                value = KillHud.DeathOn ? "true" : "false";
                return true;
            default:
                return base.GetBindingValueInternal(ref value, bindingName);
        }
    }

    private void EnsureButtonHandlers()
    {
        if (buttonHandlersBound)
        {
            return;
        }

        btnPlayer = GetChildById("btnKillPlayer") as XUiC_SimpleButton;
        btnZombie = GetChildById("btnKillZombie") as XUiC_SimpleButton;
        btnDeath = GetChildById("btnKillDeath") as XUiC_SimpleButton;
        bool any = false;
        if (btnPlayer != null)
        {
            btnPlayer.OnPressed -= OnPlayer;
            btnPlayer.OnPressed += OnPlayer;
            any = true;
        }

        if (btnZombie != null)
        {
            btnZombie.OnPressed -= OnZombie;
            btnZombie.OnPressed += OnZombie;
            any = true;
        }

        if (btnDeath != null)
        {
            btnDeath.OnPressed -= OnDeath;
            btnDeath.OnPressed += OnDeath;
            any = true;
        }

        if (any)
        {
            buttonHandlersBound = true;
        }
    }

    private void RemoveButtonHandlers()
    {
        if (!buttonHandlersBound)
        {
            return;
        }

        if (btnPlayer != null)
        {
            btnPlayer.OnPressed -= OnPlayer;
        }

        if (btnZombie != null)
        {
            btnZombie.OnPressed -= OnZombie;
        }

        if (btnDeath != null)
        {
            btnDeath.OnPressed -= OnDeath;
        }

        btnPlayer = null;
        btnZombie = null;
        btnDeath = null;
        buttonHandlersBound = false;
    }

    private void OnPlayer(XUiController sender, int mouseButton)
    {
        KillHud.TogglePlayer();
        pendingRefresh = true;
        ApplySelectedState();
    }

    private void OnZombie(XUiController sender, int mouseButton)
    {
        KillHud.ToggleZombie();
        pendingRefresh = true;
        ApplySelectedState();
    }

    private void OnDeath(XUiController sender, int mouseButton)
    {
        KillHud.ToggleDeath();
        pendingRefresh = true;
        ApplySelectedState();
    }

    private void ApplySelectedState()
    {
        SetButtonSelected(btnPlayer, KillHud.PlayerOn);
        SetButtonSelected(btnZombie, KillHud.ZombieOn);
        SetButtonSelected(btnDeath, KillHud.DeathOn);
    }

    private static void SetButtonSelected(XUiC_SimpleButton button, bool isSelected)
    {
        if (button != null && button.Button != null)
        {
            button.Button.Selected = isSelected;
        }
    }
}
