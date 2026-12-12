using HarmonyLib;
using System.Collections.Generic;
using UnityEngine;

public class InventoryZoomTestInit : IModApi
{
    public void InitMod(Mod _modInstance)
    {
        Log.Out("[InventoryZoomTest] Retired. Inventory zoom is in EnhancedAGF.");
    }
}

public static class InventoryZoom
{
    const string PrefKey = "AGF.InventoryZoomTest.Offset";
    const int MinCols = 2;
    const int MinCell = 32;

    public static readonly int[] Offsets = { -4, -2, 0, 2, 4, 6 };

    static int originCols = -1;
    static int originCell = -1;
    public static int Offset { get; private set; }
    public static bool HasStandard { get { return originCols > 0; } }
    public static int StandardCols { get { return originCols; } }
    public static int StandardCell { get { return originCell; } }

    public static void LoadSavedOffset()
    {
        int saved = PlayerPrefs.GetInt(PrefKey, 0);
        Offset = System.Array.IndexOf(Offsets, saved) >= 0 ? saved : 0;
    }

    public static string StandardText()
    {
        if (originCols <= 0)
        {
            return Localization.Get("xuiAGFInvZoomStandardPending");
        }

        return string.Format(Localization.Get("xuiAGFInvZoomStandard"), originCols, originCell);
    }

    public static string OffsetCaption(int offset)
    {
        if (offset == 0)
        {
            return "S";
        }

        return (offset > 0 ? "+" : "") + offset + "S";
    }

    public static bool IsOffsetAllowed(int offset)
    {
        if (System.Array.IndexOf(Offsets, offset) < 0)
        {
            return false;
        }

        if (originCols <= 0)
        {
            return true;
        }

        int cols = originCols + offset;
        if (cols < MinCols)
        {
            return false;
        }

        return CellFor(cols) >= MinCell;
    }

    public static void NoteOpened(XUi xui)
    {
        XUiC_Backpack backpack = xui != null ? xui.GetChildByType<XUiC_Backpack>() : null;
        XUiV_Grid grid = FindGrid(backpack);
        if (grid != null)
        {
            Capture(grid);
        }
    }

    public static void SetOffset(int offset, XUi xui)
    {
        if (System.Array.IndexOf(Offsets, offset) < 0)
        {
            return;
        }

        NoteOpened(xui);
        if (originCols > 0 && !IsOffsetAllowed(offset))
        {
            return;
        }

        Offset = offset;
        PlayerPrefs.SetInt(PrefKey, Offset);
        PlayerPrefs.Save();
        ApplyOpen(xui);
    }

    public static bool TryZoom(XUiV_ScrollView scroll, float delta)
    {
        if (scroll == null || Mathf.Abs(delta) < 0.01f)
        {
            return false;
        }

        XUiC_Backpack backpack = BackpackFromScroll(scroll);
        XUiV_Grid grid = FindGrid(backpack);
        if (grid == null)
        {
            return false;
        }

        Capture(grid);
        if (originCols <= 0)
        {
            return false;
        }

        int next = NextOffset(Offset, delta > 0f ? -1 : 1);
        if (next == Offset)
        {
            return true;
        }

        Offset = next;
        PlayerPrefs.SetInt(PrefKey, Offset);
        PlayerPrefs.Save();
        Apply(grid, scroll);
        return true;
    }

    public static void Reapply(XUiC_Backpack backpack)
    {
        XUiV_Grid grid = FindGrid(backpack);
        if (grid == null)
        {
            return;
        }

        Capture(grid);
        if (originCols <= 0)
        {
            return;
        }

        if (!IsOffsetAllowed(Offset))
        {
            Offset = 0;
        }

        if (Offset == 0 && sizedCell < 0 && grid.Columns == originCols && grid.CellWidth == originCell)
        {
            return;
        }

        Apply(grid, FindScroll(backpack, grid));
    }

    public static void KeepScale(XUiV_Grid grid)
    {
        if (!IsInventoryGrid(grid))
        {
            return;
        }

        Capture(grid);
        if (originCols <= 0 || (Offset == 0 && sizedCell < 0))
        {
            return;
        }

        ResetGridScale(grid);
        ResizeSlots(BackpackFromGrid(grid), grid, CurrentCell(), false);
    }

