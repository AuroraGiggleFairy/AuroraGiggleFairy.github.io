using System;
using System.Collections.Generic;
using Audio;
using Platform;
using UnityEngine;
using UnityEngine.Scripting;

[Preserve]
public class TEFeatureStorage : TEFeatureAbs, IInventory, IItemStackGridHolder, IHasWorldAddress
{
	public struct AlternateLootEntry
	{
		public FastTags<TagGroup.Global> tag;

		public string lootEntry;
	}

	[PublicizedFrom(EAccessModifier.Private)]
	public const int Version = 20;

	public static string PropLootList = "LootList";

	public static string PropAlternateLootList = "AlternateLootList";

	public static string PropLootStageMod = "LootStageMod";

	public static string PropLootStageBonus = "LootStageBonus";

	public static string PropIsJammed = "IsJammed";

	public static string PropIsQuestLoot = "IsQuestLoot";

	[PublicizedFrom(EAccessModifier.Private)]
	public TEFeatureLockable lockFeature;

	[PublicizedFrom(EAccessModifier.Private)]
	public TEFeatureLockPickable lockpickFeature;

	[PublicizedFrom(EAccessModifier.Private)]
	public bool isJammed;

	[PublicizedFrom(EAccessModifier.Private)]
	public bool isQuestLoot;

	[PublicizedFrom(EAccessModifier.Private)]
	public bool isReading;

	public List<AlternateLootEntry> AlternateLootList;

	[PublicizedFrom(EAccessModifier.Private)]
	public List<Entity> entityTempList;

	[PublicizedFrom(EAccessModifier.Private)]
	public ItemStackGrid itemGrid;

	[field: PublicizedFrom(EAccessModifier.Private)]
	public float LootStageMod
	{
		get; [PublicizedFrom(EAccessModifier.Private)]
		set;
	}

	[field: PublicizedFrom(EAccessModifier.Private)]
	public float LootStageBonus
	{
		get; [PublicizedFrom(EAccessModifier.Private)]
		set;
	}

	[field: PublicizedFrom(EAccessModifier.Private)]
	public string lootListName { get; set; }

	public ItemStackGrid ItemGrid => itemGrid;

	public override void Init(TileEntityComposite _parent, TileEntityFeatureData _featureData)
	{
		base.Init(_parent, _featureData);
		lockFeature = base.Parent.GetFeature<TEFeatureLockable>();
		lockpickFeature = base.Parent.GetFeature<TEFeatureLockPickable>();
		DynamicProperties props = _featureData.Props;
		if (!props.Values.ContainsKey(PropLootList))
		{
			Log.Error("Block with name " + base.Parent.TeData.Block.GetBlockName() + " does not have a loot list");
		}
		else
		{
			lootListName = props.Values[PropLootList];
		}
		float optionalValue = 0f;
		float optionalValue2 = 0f;
		props.ParseFloat(PropLootStageMod, ref optionalValue);
		props.ParseFloat(PropLootStageBonus, ref optionalValue2);
		props.ParseBool(PropIsJammed, ref isJammed);
		props.ParseBool(PropIsQuestLoot, ref isQuestLoot);
		LootStageMod = optionalValue;
		LootStageBonus = optionalValue2;
		for (int i = 1; i < 99; i++)
		{
			string key = PropAlternateLootList + i;
			if (!props.Values.ContainsKey(key))
			{
				break;
			}
			string text = "";
			if (props.Params1.ContainsKey(key))
			{
				text = props.Params1[key];
			}
			if (!string.IsNullOrEmpty(text))
			{
				FastTags<TagGroup.Global> tag = FastTags<TagGroup.Global>.Parse(text);
				if (AlternateLootList == null)
				{
					AlternateLootList = new List<AlternateLootEntry>();
				}
				AlternateLootList.Add(new AlternateLootEntry
				{
					tag = tag,
					lootEntry = props.Values[key]
				});
			}
		}
		Vector2i size = LootContainer.GetLootContainer(lootListName).size;
		itemGrid = ItemStackGrid.Create(size, XUiC_ItemStack.StackLocationTypes.LootContainer, _hasLocks: true, _hasPreferences: true, this);
		itemGrid.SlotChanged += OnSlotChanged;
	}

