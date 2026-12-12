using StatControllers;
using System;
using System.Globalization;
using System.Reflection;
using UnityEngine;

public class HeldItemIcon : Binding
{
    public HeldItemIcon(int value, string name) : base(value, name)
    {
    }

    public override string GetCurrentValue(EntityPlayer player)
    {
        ItemClass item = HeldItemClusterUtil.GetHeldItem(player);
        if (item == null)
        {
            return "ui_game_symbol_hammer";
        }

        return item.GetIconName();
    }
}

public class HeldItemIconColor : Binding
{
    public HeldItemIconColor(int value, string name) : base(value, name)
    {
    }

    public override string GetCurrentValue(EntityPlayer player)
    {
        ItemClass item = HeldItemClusterUtil.GetHeldItem(player);
        if (item == null)
        {
            return "255,255,255,255";
        }

        Color32 color = item.GetIconTint();
        return color.r + "," + color.g + "," + color.b + "," + color.a;
    }
}

public class HeldItemClusterVisible : Binding
{
    public HeldItemClusterVisible(int value, string name) : base(value, name)
    {
    }

    public override string GetCurrentValue(EntityPlayer player)
    {
        return HeldItemClusterUtil.IsVisible(player) ? "true" : "false";
    }
}

public class HeldItemMagazineFill : Binding
{
    public HeldItemMagazineFill(int value, string name) : base(value, name)
    {
    }

    public override string GetCurrentValue(EntityPlayer player)
    {
        return HeldItemClusterUtil.FormatFill(HeldItemClusterUtil.MagazineFill(player));
    }
}

public class HeldItemSpareAmmo : Binding
{
    public HeldItemSpareAmmo(int value, string name) : base(value, name)
    {
    }

    public override string GetCurrentValue(EntityPlayer player)
    {
        return HeldItemClusterUtil.SpareAmmo(player).ToString(CultureInfo.InvariantCulture);
    }
}

public class HeldItemSpareClipFill : Binding
{
    public HeldItemSpareClipFill(int value, string name) : base(value, name)
    {
    }

    public override string GetCurrentValue(EntityPlayer player)
    {
        return HeldItemClusterUtil.FormatFill(HeldItemClusterUtil.SpareClipFill(player));
    }
}

public class HeldItemSpareClips : Binding
{
    public HeldItemSpareClips(int value, string name) : base(value, name)
    {
    }

    public override string GetCurrentValue(EntityPlayer player)
    {
        return HeldItemClusterUtil.SpareClips(player).ToString(CultureInfo.InvariantCulture);
    }
}

public class HeldItemSpareVisible : Binding
{
    public HeldItemSpareVisible(int value, string name) : base(value, name)
    {
    }

    public override string GetCurrentValue(EntityPlayer player)
    {
        return HeldItemClusterUtil.SpareWellVisible(player) ? "true" : "false";
    }
}

public class HeldItemLoadedCount : Binding
{
    public HeldItemLoadedCount(int value, string name) : base(value, name)
    {
    }

    public override string GetCurrentValue(EntityPlayer player)
    {
        return HeldItemClusterUtil.LoadedCount(player).ToString(CultureInfo.InvariantCulture);
    }
}

public class HeldItemLoadedVisible : Binding
{
    public HeldItemLoadedVisible(int value, string name) : base(value, name)
    {
    }

    public override string GetCurrentValue(EntityPlayer player)
    {
        return HeldItemClusterUtil.LoadedVisible(player) ? "true" : "false";
    }
}

public class HeldItemLoadedIcon : Binding
{
    public HeldItemLoadedIcon(int value, string name) : base(value, name)
    {
    }

    public override string GetCurrentValue(EntityPlayer player)
    {
        return HeldItemClusterUtil.LoadedIcon(player);
    }
}

public class HeldItemAmmoTypeCount : Binding
{
    public HeldItemAmmoTypeCount(int value, string name) : base(value, name)
    {
    }

    public override string GetCurrentValue(EntityPlayer player)
    {
        return HeldItemClusterUtil.AmmoTypeCount(player).ToString(CultureInfo.InvariantCulture);
    }
}

public class HeldItemAltAmmoSelected : Binding
{
    private readonly int slot;

    public HeldItemAltAmmoSelected(int value, string name, int slot) : base(value, name)
    {
        this.slot = slot;
    }

    public override string GetCurrentValue(EntityPlayer player)
    {
        return HeldItemClusterUtil.AltSelected(player, slot) ? "true" : "false";
    }
}

public class HeldItemDamageVisible : Binding
{
    public HeldItemDamageVisible(int value, string name) : base(value, name)
    {
    }

    public override string GetCurrentValue(EntityPlayer player)
    {
        return HeldItemClusterUtil.DamageVisible(player) ? "true" : "false";
    }
}

public class HeldItemDurabilityFill : Binding
{
    public HeldItemDurabilityFill(int value, string name) : base(value, name)
    {
    }

    public override string GetCurrentValue(EntityPlayer player)
    {
        return HeldItemClusterUtil.FormatFill(HeldItemClusterUtil.DurabilityFill(player));
    }
}