    static void Capture(XUiV_Grid grid)
    {
        if (originCols > 0 || grid == null || grid.Columns <= 0 || grid.CellWidth <= 0)
        {
            return;
        }

        originCols = grid.Columns;
        originCell = grid.CellWidth;
        if (!IsOffsetAllowed(Offset))
        {
            Offset = 0;
        }

        Log.Out("[InventoryZoomTest] Standard " + originCols + " columns, cell " + originCell + ".");
    }

    static void ApplyOpen(XUi xui)
    {
        if (xui == null || originCols <= 0)
        {
            return;
        }

        XUiC_Backpack backpack = xui.GetChildByType<XUiC_Backpack>();
        XUiV_Grid grid = FindGrid(backpack);
        if (grid == null)
        {
            return;
        }

        Apply(grid, FindScroll(backpack, grid));
    }

    static void Apply(XUiV_Grid grid, XUiV_ScrollView scroll)
    {
        if (grid == null || originCols <= 0)
        {
            return;
        }

        int cols = originCols + Offset;
        int cell = CurrentCell();

        grid.Columns = cols;
        grid.CellWidth = cell;
        grid.CellHeight = cell;
        grid.SetDirty();

        UIGrid uiGrid = grid.grid;
        if (uiGrid != null)
        {
            uiGrid.maxPerLine = cols;
            uiGrid.cellWidth = cell;
            uiGrid.cellHeight = cell;
            uiGrid.repositionNow = true;
        }

        ResetGridScale(grid);
        XUiC_Backpack backpack = BackpackFromGrid(grid);
        if (backpack != null)
        {
            ResizeSlots(backpack, grid, cell, true);
        }

        ScheduleScroll(scroll);

        Log.Out("[InventoryZoomTest] " + OffsetCaption(Offset) + " is " + cols + " columns, cell " + cell + ".");
    }

    static XUiV_ScrollView trackedScroll;
    static int refreshLeft;

    static void ScheduleScroll(XUiV_ScrollView scroll)
    {
        if (scroll == null)
        {
            return;
        }

        trackedScroll = scroll;
        refreshLeft = 3;
    }

    public static void TickScroll(XUiV_ScrollView scroll)
    {
        if (refreshLeft <= 0 || scroll == null || scroll != trackedScroll)
        {
            return;
        }

        refreshLeft--;
        if (refreshLeft <= 1)
        {
            SyncScrollbar(scroll);
        }
    }

    public static bool ContentFits(XUiV_ScrollView scroll)
    {
        if (scroll == null || scroll.scrollView == null || originCols <= 0)
        {
            return false;
        }

        if (BackpackFromScroll(scroll) == null || (Offset == 0 && sizedCell < 0))
        {
            return false;
        }

        return !scroll.scrollView.shouldMoveVertically;
    }

    static void SyncScrollbar(XUiV_ScrollView scroll)
    {
        UIScrollView view = scroll.scrollView;
        if (view == null)
        {
            return;
        }

        view.showScrollBars = UIScrollView.ShowCondition.Always;
        if (view.verticalScrollBar != null)
        {
            view.verticalScrollBar.alpha = 1f;
        }

        view.UpdateScrollbars(true);
        view.RestrictWithinBounds(true);
        view.UpdateScrollbars(true);
        scroll.UpdateScrollbarsRequired();
    }

    static int CurrentCell()
    {
        int cols = originCols + Offset;
        if (cols < 1)
        {
            cols = 1;
        }

        return CellFor(cols);
    }

    static int CellFor(int cols)
    {
        if (cols < 1 || originCols <= 0)
        {
            return 1;
        }

        return Mathf.Max(1, (originCols * originCell) / cols);
    }

    static int NextOffset(int current, int direction)
    {
        int index = System.Array.IndexOf(Offsets, current);
        if (index < 0)
        {
            index = System.Array.IndexOf(Offsets, 0);
        }

        int next = index;
        while (true)
        {
            int candidate = next + direction;
            if (candidate < 0 || candidate >= Offsets.Length)
            {
                return current;
            }

            next = candidate;
            if (IsOffsetAllowed(Offsets[next]))
            {
                return Offsets[next];
            }
        }
    }

