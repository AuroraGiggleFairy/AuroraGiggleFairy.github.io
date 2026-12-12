using System;
using UnityEngine.Scripting;

[Preserve]
public class XUiC_ContainerStandardControls : XUiController
{
	public delegate bool MatchesFiltersDelegate(ItemStack _stack);

	public delegate void SearchFiltersChangedDelegate(MatchesFiltersDelegate _newFiltersDelegate);

	public delegate bool MoveAllowedDelegate(out XUiController _parentWindow, out XUiC_ItemStackGrid _sourceGrid, out IInventory _destinationInventory);

	public Func<PackedBoolArray> GetLockedSlotsFromStorage;

	public Action<PackedBoolArray> SetLockedSlotsToStorage;

	public Action<PackedBoolArray> ApplyLockedSlotStates;

	public Action<XUiC_ContainerStandardControls> UpdateLockedSlotStates;

	public Action<PackedBoolArray> SortPressed;

	public Action<bool> LockModeToggled;

	public MoveAllowedDelegate MoveAllowed;

	public Action<bool, bool> MoveAllDone;

	public bool MoveStartBottomRight;

	public SearchFiltersChangedDelegate SearchFiltersChanged;

	[XuiBindComponent("btnToggleLockMode", false)]
	[PublicizedFrom(EAccessModifier.Private)]
	public readonly XUiC_ButtonSelectable btnToggleLockMode;

	[XuiBindComponent("btnFilterCategory", false)]
	[PublicizedFrom(EAccessModifier.Private)]
	public readonly XUiC_ButtonSelectable btnFilterCategory;

	[XuiBindComponent("categoryFiltersArea", false)]
	[PublicizedFrom(EAccessModifier.Private)]
	public readonly XUiC_CategoryList categoryFiltersArea;

	[XuiBindComponent("btnFilterText", false)]
	[PublicizedFrom(EAccessModifier.Private)]
	public readonly XUiC_ButtonSelectable btnFilterText;

	[XuiBindComponent("txtFilterText", false)]
	[PublicizedFrom(EAccessModifier.Private)]
	public readonly XUiC_TextInput txtFilterText;

	[PublicizedFrom(EAccessModifier.Private)]
	public bool userLockMode;

	[PublicizedFrom(EAccessModifier.Private)]
	public bool filterCategories;

	[PublicizedFrom(EAccessModifier.Private)]
	public bool filterTextSelected;

	[PublicizedFrom(EAccessModifier.Private)]
	public bool filteringActive;

	[PublicizedFrom(EAccessModifier.Private)]
	public bool triggerFilterChanged;

	[PublicizedFrom(EAccessModifier.Private)]
	public TweenColor lockModeButtonColorTweener;

	public PackedBoolArray LockedSlots
	{
		get
		{
			return GetLockedSlotsFromStorage?.Invoke();
		}
		set
		{
			SetLockedSlotsToStorage?.Invoke(value);
		}
	}

	public bool UserLockMode
	{
		get
		{
			return userLockMode;
		}
		set
		{
			if (value != userLockMode)
			{
				userLockMode = value;
				if (!userLockMode)
				{
					UpdateLockedSlotStates?.Invoke(this);
				}
				if (btnToggleLockMode != null)
				{
					btnToggleLockMode.IsSelected = value;
				}
				base.WindowGroup.isEscClosable = !userLockMode;
				xui.playerUI.windowManager.GetModalWindow().isEscClosable = !userLockMode;
				IsDirty = true;
				LockModeToggled?.Invoke(userLockMode);
			}
		}
	}

	[XuiXmlBinding("filtering_active")]
	public bool FilteringActive
	{
		get
		{
			if (!FilterCategories)
			{
				return FilterTextSelected;
			}
			return true;
		}
	}

	[XuiXmlBinding("filter_categories")]
	public bool FilterCategories
	{
		get
		{
			if (filterCategories)
			{
				return btnFilterCategory?.ViewComponent.IsVisible ?? true;
			}
			return false;
		}
		set
		{
			if (filterCategories != value)
			{
				if (value)
				{
					UserLockMode = false;
					FilterTextSelected = false;
				}
				filterCategories = value;
				if (btnFilterText != null)
				{
					btnFilterCategory.IsSelected = value;
				}
				triggerFilterChanged = true;
				IsDirty = true;
			}
		}
	}

