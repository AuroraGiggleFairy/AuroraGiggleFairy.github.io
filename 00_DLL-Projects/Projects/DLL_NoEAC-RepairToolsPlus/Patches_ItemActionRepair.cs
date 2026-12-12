using HarmonyLib;
using UnityEngine;

// Repair Tools Plus repair patches: highlights, radial options and overlay for repair tools.
namespace RepairToolsPlus
{
    // Updates the repair highlight while a repair tool is held.
    [HarmonyPatch(typeof(ItemActionRepair), nameof(ItemActionRepair.OnHoldingUpdate))]
    public static class Patch_ItemActionRepair_OnHoldingUpdate
    {
        public static void Postfix(ItemActionData _actionData)
        {
            if (_actionData?.invData?.holdingEntity is EntityPlayerLocal player)
            {
                RepairHighlightManager.Instance.OnHoldingUpdate(player, _actionData);
            }
        }
    }

    // Clears the repair highlight when the repair tool is put away.
    [HarmonyPatch(typeof(ItemActionRepair), nameof(ItemActionRepair.StopHolding))]
    public static class Patch_ItemActionRepair_StopHolding
    {
        public static void Postfix(ItemActionData _data)
        {
            if (_data?.invData?.holdingEntity is EntityPlayerLocal player)
            {
                RepairHighlightManager.Instance.OnStopHolding(player);
            }
        }
    }

    // Keeps the repair highlight and HUD in step each player update.
    [HarmonyPatch(typeof(EntityPlayerLocal), nameof(EntityPlayerLocal.OnUpdateLive))]
    public static class Patch_EntityPlayerLocal_OnUpdateLive
    {
        public static void Postfix(EntityPlayerLocal __instance)
        {
            if (__instance != null)
            {
                RepairHighlightManager.Instance.CheckPeriodicTimeout();
                RepairHudStatus.RefreshIfNeeded(__instance);
            }
        }
    }

    // Handles repair and upgrade hits so the tool follows the chosen upgrade cap.
    [HarmonyPatch(typeof(ItemActionRepair), nameof(ItemActionRepair.ExecuteAction))]
    public static class Patch_ItemActionRepair_ExecuteAction
    {
        public static void Prefix(ItemActionRepair __instance, ItemActionData _actionData, bool _bReleased, out HitInfoDetails? __state)
        {
            __state = null;
            if (_bReleased) return;

            if (_actionData?.invData?.holdingEntity is EntityPlayerLocal player && player.HitInfo != null && player.HitInfo.bHitValid)
            {
                Vector3i bestTarget = RepairTargetFinder.GetBestTarget(player, __instance, _actionData);
                if (bestTarget != Vector3i.zero && bestTarget != player.HitInfo.hit.blockPos)
                {
                    __state = player.HitInfo.hit.Clone();
                    player.HitInfo.hit.blockPos = bestTarget;
                    player.HitInfo.hit.voxelData = HitInfoDetails.VoxelData.GetFrom(player.world, bestTarget);
                }
            }
        }

        public static void Postfix(ItemActionRepair __instance, ItemActionData _actionData, bool _bReleased, HitInfoDetails? __state)
        {
            if (__state.HasValue && _actionData?.invData?.holdingEntity is EntityPlayerLocal player && player.HitInfo != null)
            {
                player.HitInfo.hit.CopyFrom(__state.Value);
            }
        }
    }

    // Radial Menu Hooks: Hold R on repair tools.
    // Stone axe / claw hammer use DynamicMelee (ItemAction.HasRadial).
    // Nailgun uses Launcher (ItemActionAttack.HasRadial override), so both must be patched.
    [HarmonyPatch(typeof(ItemAction), nameof(ItemAction.HasRadial))]
    public static class Patch_ItemAction_HasRadial
    {
        public static void Postfix(ref bool __result)
        {
            if (RepairToolsRadialManager.LocalPlayerHoldingRepairTool())
            {
                __result = true;
            }
        }
    }

    // Gives repair tools a radial menu, so the player can pick options.
    [HarmonyPatch(typeof(ItemActionAttack), nameof(ItemActionAttack.HasRadial))]
    public static class Patch_ItemActionAttack_HasRadial
    {
        public static void Postfix(ref bool __result)
        {
            if (RepairToolsRadialManager.LocalPlayerHoldingRepairTool())
            {
                __result = true;
            }
        }
    }