    static bool IsInventoryGrid(XUiV_Grid grid)
    {
        if (grid == null)
        {
            return false;
        }

        if (grid.Controller is XUiC_Backpack)
        {
            return true;
        }

        return grid.ID == "inventory" && BackpackFromGrid(grid) != null;
    }

    static XUiC_Backpack BackpackFromScroll(XUiV_ScrollView scroll)
    {
        if (scroll == null)
        {
            return null;
        }

        XUiC_Backpack backpack = BackpackFrom(scroll.Controller);
        if (backpack != null)
        {
            return backpack;
        }

        return scroll.Controller != null ? scroll.Controller.GetChildByType<XUiC_Backpack>() : null;
    }

    static XUiC_Backpack BackpackFromGrid(XUiV_Grid grid)
    {
        return grid != null ? BackpackFrom(grid.Controller) : null;
    }

    static XUiC_Backpack BackpackFrom(XUiController node)
    {
        while (node != null)
        {
            if (node is XUiC_Backpack backpack)
            {
                return backpack;
            }

            node = node.Parent;
        }

        return null;
    }

    static XUiV_Grid FindGrid(XUiC_Backpack backpack)
    {
        if (backpack == null)
        {
            return null;
        }

        if (backpack.ViewComponent is XUiV_Grid own)
        {
            return own;
        }

        XUiV_Grid found = null;
        Visit(backpack, delegate (XUiController node)
        {
            if (found == null && node.ViewComponent is XUiV_Grid grid && grid.ID == "inventory")
            {
                found = grid;
            }
        });
        return found;
    }

    static XUiV_ScrollView FindScroll(XUiC_Backpack backpack, XUiV_Grid grid)
    {
        if (grid != null && grid.Controller != null && grid.Controller.Parent != null && grid.Controller.Parent.ViewComponent is XUiV_ScrollView gridScroll)
        {
            return gridScroll;
        }

        if (backpack != null && backpack.Parent != null && backpack.Parent.ViewComponent is XUiV_ScrollView parentScroll)
        {
            return parentScroll;
        }

        XUiV_ScrollView found = null;
        Visit(backpack, delegate (XUiController node)
        {
            if (found == null && node.ViewComponent is XUiV_ScrollView scroll)
            {
                found = scroll;
            }
        });
        return found;
    }

    const int TemplateCell = 73;
    static int sizedCell = -1;

