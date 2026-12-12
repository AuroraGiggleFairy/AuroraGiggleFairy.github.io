// Moves like items between bags, carts and chests.
namespace SortingCart
{
	internal static class ItemMover
	{
		public static int MoveLikeItems(StorageBox source, StorageBox dest, bool likeItemsOnly)
		{
			if (source?.Items == null || dest?.Items == null)
			{
				return 0;
			}

			int moved = 0;
			for (int s = 0; s < source.Items.Length; s++)
			{
				ItemStack slot = source.Items[s];
				if (slot == null || slot.IsEmpty() || source.IsSlotLocked(s))
				{
					continue;
				}

				ItemValue want = StackAccess.Value(slot);
				int have = StackAccess.Count(slot);
				if (want == null || want.type < 1 || have < 1)
				{
					continue;
				}

				if (likeItemsOnly && CountType(dest, want.type) <= 0)
				{
					continue;
				}

				int destBefore = CountType(dest, want.type);
				int placed = PlaceIntoDest(dest, want, have);
				int gained = CountType(dest, want.type) - destBefore;
				if (gained < 1)
				{
					continue;
				}

				if (gained > placed)
				{
					gained = placed;
				}

				if (gained > have)
				{
					gained = have;
				}

				int remain = have - gained;
				source.SetItemSilent(s, remain <= 0 ? ItemStack.Empty : new ItemStack(want.Clone(), remain));
				moved += gained;
			}

			return moved;
		}

		public static int MoveLikeItemsFromBag(Bag bag, StorageBox dest, bool likeItemsOnly, bool[] skip = null)
		{
			if (bag == null || dest?.Items == null)
			{
				return 0;
			}

			ItemStack[] slots = BagAccess.GetSlots(bag);
			if (slots == null)
			{
				return 0;
			}

			int moved = 0;
			for (int s = 0; s < slots.Length; s++)
			{
				if (skip != null && s < skip.Length && skip[s])
				{
					continue;
				}

				ItemStack slot = slots[s];
				if (slot == null || slot.IsEmpty() || StorageUtil.IsBagSlotLocked(bag, s))
				{
					continue;
				}

				ItemValue want = StackAccess.Value(slot);
				int have = StackAccess.Count(slot);
				if (want == null || want.type < 1 || have < 1)
				{
					continue;
				}

				if (likeItemsOnly && CountType(dest, want.type) <= 0)
				{
					continue;
				}

				int destBefore = CountType(dest, want.type);
				int placed = PlaceIntoDest(dest, want, have);
				int gained = CountType(dest, want.type) - destBefore;
				if (gained < 1)
				{
					continue;
				}

				if (gained > placed)
				{
					gained = placed;
				}

				if (gained > have)
				{
					gained = have;
				}

				int remain = have - gained;
				BagAccess.SetSlot(bag, s, remain <= 0 ? ItemStack.Empty : new ItemStack(want.Clone(), remain));
				moved += gained;
			}

			return moved;
		}

		public static int TakeLikeItemsFromBagOnly(Bag bag, System.Collections.Generic.IList<StorageBox> dests)
		{
			_ = bag;
			_ = dests;
			return 0;
		}

		private static int LikeItemRoom(StorageBox dest, ItemValue want)
		{
			if (dest?.Items == null || want == null)
			{
				return 0;
			}

			int type = want.type;
			int max = want.ItemClass?.Stacknumber != null ? want.ItemClass.Stacknumber.Value : 1;
			if (max < 1)
			{
				max = 1;
			}

			bool found = false;
			int room = 0;
			int empty = 0;
			for (int i = 0; i < dest.Items.Length; i++)
			{
				if (dest.IsSlotLocked(i))
				{
					continue;
				}

				ItemStack stack = dest.Items[i];
				if (stack == null || stack.IsEmpty())
				{
					empty++;
					continue;
				}

				ItemValue destValue = StackAccess.Value(stack);
				if (!SameKind(destValue, want))
				{
					continue;
				}

				found = true;
				int space = max - StackAccess.Count(stack);
				if (space > 0)
				{
					room += space;
				}
			}

			return found ? room + empty * max : 0;
		}

