using InControl;
using UnityEngine.Scripting;

[UnityEngine.Scripting.Preserve]
public class XUiC_ItemStackGrid : XUiController
{
	[PublicizedFrom(EAccessModifier.Protected)]
	public XUiC_ItemStack[] itemControllers;

	[PublicizedFrom(EAccessModifier.Protected)]
	public ItemStack[] items;

	[PublicizedFrom(EAccessModifier.Protected)]
	public XUiV_ScrollView scrollView;

	[PublicizedFrom(EAccessModifier.Protected)]
	public XUiEvent_SlotChangedEventHandler handleSlotChangedDelegate;

	[PublicizedFrom(EAccessModifier.Private)]
	public bool bAwakeCalled;

	[PublicizedFrom(EAccessModifier.Private)]
	public XUiC_ContainerStandardControls.MatchesFiltersDelegate matchesFiltersFunc;

	[PublicizedFrom(EAccessModifier.Private)]
	public bool isOver;

	[PublicizedFrom(EAccessModifier.Private)]
	public bool lastClicked;

	public virtual XUiC_ItemStack.StackLocationTypes StackLocation
	{
		[PublicizedFrom(EAccessModifier.Protected)]
		get
		{
			return XUiC_ItemStack.StackLocationTypes.Backpack;
		}
	}

	public XUiC_ContainerStandardControls.MatchesFiltersDelegate MatchesFiltersFunc
	{
		get
		{
			return matchesFiltersFunc;
		}
		set
		{
			if (matchesFiltersFunc != value)
			{
				matchesFiltersFunc = value;
				updateSearch();
			}
		}
	}

	public override void Init()
	{
		base.Init();
		if (!TryGetParentView<XUiV_ScrollView>(out scrollView))
		{
			TryGetChildView<XUiV_ScrollView>("", out scrollView);
		}
		itemControllers = GetChildrenByType<XUiC_ItemStack>();
		bAwakeCalled = true;
		IsDirty = false;
		handleSlotChangedDelegate = HandleSlotChangedEvent;
	}

	public virtual XUiC_ItemStack[] GetItemStackControllers()
	{
		return itemControllers;
	}

	public virtual ItemStack[] GetSlots()
	{
		return getUISlots();
	}

	[PublicizedFrom(EAccessModifier.Protected)]
	public virtual ItemStack[] getUISlots()
	{
		ItemStack[] array = new ItemStack[itemControllers.Length];
		for (int i = 0; i < itemControllers.Length; i++)
		{
			array[i] = itemControllers[i].ItemStack.Clone();
		}
		return array;
	}

	[PublicizedFrom(EAccessModifier.Protected)]
	public virtual void SetStacks(ItemStack[] stackList)
	{
		if (stackList != null)
		{
			XUiC_ItemInfoWindow childByType = xui.GetChildByType<XUiC_ItemInfoWindow>();
			for (int i = 0; i < stackList.Length && itemControllers.Length > i && stackList.Length > i; i++)
			{
				XUiC_ItemStack obj = itemControllers[i];
				obj.SlotChangedEvent -= handleSlotChangedDelegate;
				obj.ItemStack = stackList[i].Clone();
				obj.SlotChangedEvent += handleSlotChangedDelegate;
				obj.SlotNumber = i;
				obj.InfoWindow = childByType;
				obj.StackLocation = StackLocation;
			}
		}
	}

	public void AssembleLockSingleStack(ItemStack stack)
	{
		for (int i = 0; i < itemControllers.Length; i++)
		{
			XUiC_ItemStack xUiC_ItemStack = itemControllers[i];
			if (xUiC_ItemStack.ItemStack.itemValue.Equals(stack.itemValue))
			{
				xui.AssembleItem.CurrentItemStackController = xUiC_ItemStack;
				break;
			}
		}
	}

	public virtual void HandleSlotChangedEvent(int slotNumber, ItemStack stack)
	{
		if (items != null)
		{
			items[slotNumber] = stack.Clone();
		}
		UpdateBackend(getUISlots());
	}

	[PublicizedFrom(EAccessModifier.Protected)]
	public virtual void UpdateBackend(ItemStack[] stackList)
	{
	}

	public virtual void ClearHoveredItems()
	{
		for (int i = 0; i < itemControllers.Length; i++)
		{
			itemControllers[i].Hovered(_isOver: false);
		}
	}

	public int FindFirstEmptySlot()
	{
		int result = -1;
		for (int i = 0; i < itemControllers.Length; i++)
		{
			if (itemControllers[i].ViewComponent.IsActiveInHierarchy && itemControllers[i].ItemStack.IsEmpty())
			{
				result = i;
				break;
			}
		}
		return result;
	}

