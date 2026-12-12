using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;

// Open All Button: adds an Open All action that opens a whole stack of bundles one by one.
public class OpenAllActionInit : IModApi
{
    public void InitMod(Mod _modInstance)
    {
        var harmony = new Harmony("OpenAll.Standalone.OpenAllAction");
        harmony.PatchAll();
    }
}

// Adds the Open All entry to the item action list.
[HarmonyPatch(typeof(XUiC_ItemActionList), "AddActionListEntry")]
public static class XUiC_ItemActionList_AddActionListEntry_OpenAllPatch
{
    public static void Postfix(XUiC_ItemActionList __instance, BaseItemActionEntry actionEntry)
    {
        if (__instance == null || actionEntry == null)
        {
            return;
        }

        if (actionEntry is ItemActionEntryOpenAll)
        {
            return;
        }

        if (!OpenAllActionHelpers.IsOpenAction(actionEntry))
        {
            return;
        }

        if (OpenAllActionHelpers.HasOpenAllEntry(__instance))
        {
            return;
        }

        XUiC_ItemStack stackController = OpenAllActionHelpers.GetStackController(actionEntry);
        if (stackController == null || StackCompat.Count(stackController.ItemStack) <= 0)
        {
            return;
        }

        if (!OpenAllActionHelpers.IsEligibleForOpenAll(stackController))
        {
            return;
        }

        ItemActionEntryOpenAll openAllEntry = new ItemActionEntryOpenAll(stackController, actionEntry);
        __instance.AddActionListEntry(openAllEntry);
        OpenAllActionHelpers.PlaceOpenAllEntryBelowOpen(__instance, openAllEntry, actionEntry);
    }
}

// Runs the Open All queue while the item action list updates.
[HarmonyPatch(typeof(XUiC_ItemActionList), "Update")]
public static class XUiC_ItemActionList_Update_OpenAllQueuePatch
{
    public static void Postfix(XUiC_ItemActionList __instance, float _dt)
    {
        OpenAllActionQueue.Process(__instance);
    }
}

// Backup hook that runs the Open All queue if the list update patch is skipped.
[HarmonyPatch(typeof(XUiController), "Update")]
public static class XUiController_Update_OpenAllQueueFallbackPatch
{
    public static void Postfix(XUiController __instance, float _dt)
    {
        if (__instance is XUiC_ItemActionList actionList)
        {
            OpenAllActionQueue.Process(actionList);
        }
    }
}

// Cancels Open All when the item action list closes.
[HarmonyPatch(typeof(XUiController), "OnClose")]
public static class XUiController_OnClose_OpenAllQueueCancelPatch
{
    public static void Postfix(XUiController __instance)
    {
        if (__instance is XUiC_ItemActionList actionList)
        {
            if (OpenAllActionQueue.IsInternalCloseSuppressed(actionList))
            {
                return;
            }

            OpenAllActionQueue.Cancel(actionList, "item action list closed");
        }
    }
}

// Cancels Open All when the player clicks something else.
[HarmonyPatch(typeof(XUiController), "Pressed")]
public static class XUiController_Pressed_OpenAllQueueCancelPatch
{
    public static void Prefix(XUiController __instance, int _mouseButton)
    {
        if (!OpenAllActionQueue.HasActiveSessions())
        {
            return;
        }

        if (_mouseButton != -1 && _mouseButton != -2)
        {
            return;
        }

        if (__instance == null || OpenAllActionQueue.IsAnyInternalSuppressed())
        {
            return;
        }

        if (!OpenAllActionHelpers.IsInventoryOrContainerController(__instance))
        {
            return;
        }

        if (OpenAllActionHelpers.IsOpenAllActionButtonController(__instance))
        {
            return;
        }

        OpenAllActionQueue.CancelAll("inventory/container UI press while open all active");
    }
}

// Cancels Open All when another item action is used.
[HarmonyPatch(typeof(BaseItemActionEntry), "OnActivated")]
public static class BaseItemActionEntry_OnActivated_OpenAllQueueCancelPatch
{
    public static void Prefix(BaseItemActionEntry __instance)
    {
        if (__instance == null || __instance is ItemActionEntryOpenAll)
        {
            return;
        }

        XUiC_ItemActionList actionList = __instance.ParentActionList ?? OpenAllActionHelpers.FindParentActionList(__instance.ItemController);
        if (actionList == null || OpenAllActionQueue.IsInternalActivationSuppressed(actionList))
        {
            return;
        }

        if (OpenAllActionQueue.IsActiveFor(actionList))
        {
            OpenAllActionQueue.Cancel(actionList, "another action activated");
            OpenAllActionHelpers.SafeRefreshActionList(actionList);
        }
    }
}

