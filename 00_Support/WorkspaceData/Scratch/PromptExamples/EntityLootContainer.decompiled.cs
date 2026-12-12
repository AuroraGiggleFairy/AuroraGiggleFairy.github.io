using System;
using Unity.Profiling;
using UnityEngine.Scripting;

[Preserve]
public class EntityLootContainer : EntityContainerAbs
{
	public string OverrideLootList = "";

	public string OverrideName = "";

	public override string LocalizedEntityName
	{
		get
		{
			if (!string.IsNullOrEmpty(OverrideName))
			{
				return Localization.Get(OverrideName);
			}
			return base.LocalizedEntityName;
		}
	}

	[PublicizedFrom(EAccessModifier.Protected)]
	public override void Awake()
	{
		pmEntityType = new ProfilerMarker("EntityLootContainer");
		base.Awake();
	}

	public override void Write(PooledBinaryWriter _bw, StreamModeWrite _eStreamMode)
	{
		base.Write(_bw, _eStreamMode);
		_bw.Write(OverrideLootList);
		_bw.Write(OverrideName);
		bag.Write(_bw, _eStreamMode);
	}

	public override void Read(byte _version, PooledBinaryReader _br, StreamModeRead _eStreamMode)
	{
		base.Read(_version, _br, _eStreamMode);
		if (_version < 35)
		{
			int num = _br.ReadUInt16();
			ItemStack[] array = ItemStack.CreateArray(num);
			for (int i = 0; i < num; i++)
			{
				array[i].Read(_br);
			}
			num = _br.ReadUInt16();
			for (int j = 0; j < num; j++)
			{
				new ItemStack().Read(_br);
			}
			if (_version >= 30)
			{
				OverrideLootList = _br.ReadString();
				OverrideName = _br.ReadString();
			}
			LootContainer lootContainer = LootContainer.GetLootContainer(GetLootList());
			int num2 = array.Length;
			if (lootContainer != null)
			{
				num2 = Math.Max(num2, lootContainer.size.x * lootContainer.size.y);
			}
			if (num2 > array.Length)
			{
				ItemStack[] array2 = ItemStack.CreateArray(num2);
				for (int k = 0; k < array.Length; k++)
				{
					array2[k] = array[k];
				}
				array = array2;
			}
			bag.SetSlots(array);
		}
		else
		{
			if (_version >= 30)
			{
				OverrideLootList = _br.ReadString();
				OverrideName = _br.ReadString();
			}
			if (_version >= 35)
			{
				bag.ReadInto(_br, _eStreamMode);
			}
		}
	}

	public override string GetLootList()
	{
		if (!(OverrideLootList != ""))
		{
			return lootList;
		}
		return OverrideLootList;
	}

	[PublicizedFrom(EAccessModifier.Protected)]
	public override void HandleNavObject()
	{
		if (EntityClass.list[entityClass].NavObject != "")
		{
			NavObject = NavObjectManager.Instance.RegisterNavObject(EntityClass.list[entityClass].NavObject, this);
		}
	}

	public void SetContent(ItemStack[] _inventory, int _slotCountOverride = 0)
	{
		int val = 0;
		if (_slotCountOverride > 0)
		{
			val = _slotCountOverride;
		}
		else
		{
			LootContainer lootContainer = LootContainer.GetLootContainer(GetLootList());
			if (lootContainer != null)
			{
				Vector2i size = lootContainer.size;
				val = size.x * size.y;
			}
			val = Math.Max(val, (_inventory != null) ? _inventory.Length : 0);
		}
		if (val > 0)
		{
			ItemStack[] array = ItemStack.CreateArray(val);
			int num = 0;
			while (_inventory != null && num < _inventory.Length && num < array.Length)
			{
				array[num] = _inventory[num].Clone();
				num++;
			}
			bag.SetSlots(array);
			bag.ItemGrid.Touch();
		}
	}

	public override int DamageEntity(DamageSource _damageSource, int _strength, bool _criticalHit, float impulseScale = 1f)
	{
		if (_strength >= 99999)
		{
			removeBackpack("damaged");
		}
		return base.DamageEntity(_damageSource, _strength, _criticalHit, impulseScale);
	}

	public override string ToString()
	{
		return "[type=" + GetType().Name + ", name=" + ((itemClass != null) ? itemClass.GetItemName() : "?") + "]";
	}
}
