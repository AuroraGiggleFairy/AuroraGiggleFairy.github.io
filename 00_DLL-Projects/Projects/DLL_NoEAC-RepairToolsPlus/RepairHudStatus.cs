using HarmonyLib;

// Repair Tools Plus HUD status: shows the tool's mode and cap on the HUD.
namespace RepairToolsPlus
{
    public static class RepairHudStatus
    {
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

            ItemActionRepair repair = RepairAction(player);
            int reach = repair == null ? -1 : RepairTargetFinder.GetToolMaxDeepBlocks(player, repair);
            bool pressed = reach > 0 && RepairTargetFinder.IsUnderPressure(player);
            string heldName = player.inventory?.holdingItem == null ? "" : player.inventory.holdingItem.Name;
            string signature = heldName + "|" + reach + "|" + pressed + "|" + (int)RepairToolsSettings.CurrentCap + "|" + (RepairToolsSettings.IsDamageVisionActive ? "D" : "N");
            if (signature == lastSignature)
            {
                return;
            }

            lastSignature = signature;
            RefreshChild(window, "repairDepthAGF");
            RefreshChild(window, "repairCapAGF");
            RefreshChild(window, "repairDepthHud");
            RefreshChild(window, "repairCapHud");
            RefreshChild(window, "repairDepthVanilla");
            RefreshChild(window, "repairCapVanilla");
            RefreshChild(window, "repairViewAGF");
            RefreshChild(window, "repairViewHud");
            RefreshChild(window, "repairViewVanilla");
        }

        static void RefreshChild(XUiController window, string id)
        {
            window.GetChildById(id)?.RefreshBindingsSelfAndChildren();
        }

        public static bool Try(EntityPlayerLocal player, string bindingName, out string value)
        {
            value = null;
            bool depthText = string.Equals(bindingName, "repairDepthText", System.StringComparison.OrdinalIgnoreCase);
            bool depthIcon = string.Equals(bindingName, "repairDepthIcon", System.StringComparison.OrdinalIgnoreCase);
            bool depthColor = string.Equals(bindingName, "repairDepthColor", System.StringComparison.OrdinalIgnoreCase);
            bool depthVisible = string.Equals(bindingName, "repairDepthVisible", System.StringComparison.OrdinalIgnoreCase);
            bool capText = string.Equals(bindingName, "repairCapText", System.StringComparison.OrdinalIgnoreCase);
            bool capIcon = string.Equals(bindingName, "repairCapIcon", System.StringComparison.OrdinalIgnoreCase);
            bool capAtlas = string.Equals(bindingName, "repairCapAtlas", System.StringComparison.OrdinalIgnoreCase);
            bool capVisible = string.Equals(bindingName, "repairCapVisible", System.StringComparison.OrdinalIgnoreCase);
            bool viewText = string.Equals(bindingName, "repairViewText", System.StringComparison.OrdinalIgnoreCase);
            bool viewIcon = string.Equals(bindingName, "repairViewIcon", System.StringComparison.OrdinalIgnoreCase);
            bool viewVisible = string.Equals(bindingName, "repairViewVisible", System.StringComparison.OrdinalIgnoreCase);
            if (!depthText && !depthIcon && !depthColor && !depthVisible && !capText && !capIcon && !capAtlas && !capVisible && !viewText && !viewIcon && !viewVisible)
            {
                return false;
            }

            ItemActionRepair repair = RepairAction(player);
            bool held = repair != null;
            if (depthVisible || capVisible || viewVisible)
            {
                value = held ? "true" : "false";
                return true;
            }

            if (!held)
            {
                value = depthIcon ? "ui_game_symbol_paint_copy_block" : viewIcon ? "ui_game_symbol_search" : capIcon ? "ui_game_symbol_block_upgrade" : capAtlas ? "UIAtlas" : "255,255,255,255";
                return true;
            }

            if (depthText || depthIcon || depthColor)
            {
                int reach = RepairTargetFinder.GetToolMaxDeepBlocks(player, repair);
                bool pressed = reach > 0 && RepairTargetFinder.IsUnderPressure(player);
                if (depthIcon)
                {
                    value = pressed ? "ui_game_symbol_zombie" : "ui_game_symbol_paint_copy_block";
                }
                else if (depthColor)
                {
                    value = pressed ? "168,84,84" : "255,255,255,255";
                }
                else if (pressed || reach <= 0)
                {
                    value = Label("xuiRepairDepthSurfaceAGF", "Surface Block");
                }
                else if (reach == 1)
                {
                    value = Label("xuiRepairDepth2AGF", "2 Blocks");
                }
                else
                {
                    value = Label("xuiRepairDepth3AGF", "3 Blocks");
                }

                return true;
            }

            if (viewText)
            {
                value = ViewLabel();
            }
            else if (viewIcon)
            {
                value = "ui_game_symbol_search";
            }
            else if (capText)
            {
                value = CapLabel(RepairToolsSettings.CurrentCap);
            }
            else if (capAtlas)
            {
                value = "UIAtlas";
            }
            else
            {
                value = "ui_game_symbol_block_upgrade";
            }

            return true;
        }

