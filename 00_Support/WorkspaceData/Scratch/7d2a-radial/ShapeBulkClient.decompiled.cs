using System;
using System.Collections.Generic;
using UnityEngine;

public static class ShapeBulkClient
{
	private struct Pending
	{
		public int Id;

		public string ItemName;

		public int Held;

		public int Needed;

		public PipeBulkService.Mode Mode;

		public bool Swung;
	}

	private const int MaxPending = 8;

	private static readonly List<Pending> pending = new List<Pending>(8);

	private static int nextId = 1;

	public static void Press(World world, EntityPlayerLocal player, ItemClass tool, Vector3i start, BlockValue startValue, int face)
	{
		int cap = ShapeBulkService.GetCap(tool);
		ShapeBulkService.UpgradeScope clientScope = ShapeBulkService.ClientScope;
		PipeBulkService.Plan plan = ShapeBulkService.BuildPlan(world, start, face, player, cap, -1, clientScope);
		if (plan.Status == PipeBulkService.Status.Rejected)
		{
			return;
		}
		if (plan.Status == PipeBulkService.Status.Nothing || plan.Candidates == 0)
		{
			string key = ((plan.SkippedClaim > 0) ? "shapeBulkAllClaimed" : ((plan.Mode == PipeBulkService.Mode.Upgrade) ? "shapeBulkMaxTier" : "pipeBulkNothing"));
			Tooltip(player, Localization.Get(key));
			return;
		}
		ItemValue item = ItemClass.GetItem(plan.ItemName);
		if (item == null || item.IsEmpty())
		{
			return;
		}
		if (plan.Mode == PipeBulkService.Mode.Upgrade && !PipeBulkService.ToolAllowsUpgradeItem(PipeBulkService.GetRepairAction(tool), plan.ItemName))
		{
			Tooltip(player, string.Format(Localization.Get("shapeBulkNotAllowed"), ItemName(item)));
			return;
		}
		int val = player.inventory.GetItemCount(item) + player.bag.GetItemCount(item);
		int num = Math.Min(val, plan.ItemsNeeded);
		bool flag = num < plan.ItemsNeeded && AutoPull.ClientHasPullRemote(player);
		if (num <= 0 && !flag)
		{
			player.AddUIHarvestingItem(new ItemStack(item, 0), _bAddOnlyIfNotExisting: true);
			Tooltip(player, string.Format(Localization.Get("pipeBulkNeedItems"), ItemName(item)));
			return;
		}
		int num2 = ((num > 0) ? Take(player, item, num) : 0);
		if (num2 > 0 || flag)
		{
			int num3 = nextId++;
			if (nextId == int.MaxValue)
			{
				nextId = 1;
			}
			if (pending.Count >= 8)
			{
				pending.RemoveAt(0);
			}
			bool flag2 = num2 >= plan.ItemsNeeded;
			pending.Add(new Pending
			{
				Id = num3,
				ItemName = plan.ItemName,
				Held = num2,
				Needed = plan.ItemsNeeded,
				Mode = plan.Mode,
				Swung = flag2
			});
			if (flag2)
			{
				PipeBulkClient.Swing(player);
			}
			if (SingletonMonoBehaviour<ConnectionManager>.Instance.IsServer)
			{
				PipeBulkService.Result result = ShapeBulkService.ServerExecute(world, player, num3, start, startValue.type, face, plan.Mode, plan.ItemName, num2, clientScope);
				ApplyResult(result.RequestId, result.Mode, result.Status, result.ItemName, result.ItemsUsed, result.SkippedClaim, result.MoreBeyondCap, result.OutOfItems, result.Positions, result.OldTypes);
			}
			else
			{
				SingletonMonoBehaviour<ConnectionManager>.Instance.SendToServer(NetPackageManager.GetPackage<NetPackageShapeBulk>().SetupRequest(num3, start, startValue.type, face, plan.Mode, plan.ItemName, num2, clientScope));
			}
		}
	}