	[PublicizedFrom(EAccessModifier.Private)]
	public void OnSlotChanged(int _index)
	{
		if (!isReading)
		{
			SetModified();
		}
	}

	[PublicizedFrom(EAccessModifier.Protected)]
	public override void CopyFromInternal(TileEntityComposite _other)
	{
		if (_other.TryGetSelfOrFeature<TEFeatureStorage>(out var _typedTe))
		{
			lootListName = _typedTe.lootListName;
			ItemGrid.CopyFrom(_typedTe.ItemGrid);
		}
	}

	public override void OnDestroy()
	{
		base.OnDestroy();
		if (!GameManager.IsDedicatedServer)
		{
			XUiC_LootWindowGroup.CloseIfOpenAtPos(ToWorldPos());
		}
	}

	public override void OnAdded(Vector3i _blockPos, BlockValue _blockValue)
	{
		base.OnAdded(_blockPos, _blockValue);
		if (SingletonMonoBehaviour<ConnectionManager>.Instance.IsServer && base.Parent.Owner != null)
		{
			itemGrid.Touch();
			itemGrid.PlayerOwned = true;
			SetEmpty();
		}
	}

	public override void UpgradeDowngradeFrom(TileEntityComposite _other)
	{
		base.UpgradeDowngradeFrom(_other);
		TEFeatureStorage feature = _other.GetFeature<TEFeatureStorage>();
		if (feature != null)
		{
			Vector2i containerSize = ItemGrid.ContainerSize;
			isReading = true;
			List<ItemStack> list;
			try
			{
				ItemGrid.CopyFrom(feature.ItemGrid);
				list = ItemGrid.Resize(containerSize);
			}
			finally
			{
				isReading = false;
			}
			if (list != null)
			{
				Vector3 pos = ToWorldCenterPos();
				pos.y += 0.9f;
				GameManager.Instance.DropContentInLootContainerServer(-1, "DroppedLootContainer", pos, list.ToArray(), _skipIfEmpty: true);
			}
		}
	}

	public override void ReplacedBy(BlockValue _bvOld, BlockValue _bvNew, TileEntity _teNew)
	{
		base.ReplacedBy(_bvOld, _bvNew, _teNew);
		if (!_teNew.TryGetSelfOrFeature<TEFeatureStorage>(out var _))
		{
			GameManager.Instance.DropContentOfLootContainerServer(_bvOld, ToWorldPos(), this);
		}
	}

	public override void Reset(FastTags<TagGroup.Global> _questTags)
	{
		base.Reset(_questTags);
		if (!itemGrid.Reset())
		{
			return;
		}
		if (AlternateLootList != null)
		{
			for (int i = 0; i < AlternateLootList.Count; i++)
			{
				if (_questTags.Test_AnySet(AlternateLootList[i].tag))
				{
					lootListName = AlternateLootList[i].lootEntry;
					break;
				}
			}
		}
		SetModified();
	}

	public override void UpdateTick(World _world)
	{
		base.UpdateTick(_world);
		if (base.Parent.PlayerPlaced || !itemGrid.Touched || itemGrid.PlayerOwned || !IsEmpty() || GamePrefs.GetInt(EnumGamePrefs.LootRespawnDays) <= 0)
		{
			return;
		}
		int num = GameUtils.WorldTimeToTotalHours(itemGrid.WorldTimeTouched);
		if ((GameUtils.WorldTimeToTotalHours(_world.worldTime) - num) / 24 < GamePrefs.GetInt(EnumGamePrefs.LootRespawnDays))
		{
			if (entityTempList == null)
			{
				entityTempList = new List<Entity>();
			}
			else
			{
				entityTempList.Clear();
			}
			_world.GetEntitiesInBounds(typeof(EntityPlayer), new Bounds(ToWorldPos().ToVector3(), Vector3.one * 16f), entityTempList);
			if (entityTempList.Count > 0)
			{
				itemGrid.Touch();
				SetModified();
			}
		}
		else
		{
			itemGrid.Reset();
			SetModified();
		}
	}