	[XuiXmlBinding("filter_text_selected")]
	public bool FilterTextSelected
	{
		get
		{
			if (filterTextSelected)
			{
				return btnFilterText?.ViewComponent.IsVisible ?? true;
			}
			return false;
		}
		set
		{
			if (filterTextSelected != value)
			{
				if (value)
				{
					UserLockMode = false;
					FilterCategories = false;
				}
				filterTextSelected = value;
				if (btnFilterText != null)
				{
					btnFilterText.IsSelected = value;
				}
				triggerFilterChanged = true;
				IsDirty = true;
			}
		}
	}

	[XuiXmlBinding("filter_text")]
	public string FilterText
	{
		get
		{
			return txtFilterText?.Text;
		}
		set
		{
			if (!string.Equals(txtFilterText.Text, value, StringComparison.Ordinal))
			{
				if (txtFilterText != null)
				{
					txtFilterText.Text = value;
				}
				triggerFilterChanged = true;
				IsDirty = true;
			}
		}
	}

	public string FilterCategory
	{
		[PublicizedFrom(EAccessModifier.Private)]
		get
		{
			return categoryFiltersArea?.CurrentCategory?.CategoryName;
		}
	}

	public override void Init()
	{
		base.Init();
		XUiController childById = GetChildById("btnSort");
		if (childById != null)
		{
			childById.OnPress += [PublicizedFrom(EAccessModifier.Private)] (XUiController _, int _) =>
			{
				Sort();
			};
		}
		childById = GetChildById("btnMoveAll");
		if (childById != null)
		{
			childById.OnPress += [PublicizedFrom(EAccessModifier.Private)] (XUiController _, int _) =>
			{
				MoveAll();
			};
		}
		childById = GetChildById("btnMoveFillAndSmart");
		if (childById != null)
		{
			childById.OnPress += [PublicizedFrom(EAccessModifier.Private)] (XUiController _, int _) =>
			{
				MoveFillAndSmart();
			};
		}
		childById = GetChildById("btnMoveFillStacks");
		if (childById != null)
		{
			childById.OnPress += [PublicizedFrom(EAccessModifier.Private)] (XUiController _, int _) =>
			{
				MoveFillStacks();
			};
		}
		childById = GetChildById("btnMoveSmart");
		if (childById != null)
		{
			childById.OnPress += [PublicizedFrom(EAccessModifier.Private)] (XUiController _, int _) =>
			{
				MoveSmart();
			};
		}
		categoryFiltersArea?.SetupCategoriesDefinedForTraders();
		categoryFiltersArea?.SetCategoryToFirst();
	}

	public override void OnOpen()
	{
		base.OnOpen();
		ApplyLockedSlotStates?.Invoke(LockedSlots);
		triggerFilterChanged = true;
	}

	public override void OnClose()
	{
		base.OnClose();
		UserLockMode = false;
	}

	public void Sort()
	{
		UpdateLockedSlotStates?.Invoke(this);
		SortPressed?.Invoke(LockedSlots);
	}

	public void MoveAll()
	{
		UpdateLockedSlotStates?.Invoke(this);
		if (MoveAllowed(out var _parentWindow, out var _sourceGrid, out var _destinationInventory))
		{
			var (arg, arg2) = XUiM_LootContainer.StashItems(_parentWindow, _sourceGrid, _destinationInventory, 0, LockedSlots, XUiM_LootContainer.EItemMoveKind.All, MoveStartBottomRight);
			MoveAllDone?.Invoke(arg, arg2);
		}
	}

	public void MoveFillAndSmart()
	{
		UpdateLockedSlotStates?.Invoke(this);
		if (MoveAllowed(out var _parentWindow, out var _sourceGrid, out var _destinationInventory))
		{
			XUiM_LootContainer.StashItems(_parentWindow, _sourceGrid, _destinationInventory, 0, LockedSlots, XUiM_LootContainer.EItemMoveKind.FillOnlyFirstCreateSecond, MoveStartBottomRight);
		}
	}

	public void MoveFillStacks()
	{
		UpdateLockedSlotStates?.Invoke(this);
		if (MoveAllowed(out var _parentWindow, out var _sourceGrid, out var _destinationInventory))
		{
			XUiM_LootContainer.StashItems(_parentWindow, _sourceGrid, _destinationInventory, 0, LockedSlots, XUiM_LootContainer.EItemMoveKind.FillOnly, MoveStartBottomRight);
		}
	}