		public static int MoveLikeItemsFromBagToBag(Bag source, Bag dest, bool likeItemsOnly)
		{
			if (source == null || dest == null)
			{
				return 0;
			}

			ItemStack[] sourceSlots = BagAccess.GetSlots(source);
			if (sourceSlots == null)
			{
				return 0;
			}

			int moved = 0;
			for (int s = 0; s < sourceSlots.Length; s++)
			{
				ItemStack slot = sourceSlots[s];
				if (slot == null || slot.IsEmpty() || StorageUtil.IsBagSlotLocked(source, s))
				{
					continue;
				}

				ItemValue want = StackAccess.Value(slot);
				int have = StackAccess.Count(slot);
				if (want == null || want.type < 1 || have < 1)
				{
					continue;
				}

				if (likeItemsOnly && CountTypeBag(dest, want.type) <= 0)
				{
					continue;
				}

				int destBefore = CountTypeBag(dest, want.type);
				int placed = PlaceIntoBag(dest, want, have);
				int gained = CountTypeBag(dest, want.type) - destBefore;
				if (gained < 1)
				{
					continue;
				}

				if (gained > placed)
				{
					gained = placed;
				}

				if (gained > have)
				{
					gained = have;
				}

				int remain = have - gained;
				BagAccess.SetSlot(source, s, remain <= 0 ? ItemStack.Empty : new ItemStack(want.Clone(), remain));
				moved += gained;
			}

			return moved;
		}

		private static int MoveLikeItemsToBagSlots(ItemStack[] sourceSlots, Bag source, ItemStack[] destItems, PackedBoolArray destLocks, bool likeItemsOnly)
		{
			int moved = 0;
			for (int s = 0; s < sourceSlots.Length; s++)
			{
				if (sourceSlots[s] == null || sourceSlots[s].IsEmpty() || StorageUtil.IsBagSlotLocked(source, s))
				{
					continue;
				}

				int before = StackAccess.Count(sourceSlots[s]);
				MoveStackToArray(sourceSlots, s, destItems, destLocks, likeItemsOnly);
				int after = sourceSlots[s] == null || sourceSlots[s].IsEmpty() ? 0 : StackAccess.Count(sourceSlots[s]);
				if (after != before)
				{
					BagAccess.SetSlot(source, s, after == 0 ? ItemStack.Empty : sourceSlots[s]);
					moved += before - after;
				}
			}

			return moved;
		}

		public static int MoveLikeItemsToBagSlots(StorageBox source, ItemStack[] destItems, PackedBoolArray destLocks, bool likeItemsOnly)
		{
			if (source?.Items == null || destItems == null)
			{
				return 0;
			}

			int moved = 0;
			for (int s = 0; s < source.Items.Length; s++)
			{
				if (source.Items[s] == null || source.Items[s].IsEmpty() || source.IsSlotLocked(s))
				{
					continue;
				}

				moved += MoveStackToArray(source.Items, s, destItems, destLocks, likeItemsOnly);
			}

			if (moved > 0)
			{
				source.SetModified();
			}

			return moved;
		}

		private static int MoveStack(ItemStack[] sourceItems, int sourceIndex, StorageBox dest, bool likeItemsOnly, System.Action afterChange)
		{
			ItemStack stack = sourceItems[sourceIndex];
			if (stack == null || stack.IsEmpty())
			{
				return 0;
			}

			int start = StackAccess.Count(stack);
			bool foundMatch = false;
			ItemValue stackValue = StackAccess.Value(stack);
			for (int t = 0; t < dest.Items.Length; t++)
			{
				if (dest.IsSlotLocked(t))
				{
					continue;
				}

				ItemValue destValue = StackAccess.Value(dest.Items[t]);
				if (!SameKind(destValue, stackValue))
				{
					continue;
				}

				foundMatch = true;
				(_, bool allMoved) = dest.TryStackItem(t, stack);
				if (allMoved)
				{
					sourceItems[sourceIndex] = ItemStack.Empty;
					afterChange?.Invoke();
					return start;
				}
			}

			if (likeItemsOnly && !foundMatch)
			{
				return start - StackAccess.Count(stack);
			}

			if ((foundMatch || !likeItemsOnly) && !stack.IsEmpty() && dest.AddItem(stack))
			{
				sourceItems[sourceIndex] = ItemStack.Empty;
				afterChange?.Invoke();
				return start;
			}

			return start - StackAccess.Count(stack);
		}