        public static string ViewLabel()
        {
            if (RepairToolsSettings.IsDamageVisionActive)
            {
                return Label("xuiRepairViewDamageAGF", "Damage View");
            }

            return Label("xuiRepairViewNormalAGF", "Normal View");
        }

        public static string CapLabel(UpgradeCapTier cap)
        {
            switch (cap)
            {
                case UpgradeCapTier.Cobblestone:
                    return Label("xuiRepairCapCobbleAGF", "Up to Cobblestone");
                case UpgradeCapTier.Concrete:
                    return Label("xuiRepairCapConcreteAGF", "Up to Concrete");
                case UpgradeCapTier.Steel:
                    return Label("xuiRepairCapSteelAGF", "Up to Steel");
                default:
                    return Label("xuiRepairCapWoodAGF", "Up to Wood");
            }
        }

        static string Label(string key, string fallback)
        {
            string text = Localization.Get(key);
            if (string.IsNullOrEmpty(text) || text == key)
            {
                return fallback;
            }

            return text;
        }

        private static ItemActionRepair RepairAction(EntityPlayerLocal player)
        {
            ItemClass item = player == null || player.inventory == null ? null : player.inventory.holdingItem;
            if (item == null || item.Actions == null)
            {
                return null;
            }

            for (int i = 0; i < item.Actions.Length; i++)
            {
                ItemActionRepair repair = item.Actions[i] as ItemActionRepair;
                if (repair != null)
                {
                    return repair;
                }
            }

            return null;
        }
    }

    // Answers the repair HUD bindings on the HUD stat bar.
    [HarmonyPatch(typeof(XUiC_HUDStatBar), "GetBindingValueInternal")]
    public static class Patch_RepairHud_HUDStatBar
    {
        [HarmonyPrefix]
        public static bool Prefix(XUiC_HUDStatBar __instance, ref string _value, string _bindingName, ref bool __result)
        {
            EntityPlayerLocal player = __instance?.localPlayer ?? __instance?.xui?.playerUI?.entityPlayer;
            if (!RepairHudStatus.Try(player, _bindingName, out string hudValue))
            {
                return true;
            }

            _value = hudValue;
            __result = true;
            return false;
        }
    }

    // Answers the repair HUD bindings on other HUD windows.
    [HarmonyPatch(typeof(XUiController), "GetBindingValueInternal")]
    public static class Patch_RepairHud_Controller
    {
        [HarmonyPrefix]
        public static bool Prefix(XUiController __instance, ref string _value, string _bindingName, ref bool __result)
        {
            EntityPlayerLocal player = (__instance as XUiC_HUDStatBar)?.localPlayer ?? __instance?.xui?.playerUI?.entityPlayer;
            if (!RepairHudStatus.Try(player, _bindingName, out string hudValue))
            {
                return true;
            }

            _value = hudValue;
            __result = true;
            return false;
        }
    }
}