// Cancels Open All when a container is sorted.
[HarmonyPatch(typeof(XUiC_ContainerStandardControls), "Sort")]
public static class XUiC_ContainerStandardControls_Sort_OpenAllQueueCancelPatch
{
    public static void Prefix()
    {
        OpenAllActionQueue.CancelAll("container sort pressed");
    }
}

// Cancels Open All when the backpack is sorted.
[HarmonyPatch(typeof(XUiC_BackpackWindow), "BtnSort_OnPress")]
public static class XUiC_BackpackWindow_BtnSort_OnPress_OpenAllQueueCancelPatch
{
    public static void Prefix()
    {
        OpenAllActionQueue.CancelAll("backpack sort pressed");
    }
}

// Cancels Open All when a bag is sorted.
[HarmonyPatch(typeof(XUiC_BagContainer), "btnSort_OnPress")]
public static class XUiC_BagContainer_btnSort_OnPress_OpenAllQueueCancelPatch
{
    public static void Prefix()
    {
        OpenAllActionQueue.CancelAll("bag/container sort pressed");
    }
}

public class ItemActionEntryOpenAll : BaseItemActionEntry
{
    private const string OpenAllLocalizationKey = "lblContextActionOpenAll";
    private const string StopLocalizationKey = "lblContextActionOpenAllStop";
    private const string OpenAllIconName = "store_all_up";
    private readonly BaseItemActionEntry fallbackOpenEntry;

    public ItemActionEntryOpenAll(XUiController itemController, BaseItemActionEntry templateEntry)
        : base(
              itemController,
              OpenAllLocalizationKey,
              OpenAllActionHelpers.BuildPrefixedIconName(templateEntry?.IconName, OpenAllIconName),
              BaseItemActionEntry.GamepadShortCut.DPadLeft,
              templateEntry.SoundName,
              templateEntry.DisabledSound)
    {
          fallbackOpenEntry = templateEntry;
    }

    public override void RefreshEnabled()
    {
        XUiC_ItemActionList actionList = ParentActionList ?? OpenAllActionHelpers.FindParentActionList(ItemController);
        BaseItemActionEntry liveOpenEntry = OpenAllActionHelpers.FindOpenEntry(actionList);
        if (liveOpenEntry != null)
        {
            liveOpenEntry.RefreshEnabled();
        }
        else if (fallbackOpenEntry != null)
        {
            fallbackOpenEntry.RefreshEnabled();
        }

        BaseItemActionEntry openStateEntry = liveOpenEntry ?? fallbackOpenEntry;
        bool canOpen = openStateEntry != null && openStateEntry.Enabled;
        XUiC_ItemStack stackController = ItemController as XUiC_ItemStack ?? OpenAllActionHelpers.GetStackController(fallbackOpenEntry);
        bool isActive = OpenAllActionQueue.IsActiveFor(actionList, stackController);

        OpenAllActionHelpers.SetActionEntryLabel(this, isActive ? StopLocalizationKey : OpenAllLocalizationKey);
        Enabled = isActive || (OpenAllActionHelpers.GetStackCount(ItemController) > 0 && canOpen);
    }

    public override void OnActivated()
    {
        XUiC_ItemActionList actionList = ParentActionList ?? OpenAllActionHelpers.FindParentActionList(ItemController);
        if (actionList == null)
        {
            return;
        }

        BaseItemActionEntry liveOpenEntry = OpenAllActionHelpers.FindOpenEntry(actionList);
        BaseItemActionEntry openStateEntry = liveOpenEntry ?? fallbackOpenEntry;
        if (openStateEntry != null)
        {
            openStateEntry.RefreshEnabled();
        }

        bool isAlreadyActive = OpenAllActionQueue.IsActiveFor(actionList);
        if (!isAlreadyActive && (openStateEntry == null || !openStateEntry.Enabled))
        {
            openStateEntry?.OnDisabledActivate();
            actionList.RefreshActionList();
            return;
        }

        XUiC_ItemStack stackController = ItemController as XUiC_ItemStack ?? OpenAllActionHelpers.GetStackController(fallbackOpenEntry);
        bool started = OpenAllActionQueue.StartOrToggle(actionList, fallbackOpenEntry, stackController);
        if (started)
        {
            OpenAllActionQueue.Process(actionList);
        }

        actionList.RefreshActionList();
    }
}

public static class OpenAllActionQueue
{
    private class OpenAllSession
    {
        public XUiC_ItemActionList ActionList;
        public BaseItemActionEntry FallbackOpenEntry;
        public XUiC_ItemStack StackController;
        public int ItemType;
    }

