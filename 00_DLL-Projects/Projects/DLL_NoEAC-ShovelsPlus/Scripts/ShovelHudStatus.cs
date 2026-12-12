using HarmonyLib;
using UnityEngine;

namespace ShovelsPlus
{
    public static class ShovelHudStatus
    {
        // Matches EnhancedAGF HeldItemPickupOffset row pitch so the pickup list
        // clears one shovel status bar when EnhancedAGF does not count that bar.
        public const int ShovelRowPitch = 40;

        static string lastSignature;

        public static void RefreshIfNeeded(EntityPlayerLocal player)
        {
            if (player == null)
            {
                return;
            }

            XUiV_Window view = player.playerUI?.xui?.GetWindow("HUDRightStatBars");
            XUiController window = view?.Controller;
            if (window == null)
            {
                return;
            }

            ItemClass item = player.inventory == null ? null : player.inventory.holdingItem;
            ItemValue held = player.inventory == null ? null : player.inventory.holdingItemItemValue;
            bool leveler = AGFLevelerAction.IsLevelerTool(item);
            string signature = leveler
                ? item.Name + "|" + (int)AGFLevelerAction.GetMode(held)
                : "off";
            if (signature == lastSignature)
            {
                return;
            }

            lastSignature = signature;
            RefreshChild(window, "shovelStatusAGF");
            RefreshChild(window, "shovelStatusHud");
            RefreshChild(window, "shovelStatusVanilla");
            // Grid and CollectedItemList pos bindings live on this window, not the shovel rects.
            window.RefreshBindingsSelfAndChildren();
        }

        static void RefreshChild(XUiController window, string id)
        {
            window.GetChildById(id)?.RefreshBindingsSelfAndChildren();
        }

        public static bool EnhancedAgfLoaded()
        {
            return ModManager.GetMod("AGF-EnhancedAGF") != null;
        }

        public static bool Try(EntityPlayerLocal player, string bindingName, out string value)
        {
            value = null;
            bool text = string.Equals(bindingName, "shovelStatusText", System.StringComparison.OrdinalIgnoreCase);
            bool icon = string.Equals(bindingName, "shovelStatusIcon", System.StringComparison.OrdinalIgnoreCase);
            bool atlas = string.Equals(bindingName, "shovelStatusAtlas", System.StringComparison.OrdinalIgnoreCase);
            bool color = string.Equals(bindingName, "shovelStatusColor", System.StringComparison.OrdinalIgnoreCase);
            bool visible = string.Equals(bindingName, "shovelStatusVisible", System.StringComparison.OrdinalIgnoreCase);
            if (!text && !icon && !atlas && !color && !visible)
            {
                return false;
            }

            ItemClass item = player == null || player.inventory == null ? null : player.inventory.holdingItem;
            ItemValue held = player == null || player.inventory == null ? null : player.inventory.holdingItemItemValue;
            bool leveler = AGFLevelerAction.IsLevelerTool(item);
            if (visible)
            {
                value = leveler ? "true" : "false";
                return true;
            }

            if (!leveler)
            {
                value = icon ? "ui_game_symbol_tool" : atlas ? "UIAtlas" : color ? "255,255,255,255" : "";
                return true;
            }

            LevelerMode mode = AGFLevelerAction.GetMode(held);
            if (text)
            {
                value = AGFLevelerAction.GetModeLabel(mode);
                return true;
            }

            if (mode == LevelerMode.FlattenSmooth)
            {
                if (icon) value = "ui_game_symbol_shape_round";
                else if (atlas) value = "UIAtlas";
                else value = "255,255,255,255";
                return true;
            }

            if (mode == LevelerMode.Flushing)
            {
                if (icon) value = "ui_game_symbol_paint_copy_block";
                else if (atlas) value = "UIAtlas";
                else value = "255,255,255,255";
                return true;
            }

            if (mode == LevelerMode.Clearing)
            {
                if (icon) value = "ui_game_symbol_trash";
                else if (atlas) value = "UIAtlas";
                else value = "255,255,255,255";
                return true;
            }

            if (icon)
            {
                value = item == null ? "meleeToolShovelT1IronShovel" : item.GetIconName();
            }
            else if (atlas)
            {
                value = "ItemIconAtlas";
            }
            else
            {
                Color tint = item == null || held == null ? Color.white : item.GetIconTint(held);
                int red = Mathf.RoundToInt(Mathf.Clamp01(tint.r) * 255f);
                int green = Mathf.RoundToInt(Mathf.Clamp01(tint.g) * 255f);
                int blue = Mathf.RoundToInt(Mathf.Clamp01(tint.b) * 255f);
                value = red + "," + green + "," + blue + ",255";
            }

            return true;
        }
    }

    // Answers the shovel HUD bindings on the HUD stat bar.
    [HarmonyPatch(typeof(XUiC_HUDStatBar), "GetBindingValueInternal")]
    public static class Patch_ShovelHud_HUDStatBar
    {
        [HarmonyPrefix]
        public static bool Prefix(XUiC_HUDStatBar __instance, ref string _value, string _bindingName, ref bool __result)
        {
            EntityPlayerLocal player = __instance?.localPlayer ?? __instance?.xui?.playerUI?.entityPlayer;
            if (!ShovelHudStatus.Try(player, _bindingName, out string hudValue))
            {
                return true;
            }

            _value = hudValue;
            __result = true;
            return false;
        }
    }

    // Answers the shovel HUD bindings on other HUD windows.
    [HarmonyPatch(typeof(XUiController), "GetBindingValueInternal")]
    public static class Patch_ShovelHud_Controller
    {
        [HarmonyPrefix]
        public static bool Prefix(XUiController __instance, ref string _value, string _bindingName, ref bool __result)
        {
            EntityPlayerLocal player = (__instance as XUiC_HUDStatBar)?.localPlayer ?? __instance?.xui?.playerUI?.entityPlayer;
            if (!ShovelHudStatus.Try(player, _bindingName, out string hudValue))
            {
                return true;
            }

            _value = hudValue;
            __result = true;
            return false;
        }
    }

    // Refreshes the shovel HUD each player update when needed.
    [HarmonyPatch(typeof(EntityPlayerLocal), nameof(EntityPlayerLocal.OnUpdateLive))]
    public static class Patch_ShovelHud_Refresh
    {
        public static void Postfix(EntityPlayerLocal __instance)
        {
            ShovelHudStatus.RefreshIfNeeded(__instance);
        }
    }

    // When EnhancedAGF is loaded it sets the pickup-list offset and must not count shovel tools.
    // Add one status-row pitch for every leveler (three shovels and the auger).
    // When EnhancedAGF is not loaded, XML pos bindings move the list; do not add here.
    [HarmonyPatch(typeof(XUiC_CollectedItemList), nameof(XUiC_CollectedItemList.SetYOffset))]
    public static class Patch_ShovelHud_CollectedItemOffset
    {
        public static void Prefix(XUiC_CollectedItemList __instance, ref int _yOffset)
        {
            if (!ShovelHudStatus.EnhancedAgfLoaded())
            {
                return;
            }

            EntityPlayerLocal player = __instance?.xui?.playerUI?.entityPlayer;
            if (player == null)
            {
                return;
            }

            ItemClass item = player.inventory == null ? null : player.inventory.holdingItem;
            if (!AGFLevelerAction.IsLevelerTool(item))
            {
                return;
            }

            _yOffset += ShovelHudStatus.ShovelRowPitch;
        }
    }
}
