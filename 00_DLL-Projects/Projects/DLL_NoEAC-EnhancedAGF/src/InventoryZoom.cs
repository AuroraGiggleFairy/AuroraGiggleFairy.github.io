using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

// Bag view for the HUDPlus inventory, with the cog wheel menu.
// HUDPlus holds the layout: the cog button and the menu (hidden until this DLL shows them).
// Enhanced AGF holds the four views, the layout math, and the saved choice.
public static class InventoryZoom
{
    // Saved setting. No Scroll layouts and scrolling layouts each keep their own.
    // New keys for the View / Width menu, so the old 4-setting numbers are never read as the new ones.
    const string ViewPref = "AGF.EnhancedAGF.BagView";
    const string WidthPref = "AGF.EnhancedAGF.BagWidth";
    const string NoScrollSuffix = ".NoScroll";
    const int MaxCell = 64;          // biggest slot, the normal HUDPlus slot
    const int FitCell = 50;          // smallest Fit slot (the HUDPlus No Scroll design)
    const int MinContent = 406;      // HUDPlus bag column width, the action row needs it
    const int ScrollCols = 8;        // Scroll + Default: 8 columns of 64px (window 979 with HUDPlus)
    const int ScrollWideCols = 12;   // Scroll + Wide: 12 columns of 64px (window 1235 with HUDPlus)
    const int ScrollbarRoom = 16;    // scroll view width = bag column - 16

    // HUDPlus cog wheel names (windows.xml, windowBackpack, only when Enhanced AGF is loaded).
    const string CogId = "agfInvViewCog";
    const string MenuId = "agfInvViewMenu";
    // Menu buttons: View row (Fit, Scroll), then Width row (Default, Wide).
    static readonly string[] OptionIds = { "agfInvViewFit", "agfInvViewScroll", "agfInvWidthDefault", "agfInvWidthWide" };

    // Cog wheel View: Fit shows every unlocked slot with no scroll bar. Scroll is the game's own scroll view and bar.
    public enum BagView
    {
        Fit = 0,
        Scroll = 1
    }

    // Cog wheel Width. Fit: the room for slots, 8 or 12 columns of 64px. Scroll: Default = 8 columns, Wide = 12, always 64px.
    public enum BagWidth
    {
        Default = 0,
        Wide = 1
    }

    static bool active;
    // True when HUDPlus laid this bag out to show every slot with no scrolling (a No Scroll layout).
    static bool authoredFit;
    // True when the HUDPlus bag grid sits in the game's scroll view. Scroll needs it.
    static bool hasScroll;
    static bool prefsLoaded;
    static bool prefsFit;
    static bool loggedNoCog;
    static BagView view = BagView.Scroll;
    static BagWidth width = BagWidth.Default;

    // Read from the live HUDPlus window (the XML numbers) once per UI, before anything is changed.
    static XUiC_Backpack liveBackpack;
    static XUiV_Grid baseGrid;
    static XUiView contentView;
    static int baseContent = -1;
    static int xmlCols;
    static int xmlCell;
    static int insetX;
    static int insetY;
    static int boxHeight;
    static int maxSlots;

    // The layout shown now.
    static int shownContent = -1;
    static int shownCols;
    static int shownCell;
    static bool shownScrolls = true;
    static int shownSlots = -1;

    // Cog wheel controls of the open window.
    static XUiController wiredWindow;
    static XUiController cogCtrl;
    static XUiController menuCtrl;
    static readonly XUiController[] optionCtrls = new XUiController[4];
    static bool menuOpen;

    static readonly Dictionary<XUiView, int> stackFonts = new Dictionary<XUiView, int>();
    static readonly Dictionary<XUiView, Vector2i> heldRowPos = new Dictionary<XUiView, Vector2i>();
    static readonly Dictionary<XUiView, float> heldRowLocalX = new Dictionary<XUiView, float>();
    static readonly Dictionary<XUiView, int> xmlRowX = new Dictionary<XUiView, int>();

    const int PieceMove = 0;
    const int PieceGrow = 1;
    const int PieceRight = 2;
    const int PieceCenter = 3;
    const int PieceScroll = 4;

    static readonly List<ColumnPiece> columnPieces = new List<ColumnPiece>();
    static bool columnCaptured;

    static int sizedCell = -1;
    static FieldInfo fontField;
    static bool fontFieldSearched;

    // No Mods folder checks here. The bag view follows the HUDPlus bag window this client really has, whether HUDPlus
    // is on this PC or sent by the server: the cog wheel (only there with Enhanced AGF), the grid, its cell size, and
    // whether the grid sits in the game's scroll view. Slot counts come from the live player.
    public static void TryInstall(Harmony harmony)
    {
        if (GameManager.IsDedicatedServer)
        {
            Logging.Inform("Inventory view is off. This install is the server.");
            return;
        }

        harmony.Patch(AccessTools.Method(typeof(XUiV_ScrollView), "OnScrolled"), prefix: new HarmonyMethod(typeof(InventoryZoom), nameof(OnScrolled)));
        harmony.Patch(AccessTools.Method(typeof(XUiC_Backpack), "OnOpen"), postfix: new HarmonyMethod(typeof(InventoryZoom), nameof(OnBackpackOpen)));
        harmony.Patch(AccessTools.Method(typeof(XUiV_ScrollView), "Update"), postfix: new HarmonyMethod(typeof(InventoryZoom), nameof(OnScrollUpdate)));
        harmony.Patch(AccessTools.Method(typeof(XUiV_Grid), "Update"), postfix: new HarmonyMethod(typeof(InventoryZoom), nameof(OnGridUpdate)));
        MethodInfo stackLayout = AccessTools.Method(typeof(XUi), "calculateWindowGroupLayout");
        if (stackLayout != null)
        {
            harmony.Patch(stackLayout, prefix: new HarmonyMethod(typeof(InventoryZoom), nameof(BeforeStackLayout)));
        }
        PatchFontHold(harmony, typeof(XUiV_Label));
        PatchFontHold(harmony, typeof(XUiView));
        active = true;
        Logging.Inform("Inventory view is ready. It turns on in a HUDPlus bag window that has the cog wheel.");
    }