	public override string GetActivationText(WorldBase _world, Vector3i _blockPos, BlockValue _blockValue, EntityAlive _entityFocusing, string _activateHotkeyMarkup, string _focusedTileEntityName)
	{
		base.GetActivationText(_world, _blockPos, _blockValue, _entityFocusing, _activateHotkeyMarkup, _focusedTileEntityName);
		if (lockpickFeature != null && lockpickFeature.NeedsLockpicking())
		{
			return string.Format(Localization.Get("tooltipLocked"), _activateHotkeyMarkup, _focusedTileEntityName);
		}
		if (lockFeature != null && lockFeature.IsLocked() && !lockFeature.IsUserAllowed(PlatformManager.InternalLocalUserIdentifier))
		{
			return string.Format(Localization.Get("tooltipJammed"), _activateHotkeyMarkup, _focusedTileEntityName);
		}
		if (isJammed)
		{
			return string.Format(Localization.Get("tooltipJammed"), _activateHotkeyMarkup, _focusedTileEntityName);
		}
		if (isQuestLoot)
		{
			return string.Format(Localization.Get("lootTooltipTouched"), _activateHotkeyMarkup, _focusedTileEntityName);
		}
		if (!itemGrid.Touched)
		{
			return string.Format(Localization.Get("lootTooltipNew"), _activateHotkeyMarkup, _focusedTileEntityName);
		}
		if (IsEmpty())
		{
			return string.Format(Localization.Get("lootTooltipEmpty"), _activateHotkeyMarkup, _focusedTileEntityName);
		}
		return string.Format(Localization.Get("lootTooltipTouched"), _activateHotkeyMarkup, _focusedTileEntityName);
	}

	public override void InitBlockActivationCommands(Action<BlockActivationCommand, TileEntityComposite.EBlockCommandOrder, TileEntityFeatureData> _addCallback)
	{
		base.InitBlockActivationCommands(_addCallback);
		_addCallback(new BlockActivationCommand("Search", "search", _enabled: true), TileEntityComposite.EBlockCommandOrder.Normal, base.FeatureData);
	}

	public override bool OnBlockActivated(ReadOnlySpan<char> _commandName, WorldBase _world, Vector3i _blockPos, BlockValue _blockValue, EntityPlayerLocal _player)
	{
		base.OnBlockActivated(_commandName, _world, _blockPos, _blockValue, _player);
		if (CommandIs(_commandName, "Search"))
		{
			if ((lockFeature != null && lockFeature.IsLocked() && !lockFeature.IsUserAllowed(PlatformManager.InternalLocalUserIdentifier)) || isJammed)
			{
				Manager.BroadcastPlayByLocalPlayer(_blockPos.ToVector3() + Vector3.one * 0.5f, "Misc/locked");
				return false;
			}
			_player.AimingGun = false;
			LockManager.Instance.LockRequestLocal(this, 0);
			return true;
		}
		return false;
	}

	public byte GetItemStackGridKey(ItemStackGrid _grid)
	{
		return 0;
	}

	public ItemStackGrid GetItemStackGrid(byte _key)
	{
		return itemGrid;
	}

	public void UpdateSlot(int _idx, ItemStack _item)
	{
		ItemGrid[_idx] = _item;
		base.Parent.NotifyListeners();
	}

	public void RemoveItem(ItemValue _itemValue)
	{
		for (int i = 0; i < ItemGrid.Length; i++)
		{
			if (ItemGrid[i].itemValue.ItemClass == _itemValue.ItemClass)
			{
				UpdateSlot(i, ItemStack.Empty);
			}
		}
	}

	public int RemoveItems(ItemValue _itemValue, int _count)
	{
		int num = _count;
		int num2 = 0;
		while (_count > 0 && num2 < ItemGrid.Length)
		{
			if (ItemGrid[num2].itemValue.ItemClass == _itemValue.ItemClass)
			{
				if (_itemValue.ItemClass.CanStack())
				{
					int count = ItemGrid[num2].count;
					int num3 = ((count >= _count) ? _count : count);
					ItemGrid[num2].count -= num3;
					_count -= num3;
					if (ItemGrid[num2].count <= 0)
					{
						ItemGrid[num2].Clear();
					}
				}
				else
				{
					ItemGrid[num2].Clear();
					_count--;
				}
			}
			num2++;
		}
		base.Parent.NotifyListeners();
		return num - _count;
	}

