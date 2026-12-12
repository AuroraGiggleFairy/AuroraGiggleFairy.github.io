using System;
using System.Collections.Generic;
using UnityEngine;

public static class PipeBulkService
{
	public enum Mode : byte
	{
		None,
		Repair,
		Upgrade
	}

	public enum Status : byte
	{
		Ok,
		Nothing,
		OutOfItems,
		Changed,
		Rejected,
		NotAllowed
	}

	public struct Plan
	{
		public Mode Mode;

		public Status Status;

		public string ItemName;

		public int Candidates;

		public int ItemsNeeded;

		public int SkippedClaim;

		public int MoreBeyondCap;

		public int ToTier;
	}

	public struct Result
	{
		public int RequestId;

		public Mode Mode;

		public Status Status;

		public string ItemName;

		public int ItemsUsed;

		public int SkippedClaim;

		public int MoreBeyondCap;

		public bool OutOfItems;

		public int ToTier;

		public List<Vector3i> Positions;

		public List<int> OldTypes;
	}

	public const string ToolTag = "PipeBulkUpgrade";

	public const string PropBulkMax = "PipeBulkMax";

	public const int DefaultCap = 64;

	public const int HardCap = 256;

	public const float RunRadius = 32f;

	public const int MaxVisit = 2048;

	public const float MaxStartDistance = 8f;

	private static readonly FastTags<TagGroup.Global> toolTags = FastTags<TagGroup.Global>.Parse("PipeBulkUpgrade");

	private static readonly List<Vector3i> bfs = new List<Vector3i>(256);

	private static readonly HashSet<Vector3i> visited = new HashSet<Vector3i>();

	private static readonly List<Vector3i> picked = new List<Vector3i>(256);

	private static readonly List<int> pickedCost = new List<int>(256);

	private static readonly List<BlockChangeInfo> changes = new List<BlockChangeInfo>(256);

	private static int[] tierKeyByType;

	private static readonly List<string> tierKeys = new List<string>();

	private static readonly List<Vector3i> resultPositions = new List<Vector3i>(256);

	private static readonly List<int> resultOldTypes = new List<int>(256);

	public static List<Vector3i> PickedPositions => picked;

	public static bool IsBulkTool(ItemClass itemClass)
	{
		return itemClass?.HasAnyTags(toolTags) ?? false;
	}

	public static int GetCap(ItemClass itemClass)
	{
		int optionalValue = 64;
		if (itemClass?.Properties != null && itemClass.Properties.Contains("PipeBulkMax"))
		{
			itemClass.Properties.ParseInt("PipeBulkMax", ref optionalValue);
		}
		if (optionalValue < 1)
		{
			optionalValue = 1;
		}
		if (optionalValue > 256)
		{
			optionalValue = 256;
		}
		return optionalValue;
	}

	public static ItemActionRepair GetRepairAction(ItemClass itemClass)
	{
		if (itemClass?.Actions == null)
		{
			return null;
		}
		for (int i = 0; i < itemClass.Actions.Length; i++)
		{
			if (itemClass.Actions[i] is ItemActionRepair result)
			{
				return result;
			}
		}
		return null;
	}

	public static bool ToolAllowsUpgradeItem(ItemActionRepair action, string itemName)
	{
		if (action == null || string.IsNullOrEmpty(itemName))
		{
			return false;
		}
		if (!string.IsNullOrEmpty(action.allowedUpgradeItems) && !action.allowedUpgradeItems.ContainsCaseInsensitive(itemName))
		{
			return false;
		}
		if (!string.IsNullOrEmpty(action.restrictedUpgradeItems) && action.restrictedUpgradeItems.ContainsCaseInsensitive(itemName))
		{
			return false;
		}
		return true;
	}