    // A HUDPlus No Scroll layout starts on Fit + Default. A scrolling layout starts on Scroll + Default.
    static BagView DefaultView()
    {
        return authoredFit ? BagView.Fit : BagView.Scroll;
    }

    // No Scroll layouts and scrolling layouts keep their own choice.
    static string PrefKey(string key)
    {
        return authoredFit ? key + NoScrollSuffix : key;
    }

    // Reads the saved View and Width for the kind of bag HUDPlus made (again if that kind changes, like on another server).
    static void LoadPrefs()
    {
        if (prefsLoaded && prefsFit == authoredFit)
        {
            return;
        }

        prefsLoaded = true;
        prefsFit = authoredFit;
        int savedView = PlayerPrefs.GetInt(PrefKey(ViewPref), (int)DefaultView());
        view = savedView == (int)BagView.Fit || savedView == (int)BagView.Scroll ? (BagView)savedView : DefaultView();
        int savedWidth = PlayerPrefs.GetInt(PrefKey(WidthPref), (int)BagWidth.Default);
        width = savedWidth == (int)BagWidth.Wide ? BagWidth.Wide : BagWidth.Default;
        Log.Out("[EnhancedAGF] The bag starts on " + ModeName() + (authoredFit ? " (HUDPlus No Scroll layout)." : " (HUDPlus scrolling layout)."));
    }

    static string ModeName()
    {
        return view + " + " + width;
    }

    // Reads the bag column from the live HUDPlus window once per UI, before anything is changed.
    // Nothing here is per bag: the full bag size comes from the player, the box from the bag area.
    static bool Capture(XUiC_Backpack backpack)
    {
        if (backpack == null || backpack.xui == null)
        {
            return false;
        }

        XUiV_Grid grid = FindGrid(backpack);
        if (grid == null)
        {
            return false;
        }

        if (grid == baseGrid && baseContent > 0)
        {
            liveBackpack = backpack;
            return true;
        }

        XUiC_BackpackWindow window = backpack.xui.GetChildByType<XUiC_BackpackWindow>();
        XUiController content = FindChild(window, "content");
        if (content == null || content.ViewComponent == null || content.ViewComponent.Size.x <= 0 || content.ViewComponent.Size.y <= 0)
        {
            return false;
        }

        // The view right under the bag area that holds the grid: the scroll view, or the grid itself with No Scroll.
        XUiController holder = grid.Controller;
        while (holder != null && holder.Parent != null && holder.Parent != content)
        {
            holder = holder.Parent;
        }

        if (holder == null || holder.Parent != content || holder.ViewComponent == null)
        {
            return false;
        }

        // HUDPlus (on this PC or sent by the server) adds the cog wheel to the bag window only when Enhanced AGF is loaded.
        // No cog: not a HUDPlus bag with the Enhanced AGF parts, so the bag stays exactly as the XML made it.
        if (FindChild(window, CogId) == null)
        {
            if (!loggedNoCog)
            {
                loggedNoCog = true;
                Log.Out("[EnhancedAGF] No cog wheel in this bag window, so the bag view is off for it.");
            }

            return false;
        }
        liveBackpack = backpack;
        baseGrid = grid;
        hasScroll = holder.ViewComponent is XUiV_ScrollView;
        contentView = content.ViewComponent;
        baseContent = contentView.Size.x;
        xmlCols = Mathf.Max(1, grid.Columns);
        xmlCell = Mathf.Max(1, grid.CellWidth);
        insetX = Mathf.Max(0, holder.ViewComponent.Position.x);
        insetY = Mathf.Max(0, -holder.ViewComponent.Position.y);
        boxHeight = Mathf.Max(1, contentView.Size.y - (2 * insetY));

        int cells = 0;
        XUiC_ItemStack[] stacks = backpack.GetItemStackControllers();
        if (stacks != null)
        {
            cells = stacks.Length;
        }

        EntityPlayerLocal player = backpack.xui.playerUI != null ? backpack.xui.playerUI.entityPlayer : null;
        maxSlots = player != null && player.MaxBagSize > 0 ? player.MaxBagSize : cells;
        if (cells > 0 && maxSlots > cells)
        {
            Logging.Warning("The bag has " + cells + " cells but can hold " + maxSlots + ". Fit uses " + cells + ".");
            maxSlots = cells;
        }

        if (maxSlots < 1)
        {
            maxSlots = Mathf.Max(1, grid.Columns * grid.Rows);
        }

        Log.Out("[EnhancedAGF] Bag " + maxSlots + ", box height " + boxHeight + ". XML grid is " + xmlCols + " columns at " + xmlCell + "px, bag column " + baseContent + ".");

        // A bag area that HUDPlus laid out to show every slot with no scrolling (the No Scroll layouts) starts on Fit
        // and keeps its own saved choice. Read from the bag window HUDPlus made, not from this PC's Mods folder.
        authoredFit = grid.Rows * Mathf.Max(1, grid.CellHeight) <= boxHeight;
        LoadPrefs();
        return true;
    }

    static int CurrentSlots()
    {
        int slots = liveBackpack != null ? liveBackpack.BackpackSlots : 0;
        if (slots <= 0)
        {
            slots = maxSlots;
        }

        return Mathf.Clamp(slots, 1, Mathf.Max(1, maxSlots));
    }