	public bool IsEmpty()
	{
		for (int i = 0; i < ItemGrid.Length; i++)
		{
			if (!ItemGrid[i].IsEmpty())
			{
				return false;
			}
		}
		return true;
	}

	public void SetEmpty()
	{
		ItemGrid.Clear();
		ItemGrid.Touch();
		base.Parent.NotifyListeners();
		SetModified();
	}

	public bool ShouldDestroyOnClose()
	{
		return LootContainer.GetLootContainer(lootListName).destroyOnClose switch
		{
			LootContainer.DestroyOnClose.Empty => IsEmpty(), 
			LootContainer.DestroyOnClose.True => true, 
			_ => false, 
		};
	}

	public bool AddItem(ItemStack _itemStack)
	{
		for (int i = 0; i < ItemGrid.Length; i++)
		{
			if (ItemGrid[i].IsEmpty())
			{
				UpdateSlot(i, _itemStack);
				SetModified();
				return true;
			}
		}
		return false;
	}

	public (bool anyMoved, bool allMoved) TryStackItem(int _startIndex, ItemStack _itemStack)
	{
		bool item = false;
		int count = _itemStack.count;
		for (int i = _startIndex; i < ItemGrid.Length; i++)
		{
			int _count = _itemStack.count;
			if (_itemStack.itemValue.type == ItemGrid[i].itemValue.type && ItemGrid[i].CanStackPartly(ref _count))
			{
				ItemGrid[i].count += _count;
				_itemStack.count -= _count;
				if (_itemStack.count == 0)
				{
					break;
				}
			}
		}
		if (_itemStack.count != count)
		{
			item = true;
			SetModified();
			base.Parent.NotifyListeners();
		}
		return (anyMoved: item, allMoved: _itemStack.count == 0);
	}

	public bool HasItem(ItemValue _item)
	{
		for (int i = 0; i < ItemGrid.Length; i++)
		{
			if (ItemGrid[i].itemValue.type == _item.type)
			{
				return true;
			}
		}
		return false;
	}

	public int CountItem(ItemClass _itemClass)
	{
		int num = 0;
		for (int i = 0; i < ItemGrid.Length; i++)
		{
			if (ItemGrid[i].itemValue.ItemClass == _itemClass)
			{
				num += ItemGrid[i].count;
			}
		}
		return num;
	}

	public override void Read(PooledBinaryReader _br, StreamModeRead _eStreamMode)
	{
		isReading = true;
		try
		{
			readInternal(_br, _eStreamMode);
		}
		finally
		{
			isReading = false;
		}
	}

	[PublicizedFrom(EAccessModifier.Private)]
	public void readInternal(PooledBinaryReader _br, StreamModeRead _eStreamMode)
	{
		base.Read(_br, _eStreamMode);
		int num = ((_eStreamMode != StreamModeRead.Persistency) ? 20 : ((!base.Parent.UseLocalVersioning()) ? base.Parent.GetLegacyForkVersion() : _br.ReadUInt16()));
		if (_br.ReadBoolean())
		{
			lootListName = _br.ReadString();
		}
		if (num >= 20)
		{
			if (_eStreamMode == StreamModeRead.FromServer && base.Parent.IsUserAccessing())
			{
				ItemStackGrid.Read(_br, _eStreamMode);
			}
			else
			{
				itemGrid.ReadInto(_br, _eStreamMode);
			}
			return;
		}
		if (num == 19)
		{
			bool num2 = _br.ReadBoolean();
			ulong num3 = _br.ReadUInt32();
			bool playerOwned = _br.ReadBoolean();
			itemGrid.ReadInto(_br, _eStreamMode);
			itemGrid.WorldTimeTouched = num3;
			itemGrid.PlayerOwned = playerOwned;
			if (num2 && num3 == 0L)
			{
				itemGrid.Touch();
			}
			return;
		}
		Vector2i containerSize = new Vector2i
		{
			x = _br.ReadUInt16(),
			y = _br.ReadUInt16()
		};
		_br.ReadBoolean();
		ulong worldTimeTouched = _br.ReadUInt32();
		bool playerOwned2 = _br.ReadBoolean();
		int num4 = Math.Min(_br.ReadInt16(), containerSize.x * containerSize.y);
		ItemStack[] array = ItemStack.CreateArray(num4);
		PreferenceTracker preferenceTracker = null;
		PackedBoolArray packedBoolArray = null;
		for (int i = 0; i < num4; i++)
		{
			array[i].Read(_br);
		}
		if (_br.ReadBoolean())
		{
			preferenceTracker = new PreferenceTracker(-1);
			preferenceTracker.Read(_br);
		}
		if (num >= 12)
		{
			packedBoolArray = new PackedBoolArray();
			packedBoolArray.Read(_br);
		}
		else
		{
			packedBoolArray = new PackedBoolArray(array.Length);
		}
		itemGrid.Resize(containerSize);
		itemGrid.SetItems(array, _fireSlotChanged: false);
		itemGrid.SetSlotLocks(packedBoolArray);
		itemGrid.SetPreferences(preferenceTracker);
		itemGrid.WorldTimeTouched = worldTimeTouched;
		itemGrid.PlayerOwned = playerOwned2;
	}