	public static int GetTierKey(Block block)
	{
		if (block == null)
		{
			return -1;
		}
		int blockID = block.blockID;
		if (tierKeyByType == null || blockID >= tierKeyByType.Length)
		{
			int num = Math.Max(blockID + 1, (Block.list != null) ? Block.list.Length : (blockID + 1));
			int[] array = new int[num];
			for (int i = 0; i < num; i++)
			{
				array[i] = -2;
			}
			if (tierKeyByType != null)
			{
				Array.Copy(tierKeyByType, array, tierKeyByType.Length);
			}
			tierKeyByType = array;
		}
		int num2 = tierKeyByType[blockID];
		if (num2 != -2)
		{
			return num2;
		}
		num2 = -1;
		if (PipeConnectivity.TryGetAutoFamily(block, out var _))
		{
			string text = block.Properties.GetString("PipeShapeSet");
			if (string.IsNullOrEmpty(text))
			{
				string text2 = block.Properties.GetString("Model");
				int num3 = text2?.LastIndexOf('?') ?? (-1);
				text = ((num3 >= 0) ? text2.Substring(num3 + 1) : text2);
			}
			if (!string.IsNullOrEmpty(text))
			{
				num2 = tierKeys.IndexOf(text);
				if (num2 < 0)
				{
					tierKeys.Add(text);
					num2 = tierKeys.Count - 1;
				}
			}
		}
		tierKeyByType[blockID] = num2;
		return num2;
	}

	public static int GetTierNumber(Block block)
	{
		int tierKey = GetTierKey(block);
		if (tierKey < 0)
		{
			return 0;
		}
		string text = tierKeys[tierKey];
		int num = text.Length;
		while (num > 0 && char.IsDigit(text[num - 1]))
		{
			num--;
		}
		int result;
		return (num < text.Length && int.TryParse(text.Substring(num), out result)) ? result : 0;
	}

	public static bool IsBulkPipe(BlockValue value)
	{
		return !value.isair && !value.ischild && GetTierKey(value.Block) >= 0;
	}

	public static bool IsBulkPipeFor(ItemClass tool, BlockValue value)
	{
		return IsBulkPipe(value) && MassUpgradeConfig.IsPipeEligible(tool, value.Block);
	}

	public static string GetUpgradeItemName(Block block)
	{
		if (block == null || block.UpgradeBlock.isair)
		{
			return null;
		}
		string text = block.Properties.GetString(Block.PropUpgradeBlockClass, "Item");
		if (text != null && text.Length == 1 && text[0] == 'r' && block.RepairItems != null && block.RepairItems.Count > 0)
		{
			text = block.RepairItems[0].ItemName;
		}
		return string.IsNullOrEmpty(text) ? null : text;
	}

	public static int GetUpgradeItemCount(Block block)
	{
		int optionalValue = 1;
		block?.Properties.ParseInt(Block.PropUpgradeBlockClass, Block.PropUpgradeBlockItemCount, ref optionalValue);
		return (optionalValue >= 0) ? optionalValue : 0;
	}

	public static string GetRepairItemName(Block block)
	{
		return (block?.RepairItems != null && block.RepairItems.Count == 1) ? block.RepairItems[0].ItemName : null;
	}

	public static int GetRepairCost(BlockValue value)
	{
		Block block = value.Block;
		if (block?.RepairItems == null || block.RepairItems.Count == 0 || block.MaxDamage <= 0 || value.damage <= 0)
		{
			return 0;
		}
		float num = (float)value.damage / (float)block.MaxDamage;
		return Utils.FastMax((int)((float)block.RepairItems[0].Count * num * block.ResourceScale), 1);
	}

