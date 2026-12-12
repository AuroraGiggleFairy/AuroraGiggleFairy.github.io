using System;
using System.Collections.Generic;
using System.Reflection;
using Platform;
using UnityEngine;

namespace EnhancedAGF.SortingCart
{
    public static class SortingCartClient
    {
        private const string ProtocolCVar = ".agfSortingCartProtocol";
        private static readonly FastTags<TagGroup.Global> CartTag = FastTags<TagGroup.Global>.Parse("sortingcart");

        private delegate bool CanSortFromBagDel(EntityPlayer player, Vector3i origin);
        private delegate int SortPlayerBagDel(EntityPlayer player);
        private delegate int SortEntityBagDel(Entity sourceEntity, Bag sourceBag, EntityPlayer player);
        private delegate void RequestBackpackDel(EntityPlayer player);
        private delegate void RequestEntityDel(Entity sourceEntity, EntityPlayer player);

        private static bool s_resolved;
        private static CanSortFromBagDel s_canSortFromBag;
        private static SortPlayerBagDel s_sortPlayerBag;
        private static SortEntityBagDel s_sortEntityBag;
        private static RequestBackpackDel s_requestBackpack;
        private static RequestEntityDel s_requestEntity;

        private static float s_lastCheckTime = -1f;
        private static Vector3i s_lastCheckPos;
        private static bool s_lastCheckResult;
        private static bool s_scanActive;
        private static bool s_checkPending;
        private static EntityPlayer s_checkPlayer;
        private static Vector3i s_checkOrigin;
        private static float s_scanDoneAt = -10f;
        private static Vector3i s_scanOrigin;
        private static EntityPlayer s_scanPlayer;
        private static PlatformUserIdentifierAbs s_scanPlayerId;
        private static readonly List<Vector3i> s_claimCenters = new List<Vector3i>();
        private static int s_radius;
        private static int s_minX, s_maxX, s_minZ, s_maxZ;
        private static int s_cx, s_cz, s_minCx, s_maxCx, s_minCz, s_maxCz;

        public static bool IsSortingCartAvailable()
        {
            EnsureResolved();
            if (s_canSortFromBag != null)
                return true;

            ConnectionManager manager = SingletonMonoBehaviour<ConnectionManager>.Instance;
            if (manager != null && !manager.IsServer)
                return true;

            EntityPlayer player = GameManager.Instance?.World?.GetPrimaryPlayer();
            if (player != null && player.Buffs != null && player.Buffs.HasCustomVar(ProtocolCVar))
                return true;

            return false;
        }

        private static int workstationFrame = -1;
        private static bool workstationShowing;

        private static bool WorkstationShowing(XUi xui)
        {
            int frame = Time.frameCount;
            if (workstationFrame == frame)
                return workstationShowing;

            workstationFrame = frame;
            workstationShowing = false;
            if (xui?.WindowGroups == null)
                return false;

            for (int i = 0; i < xui.WindowGroups.Count; i++)
            {
                XUiWindowGroup group = xui.WindowGroups[i];
                if (group != null && group.isShowing && group.Controller is XUiC_WorkstationWindowGroup)
                {
                    workstationShowing = true;
                    break;
                }
            }

            return workstationShowing;
        }

        private static void EnsureResolved()
        {
            if (s_resolved)
                return;

            s_resolved = true;
            Type apiType = ScreamerAlertEnhancedGate.FindLoadedType("SortingCart.SortingCartApi");
            if (apiType == null)
                return;

            MethodInfo canSort = apiType.GetMethod("CanSortFromBag", BindingFlags.Public | BindingFlags.Static);
            if (canSort != null)
                s_canSortFromBag = (CanSortFromBagDel)Delegate.CreateDelegate(typeof(CanSortFromBagDel), canSort);

            MethodInfo sortPlayer = apiType.GetMethod("SortPlayerBag", BindingFlags.Public | BindingFlags.Static);
            if (sortPlayer != null)
                s_sortPlayerBag = (SortPlayerBagDel)Delegate.CreateDelegate(typeof(SortPlayerBagDel), sortPlayer);

            MethodInfo sortEntity = apiType.GetMethod("SortEntityBag", BindingFlags.Public | BindingFlags.Static);
            if (sortEntity != null)
                s_sortEntityBag = (SortEntityBagDel)Delegate.CreateDelegate(typeof(SortEntityBagDel), sortEntity);

            MethodInfo requestBackpack = apiType.GetMethod("RequestSortBackpack", BindingFlags.Public | BindingFlags.Static);
            if (requestBackpack != null)
                s_requestBackpack = (RequestBackpackDel)Delegate.CreateDelegate(typeof(RequestBackpackDel), requestBackpack);

            MethodInfo requestEntity = apiType.GetMethod("RequestSortEntity", BindingFlags.Public | BindingFlags.Static);
            if (requestEntity != null)
                s_requestEntity = (RequestEntityDel)Delegate.CreateDelegate(typeof(RequestEntityDel), requestEntity);
        }

