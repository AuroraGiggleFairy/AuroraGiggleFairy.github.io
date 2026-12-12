using UnityEngine;

/// <summary>
/// Puts the held paint on the circle the same way the toolbelt paints its slot.
/// </summary>
public static class PaintCircle
{
    private static XUiV_Texture rightView;
    private static XUiV_Texture fullView;
    private static int shownId = -1;
    private static bool warned;
    private static bool searched;
    private static bool clusterMissing;

    public static void Apply(EntityPlayerLocal player)
    {
        if (player == null)
        {
            return;
        }

        if (!EnsureViews(player))
        {
            if (!warned && !clusterMissing)
            {
                warned = true;
                Log.Warning("[EnhancedAGF] Paint swatch view was not found.");
            }

            return;
        }

        int textureId = CurrentTextureId(player);
        if (textureId <= 0)
        {
            shownId = -1;
            return;
        }

        if (textureId == shownId && Painted(rightView) && Painted(fullView))
        {
            return;
        }

        if (MeshDescription.meshes == null || MeshDescription.meshes.Length == 0)
        {
            return;
        }

        MeshDescription mesh = MeshDescription.meshes[0];
        if (mesh == null || mesh.textureAtlas == null || mesh.textureAtlas.uvMapping == null || textureId >= mesh.textureAtlas.uvMapping.Length)
        {
            return;
        }

        UVRectTiling tiling = mesh.textureAtlas.uvMapping[textureId];
        Paint(rightView, mesh, tiling);
        Paint(fullView, mesh, tiling);
        shownId = textureId;
    }

    private static void Paint(XUiV_Texture swatch, MeshDescription mesh, UVRectTiling tiling)
    {
        if (!IsLive(swatch))
        {
            return;
        }

        swatch.CreateMaterial();
        swatch.Texture = mesh.textureAtlas.diffuseTexture;
        if (mesh.bTextureArray)
        {
            swatch.Material.SetTexture("_BumpMap", mesh.textureAtlas.normalTexture);
            swatch.Material.SetFloat("_Index", tiling.index);
            swatch.Material.SetFloat("_Size", tiling.blockW);
        }
        else
        {
            swatch.UVRect = tiling.uv;
        }

        swatch.ForceTextureUpdate();
    }

    private static bool Painted(XUiV_Texture swatch)
    {
        if (!IsLive(swatch))
        {
            return true;
        }

        try
        {
            return swatch.Texture != null;
        }
        catch (MissingReferenceException)
        {
            return false;
        }
    }

    private static int CurrentTextureId(EntityPlayerLocal player)
    {
        ItemInventoryData held = player.inventory == null ? null : player.inventory.holdingItemData;
        if (held == null || held.actionData == null)
        {
            return 0;
        }

        ItemActionTextureBlock.ItemActionTextureBlockData data = null;
        ItemActionTextureBlock action = null;
        for (int i = 0; i < held.actionData.Count; i++)
        {
            ItemActionTextureBlock.ItemActionTextureBlockData paint = held.actionData[i] as ItemActionTextureBlock.ItemActionTextureBlockData;
            if (paint == null)
            {
                continue;
            }

            data = paint;
            ItemAction[] actions = held.item == null ? null : held.item.Actions;
            if (actions != null && i < actions.Length)
            {
                action = actions[i] as ItemActionTextureBlock;
            }
        }

        if (data == null)
        {
            return 0;
        }

        int paintId = data.idx;
        if (paintId == 0 && action != null)
        {
            paintId = action.DefaultTextureID;
        }

        BlockTextureData[] list = BlockTextureData.list;
        if (list == null || paintId < 0 || paintId >= list.Length || list[paintId] == null)
        {
            return 0;
        }

        return list[paintId].TextureID;
    }

    private static bool EnsureViews(EntityPlayerLocal player)
    {
        if (searched && IsLive(rightView) && (fullView == null || IsLive(fullView)))
        {
            return true;
        }

        // A HUD reload destroys the old views. The leftovers still look valid, so the new swatches never got the texture.
        rightView = null;
        fullView = null;
        shownId = -1;
        searched = false;
        XUiController group = player.playerUI?.xui?.FindWindowGroupByName("toolbelt");
        if (group == null)
        {
            // The toolbelt is not built yet. There is no cluster to look in, so stay quiet.
            clusterMissing = true;
            return false;
        }

        // The paint swatches live in the HUDPlus held item cluster. Without it (vanilla HUD, or a reload that skips HUDPlus) there is nothing to paint.
        clusterMissing = group.GetChildById("heldItemClusterAGF") == null;
        if (clusterMissing)
        {
            return false;
        }

        rightView = LiveOrNull(group.GetChildById("paintSwatch")?.ViewComponent as XUiV_Texture);
        fullView = LiveOrNull(group.GetChildById("paintSwatchFull")?.ViewComponent as XUiV_Texture);
        searched = true;
        return IsLive(rightView);
    }

    private static XUiV_Texture LiveOrNull(XUiV_Texture candidate)
    {
        return IsLive(candidate) ? candidate : null;
    }

    private static bool IsLive(XUiV_Texture candidate)
    {
        if (candidate == null)
        {
            return false;
        }

        try
        {
            return candidate.uiTransform != null;
        }
        catch (MissingReferenceException)
        {
            return false;
        }
    }
}