	public static Plan BuildPlan(WorldBase world, Vector3i start, EntityPlayer player, int cap, int budget)
	{
		Plan result = new Plan
		{
			ItemName = string.Empty
		};
		picked.Clear();
		pickedCost.Clear();
		if (world == null || player == null)
		{
			result.Status = Status.Rejected;
			return result;
		}
		ItemClass tool = player.inventory?.holdingItem;
		BlockValue block = world.GetBlock(start);
		if (!IsBulkPipeFor(tool, block))
		{
			result.Status = Status.Rejected;
			return result;
		}
		int tierKey = GetTierKey(block.Block);
		CollectRun(world, start, tierKey, player.GetPosition(), tool);
		PersistentPlayerData persistentPlayerData = GameManager.Instance?.persistentPlayers?.GetPlayerDataFromEntityID(player.entityId);
		bool flag = false;
		for (int i = 0; i < bfs.Count; i++)
		{
			if (world.GetBlock(bfs[i]).damage > 0)
			{
				flag = true;
				break;
			}
		}
		result.Mode = (flag ? Mode.Repair : Mode.Upgrade);
		int num = 0;
		bool flag2 = false;
		for (int j = 0; j < bfs.Count; j++)
		{
			Vector3i vector3i = bfs[j];
			BlockValue block2 = world.GetBlock(vector3i);
			Block block3 = block2.Block;
			string text;
			int num2;
			if (result.Mode == Mode.Repair)
			{
				if (block2.damage <= 0)
				{
					continue;
				}
				text = GetRepairItemName(block3);
				if (text == null)
				{
					continue;
				}
				num2 = GetRepairCost(block2);
			}
			else
			{
				text = GetUpgradeItemName(block3);
				if (text == null)
				{
					continue;
				}
				num2 = GetUpgradeItemCount(block3);
				if (result.ToTier == 0)
				{
					result.ToTier = GetTierNumber(block3.UpgradeBlock.Block);
				}
			}
			if (result.ItemName.Length == 0)
			{
				result.ItemName = text;
			}
			else if (!string.Equals(result.ItemName, text, StringComparison.Ordinal))
			{
				continue;
			}
			if (persistentPlayerData != null && !world.CanPlaceBlockAt(vector3i, persistentPlayerData))
			{
				result.SkippedClaim++;
				continue;
			}
			if (picked.Count >= cap)
			{
				result.MoreBeyondCap++;
				continue;
			}
			if (budget >= 0 && num + num2 > budget)
			{
				flag2 = true;
				break;
			}
			num += num2;
			picked.Add(vector3i);
			pickedCost.Add(num2);
		}
		result.Candidates = picked.Count;
		result.ItemsNeeded = num;
		if (picked.Count == 0)
		{
			result.Status = ((!flag2) ? Status.Nothing : Status.OutOfItems);
		}
		else
		{
			result.Status = (flag2 ? Status.OutOfItems : Status.Ok);
		}
		return result;
	}

	private static void CollectRun(WorldBase world, Vector3i start, int key, Vector3 playerPos, ItemClass tool)
	{
		bfs.Clear();
		visited.Clear();
		bfs.Add(start);
		visited.Add(start);
		float num = 1024f;
		for (int i = 0; i < bfs.Count; i++)
		{
			if (bfs.Count >= 2048)
			{
				break;
			}
			Vector3i vector3i = bfs[i];
			BlockValue block = world.GetBlock(vector3i);
			byte mask = PipeConnectivity.GetMask(block);
			for (int j = 0; j < 6; j++)
			{
				if ((mask & (1 << j)) == 0)
				{
					continue;
				}
				Vector3i vector3i2 = vector3i + PipeConnectivity.SideOffsets[j];
				if (visited.Contains(vector3i2) || world.GetChunkFromWorldPos(vector3i2) == null)
				{
					continue;
				}
				Vector3 vector = new Vector3((float)vector3i2.x + 0.5f, (float)vector3i2.y + 0.5f, (float)vector3i2.z + 0.5f);
				if ((vector - playerPos).sqrMagnitude > num)
				{
					continue;
				}
				BlockValue block2 = world.GetBlock(vector3i2);
				if (IsBulkPipeFor(tool, block2) && GetTierKey(block2.Block) == key && (PipeConnectivity.GetMask(block2) & (1 << (j ^ 1))) != 0)
				{
					visited.Add(vector3i2);
					bfs.Add(vector3i2);
					if (bfs.Count >= 2048)
					{
						break;
					}
				}
			}
		}
	}