    // Builds the Repair Tools Plus radial menu instead of the vanilla one.
    [HarmonyPatch(typeof(ItemAction), nameof(ItemAction.SetupRadial))]
    public static class Patch_ItemAction_SetupRadial
    {
        public static bool Prefix(XUiC_Radial _xuiRadialWindow, EntityPlayerLocal _epl)
        {
            return !RepairToolsRadialManager.TrySetupCapRadial(_xuiRadialWindow, _epl);
        }
    }

    // Builds the Repair Tools Plus radial menu for attack-style repair tools too.
    [HarmonyPatch(typeof(ItemActionAttack), nameof(ItemActionAttack.SetupRadial))]
    public static class Patch_ItemActionAttack_SetupRadial
    {
        public static bool Prefix(XUiC_Radial _xuiRadialWindow, EntityPlayerLocal _epl)
        {
            return !RepairToolsRadialManager.TrySetupCapRadial(_xuiRadialWindow, _epl);
        }
    }

    // F while a repair tool is held: a tap toggles Damage View. Holding F opens the radial.
    [HarmonyPatch(typeof(XUiC_Radial), nameof(XUiC_Radial.SetActivatableItemData))]
    public static class Patch_XUiC_Radial_SetActivatableItemData
    {
        public static bool Prefix(XUiC_Radial __instance, EntityPlayerLocal _epl)
        {
            if (_epl != null && RepairToolsRadialManager.IsHoldingRepairTool(_epl))
            {
                RepairToolsRadialManager.SetupActivatableRadial(__instance, _epl);
                return false;
            }
            return true;
        }
    }

    // Cap Enforcement: Prevent upgrading past selected cap
    [HarmonyPatch(typeof(ItemActionRepair), "CanRemoveRequiredResource")]
    public static class Patch_ItemActionRepair_CanRemoveRequiredResource
    {
        public static bool Prefix(ItemInventoryData data, BlockValue blockValue, ref bool __result)
        {
            if (blockValue.Block != null && !RepairToolsSettings.CanUpgradeToCap(blockValue.Block))
            {
                __result = false;
                return false;
            }
            return true;
        }
    }

    // Shows the repair overlay for targets the mod can repair.
    [HarmonyPatch(typeof(ItemActionRepair), "isShowOverlay")]
    public static class Patch_ItemActionRepair_isShowOverlay
    {
        public static void Postfix(ItemActionRepair __instance, ItemActionData _actionData, ref bool __result)
        {
            if (!__result && _actionData?.invData?.world != null && RepairTargetFinder.HasDamagedCurrentTarget(_actionData.invData.world))
            {
                __result = true;
            }
        }
    }

    // Fills the repair overlay with the mod's target info.
    [HarmonyPatch(typeof(ItemActionRepair), "getOverlayData")]
    public static class Patch_ItemActionRepair_getOverlayData
    {
        public static void Postfix(ItemActionRepair __instance, ItemActionData _actionData, ref float _perc, ref string _text)
        {
            if (_actionData?.invData?.holdingEntity is EntityPlayerLocal player)
            {
                Vector3i target = RepairTargetFinder.CurrentTarget;
                if (target != Vector3i.zero && player.world != null)
                {
                    BlockValue targetBv = player.world.GetBlock(target);
                    if (!targetBv.isair && targetBv.damage > 0)
                    {
                        int maxDamage = targetBv.Block.GetShownMaxDamage();
                        if (maxDamage > 0)
                        {
                            _perc = ((float)maxDamage - (float)targetBv.damage) / (float)maxDamage;
                            _text = $"{Utils.FastMax(0, maxDamage - targetBv.damage)}/{maxDamage}";
                        }
                    }
                }
            }
        }
    }

    // Uses the right crosshair for the mod's repair target.
    [HarmonyPatch(typeof(ItemActionRepair), nameof(ItemActionRepair.GetCrosshairType))]
    public static class Patch_ItemActionRepair_GetCrosshairType
    {
        public static void Postfix(ItemActionRepair __instance, ItemActionData _actionData, ref ItemClass.EnumCrosshairType __result)
        {
            if (__result == ItemClass.EnumCrosshairType.Plus && _actionData?.invData?.world != null
                && RepairTargetFinder.HasDamagedCurrentTarget(_actionData.invData.world))
            {
                __result = ItemClass.EnumCrosshairType.Repair;
            }
        }
    }
}