    private const int MaxOpensPerFrame = 900;
    private const long MaxFrameMilliseconds = 20;
    private static readonly Dictionary<XUiC_ItemActionList, OpenAllSession> ActiveLists = new Dictionary<XUiC_ItemActionList, OpenAllSession>();
    private static readonly HashSet<XUiC_ItemActionList> SuppressedCloseCancel = new HashSet<XUiC_ItemActionList>();
    private static readonly HashSet<XUiC_ItemActionList> SuppressedActivationCancel = new HashSet<XUiC_ItemActionList>();

    public static bool StartOrToggle(XUiC_ItemActionList actionList, BaseItemActionEntry fallbackOpenEntry, XUiC_ItemStack stackController)
    {
        if (actionList == null || stackController == null)
        {
            return false;
        }

        if (IsActiveFor(actionList, stackController))
        {
            Cancel(actionList);
            return false;
        }

        ActiveLists[actionList] = new OpenAllSession
        {
            ActionList = actionList,
            FallbackOpenEntry = fallbackOpenEntry,
            StackController = stackController,
            ItemType = StackCompat.ItemType(stackController.ItemStack)
        };

        return true;
    }

    public static void Cancel(XUiC_ItemActionList actionList, string reason = null)
    {
        if (actionList == null)
        {
            return;
        }

        ActiveLists.Remove(actionList);
    }

    public static bool HasActiveSessions()
    {
        return ActiveLists.Count > 0;
    }

    public static void CancelAll(string reason = null)
    {
        if (ActiveLists.Count == 0)
        {
            return;
        }

        var activeActionLists = new List<XUiC_ItemActionList>(ActiveLists.Keys);
        ActiveLists.Clear();

        for (int index = 0; index < activeActionLists.Count; index++)
        {
            XUiC_ItemActionList actionList = activeActionLists[index];
            if (actionList == null)
            {
                continue;
            }

            OpenAllActionHelpers.SafeRefreshActionList(actionList);
        }
    }

    public static bool IsActiveFor(XUiC_ItemActionList actionList, XUiC_ItemStack stackController)
    {
        if (actionList == null || stackController == null)
        {
            return false;
        }

        OpenAllSession session;
        if (!ActiveLists.TryGetValue(actionList, out session) || session == null)
        {
            return false;
        }

        return session.ItemType == StackCompat.ItemType(stackController.ItemStack);
    }

    public static bool IsActiveFor(XUiC_ItemActionList actionList)
    {
        return actionList != null && ActiveLists.ContainsKey(actionList);
    }

    public static bool IsInternalCloseSuppressed(XUiC_ItemActionList actionList)
    {
        return actionList != null && SuppressedCloseCancel.Contains(actionList);
    }

    public static bool IsInternalActivationSuppressed(XUiC_ItemActionList actionList)
    {
        return actionList != null && SuppressedActivationCancel.Contains(actionList);
    }

    public static bool IsAnyInternalSuppressed()
    {
        return SuppressedCloseCancel.Count > 0 || SuppressedActivationCancel.Count > 0;
    }

    public static void Process(XUiC_ItemActionList actionList)
    {
        if (actionList == null)
        {
            return;
        }

        OpenAllSession session;
        if (!ActiveLists.TryGetValue(actionList, out session) || session == null)
        {
            return;
        }

        ProcessSession(session);
    }