public class HeldItemAltAmmoVisible : Binding
{
    public HeldItemAltAmmoVisible(int value, string name) : base(value, name)
    {
    }

    public override string GetCurrentValue(EntityPlayer player)
    {
        return HeldItemClusterUtil.AltVisible(player, 0) ? "true" : "false";
    }
}

public class HeldItemAltAmmoIcon : Binding
{
    private readonly int slot;

    public HeldItemAltAmmoIcon(int value, string name, int slot) : base(value, name)
    {
        this.slot = slot;
    }

    public override string GetCurrentValue(EntityPlayer player)
    {
        return HeldItemClusterUtil.AltIcon(player, slot);
    }
}

public class HeldItemAltAmmoCount : Binding
{
    private readonly int slot;

    public HeldItemAltAmmoCount(int value, string name, int slot) : base(value, name)
    {
        this.slot = slot;
    }

    public override string GetCurrentValue(EntityPlayer player)
    {
        return HeldItemClusterUtil.AltCount(player, slot).ToString(CultureInfo.InvariantCulture);
    }
}

public class HeldItemAltAmmoSlotVisible : Binding
{
    private readonly int slot;

    public HeldItemAltAmmoSlotVisible(int value, string name, int slot) : base(value, name)
    {
        this.slot = slot;
    }

    public override string GetCurrentValue(EntityPlayer player)
    {
        return HeldItemClusterUtil.AltVisible(player, slot) ? "true" : "false";
    }
}

public class HeldItemEntityDamage : Binding
{
    public HeldItemEntityDamage(int value, string name) : base(value, name)
    {
    }

    public override string GetCurrentValue(EntityPlayer player)
    {
        return HeldItemClusterUtil.Damage(player, PassiveEffects.EntityDamage);
    }
}

public class HeldItemBlockDamage : Binding
{
    public HeldItemBlockDamage(int value, string name) : base(value, name)
    {
    }

    public override string GetCurrentValue(EntityPlayer player)
    {
        return HeldItemClusterUtil.Damage(player, PassiveEffects.BlockDamage);
    }
}

public class HeldItemWeaponIcon : Binding
{
    public HeldItemWeaponIcon(int value, string name) : base(value, name)
    {
    }

    public override string GetCurrentValue(EntityPlayer player)
    {
        return HeldItemClusterUtil.WeaponIcon(player);
    }
}

public class HeldItemDurabilityColor : Binding
{
    public HeldItemDurabilityColor(int value, string name) : base(value, name)
    {
    }

    public override string GetCurrentValue(EntityPlayer player)
    {
        return HeldItemClusterUtil.DurabilityColor(player);
    }
}

public class HeldItemStatusCount : Binding
{
    public HeldItemStatusCount(int value, string name) : base(value, name)
    {
    }

    public override string GetCurrentValue(EntityPlayer player)
    {
        return HeldItemClusterUtil.StatusCount(player).ToString(CultureInfo.InvariantCulture);
    }
}

public class HeldItemStatusText : Binding
{
    private readonly int slot;

    public HeldItemStatusText(int value, string name, int slot) : base(value, name)
    {
        this.slot = slot;
    }

    public override string GetCurrentValue(EntityPlayer player)
    {
        return HeldItemClusterUtil.StatusText(player, slot);
    }
}

public class HeldItemStatusIcon : Binding
{
    private readonly int slot;

    public HeldItemStatusIcon(int value, string name, int slot) : base(value, name)
    {
        this.slot = slot;
    }

    public override string GetCurrentValue(EntityPlayer player)
    {
        return HeldItemClusterUtil.StatusIcon(player, slot);
    }
}

public class HeldItemStatusVisible : Binding
{
    private readonly int slot;

    public HeldItemStatusVisible(int value, string name, int slot) : base(value, name)
    {
        this.slot = slot;
    }

    public override string GetCurrentValue(EntityPlayer player)
    {
        return HeldItemClusterUtil.StatusVisible(player, slot) ? "true" : "false";
    }
}

public class HeldItemStatusAtlas : Binding
{
    private readonly int slot;

    public HeldItemStatusAtlas(int value, string name, int slot) : base(value, name)
    {
        this.slot = slot;
    }

    public override string GetCurrentValue(EntityPlayer player)
    {
        return HeldItemClusterUtil.StatusAtlas(player, slot);
    }
}

public class HeldItemStatusColor : Binding
{
    private readonly int slot;

    public HeldItemStatusColor(int value, string name, int slot) : base(value, name)
    {
        this.slot = slot;
    }

    public override string GetCurrentValue(EntityPlayer player)
    {
        return HeldItemClusterUtil.StatusColor(player, slot);
    }
}

public class HeldItemPaintColor : Binding
{
    public HeldItemPaintColor(int value, string name) : base(value, name)
    {
    }

    public override string GetCurrentValue(EntityPlayer player)
    {
        return HeldItemClusterUtil.PaintColor(player);
    }
}

public class HeldItemPaintVisible : Binding
{
    public HeldItemPaintVisible(int value, string name) : base(value, name)
    {
    }