		private static int MoveStackToArray(ItemStack[] sourceItems, int sourceIndex, ItemStack[] destItems, PackedBoolArray destLocks, bool likeItemsOnly)
		{
			ItemStack stack = sourceItems[sourceIndex];
			if (stack == null || stack.IsEmpty())
			{
				return 0;
			}

			int start = StackAccess.Count(stack);
			ItemValue stackValue = StackAccess.Value(stack);
			bool foundMatch = false;
			for (int t = 0; t < destItems.Length; t++)
			{
				if (IsLocked(destLocks, t))
				{
					continue;
				}

				if (destItems[t] == null || destItems[t].IsEmpty())
				{
					continue;
				}

				ItemValue destValue = StackAccess.Value(destItems[t]);
				if (!SameKind(destValue, stackValue))
				{
					continue;
				}

				foundMatch = true;
				int space = destValue.ItemClass.Stacknumber.Value - StackAccess.Count(destItems[t]);
				if (space <= 0)
				{
					continue;
				}

				int stackCount = StackAccess.Count(stack);
				int take = stackCount < space ? stackCount : space;
				StackAccess.SetCount(destItems[t], StackAccess.Count(destItems[t]) + take);
				StackAccess.SetCount(stack, stackCount - take);
				if (StackAccess.Count(stack) <= 0)
				{
					sourceItems[sourceIndex] = ItemStack.Empty;
					return start;
				}
			}

			if (likeItemsOnly && !foundMatch)
			{
				return start - StackAccess.Count(stack);
			}

			if (foundMatch || !likeItemsOnly)
			{
				for (int t = 0; t < destItems.Length; t++)
				{
					if (IsLocked(destLocks, t))
					{
						continue;
					}

					if (destItems[t] == null || destItems[t].IsEmpty())
					{
						destItems[t] = stack.Clone();
						sourceItems[sourceIndex] = ItemStack.Empty;
						return start;
					}
				}
			}

			return start - StackAccess.Count(stack);
		}

		public static int MoveLikeItemsToBag(StorageBox source, Bag dest, bool likeItemsOnly)
		{
			if (source?.Items == null || dest == null)
			{
				return 0;
			}

			int moved = 0;
			for (int s = 0; s < source.Items.Length; s++)
			{
				ItemStack slot = source.Items[s];
				if (slot == null || slot.IsEmpty() || source.IsSlotLocked(s))
				{
					continue;
				}

				ItemValue want = StackAccess.Value(slot);
				int have = StackAccess.Count(slot);
				if (want == null || want.type < 1 || have < 1)
				{
					continue;
				}

				if (likeItemsOnly && CountTypeBag(dest, want.type) <= 0)
				{
					continue;
				}

				int destBefore = CountTypeBag(dest, want.type);
				int placed = PlaceIntoBag(dest, want, have);
				int gained = CountTypeBag(dest, want.type) - destBefore;
				if (gained < 1)
				{
					continue;
				}

				if (gained > placed)
				{
					gained = placed;
				}

				if (gained > have)
				{
					gained = have;
				}

				int remain = have - gained;
				source.UpdateSlot(s, remain <= 0 ? ItemStack.Empty : new ItemStack(want.Clone(), remain));
				moved += gained;
			}

			if (moved > 0)
			{
				source.SetModified();
			}

			return moved;
		}

		private static int CountTypeBag(Bag dest, int type)
		{
			ItemStack[] slots = BagAccess.GetSlots(dest);
			if (slots == null || type < 1)
			{
				return 0;
			}

			int count = 0;
			for (int i = 0; i < slots.Length; i++)
			{
				if (StorageUtil.IsBagSlotLocked(dest, i))
				{
					continue;
				}

				ItemStack stack = slots[i];
				if (stack == null || stack.IsEmpty())
				{
					continue;
				}

				ItemValue value = StackAccess.Value(stack);
				if (value != null && value.type == type)
				{
					count += StackAccess.Count(stack);
				}
			}

			return count;
		}

