using System.Collections.Generic;
using UniLinq;

public static class StackSortUtil
{
	public static ItemStack[] CombineAndSortStacks(ItemStack[] _stacks, int _ignoreSlots = 0, PackedBoolArray _ignoredSlots = null)
	{
		ItemStack[] array = new ItemStack[_stacks.Length];
		for (int i = 0; i < _stacks.Length; i++)
		{
			array[i] = _stacks[i].Clone();
		}
		_stacks = array;
		for (int j = _ignoreSlots; j < _stacks.Length - 1; j++)
		{
			if (_stacks[j].IsEmpty() && !IsIgnoredSlot(_ignoreSlots, _ignoredSlots, j))
			{
				for (int k = j + 1; k < _stacks.Length; k++)
				{
					if (!_stacks[k].IsEmpty() && !IsIgnoredSlot(_ignoreSlots, _ignoredSlots, k))
					{
						_stacks[j] = _stacks[k];
						_stacks[k] = ItemStack.Empty;
						break;
					}
				}
			}
			if (_stacks[j].IsEmpty())
			{
				continue;
			}
			ItemClass itemClass = _stacks[j].itemValue.ItemClass;
			int num = itemClass.MaxCount - _stacks[j].count;
			if (itemClass.HasQuality || num == 0)
			{
				continue;
			}
			for (int l = j + 1; l < _stacks.Length; l++)
			{
				if (IsIgnoredSlot(_ignoreSlots, _ignoredSlots, l))
				{
					continue;
				}
				if (_stacks[j].itemValue.type == _stacks[l].itemValue.type)
				{
					int num2 = Utils.FastMin(_stacks[l].count, num);
					_stacks[j].count += num2;
					_stacks[l].count -= num2;
					num -= num2;
					if (_stacks[l].count == 0)
					{
						_stacks[l] = ItemStack.Empty;
					}
				}
				if (num == 0)
				{
					break;
				}
			}
		}
		_stacks = SortStacks(_stacks, _ignoreSlots, _ignoredSlots);
		return _stacks;
	}

	public static ItemStack[] SortStacks(ItemStack[] _stacks, int _ignoreSlots = 0, PackedBoolArray _ignoredSlots = null)
	{
		ItemStack[] array = new ItemStack[_stacks.Length];
		for (int i = 0; i < _stacks.Length; i++)
		{
			if (IsIgnoredSlot(_ignoreSlots, _ignoredSlots, i))
			{
				array[i] = _stacks[i];
				_stacks[i] = ItemStack.Empty;
			}
		}
		IEnumerator<ItemStack> enumerator = _stacks.OrderBy(getGroup).ThenBy(getName).ThenBy([PublicizedFrom(EAccessModifier.Internal)] (ItemStack _stack) => _stack.itemValue.Quality)
			.ThenByDescending([PublicizedFrom(EAccessModifier.Internal)] (ItemStack _stack) => _stack.itemValue.UseTimes)
			.GetEnumerator();
		bool flag = enumerator.MoveNext();
		int num;
		for (num = 0; num < array.Length && flag; num++)
		{
			if (!IsIgnoredSlot(_ignoreSlots, _ignoredSlots, num))
			{
				array[num] = enumerator.Current;
				flag = enumerator.MoveNext();
			}
		}
		for (; num < array.Length; num++)
		{
			array[num] = ItemStack.Empty;
		}
		enumerator.Dispose();
		return array;
	}

	public static bool IsIgnoredSlot(int _ignoreSlots, PackedBoolArray _ignoredSlots, int _slot)
	{
		if (_slot >= _ignoreSlots)
		{
			if (_ignoredSlots != null && _slot < _ignoredSlots.Length)
			{
				return _ignoredSlots[_slot];
			}
			return false;
		}
		return true;
	}

	[PublicizedFrom(EAccessModifier.Private)]
	public static string getGroup(ItemStack _stack)
	{
		ItemClass forId = ItemClass.GetForId(_stack.itemValue.type);
		if (forId == null)
		{
			return "zzzzz";
		}
		if (forId.IsBlock())
		{
			return "aaaaa";
		}
		return forId.Groups[0];
	}

	[PublicizedFrom(EAccessModifier.Private)]
	public static string getName(ItemStack _stack)
	{
		ItemClass forId = ItemClass.GetForId(_stack.itemValue.type);
		if (forId == null)
		{
			return "zzzzz";
		}
		return forId.GetLocalizedItemName();
	}
}