        public static bool CanSortForControls(XUiC_ContainerStandardControls controls)
        {
            if (controls == null)
                return false;

            if (!IsVehicleOrDroneStorage(controls) && !IsOwnInventory(controls))
                return false;

            if (!IsSortingCartAvailable())
                return false;

            EntityPlayer player = controls.xui?.playerUI?.entityPlayer;
            if (player == null)
                return false;

            Vector3i origin;
            XUiC_BagStorageWindowGroup bagStorage = FindBagStorage(controls);
            if (bagStorage?.Entity != null)
            {
                origin = new Vector3i(bagStorage.Entity.position);
            }
            else
            {
                origin = new Vector3i(player.position);
            }

            if (s_lastCheckTime >= 0f && Near(origin, s_lastCheckPos) && Time.unscaledTime - s_lastCheckTime < 1f)
            {
                return s_lastCheckResult;
            }

            if (!s_checkPending)
            {
                s_checkPlayer = player;
                s_checkOrigin = origin;
                s_checkPending = true;
            }

            return s_lastCheckTime >= 0f && s_lastCheckResult && Near(origin, s_lastCheckPos);
        }

        // Windows are checked for being open every frame (two reads each). Everything else about the cart button waits for a window to be open.
        private static float s_nextHello;
        private static float s_nextAliveCheck;
        private static float s_nextQueueCheck;

        public static void TickCartScan()
        {
            float now = Time.unscaledTime;
            if (now >= s_nextHello)
            {
                s_nextHello = now + 1f;
                SortingCartChat.TryHello();
            }

            bool prune = now >= s_nextAliveCheck;
            if (prune)
                s_nextAliveCheck = now + 2f;

            bool anyShowing = false;
            for (int i = s_buttons.Count - 1; i >= 0; i--)
            {
                CartButton button = s_buttons[i];
                XUiWindowGroup group = button.Controls?.WindowGroup;
                bool showing = group != null && group.isShowing;

                // Closed and already hidden: nothing to do until the window opens (a dead button is dropped on the slow check).
                if (!showing && button.ClosedHandled && !prune)
                    continue;

                if (!ControlsAlive(button.Controls) || button.View == null || button.View.UiTransform == null)
                {
                    s_buttons.RemoveAt(i);
                    continue;
                }

                if (!showing)
                {
                    if (!button.ClosedHandled)
                    {
                        if (button.View.IsVisible)
                            button.View.IsVisible = false;
                        LayoutRow(button);
                        button.LastShow = false;
                        button.ClosedHandled = true;
                    }

                    continue;
                }

                if (button.ClosedHandled)
                {
                    // Just opened: check this button and queue the claim scan now.
                    button.ClosedHandled = false;
                    button.NextEval = 0f;
                    s_nextQueueCheck = 0f;
                }

                anyShowing = true;
                try
                {
                    ApplyButtonVisible(button, now);
                }
                catch (Exception)
                {
                    s_buttons.RemoveAt(i);
                }
            }

            // Inventory closed: no claim scan and no window checks.
            if (!anyShowing)
            {
                s_checkPending = false;
                s_scanActive = false;
                return;
            }

            QueueScanIfInventoryOpen();

            if (s_checkPending && !s_scanActive)
            {
                s_checkPending = false;
                if (s_checkPlayer != null)
                    RequestCartScan(s_checkPlayer, s_checkOrigin);
                else
                {
                    s_lastCheckResult = false;
                    s_lastCheckTime = Time.unscaledTime;
                }
            }

            if (s_scanActive)
                StepCartScan();
        }