    public override string GetCurrentValue(EntityPlayer player)
    {
        return HeldItemClusterUtil.PaintVisible(player) ? "true" : "false";
    }
}

internal static class HeldItemClusterUtil
{
    public static ItemClass GetHeldItem(EntityPlayer player)
    {
        if (player == null || player.inventory == null)
        {
            return null;
        }

        ItemValue held = player.inventory.holdingItemItemValue;
        return held == null ? null : held.ItemClass;
    }

    public static bool IsVisible(EntityPlayer player)
    {
        if (player == null || player.IsDead() || player.AttachedToEntity is EntityVehicle)
        {
            return false;
        }

        if (IsHudHidden(player))
        {
            return false;
        }

        ItemClass item = GetHeldItem(player);
        if (item == null || item is ItemClassBlock)
        {
            return false;
        }

        string name = item.Name ?? "";
        if (name.StartsWith("meleeHand", StringComparison.Ordinal))
        {
            return false;
        }

        if (item.IsGun() || item.IsDynamicMelee())
        {
            return true;
        }

        ItemAction[] actions = item.Actions;
        if (actions == null)
        {
            return false;
        }

        for (int i = 0; i < actions.Length; i++)
        {
            ItemAction action = actions[i];
            if (action is ItemActionDynamic || action is ItemActionMelee || action is ItemActionRanged || action is ItemActionLauncher || action is ItemActionThrownWeapon || action is ItemActionRepair || action is ItemActionTextureBlock)
            {
                return true;
            }
        }

        return false;
    }

    public static string FormatFill(float fill)
    {
        if (fill < 0f)
        {
            fill = 0f;
        }
        else if (fill > 1f)
        {
            fill = 1f;
        }

        return fill.ToString("0.###", CultureInfo.InvariantCulture);
    }

    public static int MagazineSize(EntityPlayer player)
    {
        ItemValue held = GetHeldValue(player);
        if (player == null || held == null || held.ItemClass == null || held.ItemClass.Actions == null || held.ItemClass.Actions.Length == 0)
        {
            return 0;
        }

        ItemActionAttack attack = held.ItemClass.Actions[0] as ItemActionAttack;
        if (attack == null)
        {
            return 0;
        }

        int size = (int)EffectManager.GetValue(PassiveEffects.MagazineSize, held, attack.BulletsPerMagazine, player);
        return size > 0 ? size : 0;
    }

    public static float MagazineFill(EntityPlayer player)
    {
        ItemValue held = GetHeldValue(player);
        if (IsTextureTool(held))
        {
            return AmmoBindingUtil.CountLoose(player, "resourcePaint") > 0 ? 1f : 0f;
        }

        int size = MagazineSize(player);
        if (held == null || size <= 0)
        {
            return 0f;
        }

        return held.Meta / (float)size;
    }

    public static bool SpareWellVisible(EntityPlayer player)
    {
        if (IsTextureTool(GetHeldValue(player)))
        {
            return false;
        }

        return MagazineSize(player) > 0;
    }

    public static int LoadedCount(EntityPlayer player)
    {
        ItemValue held = GetHeldValue(player);
        if (held == null)
        {
            return 0;
        }

        if (IsTextureTool(held))
        {
            return AmmoBindingUtil.CountLoose(player, "resourcePaint");
        }

        if (MagazineSize(player) <= 0)
        {
            return 0;
        }

        return held.Meta;
    }

    public static bool LoadedVisible(EntityPlayer player)
    {
        ItemValue held = GetHeldValue(player);
        if (IsTextureTool(held))
        {
            return !PaintActionInfinite(held);
        }

        return MagazineSize(player) > 0;
    }

    private static bool PaintActionInfinite(ItemValue held)
    {
        ItemAction[] actions = held == null || held.ItemClass == null ? null : held.ItemClass.Actions;
        if (actions == null)
        {
            return false;
        }

        for (int i = 0; i < actions.Length; i++)
        {
            ItemActionTextureBlock paint = actions[i] as ItemActionTextureBlock;
            if (paint != null && !paint.bRemoveTexture && paint.InfiniteAmmo)
            {
                return true;
            }
        }

        return false;
    }

    public static string LoadedIcon(EntityPlayer player)
    {
        if (IsTextureTool(GetHeldValue(player)))
        {
            ItemClass paint = ItemClass.GetItemClass("resourcePaint");
            return paint == null ? "ui_game_symbol_hammer" : paint.GetIconName();
        }

        string icon = AmmoBindingUtil.GetCurrentAmmoIconName(player);
        return string.IsNullOrEmpty(icon) ? "ui_game_symbol_hammer" : icon;
    }

    public static int AmmoTypeCount(EntityPlayer player)
    {
        AltAt(player, 0);
        return altCount;
    }

    public static bool AltSelected(EntityPlayer player, int slot)
    {
        return AltAt(player, slot).Selected;
    }

    public static bool DamageVisible(EntityPlayer player)
    {
        ItemClass item = GetHeldItem(player);
        if (item == null || !IsVisible(player))
        {
            return false;
        }

        if (PaintData(player) != null)
        {
            return false;
        }

        return item.IsGun() || item.IsDynamicMelee();
    }