    // The layout for the chosen View and Width: bag column width, columns, cell size, and whether the bag may scroll.
    // Locked rules (Aurora):
    //  Scroll: 64px slots. Default = 8 columns, Wide = 12. Column = 3 + slots + 16 bar (the game's own bar): 531 / 787.
    //    Needs the game scroll view in the HUDPlus bag. Without one there is nothing to scroll, so the bag shows Fit.
    //  Fit: no bar, no scrolling. Width room = 8 x 64 (512) or 12 x 64 (768) of slots. Cells 64 down to 50. Never taller than the box.
    //  Full bag: always a complete grid (columns x rows = max slots), the biggest cell that fits the room and the height.
    //    If no complete grid fits the room even at 50px (the 192 bag), the narrowest complete grid at 50px or more is used,
    //    at every slot count (192: 16 x 12 at 50, window 1254).
    //  Before full: steps from 64px down to the full-bag cell. As slots unlock the bag only shrinks: each step has a smaller
    //    cell and is never wider than the step before it, and never narrower than the full-bag grid it ends on.
    static void Target(out int content, out int cols, out int cell, out bool scrolls)
    {
        int side = 2 * insetX;
        if (view == BagView.Scroll && hasScroll)
        {
            cols = width == BagWidth.Wide ? ScrollWideCols : ScrollCols;
            cell = MaxCell;
            content = insetX + (cols * MaxCell) + ScrollbarRoom;
            scrolls = true;
            return;
        }

        scrolls = false;
        int room = (width == BagWidth.Wide ? ScrollWideCols : ScrollCols) * MaxCell;
        int full = Mathf.Max(1, maxSlots);
        int fullCols;
        int fullCell;
        FullGrid(full, room, out fullCols, out fullCell);
        cols = fullCols;
        cell = fullCell;
        int slots = CurrentSlots();
        int fullWidth = fullCols * fullCell;
        if (slots < full && fullWidth <= room)
        {
            int stepWidth = room;
            int stepSlots = 0;
            for (int size = MaxCell; size >= fullCell; size--)
            {
                int rows = boxHeight / size;
                int most = stepWidth / size;
                int least = (fullWidth + size - 1) / size;
                if (rows < 1 || most < 1 || most < least)
                {
                    continue;
                }

                int holds = most * rows;
                if (holds <= stepSlots)
                {
                    continue;
                }

                stepWidth = most * size;
                stepSlots = holds;
                if (holds >= slots)
                {
                    cols = most;
                    cell = size;
                    break;
                }
            }
        }

        content = Mathf.Max(MinContent, (cols * cell) + side);
    }

    // Full bag: a complete grid with no empty cells. Biggest cell (64 to 50) whose rows fit the box and whose width fits
    // the room. If none fits the room, the narrowest complete grid at 50px or more.
    static void FullGrid(int full, int room, out int cols, out int cell)
    {
        int bestCols = 0;
        int bestCell = 0;
        int narrowCols = 0;
        int narrowCell = 0;
        for (int c = 1; c <= full; c++)
        {
            if (full % c != 0)
            {
                continue;
            }

            int rows = full / c;
            int size = Mathf.Min(MaxCell, boxHeight / rows);
            if (size < FitCell)
            {
                continue;
            }

            int gridWidth = c * size;
            if (gridWidth <= room && size > bestCell)
            {
                bestCols = c;
                bestCell = size;
            }

            if (narrowCols == 0 || gridWidth < narrowCols * narrowCell)
            {
                narrowCols = c;
                narrowCell = size;
            }
        }

        if (bestCols > 0)
        {
            cols = bestCols;
            cell = bestCell;
            return;
        }

        if (narrowCols > 0)
        {
            cols = narrowCols;
            cell = narrowCell;
            return;
        }

        // No complete grid at 50px or more (an odd bag size): 50px rows that fill the box height.
        cell = FitCell;
        int fitRows = Mathf.Max(1, boxHeight / FitCell);
        cols = Mathf.Max(1, (full + fitRows - 1) / fitRows);
    }

    // Lays out the bag for the chosen view. Fit Max with No Scroll is exactly the HUDPlus XML, so nothing moves then.
    static void Relayout(XUiC_Backpack backpack, bool reflow)
    {
        if (!active || !Capture(backpack))
        {
            return;
        }

        int content;
        int cols;
        int cell;
        bool scrolls;
        Target(out content, out cols, out cell, out scrolls);
        bool widthChanged = content != shownContent;
        shownContent = content;
        shownScrolls = scrolls;
        shownSlots = CurrentSlots();
        if (widthChanged || reflow)
        {
            WidenBackpack(backpack.xui);
            Reflow(backpack.xui);
        }

        ApplyColumn(backpack);
        LayoutRow(backpack);
        ApplyGrid(backpack, cols, cell);
    }

    static void SetMode(BagView nextView, BagWidth nextWidth, XUi xui)
    {
        view = nextView;
        width = nextWidth;
        PlayerPrefs.SetInt(PrefKey(ViewPref), (int)view);
        PlayerPrefs.SetInt(PrefKey(WidthPref), (int)width);
        PlayerPrefs.Save();
        Log.Out("[EnhancedAGF] Inventory view " + ModeName() + ".");
        XUiC_Backpack backpack = xui != null ? xui.GetChildByType<XUiC_Backpack>() : liveBackpack;
        Relayout(backpack, false);
    }

    static void PatchFontHold(Harmony harmony, Type type)
    {
        MethodInfo method = AccessTools.DeclaredMethod(type, "updateData");
        if (method == null)
        {
            return;
        }

        harmony.Patch(method, postfix: new HarmonyMethod(typeof(InventoryZoom), nameof(AfterViewData)));
    }

    public static void AfterViewData(XUiView __instance)
    {
        HoldStackFont(__instance);
        Vector2i pos;
        float localX;
        if (__instance == null || !heldRowPos.TryGetValue(__instance, out pos) || !heldRowLocalX.TryGetValue(__instance, out localX))
        {
            return;
        }

        __instance.Position = pos;
        if (__instance.UiTransform != null)
        {
            Vector3 local = __instance.UiTransform.localPosition;
            local.x = localX;
            __instance.UiTransform.localPosition = local;
        }
    }

    public static void HoldStackFont(XUiView __instance)
    {
        int size;
        if (__instance != null && stackFonts.TryGetValue(__instance, out size))
        {
            ApplyFont(__instance, size);
        }
    }

    // The mouse wheel only scrolls. It never zooms. Fit views have nothing to scroll.
    public static bool OnScrolled(XUiV_ScrollView __instance, float _delta)
    {
        if (__instance != null && __instance == bagScroll)
        {
            return shownScrolls;
        }

        return !ContentFits(__instance);
    }

    public static void OnBackpackOpen(XUiC_Backpack __instance)
    {
        // A new open finds the row again once.
        ForgetRow();
        menuOpen = false;
        ShowMenu();
        Relayout(__instance, true);
    }

    public static void OnScrollUpdate(XUiV_ScrollView __instance)
    {
        TickScroll(__instance);
    }

