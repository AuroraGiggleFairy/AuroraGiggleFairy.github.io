using HarmonyLib;
using System;
using System.Reflection;
using UnityEngine;

/// <summary>
/// Client choice for the HUDPlus column cards. Green is the default. Zero is no card.
/// </summary>
public static class MenuBackgroundColor
{
    public const string PrefKey = "AGF.EnhancedAGF.MenuBackgroundColor";
    public const string OpacityPrefKey = "AGF.EnhancedAGF.MenuBackgroundOpacity";
    public const int None = 0;
    public const int Count = 10;
    public const int DefaultIndex = 2;
    public const int OpacityCount = 4;

    private static readonly Color EdgeBlack = new Color(0f, 0f, 0f, 1f);

    private static readonly Color32[] Palette =
    {
        new Color32(0, 0, 0, 0),
        new Color32(97, 63, 63, 255),
        new Color32(62, 76, 50, 255),
        new Color32(50, 77, 71, 255),
        new Color32(60, 72, 91, 255),
        new Color32(82, 64, 98, 255),
        new Color32(36, 36, 36, 255),
        new Color32(98, 60, 80, 255),
        new Color32(94, 66, 50, 255),
        new Color32(50, 76, 84, 255)
    };

    public static int Current
    {
        get
        {
            int saved = PlayerPrefs.GetInt(PrefKey, DefaultIndex);
            if (saved < 0 || saved >= Count)
            {
                return DefaultIndex;
            }

            return saved;
        }
    }

    public static int Opacity
    {
        get
        {
            int saved = PlayerPrefs.GetInt(OpacityPrefKey, 0);
            if (saved < 0 || saved >= OpacityCount)
            {
                return 0;
            }

            return saved;
        }
    }

    public static void SetOpacity(int index)
    {
        if (index < 0 || index >= OpacityCount)
        {
            return;
        }

        PlayerPrefs.SetInt(OpacityPrefKey, index);
        PlayerPrefs.Save();
        ApplyToLoadedUi();
    }

    public static void Set(int index)
    {
        if (index < 0 || index >= Count)
        {
            return;
        }

        PlayerPrefs.SetInt(PrefKey, index);
        PlayerPrefs.Save();
        ApplyToLoadedUi();
    }

    public static void Install(Harmony harmony)
    {
        try
        {
            MethodInfo method = typeof(XUiController).GetMethod(
                "OnOpen",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                null,
                Type.EmptyTypes,
                null);
            if (method == null)
            {
                Logging.Error("Menu background color could not hook window open.");
                return;
            }

            harmony.Patch(method, postfix: new HarmonyMethod(typeof(MenuBackgroundColor), nameof(OnWindowOpen)));
        }
        catch (Exception ex)
        {
            Logging.Error("Menu background color hook failed: " + ex.Message);
        }
    }

    public static void OnWindowOpen(XUiController __instance)
    {
        PaintIfCard(__instance);
    }

    public static void ApplyToLoadedUi()
    {
        EntityPlayerLocal player = GameManager.Instance != null && GameManager.Instance.World != null
            ? GameManager.Instance.World.GetPrimaryPlayer()
            : null;
        XUi xui = player != null && player.playerUI != null ? player.playerUI.xui : null;
        if (xui == null || xui.WindowGroups == null)
        {
            return;
        }

        bool show = Current != None;
        Color color = show ? (Color)Palette[Current] : Color.clear;
        for (int i = 0; i < xui.WindowGroups.Count; i++)
        {
            XUiWindowGroup group = xui.WindowGroups[i];
            if (group == null)
            {
                continue;
            }

            PaintTree(group.Controller, show, color);
        }
    }

    private static void PaintIfCard(XUiController controller)
    {
        XUiV_Sprite sprite = controller != null ? controller.ViewComponent as XUiV_Sprite : null;
        if (sprite == null)
        {
            return;
        }

        bool colorCard = IsColorCard(sprite.ID);
        bool edge = IsEdge(sprite.ID);
        if (!colorCard && !edge)
        {
            return;
        }

        bool show = Current != None;
        if (edge)
        {
            PaintPlate(sprite, show, EdgeBlack, GameOpacity(controller));
            return;
        }

        if (!show)
        {
            if (sprite.IsVisible)
            {
                sprite.IsVisible = false;
            }

            return;
        }

        PaintPlate(sprite, true, Palette[Current], GameOpacity(controller));
    }

    private static void PaintTree(XUiController node, bool show, Color color)
    {
        if (node == null)
        {
            return;
        }

        XUiV_Sprite sprite = node.ViewComponent as XUiV_Sprite;
        if (sprite != null)
        {
            bool colorCard = IsColorCard(sprite.ID);
            bool edge = IsEdge(sprite.ID);
            if (edge)
            {
                PaintPlate(sprite, show, EdgeBlack, GameOpacity(node));
            }
            else if (colorCard)
            {
                if (!show)
                {
                    if (sprite.IsVisible)
                    {
                        sprite.IsVisible = false;
                    }
                }
                else
                {
                    PaintPlate(sprite, true, color, GameOpacity(node));
                }
            }
        }

        if (node.Children == null)
        {
            return;
        }

        for (int i = 0; i < node.Children.Count; i++)
        {
            PaintTree(node.Children[i], show, color);
        }
    }

    private static float GameOpacity(XUiController node)
    {
        XUi xui = node != null ? node.xui : null;
        if (xui == null)
        {
            return 1f;
        }

        return Mathf.Clamp01(xui.BackgroundGlobalOpacity);
    }

    private static void PaintPlate(XUiV_Sprite sprite, bool show, Color rgb, float gameOpacity)
    {
        if (sprite.IsVisible != show)
        {
            sprite.IsVisible = show;
        }

        if (!show)
        {
            return;
        }

        Color color = rgb;
        float modifier = 1f;
        int step = Opacity;
        if (step >= OpacityCount - 1)
        {
            color.a = 1f;
            modifier = 0f;
        }
        else if (step > 0)
        {
            float t = step / (float)(OpacityCount - 1);
            color.a = Mathf.Lerp(gameOpacity, 1f, t);
            modifier = 0f;
        }

        bool dirty = false;
        if (sprite.Color != color)
        {
            sprite.Color = color;
            dirty = true;
        }

        if (sprite.GlobalOpacityModifier != modifier)
        {
            sprite.GlobalOpacityModifier = modifier;
            dirty = true;
        }

        if (dirty)
        {
            sprite.SetDirty();
        }
    }

    private static bool IsColorCard(string id)
    {
        return string.Equals(id, "columnCard", StringComparison.Ordinal)
            || string.Equals(id, "columnCardAuto", StringComparison.Ordinal);
    }

    private static bool IsEdge(string id)
    {
        return string.Equals(id, "columnCardEdge", StringComparison.Ordinal);
    }
}