	public static void ApplyResult(int requestId, PipeBulkService.Mode mode, PipeBulkService.Status status, string itemName, int itemsUsed, int skippedClaim, int moreBeyondCap, bool outOfItems, List<Vector3i> positions, List<int> oldTypes)
	{
		int num = -1;
		for (int i = 0; i < ShapeBulkClient.pending.Count; i++)
		{
			if (ShapeBulkClient.pending[i].Id == requestId)
			{
				num = i;
				break;
			}
		}
		if (num < 0)
		{
			return;
		}
		Pending pending = ShapeBulkClient.pending[num];
		ShapeBulkClient.pending.RemoveAt(num);
		EntityPlayerLocal entityPlayerLocal = GameManager.Instance?.World?.GetPrimaryPlayer();
		if (entityPlayerLocal == null)
		{
			return;
		}
		ItemValue item = ItemClass.GetItem(pending.ItemName);
		bool flag = item != null && !item.IsEmpty();
		int num2 = ((status == PipeBulkService.Status.Ok) ? Math.Max(0, itemsUsed) : 0);
		int num3 = Mathf.Clamp(num2, 0, pending.Held);
		int num4 = num2 - num3;
		int num5 = pending.Held - num3;
		if (num5 > 0 && flag)
		{
			GiveBack(entityPlayerLocal, item, num5);
		}
		if (num3 > 0 && flag)
		{
			entityPlayerLocal.AddUIHarvestingItem(new ItemStack(item, -num3));
		}
		int num6 = positions?.Count ?? 0;
		if (status != PipeBulkService.Status.Ok || num6 == 0)
		{
			if (status == PipeBulkService.Status.OutOfItems && num6 == 0 && flag)
			{
				entityPlayerLocal.AddUIHarvestingItem(new ItemStack(item, 0), _bAddOnlyIfNotExisting: true);
				return;
			}
			string text = Localization.Get(status switch
			{
				PipeBulkService.Status.Changed => "shapeBulkChanged", 
				PipeBulkService.Status.NotAllowed => "shapeBulkNotAllowed", 
				PipeBulkService.Status.OutOfItems => "pipeBulkOutOfItemsNone", 
				PipeBulkService.Status.Rejected => "pipeBulkRejected", 
				_ => (skippedClaim > 0) ? "shapeBulkAllClaimed" : "pipeBulkNothing", 
			});
			if (status == PipeBulkService.Status.OutOfItems && flag)
			{
				text = string.Format(text, ItemName(item), Math.Max(1, pending.Needed - num2));
			}
			else if (status == PipeBulkService.Status.NotAllowed)
			{
				text = string.Format(text, flag ? ItemName(item) : "?");
			}
			Tooltip(entityPlayerLocal, text);
			return;
		}
		if (!pending.Swung)
		{
			PipeBulkClient.Swing(entityPlayerLocal);
		}
		Block block = ((oldTypes != null && oldTypes.Count > 0) ? Block.list[oldTypes[0]] : null);
		int num7 = 0;
		string text2;
		if (mode == PipeBulkService.Mode.Repair)
		{
			if (flag && item.ItemClass?.MadeOfMaterial != null)
			{
				num7 = (int)(item.ItemClass.MadeOfMaterial.Experience * (float)num2);
			}
			if (num7 > 0)
			{
				entityPlayerLocal.Progression.AddLevelExp(num7, "_xpFromRepairBlock", Progression.XPTypes.Repairing);
			}
			text2 = string.Format(Localization.Get("shapeBulkRepaired"), num6, BlockName(block));
		}
		else
		{
			string text3 = null;
			for (int j = 0; j < num6; j++)
			{
				if (oldTypes == null)
				{
					break;
				}
				if (j >= oldTypes.Count)
				{
					break;
				}
				Block block2 = Block.list[oldTypes[j]];
				if (block2 != null)
				{
					Block block3 = block2.UpgradeBlock.Block;
					if (block3?.blockMaterial != null)
					{
						num7 += (int)(block3.blockMaterial.Experience * (float)PipeBulkService.GetUpgradeItemCount(block2));
					}
					if (text3 == null)
					{
						text3 = block2.UpgradeSound;
					}
					QuestEventManager.Current?.BlockUpgraded(block2.GetBlockName(), positions[j]);
				}
			}
			if (num7 > 0)
			{
				entityPlayerLocal.Progression.AddLevelExp(num7, "_xpFromUpgradeBlock", Progression.XPTypes.Upgrading);
			}
			if (!string.IsNullOrEmpty(text3))
			{
				entityPlayerLocal.PlayOneShot(text3);
			}
			text2 = string.Format(Localization.Get("shapeBulkUpgraded"), num6, BlockName(block), BlockName(block?.UpgradeBlock.Block));
		}
		if (flag && num2 > 0)
		{
			text2 += string.Format(Localization.Get("shapeBulkCost"), num2, ItemName(item));
		}
		if (outOfItems && flag)
		{
			text2 += string.Format(Localization.Get("pipeBulkNoteOutOf"), ItemName(item), Math.Max(1, pending.Needed - num2));
		}
		if (num4 > 0 && flag)
		{
			text2 += AutoPull.NetworkNote(item, num4);
		}
		if (skippedClaim > 0)
		{
			text2 += string.Format(Localization.Get("pipeBulkNoteClaim"), skippedClaim);
		}
		if (moreBeyondCap > 0)
		{
			text2 += string.Format(Localization.Get("pipeBulkNoteMore"), moreBeyondCap);
		}
		Tooltip(entityPlayerLocal, text2);
	}

	private static int Take(EntityPlayerLocal player, ItemValue itemValue, int count)
	{
		int num = player.inventory.DecItem(itemValue, count);
		if (num < count)
		{
			num += player.bag.DecItem(itemValue, count - num);
		}
		return num;
	}

	private static void GiveBack(EntityPlayerLocal player, ItemValue itemValue, int count)
	{
		ItemStack itemStack = new ItemStack(itemValue.Clone(), count);
		XUiM_PlayerInventory xUiM_PlayerInventory = LocalPlayerUI.GetUIForPlayer(player)?.xui?.PlayerInventory;
		if ((xUiM_PlayerInventory == null || !xUiM_PlayerInventory.AddItem(itemStack, _playCollectSound: false)) && itemStack.count > 0)
		{
			GameManager.Instance.ItemDropServer(itemStack, player.GetPosition(), Vector3.zero, player.entityId);
		}
	}

	private static string ItemName(ItemValue itemValue)
	{
		return (itemValue?.ItemClass != null) ? itemValue.ItemClass.GetLocalizedItemName() : "?";
	}

	private static string BlockName(Block block)
	{
		return (block != null) ? block.GetLocalizedBlockName() : "?";
	}

	private static void Tooltip(EntityPlayerLocal player, string text)
	{
		if (!string.IsNullOrEmpty(text))
		{
			GameManager.ShowTooltip(player, text);
		}
	}
}