    static void ResetGridScale(XUiV_Grid grid)
    {
        Transform root = grid.UiTransform;
        if (root == null)
        {
            return;
        }

        Vector3 one = new Vector3(1f, 1f, 1f);
        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child.localScale != one)
            {
                child.localScale = one;
            }
        }
    }

    static void ResizeSlots(XUiC_Backpack backpack, XUiV_Grid grid, int cell, bool force)
    {
        XUiC_ItemStack[] slots = null;
        if (grid != null && grid.Controller != null && !(grid.Controller is XUiC_Backpack))
        {
            slots = CollectSlots(grid.Controller);
        }

        if (slots == null || slots.Length == 0)
        {
            slots = backpack != null ? backpack.GetItemStackControllers() : null;
        }

        if (slots == null || slots.Length == 0)
        {
            return;
        }

        if (!force && sizedCell == cell && slots[0].ViewComponent != null && slots[0].ViewComponent.Size.x == cell)
        {
            return;
        }

        for (int i = 0; i < slots.Length; i++)
        {
            ResizeSlot(slots[i], cell);
        }

        sizedCell = cell;
    }

    static XUiC_ItemStack[] CollectSlots(XUiController root)
    {
        List<XUiC_ItemStack> slots = new List<XUiC_ItemStack>();
        Visit(root, delegate (XUiController node)
        {
            XUiC_ItemStack slot = node as XUiC_ItemStack;
            if (slot != null)
            {
                slots.Add(slot);
            }
        });
        return slots.ToArray();
    }

    static void ResizeSlot(XUiC_ItemStack slot, int cell)
    {
        if (slot == null)
        {
            return;
        }

        SetSize(slot.ViewComponent, cell, cell);
        int half = cell / 2;
        int barY = -(4 * cell / 5);
        int countY = -(3 * cell / 5);
        int barW = cell - 5;
        int font = Scaled(26, cell);
        int timerFont = Scaled(24, cell);
        int badge = Scaled(24, cell);

        Visit(slot, delegate (XUiController node)
        {
            XUiView view = node.ViewComponent;
            if (view == null || view == slot.ViewComponent)
            {
                return;
            }

            string id = view.ID;
            if (id == "backgroundMain")
            {
                SetSize(view, cell + 3, cell + 3);
            }
            else if (id == "background" || id == "backgroundTexture")
            {
                SetSize(view, cell - 2, cell - 2);
            }
            else if (id == "highlightOverlay" || id == "slotLockOverlayFill" || id == "slotLockOverlayBorder" || id == "iconSlotLockFill" || id == "iconSlotLockBorder")
            {
                SetSize(view, cell - 3, cell - 3);
            }
            else if (id == "itemIcon")
            {
                SetSize(view, cell - 11, cell - 11);
                SetPos(view, half, -half);
            }
            else if (id == "durabilityBackground" || id == "durability")
            {
                SetSize(view, barW, Scaled(10, cell));
                SetPos(view, 1, barY);
            }
            else if (id == "stackValue")
            {
                SetSize(view, barW, Scaled(28, cell));
                SetPos(view, -2, countY);
                SetFont(view, font);
            }
            else if (id == "timer")
            {
                SetSize(view, barW, Scaled(24, cell));
                SetPos(view, half, -half);
                SetFont(view, timerFont);
            }
            else if (id == "cancel")
            {
                SetSize(view, barW, barW);
            }
            else if (id == "assembleIcon")
            {
                SetSize(view, cell - 35, cell - 35);
            }
            else if (id == "rectSlotLock")
            {
                SetSize(view, cell - 2, cell - 2);
            }
            else if (id == "favoriteIcon" || id == "lockTypeIcon" || id == "itemtypeicon")
            {
                SetSize(view, badge, badge);
            }
        });
    }

    static int Scaled(int authored, int cell)
    {
        return Mathf.Max(1, Mathf.RoundToInt(authored * cell / (float)TemplateCell));
    }

    static void Visit(XUiController node, System.Action<XUiController> visit)
    {
        if (node == null)
        {
            return;
        }

        visit(node);
        if (node.Children == null)
        {
            return;
        }

        foreach (XUiController child in node.Children)
        {
            Visit(child, visit);
        }
    }

    static void SetSize(XUiView view, int width, int height)
    {
        if (view == null)
        {
            return;
        }

        view.Size = new Vector2i(Mathf.Max(1, width), Mathf.Max(1, height));
        view.SetDirty();
    }

    static void SetPos(XUiView view, int x, int y)
    {
        if (view == null)
        {
            return;
        }

        view.Position = new Vector2i(x, y);
        view.SetDirty();
    }

    static void SetFont(XUiView view, int size)
    {
        if (view == null || view.UiTransform == null)
        {
            return;
        }

        UILabel label = view.UiTransform.GetComponent<UILabel>();
        if (label != null && label.fontSize != size)
        {
            label.fontSize = size;
        }
    }

}

[HarmonyPatch(typeof(XUiV_ScrollView), "OnScrolled")]
public static class InventoryZoom_OnScrolled
{
    static bool Prefix(XUiV_ScrollView __instance, float _delta)
    {
        if (!Input.GetKey(KeyCode.LeftControl) && !Input.GetKey(KeyCode.RightControl))
        {
            return !InventoryZoom.ContentFits(__instance);
        }

        return !InventoryZoom.TryZoom(__instance, _delta);
    }
}

[HarmonyPatch(typeof(XUiC_Backpack), "OnOpen")]
public static class InventoryZoom_OnOpen
{
    static void Postfix(XUiC_Backpack __instance)
    {
        InventoryZoom.Reapply(__instance);
    }
}

[HarmonyPatch(typeof(XUiV_ScrollView), "Update")]
public static class InventoryZoom_ScrollUpdate
{
    static void Postfix(XUiV_ScrollView __instance)
    {
        InventoryZoom.TickScroll(__instance);
    }
}

[HarmonyPatch(typeof(XUiV_Grid), "Update")]
public static class InventoryZoom_GridUpdate
{
    static void Postfix(XUiV_Grid __instance)
    {
        InventoryZoom.KeepScale(__instance);
    }
}