        private static bool ControlsAlive(XUiC_ContainerStandardControls controls)
        {
            if (controls == null)
                return false;

            try
            {
                XUiView view = controls.ViewComponent;
                if (view != null && view.UiTransform == null)
                    return false;

                XUi xui = controls.xui;
                if (xui == null || xui.playerUI == null)
                    return false;

                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static void QueueScanIfInventoryOpen()
        {
            if (s_checkPending || s_scanActive)
                return;

            // Looked at four times a second (and at once when a window opens), not every frame.
            float now = Time.unscaledTime;
            if (now < s_nextQueueCheck)
                return;

            s_nextQueueCheck = now + 0.25f;

            for (int i = 0; i < s_buttons.Count; i++)
            {
                XUiC_ContainerStandardControls controls = s_buttons[i].Controls;
                if (controls.WindowGroup == null || !controls.WindowGroup.isShowing)
                    continue;

                EntityPlayer player = controls.xui?.playerUI?.entityPlayer;
                if (player == null)
                    continue;

                Vector3i origin;
                XUiC_BagStorageWindowGroup bagStorage = FindBagStorage(controls);
                if (bagStorage?.Entity != null)
                    origin = new Vector3i(bagStorage.Entity.position);
                else
                    origin = new Vector3i(player.position);

                if (s_lastCheckTime >= 0f && Near(origin, s_lastCheckPos) && Time.unscaledTime - s_lastCheckTime < 1f)
                    return;

                if (!IsVehicleOrDroneStorage(controls) && !IsOwnInventory(controls))
                    continue;

                s_checkPlayer = player;
                s_checkOrigin = origin;
                s_checkPending = true;
                return;
            }
        }

        private static void RequestCartScan(EntityPlayer player, Vector3i origin)
        {
            if (s_scanActive && Near(origin, s_scanOrigin))
                return;
            if (Time.unscaledTime - s_scanDoneAt < 3f && Near(origin, s_scanOrigin))
                return;

            s_scanOrigin = origin;
            s_scanPlayer = player;
            s_scanActive = false;

            World world = GameManager.Instance?.World;
            PersistentPlayerList players = GameManager.Instance?.persistentPlayers;
            PersistentPlayerData playerData = players?.GetPlayerDataFromEntityID(player.entityId);
            if (world == null || players?.Players == null || playerData == null)
            {
                FinishCartScan(false);
                return;
            }

            int size = GameStats.GetInt(EnumGameStats.LandClaimSize);
            if (size < 1) size = GamePrefs.GetInt(EnumGamePrefs.LandClaimSize);
            if (size < 1) size = 1;
            s_radius = (size % 2 == 1 ? size - 1 : size) / 2;
            if (s_radius < 1) s_radius = 1;

            s_minX = int.MaxValue;
            s_maxX = int.MinValue;
            s_minZ = int.MaxValue;
            s_maxZ = int.MinValue;
            s_claimCenters.Clear();
            bool any = false;
            foreach (KeyValuePair<PlatformUserIdentifierAbs, PersistentPlayerData> kvp in players.Players)
            {
                PersistentPlayerData owner = kvp.Value;
                if (owner == null || !world.IsLandProtectionValidForPlayer(owner))
                    continue;
                bool allowed = (owner.PrimaryId != null && owner.PrimaryId.Equals(playerData.PrimaryId))
                    || owner.IsAlly(playerData)
                    || (player.Party != null && player.Party.ContainsMember(owner.EntityId));
                if (!allowed)
                    continue;
                var blocks = owner.GetLandProtectionBlocks();
                if (blocks == null)
                    continue;
                foreach (Vector3i pos in blocks)
                {
                    if (pos.x < origin.x - s_radius || pos.x > origin.x + s_radius || pos.z < origin.z - s_radius || pos.z > origin.z + s_radius)
                        continue;
                    any = true;
                    s_claimCenters.Add(pos);
                    s_minX = Mathf.Min(s_minX, pos.x - s_radius);
                    s_maxX = Mathf.Max(s_maxX, pos.x + s_radius);
                    s_minZ = Mathf.Min(s_minZ, pos.z - s_radius);
                    s_maxZ = Mathf.Max(s_maxZ, pos.z + s_radius);
                }
            }

            if (!any && world.IsMyLandProtectedBlock(origin, playerData))
            {
                any = true;
                s_claimCenters.Add(origin);
                s_minX = origin.x - s_radius;
                s_maxX = origin.x + s_radius;
                s_minZ = origin.z - s_radius;
                s_maxZ = origin.z + s_radius;
            }

            if (!any)
            {
                FinishCartScan(false);
                return;
            }

            s_minCx = s_minX >> 4;
            s_maxCx = s_maxX >> 4;
            s_minCz = s_minZ >> 4;
            s_maxCz = s_maxZ >> 4;
            s_cx = s_minCx;
            s_cz = s_minCz;
            s_scanPlayerId = playerData.PrimaryId;
            s_scanActive = true;
        }

        private static void StepCartScan()
        {
            World world = GameManager.Instance?.World;
            if (world == null || s_scanPlayer == null)
            {
                FinishCartScan(false);
                return;
            }

            if (world.GetChunkFromWorldPos(s_cx << 4, 128, s_cz << 4) is Chunk chunk)
            {
                DictionaryList<Vector3i, TileEntity> tes = chunk.GetTileEntities();
                if (tes?.dict != null)
                {
                    foreach (KeyValuePair<Vector3i, TileEntity> kvp in tes.dict)
                    {
                        TileEntity te = kvp.Value;
                        if (te == null)
                            continue;
                        Vector3i pos = te.ToWorldPos();
                        if (!InsideScannedClaim(pos))
                            continue;
                        Block block = te.blockValue.Block;
                        if (block == null || !block.Tags.Test_AnySet(CartTag))
                            continue;
                        ILockable lockable = te is TileEntityComposite comp ? comp.GetFeature<TEFeatureLockable>() : te as ILockable;
                        if (lockable != null && lockable.IsLocked())
                        {
                            PlatformUserIdentifierAbs owner = lockable.GetOwner();
                            bool allowed = s_scanPlayerId != null
                                && (lockable.IsUserAllowed(s_scanPlayerId)
                                    || lockable.IsOwner(s_scanPlayerId)
                                    || owner != null && owner.Equals(s_scanPlayerId));
                            if (!allowed)
                                continue;
                        }
                        FinishCartScan(true);
                        return;
                    }
                }
            }

            s_cz++;
            if (s_cz > s_maxCz)
            {
                s_cz = s_minCz;
                s_cx++;
            }
            if (s_cx > s_maxCx)
                FinishCartScan(false);
        }

        private static void FinishCartScan(bool found)
        {
            s_scanActive = false;
            s_scanDoneAt = Time.unscaledTime;
            s_lastCheckResult = found;
            s_lastCheckPos = s_scanOrigin;
            s_lastCheckTime = s_scanDoneAt;
        }

        private static bool InsideScannedClaim(Vector3i pos)
        {
            for (int i = 0; i < s_claimCenters.Count; i++)
            {
                Vector3i claim = s_claimCenters[i];
                if (pos.x >= claim.x - s_radius && pos.x <= claim.x + s_radius
                    && pos.z >= claim.z - s_radius && pos.z <= claim.z + s_radius)
                    return true;
            }

            return false;
        }

        private static bool Near(Vector3i a, Vector3i b)
        {
            int dx = a.x > b.x ? a.x - b.x : b.x - a.x;
            int dz = a.z > b.z ? a.z - b.z : b.z - a.z;
            return dx <= 8 && dz <= 8;
        }

        private sealed class RowSlot
        {
            public XUiView Mover;
            public XUiView Shown;
            public int BaseX;
            public int BaseY;
        }

        private sealed class CartButton
        {
            public XUiC_ContainerStandardControls Controls;
            public XUiView View;
            public List<RowSlot> Row;
            public int LayoutSig = int.MinValue;
            public bool ClosedHandled;
            public bool LastShow;
            public float NextEval;
            public float ScanStamp = float.NaN;
        }

        private static readonly List<CartButton> s_buttons = new List<CartButton>();

        public static void RegisterControls(XUiC_ContainerStandardControls controls)
        {
            if (controls == null)
                return;

            for (int i = 0; i < s_buttons.Count; i++)
            {
                if (s_buttons[i].Controls == controls)
                    return;
            }

            XUiView view = controls.GetChildById("btnSortingCartSort")?.ViewComponent;
            if (view == null)
                return;

            s_buttons.Add(new CartButton { Controls = controls, View = view });
        }

        // The cart button is worked out when the window opens, when a claim scan finishes, and five times a second after that.
        // Every frame only the saved answer is kept on the button (one compare).
        private static void ApplyButtonVisible(CartButton button, float now)
        {
            XUiC_ContainerStandardControls controls = button.Controls;
            XUiView view = button.View;
            if (view == null || view.UiTransform == null)
                return;

            if (now >= button.NextEval || button.ScanStamp != s_lastCheckTime)
            {
                button.NextEval = now + 0.2f;
                button.ScanStamp = s_lastCheckTime;
                button.LastShow = controls.WindowGroup != null
                    && controls.WindowGroup.isShowing
                    && !StorageLaptopOpen(controls.xui)
                    && (IsVehicleOrDroneStorage(controls) || IsOwnInventory(controls))
                    && s_lastCheckTime >= 0f
                    && s_lastCheckResult;

                if (view.IsVisible != button.LastShow)
                    view.IsVisible = button.LastShow;

                LayoutRow(button);
                return;
            }

            if (view.IsVisible != button.LastShow)
                view.IsVisible = button.LastShow;
        }

        private static readonly string[] RowButtonIds =
        {
            "btnToggleLockMode",
            "btnSort",
            "btnMoveFillAndSmart",
            "btnMoveAll",
            "btnSortingCartSort"
        };

        private static void LayoutRow(CartButton button)
        {
            // The bag window's row is laid out by the inventory view (InventoryZoom), which reads the HUDPlus spots once.
            // Moving it here first would hand that code shifted spots as if they were the XML ones.
            if (button.Controls?.GetParentByType<XUiC_BackpackWindow>() != null)
                return;

            EnsureRow(button);
            List<RowSlot> row = button.Row;
            if (row == null || row.Count == 0)
                return;

            int sig = 17;
            int visibleCount = 0;
            for (int i = 0; i < row.Count; i++)
            {
                bool on = row[i].Shown != null && row[i].Shown.IsVisible;
                sig = sig * 2 + (on ? 1 : 0);
                if (on)
                    visibleCount++;
            }

            if (sig == button.LayoutSig)
                return;

            button.LayoutSig = sig;
            if (visibleCount == 0 || row.Count == 0)
                return;

            int step = row.Count > 1 ? (row[row.Count - 1].BaseX - row[0].BaseX) / (row.Count - 1) : 0;
            int center = (row[0].BaseX + row[row.Count - 1].BaseX) / 2;
            int start = center - (step * (visibleCount - 1)) / 2;
            int place = 0;
            for (int i = 0; i < row.Count; i++)
            {
                RowSlot slot = row[i];
                if (slot.Shown == null || !slot.Shown.IsVisible || slot.Mover == null)
                    continue;

                int x = start + step * place;
                place++;
                if (slot.Mover.Position.x == x && slot.Mover.Position.y == slot.BaseY)
                    continue;

                slot.Mover.Position = new Vector2i(x, slot.BaseY);
                slot.Mover.SetDirty();
            }
        }

        private static void EnsureRow(CartButton button)
        {
            if (button.Row != null)
                return;

            button.Row = new List<RowSlot>();
            XUiController cart = button.View?.Controller;
            XUiController row = cart?.Parent;
            if (row == null || button.Controls == null)
                return;

            int cartY = button.View.Position.y;
            for (int i = 0; i < RowButtonIds.Length; i++)
            {
                XUiController found = button.Controls.GetChildById(RowButtonIds[i]);
                XUiView shown = found?.ViewComponent;
                if (shown == null)
                    continue;

                XUiView mover = RowMover(found, row, cartY);
                if (mover == null)
                    continue;

                bool exists = false;
                for (int j = 0; j < button.Row.Count; j++)
                {
                    if (button.Row[j].Mover == mover)
                    {
                        exists = true;
                        break;
                    }
                }

                if (exists)
                    continue;

                if (Math.Abs(mover.Position.y - cartY) > 2)
                    continue;

                button.Row.Add(new RowSlot
                {
                    Mover = mover,
                    Shown = shown,
                    BaseX = mover.Position.x,
                    BaseY = mover.Position.y
                });
            }

            button.Row.Sort((a, b) => a.BaseX.CompareTo(b.BaseX));
        }

        private static XUiView RowMover(XUiController found, XUiController row, int cartY)
        {
            XUiController top = found;
            while (top.Parent != null && top.Parent != row)
                top = top.Parent;

            XUiView topView = top?.ViewComponent;
            if (top.Parent == row && topView != null && Math.Abs(topView.Position.y - cartY) <= 2)
                return topView;

            return found.ViewComponent;
        }

        private static bool IsVehicleOrDroneStorage(XUiC_ContainerStandardControls controls)
        {
            XUiC_BagStorageWindowGroup bagStorage = FindBagStorage(controls);
            return bagStorage?.Entity is EntityVehicle || bagStorage?.Entity is EntityDrone;
        }

        private static readonly string[] OtherScreens =
        {
            "looting", "combine", "creative", "questTurnIn",
            "vehicle", "junkDrone", "assemble", "trader", "powersource", "powertrigger",
            "powerrangedtrap", "dewcollector", "dialog", "storageLaptop"
        };

        private static bool IsOwnInventory(XUiC_ContainerStandardControls controls)
        {
            if (controls?.xui == null || FindBagStorage(controls) != null)
                return false;

            GUIWindowManager windows = controls.xui.playerUI?.windowManager;
            if (windows == null)
                return false;

            // The inventory key opens the character page and the backpack together.
            if (!windows.IsWindowOpen("backpack") && !windows.IsWindowOpen("character"))
                return false;

            for (int i = 0; i < OtherScreens.Length; i++)
            {
                if (windows.IsWindowOpen(OtherScreens[i]))
                    return false;
            }

            if (WorkstationShowing(controls.xui))
                return false;

            return true;
        }

        private static bool StorageLaptopOpen(XUi xui)
        {
            GUIWindowManager windows = xui?.playerUI?.windowManager;
            if (windows == null)
                return false;

            // Absent when Storage Laptop is not installed, so the cart button stays available.
            return windows.IsWindowOpen("storageLaptop");
        }

        private static XUiC_BagStorageWindowGroup FindBagStorage(XUiC_ContainerStandardControls controls)
        {
            if (controls == null)
            {
                return null;
            }

            XUiC_BagStorageWindowGroup fromParent = controls.GetParentByType<XUiC_BagStorageWindowGroup>();
            if (fromParent != null)
            {
                return fromParent;
            }

            if (controls.WindowGroup?.Controller is XUiC_BagStorageWindowGroup group)
                return group;

            return null;
        }

        public static void OnSortButtonPressed(XUiC_ContainerStandardControls controls)
        {
            if (controls == null || controls.xui?.playerUI?.entityPlayer == null)
                return;

            if (StorageLaptopOpen(controls.xui))
                return;

            EntityPlayer player = controls.xui.playerUI.entityPlayer;
            if (!CanSortForControls(controls))
            {
                EnsureResolved();
                Vector3i origin = new Vector3i(player.position);
                XUiC_BagStorageWindowGroup bag = FindBagStorage(controls);
                if (bag?.Entity != null)
                    origin = new Vector3i(bag.Entity.position);
                if (s_canSortFromBag == null || !s_canSortFromBag(player, origin))
                    return;
                s_lastCheckResult = true;
            }
            ConnectionManager manager = SingletonMonoBehaviour<ConnectionManager>.Instance;
            bool isServer = manager != null && manager.IsServer;
            XUiC_BagStorageWindowGroup bagStorage = FindBagStorage(controls);
            EnsureResolved();

            if (IsVehicleOrDroneStorage(controls))
            {
                if (bagStorage?.Entity == null || bagStorage.Bag == null)
                    return;

                if (!isServer)
                {
                    SortingCartChat.Request(player, bagStorage.Bag, bagStorage.Entity.entityId);
                    return;
                }

                if (s_requestEntity != null)
                {
                    s_requestEntity(bagStorage.Entity, player);
                }
                else if (isServer && s_sortEntityBag != null)
                {
                    s_sortEntityBag(bagStorage.Entity, bagStorage.Bag, player);
                }

                if (isServer)
                {
                    RefreshEntityBag(bagStorage);
                }

                return;
            }

            if (!isServer)
            {
                SortingCartChat.Request(player, player.bag, 0);
                return;
            }

            if (s_requestBackpack != null)
            {
                s_requestBackpack(player);
            }
            else if (isServer && s_sortPlayerBag != null)
            {
                s_sortPlayerBag(player);
            }
        }

        private static void RefreshEntityBag(XUiC_BagStorageWindowGroup bagStorage)
        {
            if (bagStorage?.Bag == null)
            {
                return;
            }

            XUiC_BagContainer bagCtrl = bagStorage.GetChildByType<XUiC_BagContainer>();
            if (bagCtrl != null)
            {
                bagCtrl.OnBagItemChangedInternal();
            }
            else
            {
                bagStorage.Bag.onBackpackChanged();
            }
        }
    }
}