    public static int SpareAmmo(EntityPlayer player)
    {
        if (MagazineSize(player) <= 0)
        {
            return 0;
        }

        AmmoBindingUtil.GetCurrentAmmoInfo(player, out ItemValue ammoItemValue, out int spare);
        if (ammoItemValue == null || spare < 0)
        {
            return 0;
        }

        return spare;
    }

    public static int SpareClips(EntityPlayer player)
    {
        int size = MagazineSize(player);
        if (size <= 0)
        {
            return 0;
        }

        int clips = SpareAmmo(player) / size;
        return clips > 0 ? clips : 0;
    }

    public static float SpareClipFill(EntityPlayer player)
    {
        int clips = SpareClips(player);
        if (clips > 4)
        {
            clips = 4;
        }

        return clips / 4f;
    }

    public static float DurabilityFill(EntityPlayer player)
    {
        ItemValue held = GetHeldValue(player);
        if (held == null || held.MaxUseTimes <= 0)
        {
            return 0f;
        }

        return held.PercentUsesLeft;
    }

    public static bool IsSpriteBinding(string bindingName)
    {
        if (string.IsNullOrEmpty(bindingName))
        {
            return false;
        }

        if (string.Equals(bindingName, "HeldItemIcon", StringComparison.OrdinalIgnoreCase) || string.Equals(bindingName, "HeldItemWeaponIcon", StringComparison.OrdinalIgnoreCase) || string.Equals(bindingName, "HeldItemLoadedIcon", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return bindingName.StartsWith("HeldItemAltAmmo", StringComparison.OrdinalIgnoreCase) && bindingName.EndsWith("Icon", StringComparison.OrdinalIgnoreCase);
    }

    public static string AltIcon(EntityPlayer player, int slot)
    {
        AltAmmo alt = AltAt(player, slot);
        return string.IsNullOrEmpty(alt.Icon) ? "ui_game_symbol_hammer" : alt.Icon;
    }

    public static int AltCount(EntityPlayer player, int slot)
    {
        return AltAt(player, slot).Count;
    }

    public static bool AltVisible(EntityPlayer player, int slot)
    {
        return AltAt(player, slot).Visible;
    }

    public static string Damage(EntityPlayer player, PassiveEffects effect)
    {
        ItemValue held = GetHeldValue(player);
        if (player == null || held == null || held.ItemClass == null)
        {
            return "0";
        }

        string listed = ListedShot(player, held, effect);
        if (effect == PassiveEffects.EntityDamage)
        {
            return EntityShot(player, held, listed);
        }

        return string.IsNullOrEmpty(listed) ? BlockShot(player, held) : listed;
    }

    /// <summary>
    /// One pellet is the listed shot. More than one pellet is a shotgun shell: the total, then the pellet math.
    /// </summary>
    private static string EntityShot(EntityPlayer player, ItemValue held, string listed)
    {
        if (string.IsNullOrEmpty(listed))
        {
            return "0";
        }

        int pellets = PelletCount(player, held);
        if (pellets <= 1)
        {
            return listed;
        }

        float per;
        if (!float.TryParse(listed, NumberStyles.Float, CultureInfo.InvariantCulture, out per))
        {
            return listed;
        }

        float total = per * pellets;
        return total.ToString("0.#", CultureInfo.InvariantCulture) + " (" + listed + " x " + pellets.ToString(CultureInfo.InvariantCulture) + ")";
    }

    private static int PelletCount(EntityPlayer player, ItemValue held)
    {
        float rays = EffectManager.GetValue(PassiveEffects.RoundRayCount, held, 1f, player);
        int count = (int)rays;
        return count < 1 ? 1 : count;
    }

    /// <summary>
    /// Gun display lists do not include block damage. That number is on the loaded ammo, and the held item already includes it.
    /// </summary>
    private static string BlockShot(EntityPlayer player, ItemValue held)
    {
        ItemAction[] actions = held.ItemClass.Actions;
        if (actions == null)
        {
            return "0";
        }

        for (int i = 0; i < actions.Length; i++)
        {
            if (!(actions[i] is ItemActionAttack))
            {
                continue;
            }

            FastTags<TagGroup.Global> tags = i == 0 ? ItemActionAttack.PrimaryTag : ItemActionAttack.SecondaryTag;
            tags |= held.ItemClass.ItemTags;
            tags |= player.CurrentStanceTag | player.CurrentMovementTag;
            float damage = EffectManager.GetValue(PassiveEffects.BlockDamage, held, 0f, player, null, tags);
            damage *= ItemActionAttack.BlockDamagePercent;
            if (damage <= 0f)
            {
                return "0";
            }

            return damage.ToString("0.#", CultureInfo.InvariantCulture);
        }

        return "0";
    }

    private struct StatusRow
    {
        public string Text;
        public string Icon;
        public string Atlas;
        public string Color;
        public bool Visible;
    }

    private const int StatusSlots = 3;
    private static readonly StatusRow[] StatusRows = new StatusRow[StatusSlots];
    private static int statusCount;
    private static int statusFrame = -1;
    private static int statusPlayer = -1;
    private static string paintColor = "";
    private static bool paintVisible;
    private static bool repairLookupDone;
    private static FieldInfo repairCapField;

    public static int StatusCount(EntityPlayer player)
    {
        RefreshStatus(player);
        return statusCount;
    }

    public static string StatusText(EntityPlayer player, int slot)
    {
        RefreshStatus(player);
        return slot >= 0 && slot < statusCount ? StatusRows[slot].Text : "";
    }

    public static string StatusIcon(EntityPlayer player, int slot)
    {
        RefreshStatus(player);
        return slot >= 0 && slot < statusCount ? StatusRows[slot].Icon : "ui_game_symbol_tool";
    }

    public static string StatusAtlas(EntityPlayer player, int slot)
    {
        RefreshStatus(player);
        if (slot < 0 || slot >= statusCount || string.IsNullOrEmpty(StatusRows[slot].Atlas))
        {
            return "UIAtlas";
        }

        return StatusRows[slot].Atlas;
    }

    public static string StatusColor(EntityPlayer player, int slot)
    {
        RefreshStatus(player);
        if (slot < 0 || slot >= statusCount || string.IsNullOrEmpty(StatusRows[slot].Color))
        {
            return "255,255,255,255";
        }

        return StatusRows[slot].Color;
    }

    public static bool StatusVisible(EntityPlayer player, int slot)
    {
        RefreshStatus(player);
        return slot >= 0 && slot < statusCount && StatusRows[slot].Visible;
    }

    public static string PaintColor(EntityPlayer player)
    {
        RefreshStatus(player);
        return string.IsNullOrEmpty(paintColor) ? "255,255,255,255" : paintColor;
    }

    public static bool PaintVisible(EntityPlayer player)
    {
        RefreshStatus(player);
        return paintVisible;
    }

    /// <summary>
    /// Closest row to the cluster is slot 0. Paint shows the short status name, then the sides box. The word Paint is left off. Off says One Side. The cube icon stays on both.
    /// A repair tool shows depth, the upgrade cap, and the vision mode, when Repair Tools Plus is loaded.
    /// Icons match the radial entry for that choice. Depth is the one row with its own icon.
    /// </summary>
    private static void RefreshStatus(EntityPlayer player)
    {
        int frame = Time.frameCount;
        int playerId = player == null ? -1 : player.entityId;
        if (frame == statusFrame && playerId == statusPlayer)
        {
            return;
        }

        statusFrame = frame;
        statusPlayer = playerId;
        statusCount = 0;
        paintColor = "";
        paintVisible = false;
        for (int i = 0; i < StatusRows.Length; i++)
        {
            StatusRows[i] = default(StatusRow);
        }

        if (!IsVisible(player))
        {
            return;
        }

        ItemActionTextureBlock.ItemActionTextureBlockData paint = PaintData(player);
        if (paint != null)
        {
            AddPaint(paint);
            return;
        }

        if (HoldsRepair(player) && RepairCapReady())
        {
            // Depth, upgrade cap, and vision. The pickup list sits above these three rows.
            statusCount += 3;
        }
    }

    private static void AddPaint(ItemActionTextureBlock.ItemActionTextureBlockData paint)
    {
        string modeText;
        string modeIcon;
        switch (paint.paintMode)
        {
            case ItemActionTextureBlock.EnumPaintMode.Multiple:
                modeText = Localization.Get("xuiPaintRollerAGF");
                modeIcon = "ui_game_symbol_paint_roller";
                break;
            case ItemActionTextureBlock.EnumPaintMode.Spray:
                modeText = Localization.Get("xuiSprayGun");
                modeIcon = "ui_game_symbol_paint_spraygun";
                break;
            case ItemActionTextureBlock.EnumPaintMode.Fill:
                modeText = Localization.Get("xuiPaintSurfaceAGF");
                modeIcon = "ui_game_symbol_flood_fill";
                break;
            default:
                modeText = Localization.Get("xuiPaintBrushAGF");
                modeIcon = "ui_game_symbol_paint_brush";
                break;
        }

        AddStatus(modeText, modeIcon);
        AddStatus(
            paint.bPaintAllSides ? Localization.Get("xuiPaintAllSidesAGF") : Localization.Get("xuiPaintOneSideAGF"),
            "ui_game_symbol_paint_allsides");

        paintColor = TextureColor(paint.idx);
        paintVisible = true;
    }

    private static void AddRepair(EntityPlayer player)
    {
        ItemActionRepair repair = RepairAction(player);
        float amount = repair == null ? 0f : repair.GetRepairAmount();
        if (amount <= 100f)
        {
            AddStatus("Surface", "ui_game_symbol_mining");
        }
        else if (amount <= 400f)
        {
            AddStatus("1 deep", "ui_game_symbol_mining");
        }
        else
        {
            AddStatus("2 deep", "ui_game_symbol_mining");
        }

        object cap = repairCapField.GetValue(null);
        string name = cap == null ? "" : cap.ToString();
        string capIcon = "ui_game_symbol_tool";
        string capAtlas = "UIAtlas";
        if (name == "Wood")
        {
            capIcon = "resourceWood";
            capAtlas = "ItemIconAtlas";
        }
        else if (name == "Cobblestone")
        {
            name = "Cobble";
            capIcon = "resourceCobblestones";
            capAtlas = "ItemIconAtlas";
        }
        else if (name == "Concrete")
        {
            capIcon = "resourceConcreteMix";
            capAtlas = "ItemIconAtlas";
        }
        else if (name == "Steel")
        {
            capIcon = "resourceForgedSteel";
            capAtlas = "ItemIconAtlas";
        }

        if (name.Length > 0)
        {
            AddStatus(name, capIcon, capAtlas);
        }
    }

    private static void AddStatus(string text, string icon, string atlas = "UIAtlas", string color = "255,255,255,255")
    {
        if (statusCount >= StatusRows.Length)
        {
            return;
        }

        StatusRows[statusCount].Text = text;
        StatusRows[statusCount].Icon = icon;
        StatusRows[statusCount].Atlas = atlas;
        StatusRows[statusCount].Color = color;
        StatusRows[statusCount].Visible = true;
        statusCount++;
    }

    private static ItemActionTextureBlock.ItemActionTextureBlockData PaintData(EntityPlayer player)
    {
        ItemInventoryData held = player.inventory == null ? null : player.inventory.holdingItemData;
        if (held == null || held.actionData == null)
        {
            return null;
        }

        ItemActionTextureBlock.ItemActionTextureBlockData found = null;
        for (int i = 0; i < held.actionData.Count; i++)
        {
            ItemActionTextureBlock.ItemActionTextureBlockData paint = held.actionData[i] as ItemActionTextureBlock.ItemActionTextureBlockData;
            if (paint != null)
            {
                found = paint;
            }
        }

        return found;
    }

    private static string TextureColor(int idx)
    {
        if (BlockTextureData.list == null || idx < 0 || idx >= BlockTextureData.list.Length)
        {
            return "";
        }

        BlockTextureData texture = BlockTextureData.list[idx];
        if (texture == null)
        {
            return "";
        }

        Color color = Color.gray;
        int textureId = texture.TextureID;
        MeshDescription mesh = MeshDescription.meshes != null && MeshDescription.meshes.Length > 0 ? MeshDescription.meshes[0] : null;
        if (textureId != 0 && mesh != null && mesh.textureAtlas != null && mesh.textureAtlas.uvMapping != null && textureId >= 0 && textureId < mesh.textureAtlas.uvMapping.Length)
        {
            color = mesh.textureAtlas.uvMapping[textureId].color;
        }

        int red = Mathf.RoundToInt(Mathf.Clamp01(color.r) * 255f);
        int green = Mathf.RoundToInt(Mathf.Clamp01(color.g) * 255f);
        int blue = Mathf.RoundToInt(Mathf.Clamp01(color.b) * 255f);
        return red.ToString(CultureInfo.InvariantCulture) + "," + green.ToString(CultureInfo.InvariantCulture) + "," + blue.ToString(CultureInfo.InvariantCulture) + ",255";
    }

    private static bool HoldsRepair(EntityPlayer player)
    {
        return RepairAction(player) != null;
    }

    private static ItemActionRepair RepairAction(EntityPlayer player)
    {
        ItemClass item = GetHeldItem(player);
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

    private static bool RepairCapReady()
    {
        if (repairLookupDone)
        {
            return repairCapField != null;
        }

        repairLookupDone = true;
        Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
        for (int i = 0; i < assemblies.Length; i++)
        {
            Type settings = assemblies[i].GetType("RepairToolsPlus.RepairToolsSettings");
            if (settings == null)
            {
                continue;
            }

            repairCapField = settings.GetField("CurrentCap", BindingFlags.Public | BindingFlags.Static);
            break;
        }

        return repairCapField != null;
    }

    private static string ColorText(Color color)
    {
        int red = Mathf.RoundToInt(Mathf.Clamp01(color.r) * 255f);
        int green = Mathf.RoundToInt(Mathf.Clamp01(color.g) * 255f);
        int blue = Mathf.RoundToInt(Mathf.Clamp01(color.b) * 255f);
        int alpha = Mathf.RoundToInt(Mathf.Clamp01(color.a) * 255f);
        if (alpha <= 0)
        {
            alpha = 255;
        }

        return red.ToString(CultureInfo.InvariantCulture) + "," + green.ToString(CultureInfo.InvariantCulture) + "," + blue.ToString(CultureInfo.InvariantCulture) + "," + alpha.ToString(CultureInfo.InvariantCulture);
    }

    public static string WeaponIcon(EntityPlayer player)
    {
        ItemClass item = GetHeldItem(player);
        if (item == null)
        {
            return "ui_game_symbol_tool";
        }

        if (item.HasAnyTags(ToolTags))
        {
            return "ui_game_symbol_tool";
        }

        if (item.HasAnyTags(ShotgunTags))
        {
            return "ui_game_symbol_shotgun";
        }

        if (item.HasAnyTags(MachineGunTags))
        {
            return "ui_game_symbol_rifle";
        }

        if (item.HasAnyTags(RifleTags))
        {
            return "ui_game_symbol_long_shot";
        }

        if (item.HasAnyTags(HandgunTags))
        {
            return "ui_game_symbol_pistol";
        }

        if (item.HasAnyTags(ArcheryTags))
        {
            return "ui_game_symbol_archery";
        }

        if (item.HasAnyTags(SpearTags))
        {
            return "ui_game_symbol_spear";
        }

        if (item.HasAnyTags(SledgeTags))
        {
            return "ui_game_symbol_sledge";
        }

        if (item.HasAnyTags(ClubTags))
        {
            return "ui_game_symbol_club";
        }

        if (item.HasAnyTags(KnifeTags))
        {
            return "ui_game_symbol_knife";
        }

        if (item.HasAnyTags(KnuckleTags))
        {
            return "ui_game_symbol_boxer";
        }

        if (item.HasAnyTags(BatonTags))
        {
            return "ui_game_symbol_electric_power";
        }

        if (item.IsGun())
        {
            return "ui_game_symbol_pistol";
        }

        return "ui_game_symbol_melee";
    }

    public static string DurabilityColor(EntityPlayer player)
    {
        ItemValue held = GetHeldValue(player);
        if (held == null || held.MaxUseTimes <= 0)
        {
            return "255,255,255,255";
        }

        if (held.Quality <= 0)
        {
            return "70,155,175,255";
        }

        Color32 color = QualityInfo.GetQualityColor(held.Quality);
        return color.r + "," + color.g + "," + color.b + ",255";
    }

    private static ItemValue GetHeldValue(EntityPlayer player)
    {
        if (player == null || player.inventory == null)
        {
            return null;
        }

        return player.inventory.holdingItemItemValue;
    }

    private static bool IsHudHidden(EntityPlayer player)
    {
        EntityPlayerLocal localPlayer = player as EntityPlayerLocal;
        if (localPlayer == null)
        {
            return false;
        }

        LocalPlayerUI ui = LocalPlayerUI.GetUIForPlayer(localPlayer);
        if (ui == null || ui.windowManager == null)
        {
            return false;
        }

        if (ui.windowManager.IsFullHUDDisabled())
        {
            return true;
        }

        bool inMenu = ui.xui != null && ui.xui.DragAndDropWindow != null && ui.xui.DragAndDropWindow.InMenu;
        return !inMenu && ui.windowManager.IsHUDPartialHidden();
    }

    private struct AltAmmo
    {
        public string Icon;
        public int Count;
        public bool Visible;
        public bool Selected;
    }

    private static readonly AltAmmo[] AltSlots = new AltAmmo[9];
    private static int altCount;
    private static int altFrame = -1;
    private static int altPlayer = -1;

    private static readonly FastTags<TagGroup.Global> ToolTags = FastTags<TagGroup.Global>.Parse("tool,motorTool,miningTool,repairTool");
    private static readonly FastTags<TagGroup.Global> ShotgunTags = FastTags<TagGroup.Global>.Parse("shotgun,shotgunSkill,perkBoomstick");
    private static readonly FastTags<TagGroup.Global> MachineGunTags = FastTags<TagGroup.Global>.Parse("machinegunSkill,perkMachineGunner");
    private static readonly FastTags<TagGroup.Global> RifleTags = FastTags<TagGroup.Global>.Parse("rifleSkill,perkDeadEye");
    private static readonly FastTags<TagGroup.Global> HandgunTags = FastTags<TagGroup.Global>.Parse("handgunSkill,perkGunslinger,pistol,revolver");
    private static readonly FastTags<TagGroup.Global> ArcheryTags = FastTags<TagGroup.Global>.Parse("bowSkill,perkArchery,archery,bow,crossbow");
    private static readonly FastTags<TagGroup.Global> SpearTags = FastTags<TagGroup.Global>.Parse("spearSkill,perkJavelinMaster");
    private static readonly FastTags<TagGroup.Global> SledgeTags = FastTags<TagGroup.Global>.Parse("sledge,sledgeSkill,perkSkullCrusher");
    private static readonly FastTags<TagGroup.Global> ClubTags = FastTags<TagGroup.Global>.Parse("club,clubSkill,perkPummelPete");
    private static readonly FastTags<TagGroup.Global> KnifeTags = FastTags<TagGroup.Global>.Parse("knife,bladeSkill,perkDeepCuts");
    private static readonly FastTags<TagGroup.Global> KnuckleTags = FastTags<TagGroup.Global>.Parse("knuckleSkill,perkBrawler");
    private static readonly FastTags<TagGroup.Global> BatonTags = FastTags<TagGroup.Global>.Parse("stunBaton,perkElectrocutioner");

    private static AltAmmo AltAt(EntityPlayer player, int slot)
    {
        if (slot < 0 || slot >= AltSlots.Length)
        {
            return default(AltAmmo);
        }

        int frame = Time.frameCount;
        int playerId = player == null ? -1 : player.entityId;
        if (frame != altFrame || playerId != altPlayer)
        {
            FillAlts(player);
            altFrame = frame;
            altPlayer = playerId;
            HeldItemPickupOffset.Apply(player);
        }

        return AltSlots[slot];
    }

    private static void FillAlts(EntityPlayer player)
    {
        altCount = 0;
        for (int i = 0; i < AltSlots.Length; i++)
        {
            AltSlots[i] = default(AltAmmo);
        }

        ItemValue held = GetHeldValue(player);
        if (player == null || held == null || held.ItemClass == null || held.ItemClass.Actions == null || held.ItemClass.Actions.Length == 0)
        {
            return;
        }

        ItemActionAttack attack = held.ItemClass.Actions[0] as ItemActionAttack;
        string[] names = attack == null ? null : attack.MagazineItemNames;
        if (names == null || names.Length < 2 || !HasSpareAmmo(names))
        {
            return;
        }

        int selected = AmmoIndex(held);
        if (selected < 0 || selected >= names.Length)
        {
            selected = 0;
        }

        int slot = 0;
        for (int i = 0; i < names.Length && slot < AltSlots.Length; i++)
        {
            if (string.IsNullOrEmpty(names[i]) || !IsAmmoItem(names[i]))
            {
                continue;
            }

            ItemClass ammo = ItemClass.GetItemClass(names[i]);
            AltSlots[slot] = new AltAmmo
            {
                Icon = ammo == null ? "ui_game_symbol_hammer" : ammo.GetIconName(),
                Count = AmmoBindingUtil.CountLoose(player, names[i]),
                Visible = true,
                Selected = i == selected
            };
            slot++;
        }

        altCount = slot;
    }

    private static bool IsTextureTool(ItemValue held)
    {
        ItemAction[] actions = held == null || held.ItemClass == null ? null : held.ItemClass.Actions;
        if (actions == null)
        {
            return false;
        }

        for (int i = 0; i < actions.Length; i++)
        {
            if (actions[i] is ItemActionTextureBlock)
            {
                return true;
            }
        }

        return false;
    }

    private static readonly FastTags<TagGroup.Global> SecondaryTags = FastTags<TagGroup.Global>.Parse("secondary");

    /// <summary>
    /// Same number the item window lists for one shot. That value already includes the held weapon, its ammo, quality, mods, and perks. It is the in-range shot, before a head hit adds extra.
    /// </summary>
    private static string ListedShot(EntityPlayer player, ItemValue held, PassiveEffects effect)
    {
        UIDisplayInfoManager manager = UIDisplayInfoManager.Current;
        if (manager == null || string.IsNullOrEmpty(held.ItemClass.DisplayType))
        {
            return "";
        }

        ItemDisplayEntry display = manager.GetDisplayStatsForTag(held.ItemClass.DisplayType);
        if (display == null || display.DisplayStats == null)
        {
            return "";
        }

        DisplayInfoEntry chosen = null;
        for (int i = 0; i < display.DisplayStats.Count; i++)
        {
            DisplayInfoEntry entry = display.DisplayStats[i];
            if (entry == null || entry.StatType != effect)
            {
                continue;
            }

            if (!entry.Tags.IsEmpty && entry.Tags.Test_AnySet(SecondaryTags))
            {
                continue;
            }

            chosen = entry;
            break;
        }

        EntityPlayerLocal local = player as EntityPlayerLocal;
        if (chosen == null || local == null)
        {
            return "";
        }

        string text = XUiM_ItemStack.GetStatItemValueTextWithCompareInfo(held, ItemValue.None, local, chosen);
        return PlainNumber(text);
    }

    private static bool HasSpareAmmo(string[] names)
    {
        int ammoTypes = 0;
        for (int i = 0; i < names.Length; i++)
        {
            if (IsAmmoItem(names[i]))
            {
                ammoTypes++;
            }
        }

        return ammoTypes >= 2;
    }

    private static bool IsAmmoItem(string name)
    {
        return !string.IsNullOrEmpty(name) && name.StartsWith("ammo", StringComparison.OrdinalIgnoreCase);
    }

    private static string PlainNumber(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return "";
        }

        System.Text.StringBuilder builder = new System.Text.StringBuilder(text.Length);
        bool skipping = false;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c == '[')
            {
                skipping = true;
                continue;
            }

            if (skipping)
            {
                if (c == ']')
                {
                    skipping = false;
                }

                continue;
            }

            if ((c >= '0' && c <= '9') || c == '.' || c == '-')
            {
                builder.Append(c);
                continue;
            }

            if (builder.Length > 0)
            {
                break;
            }
        }

        return builder.Length == 0 ? "" : builder.ToString();
    }

    private static int AmmoIndex(ItemValue held)
    {
        if (held == null)
        {
            return 0;
        }

        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        PropertyInfo property = typeof(ItemValue).GetProperty("SelectedAmmoTypeIndex", flags);
        if (property != null)
        {
            object value = property.GetValue(held, null);
            return value == null ? 0 : Convert.ToInt32(value);
        }

        FieldInfo field = typeof(ItemValue).GetField("SelectedAmmoTypeIndex", flags);
        if (field != null)
        {
            object value = field.GetValue(held);
            return value == null ? 0 : Convert.ToInt32(value);
        }

        return 0;
    }
}