    public static void OnGridUpdate(XUiV_Grid __instance)
    {
        bool inventory = IsInventoryGrid(__instance);
        if (inventory && baseContent > 0)
        {
            XUiC_Backpack backpack = BackpackFromGrid(__instance);
            // Fit Current follows the bag size live (a perk or mod that adds slots).
            if (view == BagView.Fit && shownSlots > 0 && backpack == liveBackpack && CurrentSlots() != shownSlots)
            {
                Relayout(backpack, false);
            }

            ApplyColumn(backpack);
            LayoutRow(backpack);
        }

        KeepScale(__instance);
    }

    // Finds the HUDPlus cog wheel controls once per window and hooks their clicks.
    static void WireWheel(XUiController window)
    {
        if (window == null || window == wiredWindow)
        {
            return;
        }

        wiredWindow = window;
        cogCtrl = FindChild(window, CogId);
        menuCtrl = FindChild(window, MenuId);
        if (cogCtrl != null)
        {
            cogCtrl.OnPress += OnCogPress;
        }

        for (int i = 0; i < OptionIds.Length; i++)
        {
            optionCtrls[i] = FindChild(window, OptionIds[i]);
            if (optionCtrls[i] != null)
            {
                optionCtrls[i].OnPress += OnOptionPress;
            }
        }

        menuOpen = false;
        ShowMenu();
        if (cogCtrl == null)
        {
            Log.Out("[EnhancedAGF] No cog wheel in this HUDPlus bag window. Views still work with the saved choice.");
        }
    }

    static void OnCogPress(XUiController _sender, int _mouseButton)
    {
        menuOpen = !menuOpen;
        ShowMenu();
    }

    static void OnOptionPress(XUiController _sender, int _mouseButton)
    {
        int index = Array.IndexOf(optionCtrls, _sender);
        if (index < 0)
        {
            return;
        }

        // Picking a setting keeps the menu open. Only the cog (or closing the bag) closes it.
        ShowMenu();
        BagView nextView = index == 0 ? BagView.Fit : index == 1 ? BagView.Scroll : view;
        BagWidth nextWidth = index == 2 ? BagWidth.Default : index == 3 ? BagWidth.Wide : width;
        if (nextView != view || nextWidth != width)
        {
            SetMode(nextView, nextWidth, _sender != null ? _sender.xui : null);
        }
    }

    static void ShowMenu()
    {
        XUiView menu = menuCtrl != null ? menuCtrl.ViewComponent : null;
        if (menu != null && menu.IsVisible != menuOpen)
        {
            menu.IsVisible = menuOpen;
        }

        XUiV_Button cog = cogCtrl != null ? cogCtrl.ViewComponent as XUiV_Button : null;
        if (cog != null && cog.Selected != menuOpen)
        {
            cog.Selected = menuOpen;
        }

        for (int i = 0; i < optionCtrls.Length; i++)
        {
            XUiV_Button button = optionCtrls[i] != null ? optionCtrls[i].ViewComponent as XUiV_Button : null;
            bool selected = i < 2 ? (int)view == i : (int)width == i - 2;
            if (button != null && button.Selected != selected)
            {
                button.Selected = selected;
            }
        }
    }

    const string MenuFillId = "agfInvViewMenuFill";
    const string MenuBorderId = "agfInvViewMenuBorder";
    const string MenuGroupId = "agfInvViewMenuGroup";

    static XUiView MenuPart(string id)
    {
        XUiController part = menuCtrl != null ? FindChild(menuCtrl, id) : null;
        return part != null ? part.ViewComponent : null;
    }

    static void SizeTo(XUiView view, int width)
    {
        if (view != null && view.Size.x != width)
        {
            view.Size = new Vector2i(width, view.Size.y);
            view.SetDirty();
        }
    }

    // Action row: the cog sits on the far right. The shown buttons are centred, or packed left if they would reach the cog.
    // The row is laid out when something changes (the state key below), not every frame.
    // A frame only reads a few values: which buttons are shown, the saved key, and where a few views were left.
    // Found once per window open (ForgetRow clears them on open, on a UI reload, or when the window is gone).
    static bool rowCached;
    static XUiController rowParent;
    static XUiController rowSort;
    static XUiView rowCog;
    static XUiView rowMenu;
    static XUiView rowMenuFill;
    static XUiView rowMenuBorder;
    static XUiView rowMenuGroup;
    static XUiC_BackpackWindow bagWindow;
    // Every button of the row, shown or not, in HUDPlus XML order. The shown ones are listed again only when the row is laid out.
    static readonly List<XUiController> rowAll = new List<XUiController>();
    static readonly List<XUiController> rowShown = new List<XUiController>();

    // State key of the last layout: view, width, column width, slot count, scroll bar, and which buttons are shown (the cart button).
    static bool rowKeySet;
    static BagView rowKeyView;
    static BagWidth rowKeyWidth;
    static int rowKeyContent;
    static int rowKeySlots;
    static bool rowKeyScrolls;
    static int rowKeyMask;

    // Spot check: where a few views were left by the last layout. The game can reset a position when it refreshes a view.
    const int RowChecks = 3;
    static readonly XUiView[] rowCheck = new XUiView[RowChecks];
    static readonly Vector2i[] rowCheckPos = new Vector2i[RowChecks];
    static int rowCheckCount;

    static void ForgetRow()
    {
        rowCached = false;
        rowKeySet = false;
        rowParent = null;
        rowSort = null;
        rowCog = null;
        rowMenu = null;
        rowMenuFill = null;
        rowMenuBorder = null;
        rowMenuGroup = null;
        bagWindow = null;
        rowAll.Clear();
        rowShown.Clear();
        for (int i = 0; i < RowChecks; i++)
        {
            rowCheck[i] = null;
        }

        rowCheckCount = 0;
    }

    // The backpack window, looked up once and kept until ForgetRow or ForgetUi.
    static XUiC_BackpackWindow BagWindow(XUi xui)
    {
        if (bagWindow != null && bagWindow.ViewComponent != null && bagWindow.ViewComponent.UiTransform != null)
        {
            return bagWindow;
        }

        bagWindow = xui != null ? xui.GetChildByType<XUiC_BackpackWindow>() : null;
        return bagWindow;
    }

