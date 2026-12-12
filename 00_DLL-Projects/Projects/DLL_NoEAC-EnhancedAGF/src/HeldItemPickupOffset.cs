using HarmonyLib;
using UnityEngine;

/// <summary>
/// Pickups, XP, and skill notices share one list. The list sits just above
/// the cluster, plus the item-status rows that are showing.
/// </summary>
[HarmonyPatch(typeof(XUiC_HUDStatBar), "setupActiveItemEntry")]
public static class HeldItemPickupOffset
{
    // Cluster top is y=87. Each status row above it is 36 tall with a 4 gap, so 40 per row.
    // The list bottom sits 6 above the top of whichever bar is showing.
    private const int ClusterTop = 87;
    private const int RowPitch = 40;
    private const int Gap = 6;

    private static int appliedFrame = -1;
    private static int appliedPlayer = -1;

    private static void Postfix(XUiC_HUDStatBar __instance)
    {
        Apply(__instance?.xui?.playerUI?.entityPlayer);
    }

    public static void Apply(EntityPlayer player)
    {
        EntityPlayerLocal local = player as EntityPlayerLocal;
        if (local == null)
        {
            return;
        }

        int frame = Time.frameCount;
        if (frame == appliedFrame && local.entityId == appliedPlayer)
        {
            return;
        }

        appliedFrame = frame;
        appliedPlayer = local.entityId;

        LocalPlayerUI ui = LocalPlayerUI.GetUIForPlayer(local);
        XUiC_CollectedItemList list = ui?.xui?.CollectedItemList;
        if (list == null)
        {
            return;
        }

        int rows = 0;
        int ammoRows = 0;
        if (player.AttachedToEntity is EntityVehicle)
        {
            // The mounted word is one box. Manual, Cruise, and flight modes share it.
            if (ModManager.GetMod("AGF-AutoRun") != null)
            {
                rows = 1;
            }
        }
        else if (HeldItemClusterUtil.IsVisible(player))
        {
            rows = HeldItemClusterUtil.StatusCount(player);
            int ammoCount = HeldItemClusterUtil.AmmoTypeCount(player);
            if (ammoCount > 0)
            {
                ammoRows = (ammoCount + 2) / 3;
                if (ammoRows > 3)
                {
                    ammoRows = 3;
                }
            }
        }
        else
        {
            list.SetYOffset(0);
            return;
        }

        list.SetYOffset(ClusterTop + Gap + ammoRows * 54 + rows * RowPitch);
    }
}

[HarmonyPatch(typeof(XUiC_HUDStatBar), "Update")]
public static class HeldItemPickupOffsetTick
{
    private static int frame = -1;

    private static void Postfix(XUiC_HUDStatBar __instance)
    {
        int now = Time.frameCount;
        if (now == frame)
        {
            return;
        }

        frame = now;
        EntityPlayerLocal local = __instance?.xui?.playerUI?.entityPlayer;
        HeldItemPickupOffset.Apply(local);
        PaintCircle.Apply(local);
    }
}