		private static int PlaceIntoBag(Bag dest, ItemValue want, int count)
		{
			ItemStack[] slots = BagAccess.GetSlots(dest);
			if (slots == null)
			{
				return 0;
			}

			int left = count;
			int max = MaxStack(want);
			for (int t = 0; t < slots.Length && left > 0; t++)
			{
				if (StorageUtil.IsBagSlotLocked(dest, t))
				{
					continue;
				}

				ItemStack slot = slots[t];
				if (slot == null || slot.IsEmpty())
				{
					continue;
				}

				ItemValue destValue = StackAccess.Value(slot);
				if (destValue == null || destValue.type != want.type)
				{
					continue;
				}

				int space = max - StackAccess.Count(slot);
				if (space <= 0)
				{
					continue;
				}

				int take = left < space ? left : space;
				BagAccess.SetSlot(dest, t, new ItemStack(destValue.Clone(), StackAccess.Count(slot) + take));
				left -= take;
			}

			for (int t = 0; t < slots.Length && left > 0; t++)
			{
				if (StorageUtil.IsBagSlotLocked(dest, t))
				{
					continue;
				}

				ItemStack slot = slots[t];
				if (slot != null && !slot.IsEmpty())
				{
					continue;
				}

				int take = left < max ? left : max;
				BagAccess.SetSlot(dest, t, new ItemStack(want.Clone(), take));
				left -= take;
			}

			return count - left;
		}

		private static int CountType(StorageBox dest, int type)
		{
			if (dest?.Items == null || type < 1)
			{
				return 0;
			}

			int count = 0;
			for (int i = 0; i < dest.Items.Length; i++)
			{
				ItemStack stack = dest.Items[i];
				if (stack == null || stack.IsEmpty())
				{
					continue;
				}

				ItemValue value = StackAccess.Value(stack);
				if (value != null && value.type == type)
				{
					count += StackAccess.Count(stack);
				}
			}

			return count;
		}

		private static int PlaceIntoDest(StorageBox dest, ItemValue want, int count)
		{
			int left = count;
			int max = MaxStack(want);
			for (int t = 0; t < dest.Items.Length && left > 0; t++)
			{
				if (dest.IsSlotLocked(t))
				{
					continue;
				}

				ItemStack slot = dest.Items[t];
				if (slot == null || slot.IsEmpty())
				{
					continue;
				}

				ItemValue destValue = StackAccess.Value(slot);
				if (destValue == null || destValue.type != want.type)
				{
					continue;
				}

				int space = max - StackAccess.Count(slot);
				if (space <= 0)
				{
					continue;
				}

				int take = left < space ? left : space;
				dest.SetItemSilent(t, new ItemStack(destValue.Clone(), StackAccess.Count(slot) + take));
				left -= take;
			}

			for (int t = 0; t < dest.Items.Length && left > 0; t++)
			{
				if (dest.IsSlotLocked(t))
				{
					continue;
				}

				ItemStack slot = dest.Items[t];
				if (slot != null && !slot.IsEmpty())
				{
					continue;
				}

				int take = left < max ? left : max;
				dest.SetItemSilent(t, new ItemStack(want.Clone(), take));
				left -= take;
			}

			return count - left;
		}

		private static int MaxStack(ItemValue want)
		{
			ItemClass itemClass = want?.ItemClass;
			if (itemClass == null && want != null && want.type > 0)
			{
				itemClass = ItemClass.GetForId(want.type);
			}

			int max = 1;
			if (itemClass != null)
			{
				if (itemClass.Stacknumber != null && itemClass.Stacknumber.Value > 0)
				{
					max = itemClass.Stacknumber.Value;
				}
				else if (itemClass.MaxCount > 0)
				{
					max = itemClass.MaxCount;
				}
			}

			return max < 1 ? 1 : max;
		}

		private static bool SameKind(ItemValue a, ItemValue b)
		{
			if (a == null || b == null || a.type < 1 || b.type < 1)
			{
				return false;
			}

			return a.type == b.type;
		}

		private static bool IsLocked(PackedBoolArray locks, int index)
		{
			return locks != null && index >= 0 && index < locks.Length && locks[index];
		}

		private static void SortDest(StorageBox dest)
		{
			dest.ApplySortedItems(StackSortUtil.CombineAndSortStacks(dest.Items, 0, dest.SlotLocks));
		}

		private static void SortBag(Bag dest)
		{
			ItemStack[] slots = BagAccess.GetSlots(dest);
			if (slots == null)
			{
				return;
			}

			BagAccess.SetSlots(dest, StackSortUtil.CombineAndSortStacks(slots, 0, BagAccess.LockedSlots(dest)));
		}
	}
}