	public override void OnOpen()
	{
		base.OnOpen();
		ThreadManager.RunTaskAfterFrames(updateSearch);
		IsDirty = true;
		xui.playerUI.RegisterItemStackGrid(this);
	}

	public override void OnClose()
	{
		base.OnClose();
		ClearHoveredItems();
		xui.playerUI.UnregisterItemStackGrid(this);
	}

	public override void Update(float _dt)
	{
		base.Update(_dt);
		handleItemDrop();
		handleDirtyUpdateDefault();
	}

	[PublicizedFrom(EAccessModifier.Protected)]
	public override void OnHovered(bool _isOver)
	{
		base.OnHovered(_isOver);
		isOver = _isOver;
		xui.CalloutWindow.UpdateCalloutsForItemStack(base.ViewComponent.UiTransform.gameObject, null, isOver);
	}

	[PublicizedFrom(EAccessModifier.Private)]
	public void handleItemDrop()
	{
		PlayerActionsGUI gUIActions = xui.playerUI.playerInput.GUIActions;
		CursorControllerAbs cursorController = xui.playerUI.CursorController;
		bool mouseButtonUp = cursorController.GetMouseButtonUp(UICamera.MouseButton.LeftButton);
		bool mouseButtonDown = cursorController.GetMouseButtonDown(UICamera.MouseButton.LeftButton);
		bool mouseButtonUp2 = cursorController.GetMouseButtonUp(UICamera.MouseButton.RightButton);
		bool mouseButtonDown2 = cursorController.GetMouseButtonDown(UICamera.MouseButton.RightButton);
		if (!isOver || !base.ViewComponent.UiTransformIsHovered || !base.ViewComponent.EventOnPress)
		{
			lastClicked = false;
		}
		else
		{
			if (xui.DragAndDropWindow.CurrentStack.IsEmpty())
			{
				return;
			}
			if (gUIActions.LastInputType == BindingSourceType.DeviceBindingSource)
			{
				bool wasReleased = gUIActions.Submit.WasReleased;
				bool wasReleased2 = gUIActions.HalfStack.WasReleased;
				if (wasReleased)
				{
					dropDragAndDropItem();
				}
				else if (wasReleased2)
				{
					dropDragAndDropItem(1);
				}
				return;
			}
			if (mouseButtonDown || mouseButtonDown2)
			{
				lastClicked = true;
			}
			if (lastClicked)
			{
				if (mouseButtonUp)
				{
					dropDragAndDropItem();
					lastClicked = false;
				}
				else if (mouseButtonUp2)
				{
					dropDragAndDropItem(1);
					lastClicked = false;
				}
			}
		}
	}

	[PublicizedFrom(EAccessModifier.Private)]
	public void dropDragAndDropItem(int _dropCount = -1)
	{
		ItemStack itemStack = xui.DragAndDropWindow.CurrentStack;
		int count = itemStack.count;
		if (_dropCount <= 0 || _dropCount > count)
		{
			_dropCount = count;
		}
		ItemStack itemStack2 = itemStack.Clone();
		itemStack2.count = _dropCount;
		dropItemToGrid(itemStack2);
		if (_dropCount != itemStack2.count)
		{
			itemControllers[0].PlayPlaceSound(itemStack);
			itemStack.count -= _dropCount - itemStack2.count;
			if (itemStack.count == 0)
			{
				itemStack = ItemStack.Empty;
			}
			xui.DragAndDropWindow.SetCurrentStack(itemStack, playPickupSound: false);
		}
		xui.CalloutWindow.UpdateCalloutsForItemStack(base.ViewComponent.UiTransform.gameObject, null, isOver);
	}

	[PublicizedFrom(EAccessModifier.Protected)]
	public virtual void dropItemToGrid(ItemStack _dropStack)
	{
	}

	[PublicizedFrom(EAccessModifier.Protected)]
	public void updateSearch()
	{
		XUiC_ItemStack[] array = itemControllers;
		foreach (XUiC_ItemStack uiItemStack in array)
		{
			if (uiItemStack == null)
			{
				continue;
			}
			bool flag = true;
			if (MatchesFiltersFunc != null)
			{
				ItemStack itemStack = uiItemStack.ItemStack;
				flag = MatchesFiltersFunc(itemStack);
			}
			uiItemStack.MatchesSearch = flag;
			if (flag && uiItemStack.IsSelected && scrollView != null)
			{
				ThreadManager.RunTaskAfterFrames([PublicizedFrom(EAccessModifier.Internal)] () =>
				{
					scrollView.MakeVisible(uiItemStack.ViewComponent);
				});
			}
		}
	}
}