    // Finds the row once: the sort button, the buttons beside it, the cog, and the menu parts.
    static bool CacheRow(XUiC_Backpack backpack)
    {
        XUiC_BackpackWindow window = BagWindow(backpack.xui);
        WireWheel(window);
        XUiController sort = FindChild(window, "btnSort");
        if (sort == null || sort.Parent == null || sort.ViewComponent == null || sort.ViewComponent.UiTransform == null)
        {
            return false;
        }

        XUiController parent = sort.Parent;
        int rowY = sort.ViewComponent.Position.y;
        rowAll.Clear();
        if (parent.Children != null)
        {
            foreach (XUiController child in parent.Children)
            {
                XUiView view = child != null ? child.ViewComponent : null;
                if (view == null || string.IsNullOrEmpty(view.ID) || !view.ID.StartsWith("btn"))
                {
                    continue;
                }

                if (Mathf.Abs(view.Position.y - rowY) > 6)
                {
                    continue;
                }

                if (!xmlRowX.ContainsKey(view))
                {
                    xmlRowX[view] = CenterX(view);
                }

                rowAll.Add(child);
            }
        }

        rowAll.Sort(delegate (XUiController a, XUiController b)
        {
            return xmlRowX[a.ViewComponent].CompareTo(xmlRowX[b.ViewComponent]);
        });

        rowParent = parent;
        rowSort = sort;
        rowCog = cogCtrl != null && cogCtrl.Parent == parent ? cogCtrl.ViewComponent : null;
        rowMenu = menuCtrl != null ? menuCtrl.ViewComponent : null;
        rowMenuFill = MenuPart(MenuFillId);
        rowMenuBorder = MenuPart(MenuBorderId);
        rowMenuGroup = MenuPart(MenuGroupId);
        rowKeySet = false;
        rowCached = true;
        return true;
    }

    // One bit per button of the row: set while the button is shown.
    static int RowMask()
    {
        int mask = 0;
        for (int i = 0; i < rowAll.Count && i < 31; i++)
        {
            XUiView view = rowAll[i].ViewComponent;
            if (view != null && (view.UiTransform == null || view.UiTransform.gameObject.activeInHierarchy))
            {
                mask |= 1 << i;
            }
        }

        return mask;
    }

    static bool RowHeld()
    {
        for (int i = 0; i < rowCheckCount; i++)
        {
            XUiView view = rowCheck[i];
            if (view == null)
            {
                return false;
            }

            Vector2i pos = view.Position;
            if (pos.x != rowCheckPos[i].x || pos.y != rowCheckPos[i].y)
            {
                return false;
            }
        }

        return true;
    }

    static void RememberRowSpot(XUiView view)
    {
        if (view == null || rowCheckCount >= RowChecks)
        {
            return;
        }

        rowCheck[rowCheckCount] = view;
        rowCheckPos[rowCheckCount] = view.Position;
        rowCheckCount++;
    }

    // Called every frame the bag grid updates. Does the work only when the state key changed or a spot was reset.
    static void LayoutRow(XUiC_Backpack backpack)
    {
        if (backpack == null || backpack.xui == null)
        {
            return;
        }

        if (rowCached && (rowSort.ViewComponent == null || rowSort.ViewComponent.UiTransform == null))
        {
            ForgetRow();
        }

        if (!rowCached && !CacheRow(backpack))
        {
            return;
        }

        int mask = RowMask();
        bool same = rowKeySet
            && rowKeyView == view
            && rowKeyWidth == width
            && rowKeyContent == shownContent
            && rowKeySlots == shownSlots
            && rowKeyScrolls == shownScrolls
            && rowKeyMask == mask;
        if (same && RowHeld())
        {
            // Nothing changed. These two only compare and set when different.
            if (rowCog != null && !rowCog.IsVisible)
            {
                rowCog.IsVisible = true;
            }

            ShowMenu();
            return;
        }

        rowKeySet = true;
        rowKeyView = view;
        rowKeyWidth = width;
        rowKeyContent = shownContent;
        rowKeySlots = shownSlots;
        rowKeyScrolls = shownScrolls;
        rowKeyMask = mask;
        PlaceRow(mask);
    }

    static void PlaceRow(int mask)
    {
        List<XUiController> row = rowShown;
        row.Clear();
        for (int i = 0; i < rowAll.Count && i < 31; i++)
        {
            if ((mask & (1 << i)) != 0)
            {
                row.Add(rowAll[i]);
            }
        }

        XUiController sort = rowSort;
        XUiController parent = rowParent;
        int rowY = sort.ViewComponent.Position.y;
        int anchorXml = sort.ViewComponent.Position.x;
        float anchorLocal = sort.ViewComponent.UiTransform.localPosition.x;
        float localPerXml = LocalPerXml(sort, row);
        // Intended bag column, not the row's current size, which can still be the XML width on the first open.
        int columnWidth = shownContent > 0 ? shownContent : (parent.ViewComponent != null && parent.ViewComponent.Size.x > 0 ? parent.ViewComponent.Size.x : MinContent);
        int iconSize = 30;
        int stride = 40;
        int gap = stride - iconSize;

        // Cog on the far right of the row.
        XUiView cog = rowCog;
        int rowRight = columnWidth;
        if (cog != null)
        {
            int cogCenter = columnWidth - gap - (iconSize / 2);
            PlaceCenter(cog, cogCenter, rowY, anchorXml, anchorLocal, localPerXml);

            if (!cog.IsVisible)
            {
                cog.IsVisible = true;
            }

            rowRight = cogCenter - (iconSize / 2);
        }

        // Menu: covers all three action rows (buttons, filters, search) at the column width. The cog stays on top.
        // The button group (316 wide) is centred, and kept clear of the cog. It never reaches the bag.
        XUiView menu = rowMenu;
        if (menu != null)
        {
            if (menu.Position.x != 0)
            {
                menu.Position = new Vector2i(0, menu.Position.y);
                menu.SetDirty();
            }

            SizeTo(menu, columnWidth);
            SizeTo(rowMenuFill, columnWidth);
            SizeTo(rowMenuBorder, columnWidth);
            XUiView group = rowMenuGroup;
            if (group != null)
            {
                int groupX = Mathf.Max(0, Mathf.Min((columnWidth - group.Size.x) / 2, rowRight - gap - group.Size.x));
                if (group.Position.x != groupX)
                {
                    group.Position = new Vector2i(groupX, group.Position.y);
                    group.SetDirty();
                }
            }
        }

        ShowMenu();

        int rightLimit = rowRight - gap;
        int span = (row.Count - 1) * stride;
        int first = (columnWidth / 2) - (span / 2);
        if (first + span + (iconSize / 2) > rightLimit)
        {
            first = gap + (iconSize / 2);
        }

        for (int i = 0; i < row.Count; i++)
        {
            XUiView view = row[i].ViewComponent;
            int target = first + (i * stride);
            if (CenterX(view) != target)
            {
                PlaceCenter(view, target, rowY, anchorXml, anchorLocal, localPerXml);
            }
        }

        // Remember where the first and last shown button and the cog were left, for the spot check.
        rowCheckCount = 0;
        if (row.Count > 0)
        {
            RememberRowSpot(row[0].ViewComponent);
            if (row.Count > 1)
            {
                RememberRowSpot(row[row.Count - 1].ViewComponent);
            }
        }

        RememberRowSpot(cog);
    }




