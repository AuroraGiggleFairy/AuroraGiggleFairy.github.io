using HarmonyLib;

// Shovels Plus tool modes: adds a radial menu to pick the leveler mode.
namespace ShovelsPlus
{
    // Gives leveler tools a radial menu.
    [HarmonyPatch(typeof(ItemAction), nameof(ItemAction.HasRadial))]
    public static class Patch_Leveler_ItemAction_HasRadial
    {
        public static void Postfix(ItemAction __instance, ref bool __result)
        {
            ItemClass item = __instance?.item ?? GameManager.Instance?.World?.GetPrimaryPlayer()?.inventory?.holdingItem;
            if (AGFLevelerAction.IsLevelerTool(item))
            {
                __result = true;
            }
        }
    }

    // Gives attack-style leveler tools a radial menu too.
    [HarmonyPatch(typeof(ItemActionAttack), nameof(ItemActionAttack.HasRadial))]
    public static class Patch_Leveler_Attack_HasRadial
    {
        public static void Postfix(ItemActionAttack __instance, ref bool __result)
        {
            ItemClass item = __instance?.item ?? GameManager.Instance?.World?.GetPrimaryPlayer()?.inventory?.holdingItem;
            if (AGFLevelerAction.IsLevelerTool(item))
            {
                __result = true;
            }
        }
    }

    // Builds the leveler mode radial menu instead of the vanilla one.
    [HarmonyPatch(typeof(ItemAction), nameof(ItemAction.SetupRadial))]
    public static class Patch_Leveler_ItemAction_SetupRadial
    {
        public static bool Prefix(ItemAction __instance, XUiC_Radial _xuiRadialWindow, EntityPlayerLocal _epl)
        {
            return !TrySetup(__instance?.item, _xuiRadialWindow, _epl);
        }

        public static bool TrySetup(ItemClass item, XUiC_Radial radial, EntityPlayerLocal player)
        {
            player = player ?? GameManager.Instance?.World?.GetPrimaryPlayer();
            if (radial == null || player == null) return false;
            if (!AGFLevelerAction.IsLevelerTool(item ?? player.inventory?.holdingItem)) return false;
            AGFLevelerAction.SetupModeRadial(radial, player);
            return true;
        }
    }

    // Builds the leveler radial menu for attack-style tools too.
    [HarmonyPatch(typeof(ItemActionAttack), nameof(ItemActionAttack.SetupRadial))]
    public static class Patch_Leveler_Attack_SetupRadial
    {
        public static bool Prefix(ItemActionAttack __instance, XUiC_Radial _xuiRadialWindow, EntityPlayerLocal _epl)
        {
            return !Patch_Leveler_ItemAction_SetupRadial.TrySetup(__instance?.item, _xuiRadialWindow, _epl);
        }
    }

    // Runs the leveler action instead of a normal melee hit when leveling.
    [HarmonyPatch(typeof(ItemActionDynamicMelee), nameof(ItemActionDynamicMelee.ExecuteAction))]
    public static class Patch_Leveler_MeleeExecute
    {
        public static bool Prefix(ItemActionData _actionData, bool _bReleased)
        {
            return !AGFLevelerAction.TryExecuteLeveler(_actionData, _bReleased);
        }
    }

    // Runs the leveler action for ranged-style tools when leveling.
    [HarmonyPatch(typeof(ItemActionRanged), nameof(ItemActionRanged.ExecuteAction))]
    public static class Patch_Leveler_RangedExecute
    {
        public static bool Prefix(ItemActionData _actionData, bool _bReleased)
        {
            return !AGFLevelerAction.TryExecuteLeveler(_actionData, _bReleased);
        }
    }

    // Right click on a leveler that repairs (Master Tool): in a leveling mode it runs the leveler's second action.
    // In Digging mode TryExecuteLeveler returns false, so the right click repairs as normal.
    [HarmonyPatch(typeof(ItemActionRepair), nameof(ItemActionRepair.ExecuteAction))]
    public static class Patch_Leveler_RepairExecute
    {
        [HarmonyPriority(Priority.First)]
        public static bool Prefix(ItemActionData _actionData, bool _bReleased)
        {
            return !AGFLevelerAction.TryExecuteLeveler(_actionData, _bReleased);
        }
    }

    // Master Tool only: the game sends right click to its repair action just once per click, so while right click is
    // held in a leveling mode this repeats the leveler's second action. Other leveler tools are not touched.
    [HarmonyPatch(typeof(ItemActionRepair), nameof(ItemActionRepair.OnHoldingUpdate))]
    public static class Patch_Leveler_RepairHoldRepeat
    {
        public static void Postfix(ItemActionData _actionData)
        {
            if (_actionData?.invData?.item == null || _actionData.indexInEntityOfAction != 1) return;
            if (!(_actionData.invData.holdingEntity is EntityPlayerLocal player)) return;
            if (!AGFLevelerAction.IsMasterTool(_actionData.invData.item)) return;
            if (!AGFLevelerAction.IsSculpting(_actionData.invData.itemValue)) return;

            GUIWindowManager windows = player.playerUI?.windowManager;
            if (windows == null || windows.IsModalWindowOpen() || windows.IsCursorWindowOpen()) return;

            PlayerActionsLocal input = player.playerInput;
            if (input == null || !input.Enabled || !input.Secondary.IsPressed) return;

            AGFLevelerAction.TryExecuteLeveler(_actionData, false);
        }
    }

    // Stops the normal hit raycast while leveling, so blocks are not damaged.
    [HarmonyPatch(typeof(ItemActionDynamic), nameof(ItemActionDynamic.Raycast))]
    public static class Patch_Leveler_DynamicRaycast
    {
        public static bool Prefix(ItemActionDynamic.ItemActionDynamicData _actionData, ref bool __result)
        {
            return !BlockHit(_actionData, ref __result);
        }

        public static bool BlockHit(ItemActionData actionData, ref bool result)
        {
            if (actionData?.invData?.item == null) return false;
            if (!AGFLevelerAction.IsLevelerTool(actionData.invData.item)) return false;
            if (!AGFLevelerAction.IsSculpting(actionData.invData.itemValue)) return false;
            result = false;
            return true;
        }
    }

    // Stops the normal graze hit while leveling.
    [HarmonyPatch(typeof(ItemActionDynamic), nameof(ItemActionDynamic.GrazeCast))]
    public static class Patch_Leveler_DynamicGraze
    {
        public static bool Prefix(ItemActionDynamic.ItemActionDynamicData _actionData, ref bool __result)
        {
            return !Patch_Leveler_DynamicRaycast.BlockHit(_actionData, ref __result);
        }
    }

    // Stops the melee hit raycast while leveling.
    [HarmonyPatch(typeof(ItemActionDynamicMelee), nameof(ItemActionDynamicMelee.Raycast))]
    public static class Patch_Leveler_MeleeRaycast
    {
        public static bool Prefix(ItemActionDynamic.ItemActionDynamicData _actionData, ref bool __result)
        {
            return !Patch_Leveler_DynamicRaycast.BlockHit(_actionData, ref __result);
        }
    }

    // Stops the melee graze hit while leveling.
    [HarmonyPatch(typeof(ItemActionDynamicMelee), nameof(ItemActionDynamicMelee.GrazeCast))]
    public static class Patch_Leveler_MeleeGraze
    {
        public static bool Prefix(ItemActionDynamic.ItemActionDynamicData _actionData, ref bool __result)
        {
            return !Patch_Leveler_DynamicRaycast.BlockHit(_actionData, ref __result);
        }
    }
}