	public void MoveSmart()
	{
		UpdateLockedSlotStates?.Invoke(this);
		if (MoveAllowed(out var _parentWindow, out var _sourceGrid, out var _destinationInventory))
		{
			XUiM_LootContainer.StashItems(_parentWindow, _sourceGrid, _destinationInventory, 0, LockedSlots, XUiM_LootContainer.EItemMoveKind.FillAndCreate, MoveStartBottomRight);
		}
	}

	[XuiBindEvent("OnButtonSelected", "btnToggleLockMode")]
	public void btnToggleLockMode_Selected(XUiC_ButtonSelectable _sender, bool _isSelected)
	{
		UserLockMode = _isSelected;
	}

	[XuiBindEvent("OnButtonSelected", "btnFilterCategory")]
	public void btnFilterCategory_Selected(XUiC_ButtonSelectable _sender, bool _isSelected)
	{
		FilterCategories = _isSelected;
	}

	[XuiBindEvent("OnButtonSelected", "btnFilterText")]
	public void btnFilterText_Selected(XUiC_ButtonSelectable _sender, bool _isSelected)
	{
		FilterTextSelected = _isSelected;
	}

	[XuiBindEvent("OnChangeHandler", "txtFilterText")]
	[PublicizedFrom(EAccessModifier.Private)]
	public void searchInputChanged(XUiController _sender, string _text, bool _changeFromCode)
	{
		triggerFilterChanged = true;
	}

	[XuiBindEvent("CategoryChanged", "categoryFiltersArea")]
	[PublicizedFrom(EAccessModifier.Private)]
	public void filterCategoryChanged(XUiC_CategoryEntry _categoryEntry)
	{
		triggerFilterChanged = true;
	}

	[PublicizedFrom(EAccessModifier.Private)]
	public MatchesFiltersDelegate GetActiveFilters()
	{
		if (!FilteringActive)
		{
			return null;
		}
		MatchesFiltersDelegate matchesFiltersDelegate = null;
		string filterText = FilterText;
		if (FilterTextSelected && !string.IsNullOrEmpty(filterText))
		{
			matchesFiltersDelegate = CombineDelegates(matchesFiltersDelegate, [PublicizedFrom(EAccessModifier.Internal)] (ItemStack stack) =>
			{
				if (stack.IsEmpty())
				{
					return false;
				}
				ItemClass itemClass = stack.itemValue.ItemClass;
				return itemClass.GetItemName().Contains(filterText, StringComparison.CurrentCultureIgnoreCase) || itemClass.GetLocalizedItemName().Contains(filterText, StringComparison.CurrentCultureIgnoreCase);
			});
		}
		string itemGroupName = FilterCategory;
		if (FilterCategories && !string.IsNullOrEmpty(itemGroupName))
		{
			matchesFiltersDelegate = CombineDelegates(matchesFiltersDelegate, [PublicizedFrom(EAccessModifier.Internal)] (ItemStack stack) =>
			{
				if (stack.IsEmpty())
				{
					return false;
				}
				ItemClass itemClass = stack.itemValue.ItemClass;
				string[] array = itemClass.Groups;
				if (itemClass.IsBlock())
				{
					array = Block.list[stack.itemValue.type].GroupNames;
				}
				for (int i = 0; i < array.Length; i++)
				{
					if (array[i] != null && array[i].EqualsCaseInsensitive(itemGroupName))
					{
						return true;
					}
				}
				return false;
			});
		}
		return matchesFiltersDelegate;
		[PublicizedFrom(EAccessModifier.Internal)]
		static MatchesFiltersDelegate CombineDelegates(MatchesFiltersDelegate _old, MatchesFiltersDelegate _new)
		{
			if (_old == null)
			{
				return _new;
			}
			return [PublicizedFrom(EAccessModifier.Internal)] (ItemStack stack) => _old(stack) && _new(stack);
		}
	}

	public override bool ParseAttribute(string _name, string _value)
	{
		if (_name == "move_start_bottom_left")
		{
			MoveStartBottomRight = StringParsers.ParseBool(_value);
			return true;
		}
		return base.ParseAttribute(_name, _value);
	}

	public override void Update(float _dt)
	{
		base.Update(_dt);
		if (UserLockMode)
		{
			PlayerActionsLocal playerInput = xui.playerUI.playerInput;
			if (playerInput.GUIActions.Cancel.WasPressed || playerInput.PermanentActions.Cancel.WasPressed)
			{
				UserLockMode = false;
			}
		}
		handleDirtyUpdateDefault();
		if (triggerFilterChanged)
		{
			triggerFilterChanged = false;
			SearchFiltersChanged?.Invoke(GetActiveFilters());
		}
	}
}