    static int CenterX(XUiView view)
    {
        if (view == null)
        {
            return 0;
        }

        if (IsCenter(view))
        {
            return view.Position.x;
        }

        return view.Position.x + (view.Size.x / 2);
    }

    static void PlaceCenter(XUiView view, int center, int y, int anchorXml, float anchorLocal, float localPerXml)
    {
        if (view == null)
        {
            return;
        }

        int x = IsCenter(view) ? center : center - (view.Size.x / 2);
        view.Position = new Vector2i(x, y);
        view.SetDirty();
        float localX = anchorLocal + ((x - anchorXml) * localPerXml);
        heldRowPos[view] = view.Position;
        heldRowLocalX[view] = localX;
        if (view.UiTransform != null)
        {
            Vector3 local = view.UiTransform.localPosition;
            local.x = localX;
            view.UiTransform.localPosition = local;
        }
    }

    static bool IsCenter(XUiView view)
    {
        if (view == null || view.UiTransform == null)
        {
            return true;
        }

        UIWidget widget = view.UiTransform.GetComponent<UIWidget>();
        return widget == null || widget.pivot == UIWidget.Pivot.Center;
    }

    static float LocalPerXml(XUiController sort, List<XUiController> row)
    {
        for (int i = 0; i < row.Count; i++)
        {
            if (row[i] == sort || row[i].ViewComponent == null || row[i].ViewComponent.UiTransform == null)
            {
                continue;
            }

            float xml = row[i].ViewComponent.Position.x - sort.ViewComponent.Position.x;
            if (Mathf.Abs(xml) < 1f)
            {
                continue;
            }

            float local = row[i].ViewComponent.UiTransform.localPosition.x - sort.ViewComponent.UiTransform.localPosition.x;
            return local / xml;
        }

        return 1f;
    }

    static XUiController FindChild(XUiController root, string id)
    {
        if (root == null)
        {
            return null;
        }

        XUiController found = null;
        Visit(root, delegate (XUiController node)
        {
            if (found == null && node.ViewComponent != null && node.ViewComponent.ID == id)
            {
                found = node;
            }
        });
        return found;
    }


    // Moves and sizes the bag column pieces for the view's width. Height is never changed.
    // delta = view width - HUDPlus XML width. Fit Max with No Scroll gives delta 0, the XML layout.
    static void ApplyColumn(XUiC_Backpack backpack)
    {
        if (backpack == null || backpack.xui == null || baseContent <= 0 || shownContent <= 0)
        {
            return;
        }

        XUiC_BackpackWindow window = BagWindow(backpack.xui);
        if (window == null || window.ViewComponent == null)
        {
            return;
        }

        if (!columnCaptured)
        {
            CaptureColumn(window);
            columnCaptured = columnPieces.Count > 0;
        }

        int delta = shownContent - baseContent;
        for (int i = 0; i < columnPieces.Count; i++)
        {
            ColumnPiece piece = columnPieces[i];
            if (piece.view == null)
            {
                continue;
            }

            int x = piece.x;
            int width = piece.w;
            switch (piece.kind)
            {
                case PieceRight:
                    x += delta;
                    break;
                case PieceCenter:
                    x += delta / 2;
                    break;
                case PieceScroll:
                    // Scroll: the vanilla rule, bag column - 16 (the bar sits at column - 16, right after the slots).
                    // Fit: the whole box inside the border.
                    width = shownScrolls ? shownContent - ScrollbarRoom : shownContent - (2 * insetX);
                    break;
                default:
                    width += delta;
                    break;
            }

            width = Mathf.Max(1, width);
            if (piece.view.Position.x == x && piece.view.Size.x == width && piece.view.Size.y == piece.h)
            {
                continue;
            }

            piece.view.Position = new Vector2i(x, piece.view.Position.y);
            piece.view.Size = new Vector2i(width, Mathf.Max(1, piece.h));
            piece.view.SetDirty();
        }
    }

    static void CaptureColumn(XUiController window)
    {
        CaptureColumnChildren(window, "");
    }