    private static void ProcessSession(OpenAllSession session)
    {
        if (session == null || session.ActionList == null)
        {
            return;
        }

        XUiC_ItemActionList actionList = session.ActionList;

        int opensPerformed = 0;
        Stopwatch stopwatch = Stopwatch.StartNew();

        BaseItemActionEntry initialLiveOpen = OpenAllActionHelpers.FindOpenEntry(actionList);
        BaseItemActionEntry initialOpenEntry = initialLiveOpen ?? session.FallbackOpenEntry;
        XUiC_ItemStack initialStackController = OpenAllActionHelpers.GetStackController(initialOpenEntry) ?? session.StackController;

        int allowedOpensThisFrame = MaxOpensPerFrame;
        if (initialStackController != null)
        {
            int stackCount = StackCompat.Count(initialStackController.ItemStack);
            if (stackCount > 0)
            {
                allowedOpensThisFrame = Math.Min(MaxOpensPerFrame, stackCount);
            }
        }

        for (int index = 0; index < allowedOpensThisFrame; index++)
        {
            OpenAllSession latestSession;
            if (!ActiveLists.TryGetValue(actionList, out latestSession) || latestSession == null)
            {
                return;
            }

            BaseItemActionEntry liveOpenEntry = OpenAllActionHelpers.FindOpenEntry(actionList);
            BaseItemActionEntry openEntry = liveOpenEntry ?? latestSession.FallbackOpenEntry;
            if (openEntry == null)
            {
                ActiveLists.Remove(actionList);
                return;
            }

            XUiC_ItemStack stackController = OpenAllActionHelpers.GetStackController(openEntry) ?? latestSession.StackController;
            if (stackController == null)
            {
                ActiveLists.Remove(actionList);
                return;
            }

            int previousCount = StackCompat.Count(stackController.ItemStack);
            if (previousCount <= 0)
            {
                ActiveLists.Remove(actionList);
                OpenAllActionHelpers.SafeRefreshActionList(actionList);
                return;
            }

            if (!OpenAllActionHelpers.CanAcceptOpenBundleOutputs(stackController))
            {
                ActiveLists.Remove(actionList);
                OpenAllActionHelpers.SafeRefreshActionList(actionList);
                return;
            }

            SuppressedCloseCancel.Add(actionList);
            SuppressedActivationCancel.Add(actionList);
            try
            {
                openEntry.OnActivated();
            }
            finally
            {
                SuppressedActivationCancel.Remove(actionList);
                SuppressedCloseCancel.Remove(actionList);
            }

            int currentCount = StackCompat.Count(stackController.ItemStack);
            if (currentCount <= 0)
            {
                ActiveLists.Remove(actionList);
                OpenAllActionHelpers.SafeRefreshActionList(actionList);
                return;
            }

            if (currentCount >= previousCount)
            {
                BaseItemActionEntry stateEntry = liveOpenEntry ?? openEntry;
                stateEntry.RefreshEnabled();
                if (!stateEntry.Enabled && StackCompat.Count(stackController.ItemStack) > 1)
                {
                    stateEntry.OnDisabledActivate();
                    ActiveLists.Remove(actionList);
                    OpenAllActionHelpers.SafeRefreshActionList(actionList);
                    return;
                }

                BaseItemActionEntry refreshedOpenEntry = OpenAllActionHelpers.FindOpenEntry(actionList);
                XUiC_ItemStack refreshedStackController = OpenAllActionHelpers.GetStackController(refreshedOpenEntry);
                int refreshedCount = refreshedStackController?.ItemStack != null ? StackCompat.Count(refreshedStackController.ItemStack) : currentCount;
                if (refreshedCount < previousCount)
                {
                    opensPerformed++;
                    if (stopwatch.ElapsedMilliseconds >= MaxFrameMilliseconds)
                    {
                        break;
                    }

                    continue;
                }

                ActiveLists.Remove(actionList);
                OpenAllActionHelpers.SafeRefreshActionList(actionList);
                return;
            }

            opensPerformed++;

            if (stopwatch.ElapsedMilliseconds >= MaxFrameMilliseconds)
            {
                break;
            }
        }
    }
}

