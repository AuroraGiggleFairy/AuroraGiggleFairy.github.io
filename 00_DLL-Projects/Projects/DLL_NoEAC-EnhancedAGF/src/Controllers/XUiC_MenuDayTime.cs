using UnityEngine;

/// <summary>
/// Menu header plate: day number, time, and outdoor temperature.
/// </summary>
public class XUiC_MenuDayTime : XUiController
{

    public override void Update(float dt)
    {
        base.Update(dt);
        if (XUi.IsGameRunning())
        {
            RefreshBindings();
        }
    }

    public override bool GetBindingValueInternal(ref string value, string bindingName)
    {
        if (string.IsNullOrEmpty(bindingName))
        {
            return base.GetBindingValueInternal(ref value, bindingName);
        }

        switch (bindingName)
        {
            case "showtime":
                value = ShowTime().ToString();
                return true;
            case "menu_day_title":
                value = Localization.Get("xuiDay");
                return true;
            case "menu_time_title":
                value = Localization.Get("xuiTime");
                return true;
            case "menu_outdoor_title":
                value = Localization.Get("xuifOutdoor");
                return true;
            case "menu_day_value":
                value = DayValue();
                return true;
            case "menu_time_value":
                value = "[DECEA3]" + TimeValue() + "[-]";
                return true;
            case "menu_outdoor_value":
                value = OutdoorValue();
                return true;
            case "day":
                value = DayNumber();
                return true;
            case "daytitle":
                value = Localization.Get("xuiDay");
                return true;
            case "timetitle":
                value = Localization.Get("xuiTime");
                return true;
            case "time":
                value = TimeValue();
                return true;
            case "daycolor":
                value = DayColor();
                return true;
            default:
                return base.GetBindingValueInternal(ref value, bindingName);
        }
    }

    private static bool ShowTime()
    {
        EntityPlayerLocal player = Player();
        if (player == null)
        {
            return true;
        }

        return EffectManager.GetValue(PassiveEffects.NoTimeDisplay, null, 0f, player) == 0f
            && SandboxOptions.SandboxOptionManager.GetBool(SandboxOptions.SandboxOptions.ShowDayTime);
    }

    private static string DayValue()
    {
        if (!XUi.IsGameRunning() || GameManager.Instance == null || GameManager.Instance.World == null)
        {
            return "";
        }

        ulong worldTime = GameManager.Instance.World.worldTime;
        string text = GameUtils.WorldTimeToDays(worldTime).ToString();
        return BloodMoon(worldTime) ? "[FF0000]" + text + "[-]" : text;
    }

    private static string DayNumber()
    {
        if (!XUi.IsGameRunning() || GameManager.Instance == null || GameManager.Instance.World == null)
        {
            return "0";
        }

        return GameUtils.WorldTimeToDays(GameManager.Instance.World.worldTime).ToString();
    }

    private static string DayColor()
    {
        if (!XUi.IsGameRunning() || GameManager.Instance == null || GameManager.Instance.World == null)
        {
            return "FFFFFF";
        }

        return BloodMoon(GameManager.Instance.World.worldTime) ? "FF0000" : "FFFFFF";
    }

    private static string TimeValue()
    {
        if (!XUi.IsGameRunning() || GameManager.Instance == null || GameManager.Instance.World == null)
        {
            return "";
        }

        (int Days, int Hours, int Minutes) parts = GameUtils.WorldTimeToElements(GameManager.Instance.World.worldTime);
        return parts.Hours.ToString("00") + ":" + parts.Minutes.ToString("00");
    }

    private static string OutdoorValue()
    {
        EntityPlayerLocal player = Player();
        if (player == null || !World.TemperatureSurvival)
        {
            return "";
        }

        string temp = XUiM_Player.GetOutsideTemp(player);
        if (string.IsNullOrEmpty(temp) || temp.IndexOf('[') >= 0)
        {
            return temp ?? "";
        }

        float degrees = player.Buffs != null ? player.Buffs.GetCustomVar("_outsidetemp") : 0f;
        return "[" + TempColor(degrees) + "]" + temp + "[-]";
    }

    private static bool BloodMoon(ulong worldTime)
    {
        int warningHour = World.BloodMoonWarningHour;
        if (warningHour == -1)
        {
            return false;
        }

        (int Days, int Hours, int Minutes) parts = GameUtils.WorldTimeToElements(worldTime);
        return GameStats.GetInt(EnumGameStats.BloodMoonDay) == parts.Days && warningHour <= parts.Hours;
    }

    private static string TempColor(float temp)
    {
        if (temp <= 32f)
        {
            return "0099FF";
        }

        if (temp <= 50f)
        {
            return "00FFFF";
        }

        if (temp >= 100f)
        {
            return "FF0000";
        }

        if (temp >= 85f)
        {
            return "FF8000";
        }

        return "FFFFFF";
    }

    private static EntityPlayerLocal Player()
    {
        if (GameManager.Instance == null || GameManager.Instance.World == null)
        {
            return null;
        }

        return GameManager.Instance.World.GetPrimaryPlayer();
    }
}