    static void CaptureColumnChildren(XUiController node, string parentId)
    {
        if (node == null || node.Children == null || node.ViewComponent is XUiV_Grid)
        {
            return;
        }

        foreach (XUiController child in node.Children)
        {
            XUiView view = child != null ? child.ViewComponent : null;
            if (view == null)
            {
                continue;
            }

            string id = view.ID ?? "";
            // The cog wheel is placed by LayoutRow.
            if (id.StartsWith("agfInvView"))
            {
                continue;
            }

            if (view is XUiV_Grid)
            {
                // Filter icons stay centred over the bag column. The bag grid is sized by the view.
                if (view != baseGrid && parentId == "filters")
                {
                    AddPiece(view, PieceCenter);
                }

                continue;
            }

            int kind = -1;
            if (id == "columnCardEdge" || id == "columnCard" || id == "header" || id == "actions" || id == "content")
            {
                kind = PieceMove;
            }
            else if (view is XUiV_ScrollView)
            {
                kind = PieceScroll;
            }
            else if (id == "textSearchArea")
            {
                kind = PieceCenter;
            }
            else if (id == "rowFill" || id == "actionBorder" || id == "sprBackground" || id == "inventoryBorder")
            {
                kind = PieceGrow;
            }
            else if (parentId == "header" && view.Position.x >= 200)
            {
                kind = PieceRight;
            }
            else if ((parentId == "header" || parentId == "actions" || parentId == "content") && view.Size.x >= 380 && view.Position.x <= 20)
            {
                kind = PieceGrow;
            }
            else if (parentId == "content" && view.Position.x >= 350)
            {
                kind = PieceRight;
            }
            else if (view.Size.x >= 380 && view.Position.x <= 20 && parentId != "textSearchArea")
            {
                kind = PieceGrow;
            }

            if (kind >= 0)
            {
                AddPiece(view, kind);
            }

            // Pieces inside the search box move with it.
            if (id == "textSearchArea")
            {
                continue;
            }

            CaptureColumnChildren(child, id.Length > 0 ? id : parentId);
        }
    }

    static void AddPiece(XUiView view, int kind)
    {
        if (view == null)
        {
            return;
        }

        ColumnPiece piece = new ColumnPiece();
        piece.view = view;
        piece.x = view.Position.x;
        piece.y = view.Position.y;
        piece.w = view.Size.x;
        piece.h = view.Size.y;
        piece.kind = kind;
        columnPieces.Add(piece);
    }

    class ColumnPiece
    {
        public XUiView view;
        public int x;
        public int y;
        public int w;
        public int h;
        public int kind;
    }

    // Sets the grid columns and cell size. When the grid already matches and no slot was resized, nothing is touched.
    static void ApplyGrid(XUiC_Backpack backpack, int cols, int cell)
    {
        XUiV_Grid grid = baseGrid;
        if (grid == null)
        {
            return;
        }

        shownCols = cols;
        shownCell = cell;
        XUiV_ScrollView scroll = FindScroll(backpack, grid);
        bagScroll = scroll;
        KeepFitStill(scroll);
        if (sizedCell < 0 && grid.Columns == cols && grid.CellWidth == cell)
        {
            ScheduleScroll(scroll);
            return;
        }

        Apply(grid, scroll, cols, cell);
    }

    static void KeepScale(XUiV_Grid grid)
    {
        if (!IsInventoryGrid(grid) || sizedCell < 0)
        {
            return;
        }

        ResetGridScale(grid);
        ResizeSlots(BackpackFromGrid(grid), grid, CurrentCell(), false);
    }

    static void Apply(XUiV_Grid grid, XUiV_ScrollView scroll, int cols, int cell)
    {
        if (grid == null)
        {
            return;
        }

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
        Log.Out("[EnhancedAGF] Inventory view " + ModeName() + ": " + cols + " columns, cell " + cell + ", bag column " + shownContent + ".");
    }

    static XUiV_ScrollView trackedScroll;
    static XUiV_ScrollView bagScroll;    // the bag's own game scroll view (No Scroll with Enhanced AGF, or the scrolling bag)

    // Fit never scrolls and shows no bar. Scroll is the plain game scroll view and bar.
    // Why Fit needs this: each slot's black frame (backgroundMain in the slot template) starts 3px above and left of its cell
    // (pos -3,3, size cell+3), so a grid that fills the box (12 x 50 = 600, 10 x 60 = 600) measures 603 against the
    // 601 scroll area and the game lets it scroll 2px. The game also only fades the bar's thumb when nothing scrolls;
    // its border and background stay drawn. So Fit turns the scroll view off (top position) and hides the whole bar.
    static void KeepFitStill(XUiV_ScrollView scroll)
    {
        if (scroll == null || scroll != bagScroll)
        {
            return;
        }

        bool scrolls = shownScrolls;
        XUiView bar = GameBar();
        if (bar != null && bar.IsVisible != scrolls)
        {
            bar.IsVisible = scrolls;
        }

        UIScrollView ngui = scroll.scrollView;
        if (ngui == null || ngui.enabled == scrolls)
        {
            return;
        }

        if (!scrolls)
        {
            ngui.DisableSpring();
            ngui.currentMomentum = Vector3.zero;
            ngui.ResetPosition();
        }

        ngui.enabled = scrolls;
        if (scrolls)
        {
            ngui.ResetPosition();
        }
    }

    // The game scroll bar in the bag area (the <defaultscrollbar> line).
    static XUiView GameBar()
    {
        XUiController content = contentView != null ? contentView.Controller : null;
        if (content == null || content.Children == null)
        {
            return null;
        }

        foreach (XUiController child in content.Children)
        {
            if (child != null && child.ViewComponent is XUiV_ScrollBar)
            {
                return child.ViewComponent;
            }
        }

        return null;
    }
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
        KeepFitStill(scroll);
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

    static void SyncScrollbar(XUiV_ScrollView scroll)
    {
        UIScrollView view = scroll.scrollView;
        if (view == null)
        {
            return;
        }

        // Views that scroll keep the HUDPlus bar always shown. Fit views hide it (nothing to scroll).
        view.showScrollBars = shownScrolls ? UIScrollView.ShowCondition.Always : UIScrollView.ShowCondition.OnlyIfNeeded;
        if (view.verticalScrollBar != null)
        {
            view.verticalScrollBar.alpha = 1f;
        }

        view.UpdateScrollbars(true);
        view.RestrictWithinBounds(true);
        view.UpdateScrollbars(true);
        scroll.UpdateScrollbarsRequired();
    }

    static bool ContentFits(XUiV_ScrollView scroll)
    {
        if (scroll == null || scroll.scrollView == null || sizedCell < 0)
        {
            return false;
        }

        if (BackpackFromScroll(scroll) == null)
        {
            return false;
        }

        return !scroll.scrollView.shouldMoveVertically;
    }


    static int CurrentCell()
    {
        if (shownCell > 0)
        {
            return shownCell;
        }

        return baseGrid != null ? Mathf.Max(1, baseGrid.CellWidth) : MaxCell;
    }