public static class OpenAllActionHelpers
{
    private const string OpenLocalizationKey = "lblContextActionOpen";
    private const string OpenDisplayText = "Open";
    private static readonly FieldInfo ItemActionEntriesField = typeof(XUiC_ItemActionList).GetField("itemActionEntries", BindingFlags.NonPublic | BindingFlags.Instance);
    private static readonly PropertyInfo BaseItemActionEntryItemControllerProperty = typeof(BaseItemActionEntry).GetProperty("ItemController", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
    private static readonly PropertyInfo BaseItemActionEntryActionNameProperty = typeof(BaseItemActionEntry).GetProperty("ActionName", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
    private static readonly FieldInfo BaseItemActionEntryActionNameField = typeof(BaseItemActionEntry).GetField("actionName", BindingFlags.NonPublic | BindingFlags.Instance)
        ?? typeof(BaseItemActionEntry).GetField("_actionName", BindingFlags.NonPublic | BindingFlags.Instance)
        ?? typeof(BaseItemActionEntry).GetField("ActionName", BindingFlags.NonPublic | BindingFlags.Instance);

    public static bool HasOpenAllEntry(XUiC_ItemActionList actionList)
    {
        List<BaseItemActionEntry> entries = GetEntries(actionList);
        if (entries == null)
        {
            return false;
        }

        for (int index = 0; index < entries.Count; index++)
        {
            if (entries[index] is ItemActionEntryOpenAll)
            {
                return true;
            }
        }

        return false;
    }

    public static void PlaceOpenAllEntryBelowOpen(XUiC_ItemActionList actionList, BaseItemActionEntry openAllEntry, BaseItemActionEntry openEntry)
    {
        List<BaseItemActionEntry> entries = GetEntries(actionList);
        if (entries == null || openAllEntry == null)
        {
            return;
        }

        entries.Remove(openAllEntry);

        int openIndex = openEntry != null ? entries.IndexOf(openEntry) : -1;
        if (openIndex < 0)
        {
            BaseItemActionEntry resolvedOpenEntry = FindOpenEntry(actionList);
            openIndex = resolvedOpenEntry != null ? entries.IndexOf(resolvedOpenEntry) : -1;
        }

        int insertIndex = openIndex >= 0 ? openIndex + 1 : entries.Count;
        if (insertIndex < 0 || insertIndex > entries.Count)
        {
            insertIndex = entries.Count;
        }

        entries.Insert(insertIndex, openAllEntry);
    }

    public static void SetActionEntryLabel(BaseItemActionEntry entry, string actionName)
    {
        if (entry == null || string.IsNullOrEmpty(actionName))
        {
            return;
        }

        string localizedActionName = actionName;
        try
        {
            string resolved = Localization.Get(actionName);
            if (!string.IsNullOrEmpty(resolved))
            {
                localizedActionName = resolved;
            }
        }
        catch
        {
        }

        try
        {
            if (BaseItemActionEntryActionNameProperty != null && BaseItemActionEntryActionNameProperty.CanWrite)
            {
                BaseItemActionEntryActionNameProperty.SetValue(entry, localizedActionName, null);
                return;
            }

            if (BaseItemActionEntryActionNameField != null)
            {
                BaseItemActionEntryActionNameField.SetValue(entry, localizedActionName);
            }
        }
        catch
        {
        }
    }

    public static void SafeRefreshActionList(XUiC_ItemActionList actionList)
    {
        if (actionList == null)
        {
            return;
        }

        try
        {
            actionList.RefreshActionList();
        }
        catch
        {
        }
    }

    public static BaseItemActionEntry FindOpenEntry(XUiC_ItemActionList actionList)
    {
        List<BaseItemActionEntry> entries = GetEntries(actionList);
        if (entries == null || entries.Count == 0)
        {
            return null;
        }

        for (int index = 0; index < entries.Count; index++)
        {
            BaseItemActionEntry entry = entries[index];
            if (entry == null || entry is ItemActionEntryOpenAll)
            {
                continue;
            }

            if (IsVanillaOpenUseAction(entry))
            {
                return entry;
            }
        }

        for (int index = 0; index < entries.Count; index++)
        {
            BaseItemActionEntry entry = entries[index];
            if (entry == null || entry is ItemActionEntryOpenAll)
            {
                continue;
            }

            if (ActionNameMatches(entry.ActionName, OpenLocalizationKey, OpenDisplayText))
            {
                return entry;
            }
        }

        for (int index = 0; index < entries.Count; index++)
        {
            BaseItemActionEntry entry = entries[index];
            if (entry == null || entry is ItemActionEntryOpenAll)
            {
                continue;
            }

            string typeName = entry.GetType().Name;
            if (!string.IsNullOrEmpty(typeName) && typeName.IndexOf("Open", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return entry;
            }
        }

        return null;
    }

    public static BaseItemActionEntry FindOpenEntryFromController(XUiController itemController)
    {
        if (itemController == null)
        {
            return null;
        }

        XUiController current = itemController;
        while (current != null)
        {
            if (current is XUiC_ItemActionList actionList)
            {
                return FindOpenEntry(actionList);
            }

            current = current.Parent;
        }

        return null;
    }

    public static XUiC_ItemActionList FindParentActionList(XUiController itemController)
    {
        if (itemController == null)
        {
            return null;
        }

        XUiController current = itemController;
        while (current != null)
        {
            if (current is XUiC_ItemActionList actionList)
            {
                return actionList;
            }

            current = current.Parent;
        }

        return null;
    }

    public static int GetStackCount(XUiController itemController)
    {
        if (itemController is XUiC_ItemStack itemStackController)
        {
            return StackCompat.Count(itemStackController.ItemStack);
        }

        return 0;
    }

    public static XUiC_ItemStack GetStackController(BaseItemActionEntry entry)
    {
        if (entry == null || BaseItemActionEntryItemControllerProperty == null)
        {
            return null;
        }

        return BaseItemActionEntryItemControllerProperty.GetValue(entry, null) as XUiC_ItemStack;
    }

    public static bool IsVanillaOpenUseAction(BaseItemActionEntry entry)
    {
        return entry is ItemActionEntryUse useEntry
            && useEntry.consumeType == ItemActionEntryUse.ConsumeType.Open;
    }

    public static bool IsOpenAction(BaseItemActionEntry entry)
    {
        if (entry == null || entry is ItemActionEntryOpenAll)
        {
            return false;
        }

        if (IsVanillaOpenUseAction(entry))
        {
            return true;
        }

        if (ActionNameMatches(entry.ActionName, OpenLocalizationKey, OpenDisplayText))
        {
            return true;
        }

        string entryType = entry.GetType().Name;
        return !string.IsNullOrEmpty(entryType) && entryType.IndexOf("Open", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    public static bool IsInventoryOrContainerController(XUiController controller)
    {
        XUiController current = controller;
        while (current != null)
        {
            if (current is XUiC_ItemActionList ||
                current is XUiC_ItemStackGrid ||
                current is XUiC_BackpackWindow ||
                current is XUiC_BagContainer ||
                current is XUiC_ContainerStandardControls)
            {
                return true;
            }

            string typeName = current.GetType().Name;
            if (!string.IsNullOrEmpty(typeName) &&
                (typeName.IndexOf("Loot", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 typeName.IndexOf("Container", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 typeName.IndexOf("Backpack", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 typeName.IndexOf("Vehicle", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 typeName.IndexOf("ItemStack", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 typeName.IndexOf("Storage", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                return true;
            }

            current = current.Parent;
        }

        return false;
    }

    public static bool IsOpenAllActionButtonController(XUiController controller)
    {
        XUiController current = controller;
        while (current != null)
        {
            if (current is XUiC_ItemActionEntry entryController)
            {
                return entryController.ItemActionEntry is ItemActionEntryOpenAll;
            }

            current = current.Parent;
        }

        return false;
    }

    public static bool CanAcceptOpenBundleOutputs(XUiC_ItemStack stackController)
    {
        return CountOpenableByCapacity(stackController, 1) > 0;
    }

    public static int CountOpenableByCapacity(XUiC_ItemStack stackController, int maxChecks)
    {
        if (stackController == null || maxChecks <= 0)
        {
            return 0;
        }

        // Match vanilla OpenBundle: outputs always go to player backpack/toolbelt.
        EntityPlayerLocal player = GameManager.Instance?.World?.GetPrimaryPlayer();
        if (player == null)
        {
            return maxChecks;
        }

        ItemClass itemClass = StackCompat.Value(stackController.ItemStack)?.ItemClass;
        if (itemClass?.Actions == null)
        {
            return maxChecks;
        }

        for (int actionIndex = 0; actionIndex < itemClass.Actions.Length; actionIndex++)
        {
            if (!(itemClass.Actions[actionIndex] is ItemActionOpenBundle openBundle))
            {
                continue;
            }

            List<ItemStack> outputs = BuildFixedOpenBundleOutputs(openBundle);
            if (outputs.Count == 0)
            {
                return maxChecks;
            }

            List<ItemStack> simulatedSlots = BuildSimulatedPlayerSlots(player);
            int openableCount = 0;
            for (int checkIndex = 0; checkIndex < maxChecks; checkIndex++)
            {
                if (!TryPlaceAllOutputsIntoSimulatedSlots(simulatedSlots, outputs))
                {
                    break;
                }

                openableCount++;
            }

            return openableCount;
        }

        return maxChecks;
    }

    private static bool TryPlaceAllOutputsIntoSimulatedSlots(List<ItemStack> simulatedSlots, List<ItemStack> outputs)
    {
        if (outputs == null || outputs.Count == 0)
        {
            return true;
        }

        for (int outputIndex = 0; outputIndex < outputs.Count; outputIndex++)
        {
            if (!TryPlaceOutputIntoSimulatedSlots(simulatedSlots, outputs[outputIndex]))
            {
                return false;
            }
        }

        return true;
    }

    public static bool IsEligibleForOpenAll(XUiC_ItemStack stackController)
    {
        if (stackController == null)
        {
            return false;
        }

        ItemClass itemClass = StackCompat.Value(stackController.ItemStack)?.ItemClass;
        if (itemClass?.Actions == null)
        {
            return false;
        }

        for (int actionIndex = 0; actionIndex < itemClass.Actions.Length; actionIndex++)
        {
            if (!(itemClass.Actions[actionIndex] is ItemActionOpenBundle openBundle))
            {
                continue;
            }

            if (openBundle.CreateItem != null && openBundle.CreateItem.Length > 0)
            {
                return true;
            }
        }

        return false;
    }

    private static List<ItemStack> BuildFixedOpenBundleOutputs(ItemActionOpenBundle openBundle)
    {
        var outputs = new List<ItemStack>();
        if (openBundle == null || openBundle.CreateItem == null || openBundle.CreateItem.Length == 0)
        {
            return outputs;
        }

        for (int index = 0; index < openBundle.CreateItem.Length; index++)
        {
            string itemName = openBundle.CreateItem[index];
            if (string.IsNullOrWhiteSpace(itemName))
            {
                continue;
            }

            ItemValue outputItemValue = ItemClass.GetItem(itemName, true);
            if (outputItemValue.ItemClass == null)
            {
                continue;
            }

            int count = 1;
            if (openBundle.CreateItemCount != null && index < openBundle.CreateItemCount.Length)
            {
                string rawCount = openBundle.CreateItemCount[index];
                if (!string.IsNullOrWhiteSpace(rawCount) && int.TryParse(rawCount, out int parsedCount) && parsedCount > 0)
                {
                    count = parsedCount;
                }
            }

            outputs.Add(new ItemStack(outputItemValue, count));
        }

        return outputs;
    }

    private static List<ItemStack> BuildSimulatedPlayerSlots(EntityPlayerLocal player)
    {
        var simulatedSlots = new List<ItemStack>();

        ItemStack[] bagSlots = StackCompat.Slots(player?.bag);
        if (bagSlots != null)
        {
            for (int index = 0; index < bagSlots.Length; index++)
            {
                simulatedSlots.Add(bagSlots[index]?.Clone());
            }
        }

        ItemStack[] toolbeltSlots = StackCompat.Slots(player?.inventory);
        if (toolbeltSlots != null)
        {
            int publicSlots = StackCompat.IntMember(player.inventory, "PUBLIC_SLOTS");
            if (publicSlots <= 0 || publicSlots > toolbeltSlots.Length)
            {
                publicSlots = toolbeltSlots.Length;
            }

            int dummySlotIndex = StackCompat.IntMember(player.inventory, "DUMMY_SLOT_IDX");
            for (int index = 0; index < publicSlots; index++)
            {
                if (index == dummySlotIndex)
                {
                    continue;
                }

                simulatedSlots.Add(toolbeltSlots[index]?.Clone());
            }
        }

        return simulatedSlots;
    }

    private static bool TryPlaceOutputIntoSimulatedSlots(List<ItemStack> simulatedSlots, ItemStack output)
    {
        if (output == null || output.IsEmpty() || StackCompat.Count(output) <= 0)
        {
            return true;
        }

        if (simulatedSlots == null)
        {
            return false;
        }

        int remaining = StackCompat.Count(output);

        for (int index = 0; index < simulatedSlots.Count && remaining > 0; index++)
        {
            ItemStack slot = simulatedSlots[index];
            if (slot == null || slot.IsEmpty())
            {
                continue;
            }

            if (StackCompat.ItemType(slot) != StackCompat.ItemType(output))
            {
                continue;
            }

            int slotMaxStackSize = GetMaxStackSize(StackCompat.Value(slot));
            if (slotMaxStackSize <= 0)
            {
                continue;
            }

            int freeSpace = slotMaxStackSize - StackCompat.Count(slot);
            if (freeSpace <= 0)
            {
                continue;
            }

            int transferred = Math.Min(remaining, freeSpace);
            StackCompat.SetCount(slot, StackCompat.Count(slot) + transferred);
            remaining -= transferred;
        }

        int maxStackSize = GetMaxStackSize(StackCompat.Value(output));
        if (maxStackSize <= 0)
        {
            maxStackSize = remaining;
        }

        while (remaining > 0)
        {
            int emptyIndex = -1;
            for (int index = 0; index < simulatedSlots.Count; index++)
            {
                ItemStack slot = simulatedSlots[index];
                if (slot == null || slot.IsEmpty())
                {
                    emptyIndex = index;
                    break;
                }
            }

            if (emptyIndex < 0)
            {
                return false;
            }

            int placeCount = Math.Min(remaining, maxStackSize);
            simulatedSlots[emptyIndex] = new ItemStack(StackCompat.Value(output), placeCount);
            remaining -= placeCount;
        }

        return true;
    }

    private static int GetMaxStackSize(ItemValue itemValue)
    {
        if (itemValue == null)
        {
            return -1;
        }

        try
        {
            ItemClass itemClass = itemValue.ItemClass;
            if (itemClass == null)
            {
                return -1;
            }

            object stackNumberObject = GetMemberValue(itemClass, "Stacknumber", "StackNumber", "stacknumber", "stackNumber");
            if (TryConvertToPositiveInt(stackNumberObject, out int directStackNumber))
            {
                return directStackNumber;
            }

            if (stackNumberObject != null)
            {
                object nestedValue = GetMemberValue(stackNumberObject, "Value", "value", "Max", "max");
                if (TryConvertToPositiveInt(nestedValue, out int nestedStackNumber))
                {
                    return nestedStackNumber;
                }
            }
        }
        catch
        {
        }

        return -1;
    }

    private static object GetMemberValue(object instance, params string[] memberNames)
    {
        if (instance == null || memberNames == null || memberNames.Length == 0)
        {
            return null;
        }

        Type type = instance.GetType();
        BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        for (int index = 0; index < memberNames.Length; index++)
        {
            string memberName = memberNames[index];
            if (string.IsNullOrEmpty(memberName))
            {
                continue;
            }

            PropertyInfo property = type.GetProperty(memberName, flags);
            if (property != null)
            {
                return property.GetValue(instance, null);
            }

            FieldInfo field = type.GetField(memberName, flags);
            if (field != null)
            {
                return field.GetValue(instance);
            }
        }

        return null;
    }

    private static bool TryConvertToPositiveInt(object value, out int result)
    {
        result = -1;
        if (value == null)
        {
            return false;
        }

        try
        {
            int parsed = Convert.ToInt32(value);
            if (parsed > 0)
            {
                result = parsed;
                return true;
            }
        }
        catch
        {
        }

        return false;
    }

    public static string BuildPrefixedIconName(string templateIconName, string iconCore)
    {
        if (string.IsNullOrEmpty(iconCore))
        {
            return templateIconName;
        }

        if (string.IsNullOrEmpty(templateIconName))
        {
            return iconCore;
        }

        int lastUnderscore = templateIconName.LastIndexOf('_');
        if (lastUnderscore <= 0)
        {
            return iconCore;
        }

        string prefix = templateIconName.Substring(0, lastUnderscore + 1);
        return prefix + iconCore;
    }

    public static bool IsInventoryAndToolbeltFull()
    {
        EntityPlayerLocal player = GameManager.Instance?.World?.GetPrimaryPlayer();
        if (player == null)
        {
            return false;
        }

        bool bagHasSpace = HasAnyEmptyBagSlot(player.bag);
        bool toolbeltHasSpace = HasAnyEmptyToolbeltSlot(player.inventory);
        return !bagHasSpace && !toolbeltHasSpace;
    }

    private static bool HasAnyEmptyBagSlot(Bag bag)
    {
        if (bag == null)
        {
            return false;
        }

        ItemStack[] slots = StackCompat.Slots(bag);
        if (slots == null || slots.Length == 0)
        {
            return false;
        }

        for (int index = 0; index < slots.Length; index++)
        {
            ItemStack stack = slots[index];
            if (stack == null || stack.IsEmpty())
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasAnyEmptyToolbeltSlot(Inventory inventory)
    {
        if (inventory == null)
        {
            return false;
        }

        ItemStack[] slots = StackCompat.Slots(inventory);
        if (slots == null || slots.Length == 0)
        {
            return false;
        }

        int publicSlots = StackCompat.IntMember(inventory, "PUBLIC_SLOTS");
        if (publicSlots <= 0 || publicSlots > slots.Length)
        {
            publicSlots = slots.Length;
        }

        int dummySlotIndex = StackCompat.IntMember(inventory, "DUMMY_SLOT_IDX");
        for (int index = 0; index < publicSlots; index++)
        {
            if (index == dummySlotIndex)
            {
                continue;
            }

            ItemStack stack = slots[index];
            if (stack == null || stack.IsEmpty())
            {
                return true;
            }
        }

        return false;
    }

    private static bool ActionNameMatches(string actionName, string localizationKey, string englishText)
    {
        if (string.IsNullOrEmpty(actionName))
        {
            return false;
        }

        if (string.Equals(actionName, localizationKey, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(actionName, englishText, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        string localized = TryGetLocalized(localizationKey);
        return !string.IsNullOrEmpty(localized) && string.Equals(actionName, localized, StringComparison.OrdinalIgnoreCase);
    }

    private static string TryGetLocalized(string localizationKey)
    {
        if (string.IsNullOrEmpty(localizationKey))
        {
            return null;
        }

        try
        {
            string resolved = Localization.Get(localizationKey);
            return string.IsNullOrEmpty(resolved) ? null : resolved;
        }
        catch
        {
            return null;
        }
    }

    private static List<BaseItemActionEntry> GetEntries(XUiC_ItemActionList actionList)
    {
        if (actionList == null || ItemActionEntriesField == null)
        {
            return null;
        }

        return ItemActionEntriesField.GetValue(actionList) as List<BaseItemActionEntry>;
    }

    public static int GetEntryCount(XUiC_ItemActionList actionList)
    {
        List<BaseItemActionEntry> entries = GetEntries(actionList);
        return entries?.Count ?? 0;
    }
}