	public override void Write(PooledBinaryWriter _bw, StreamModeWrite _eStreamMode)
	{
		base.Write(_bw, _eStreamMode);
		if (_eStreamMode == StreamModeWrite.Persistency)
		{
			_bw.Write((ushort)20);
		}
		bool flag = !string.IsNullOrEmpty(lootListName);
		_bw.Write(flag);
		if (flag)
		{
			_bw.Write(lootListName);
		}
		itemGrid.Write(_bw, _eStreamMode);
	}

	public override bool OnLockRequestServer(int _lockingPlayerID, PooledBinaryReader _brLocalContext, ushort _channel)
	{
		if (!itemGrid.PlayerOwned && !itemGrid.Touched)
		{
			BlockValue block = GameManager.Instance.World.GetBlock(ToWorldPos());
			GameManager.Instance.lootManager.LootContainerOpened(this, _lockingPlayerID, block.Block.Tags);
		}
		return true;
	}

	public override void OnLockResponseServer(int _lockingPlayerID, PooledBinaryWriter _bwServerContext, ushort _channel)
	{
		bool flag = !itemGrid.PlayerOwned && !itemGrid.Touched;
		itemGrid.Touch();
		if (flag)
		{
			SetModified();
		}
		_bwServerContext.Write(flag);
		itemGrid.Write(_bwServerContext, StreamModeWrite.ToClient);
	}

	public override bool OnLockResponseLocal(bool _success, PooledBinaryReader _brServerContext, ushort _channel)
	{
		LocalPlayerUI uIForPrimaryPlayer = LocalPlayerUI.GetUIForPrimaryPlayer();
		if (!_success)
		{
			GameManager.ShowTooltip(uIForPrimaryPlayer.entityPlayer, Localization.Get("ttNoInteractItem"), string.Empty, "ui_denied");
			return false;
		}
		bool flag = _brServerContext.ReadBoolean();
		itemGrid.ReadInto(_brServerContext, StreamModeRead.FromServer);
		BlockValue block = GameManager.Instance.World.GetBlock(ToWorldPos());
		string localizedBlockName = block.Block.GetLocalizedBlockName();
		((XUiC_LootWindowGroup)uIForPrimaryPlayer.xui.FindWindowGroupByName(XUiC_LootWindowGroup.ID)).OpenLooting(localizedBlockName, this, flag);
		LootContainer lootContainer = LootContainer.GetLootContainer(lootListName);
		if (lootContainer != null && uIForPrimaryPlayer.entityPlayer != null)
		{
			lootContainer.ExecuteBuffActions(uIForPrimaryPlayer.entityPlayer.entityId, uIForPrimaryPlayer.entityPlayer);
		}
		if (!GameManager.Instance.World.IsEditor() && flag)
		{
			EntityPlayerLocal entityPlayer = uIForPrimaryPlayer.entityPlayer;
			entityPlayer.MinEventContext.TileEntity = this;
			entityPlayer.MinEventContext.BlockValue = block;
			entityPlayer.FireEvent(MinEventTypes.onSelfOpenLootContainer);
		}
		return true;
	}

	public override void OnUnlockedServer(int _unlockingPlayerId, ushort _channel)
	{
		GameManager.Instance.CheckDestroyTileEntity(this, ToWorldPos());
	}
}