    public static void ForgetUi()
    {
        columnPieces.Clear();
        columnCaptured = false;
        stackFonts.Clear();
        heldRowPos.Clear();
        heldRowLocalX.Clear();
        xmlRowX.Clear();
        sizedCell = -1;
        contentView = null;
        baseGrid = null;
        liveBackpack = null;
        bagScroll = null;
        baseContent = -1;
        backpackWidth = -1;
        shownContent = -1;
        shownCell = 0;
        shownSlots = -1;
        wiredWindow = null;
        cogCtrl = null;
        menuCtrl = null;
        for (int i = 0; i < optionCtrls.Length; i++)
        {
            optionCtrls[i] = null;
        }

        menuOpen = false;
        ForgetRow();
    }

    static int backpackWidth = -1;

    public static void BeforeStackLayout(XUi __instance, XUiWindowGroup _wg)
    {
        if (!StackLayoutRuns(_wg))
        {
            return;
        }

        WidenBackpack(__instance);
    }

    static bool StackLayoutRuns(XUiWindowGroup group)
    {
        if (group == null || group.Id == "backpack" || group.Controller == null || group.Controller.Children == null)
        {
            return false;
        }

        return group.HasStackPanelWindows();
    }

    // Window width = HUDPlus XML width + (view bag column - XML bag column). Height is never changed.
    static void WidenBackpack(XUi xui)
    {
        if (!active || xui == null)
        {
            return;
        }

        XUiC_BackpackWindow window = xui.GetChildByType<XUiC_BackpackWindow>();
        XUiV_Window view = window != null ? window.ViewComponent as XUiV_Window : null;
        if (view == null)
        {
            return;
        }

        if (backpackWidth < 0)
        {
            backpackWidth = view.Size.x;
        }

        if (shownContent <= 0 || baseContent <= 0)
        {
            return;
        }

        int width = backpackWidth + (shownContent - baseContent);
        if (view.Size.x == width)
        {
            return;
        }

        view.Size = new Vector2i(width, view.Size.y);
    }

    static void Reflow(XUi xui)
    {
        if (xui == null)
        {
            return;
        }

        xui.RecenterWindowGroup(null, true);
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

    // One rule for every HUDPlus bag slot, whichever one the HUDPlus window really has. The regular slot (templates 4,
    // item_stackAGF) and the scaled slot (templates 4.1, item_stackAGF_noscroll) are the same at 64px, and every 4.1 number
    // is Floor((n * cell + 32) / 64) from that 64px design. So this rule gives the XML slot back at 64px and at 50px,
    // and the same look at every size in between, for both slots.
    static void ResizeSlot(XUiC_ItemStack slot, int cell)
    {
        if (slot == null)
        {
            return;
        }

        ResizeTemplateSlot(slot, cell);
    }

    // Same numbers as the HUDPlus 4.1 scaled slot (item_stackAGF_noscroll): Floor((n * cell + 32) / 64) from the 64px design.
    // At 50px this is exactly the XML slot, so going back to fit to max looks the same as without Enhanced AGF.
    static void ResizeTemplateSlot(XUiC_ItemStack slot, int cell)
    {
        SetSize(slot.ViewComponent, cell, cell);
        int half = cell / 2;
        int bar = TemplateScaled(59, cell);
        int barHeight = TemplateScaled(10, cell);
        int barY = -((4 * cell) / 5);
        int badge = TemplateScaled(24, cell);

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
            else if (id == "background" || id == "backgroundTexture" || id == "rectSlotLock")
            {
                SetSize(view, cell - 2, cell - 2);
            }
            else if (id == "highlightOverlay" || id == "slotLockOverlayFill" || id == "slotLockOverlayBorder" || id == "iconSlotLockFill" || id == "iconSlotLockBorder")
            {
                SetSize(view, cell - 3, cell - 3);
            }
            else if (id == "itemIcon")
            {
                int icon = TemplateScaled(53, cell);
                SetSize(view, icon, icon);
                SetPos(view, half, -half);
            }
            else if (id == "durabilityBackground" || id == "durability")
            {
                SetSize(view, bar, barHeight);
                SetPos(view, 1, barY);
            }
            else if (id == "stackValue")
            {
                SetSize(view, bar, TemplateScaled(28, cell));
                SetPos(view, -2, -((3 * cell) / 5));
                RememberFont(view, TemplateScaled(26, cell));
            }
            else if (id == "timer")
            {
                SetSize(view, bar, TemplateScaled(24, cell));
                SetPos(view, half, -half);
                RememberFont(view, TemplateScaled(24, cell));
            }
            else if (id == "cancel")
            {
                SetSize(view, bar, bar);
            }
            else if (id == "assembleIcon")
            {
                int size = TemplateScaled(29, cell);
                int at = TemplateScaled(14, cell);
                SetSize(view, size, size);
                SetPos(view, at, -at);
            }
            else if (id == "quickswapIcon")
            {
                int size = TemplateScaled(30, cell);
                SetSize(view, size, size);
                SetPos(view, TemplateScaled(40, cell), -2);
            }
            else if (id == "favoriteIcon" || id == "lockTypeIcon" || id == "itemtypeicon")
            {
                SetSize(view, badge, badge);
            }
        });
    }

    static int TemplateScaled(int authored, int cell)
    {
        return Mathf.Max(1, ((authored * cell) + 32) / 64);
    }

    static void Visit(XUiController node, Action<XUiController> visit)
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

    static void RememberFont(XUiView view, int size)
    {
        if (view == null)
        {
            return;
        }

        stackFonts[view] = size;
        ApplyFont(view, size);
    }

    static void ApplyFont(XUiView view, int size)
    {
        if (!fontFieldSearched)
        {
            fontFieldSearched = true;
            for (Type type = view.GetType(); type != null; type = type.BaseType)
            {
                FieldInfo field = type.GetField("fontSize", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (field != null && field.FieldType == typeof(int))
                {
                    fontField = field;
                    break;
                }
            }
        }

        if (fontField != null)
        {
            fontField.SetValue(view, size);
        }

        if (view.UiTransform == null)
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