	public static Result ServerExecute(World world, EntityPlayer player, int requestId, Vector3i start, int startType, Mode clientMode, string clientItem, int held)
	{
		Result result = new Result
		{
			RequestId = requestId,
			Mode = clientMode,
			ItemName = (clientItem ?? string.Empty)
		};
		resultPositions.Clear();
		resultOldTypes.Clear();
		result.Positions = resultPositions;
		result.OldTypes = resultOldTypes;
		if (world == null || player == null || player.IsDead() || held < 0)
		{
			result.Status = Status.Rejected;
			return result;
		}
		ItemClass itemClass = player.inventory?.holdingItem;
		if (!IsBulkTool(itemClass))
		{
			result.Status = Status.Rejected;
			return result;
		}
		Vector3 vector = new Vector3((float)start.x + 0.5f, (float)start.y + 0.5f, (float)start.z + 0.5f);
		if ((vector - player.GetPosition()).sqrMagnitude > 64f || world.GetChunkFromWorldPos(start) == null)
		{
			result.Status = Status.Rejected;
			return result;
		}
		BlockValue block = world.GetBlock(start);
		if (block.type != startType || !IsBulkPipeFor(itemClass, block))
		{
			result.Status = Status.Changed;
			return result;
		}
		int cap = GetCap(itemClass);
		Plan plan = BuildPlan(world, start, player, cap, held);
		result.SkippedClaim = plan.SkippedClaim;
		result.MoreBeyondCap = plan.MoreBeyondCap;
		result.ToTier = plan.ToTier;
		if (plan.Mode != clientMode || (plan.ItemName.Length > 0 && !string.Equals(plan.ItemName, clientItem, StringComparison.Ordinal)))
		{
			result.Status = Status.Changed;
			return result;
		}
		if (plan.Mode == Mode.Upgrade && plan.ItemName.Length > 0 && !ToolAllowsUpgradeItem(GetRepairAction(itemClass), plan.ItemName))
		{
			result.Status = Status.NotAllowed;
			return result;
		}
		if (plan.Status == Status.OutOfItems && plan.ItemName.Length > 0)
		{
			plan = TopUpFromNetwork(world, player, start, cap, held, plan);
			result.SkippedClaim = plan.SkippedClaim;
			result.MoreBeyondCap = plan.MoreBeyondCap;
			result.ToTier = plan.ToTier;
		}
		result.OutOfItems = plan.Status == Status.OutOfItems;
		if (picked.Count == 0)
		{
			result.Status = plan.Status;
			return result;
		}
		changes.Clear();
		for (int i = 0; i < picked.Count; i++)
		{
			Vector3i vector3i = picked[i];
			BlockValue block2 = world.GetBlock(vector3i);
			BlockValue blockValue;
			if (plan.Mode == Mode.Repair)
			{
				blockValue = block2;
				blockValue.damage = 0;
			}
			else
			{
				blockValue = block2.Block.UpgradeBlock;
				blockValue.rotation = block2.rotation;
				blockValue.meta2and1 = block2.meta2and1;
				blockValue.damage = 0;
			}
			changes.Add(new BlockChangeInfo(new BlockValueRef(vector3i), blockValue, _updateLight: false, player.entityId));
			resultPositions.Add(vector3i);
			resultOldTypes.Add(block2.type);
		}
		PersistentPlayerData obj = GameManager.Instance.persistentPlayers?.GetPlayerDataFromEntityID(player.entityId);
		GameManager.Instance.SetBlocksRPC(new List<BlockChangeInfo>(changes), obj?.PrimaryId);
		if (DynamicMeshManager.CONTENT_ENABLED)
		{
			for (int j = 0; j < changes.Count; j++)
			{
				DynamicMeshManager.ChunkChanged(changes[j].blockValueRef, player.entityId, changes[j].blockValue.type);
			}
		}
		changes.Clear();
		result.Status = Status.Ok;
		result.ItemsUsed = plan.ItemsNeeded;
		return result;
	}

	private static Plan TopUpFromNetwork(World world, EntityPlayer player, Vector3i start, int cap, int held, Plan plan)
	{
		if (AutoPull.ServerCollectSources(player) == 0)
		{
			return plan;
		}
		ItemValue itemCached = AutoPull.GetItemCached(plan.ItemName);
		int num = AutoPull.ServerAvailable(itemCached);
		if (num <= 0)
		{
			return plan;
		}
		Plan result = BuildPlan(world, start, player, cap, held + num);
		int num2 = result.ItemsNeeded - held;
		if (num2 <= 0)
		{
			return result;
		}
		int num3 = AutoPull.ServerTake(world, itemCached, num2);
		if (num3 >= num2)
		{
			return result;
		}
		Plan result2 = BuildPlan(world, start, player, cap, held + num3);
		int num4 = Math.Min(num3, held + num3 - result2.ItemsNeeded);
		if (num4 > 0)
		{
			AutoPull.ServerReturn(world, player, itemCached, num4);
		}
		return result2;
	}
}
