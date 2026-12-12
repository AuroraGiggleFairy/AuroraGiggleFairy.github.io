using System;
using System.Collections.Generic;
using UnityEngine;

public static class ShapeBulkService
{
	public enum UpgradeScope : byte
	{
		Face,
		Block
	}

	public const string PropBulkMax = "ShapeBulkMax";

	public const string PropRadius = "ShapeBulkRadius";

	public const string PropMatch = "ShapeBulkMatch";

	public const int DefaultCap = 64;

	public const int HardCap = 256;

	public const float DefaultRadius = 8f;

	public const float MaxRadius = 32f;

	public const int MaxVisit = 512;

	public const float MaxStartDistance = 8f;

	private const string ScopePrefKey = "7dtaShapeBulkScope";

	private static UpgradeScope clientScope = UpgradeScope.Face;

	private static bool clientScopeLoaded;

	public static readonly Vector3i[] FaceOffsets = new Vector3i[6]
	{
		new Vector3i(1, 0, 0),
		new Vector3i(-1, 0, 0),
		new Vector3i(0, 1, 0),
		new Vector3i(0, -1, 0),
		new Vector3i(0, 0, 1),
		new Vector3i(0, 0, -1)
	};

	private static readonly List<Vector3i> bfs = new List<Vector3i>(512);

	private static readonly HashSet<Vector3i> visited = new HashSet<Vector3i>();

	private static readonly List<Vector3i> picked = new List<Vector3i>(256);

	private static readonly List<int> pickedCost = new List<int>(256);

	private static readonly List<Vector3i> resultPositions = new List<Vector3i>(256);

	private static readonly List<int> resultOldTypes = new List<int>(256);

	public static UpgradeScope ClientScope
	{
		get
		{
			EnsureClientScope();
			return clientScope;
		}
	}

	public static UpgradeScope ClampScope(UpgradeScope scope)
	{
		return (scope == UpgradeScope.Block) ? UpgradeScope.Block : UpgradeScope.Face;
	}

	public static void SetClientScope(UpgradeScope scope)
	{
		clientScope = ClampScope(scope);
		clientScopeLoaded = true;
		try
		{
			PlayerPrefs.SetInt("7dtaShapeBulkScope", (int)clientScope);
			PlayerPrefs.Save();
		}
		catch
		{
		}
	}

	private static void EnsureClientScope()
	{
		if (!clientScopeLoaded)
		{
			clientScopeLoaded = true;
			int num = 0;
			try
			{
				num = PlayerPrefs.GetInt("7dtaShapeBulkScope", 0);
			}
			catch
			{
			}
			clientScope = ClampScope((UpgradeScope)num);
		}
	}

	public static int GetCap(ItemClass tool)
	{
		int optionalValue = 64;
		if (tool?.Properties != null && tool.Properties.Contains("ShapeBulkMax"))
		{
			tool.Properties.ParseInt("ShapeBulkMax", ref optionalValue);
		}
		return Mathf.Clamp(optionalValue, 1, 256);
	}

	public static float GetRadius(ItemClass tool)
	{
		float optionalValue = 8f;
		if (tool?.Properties != null && tool.Properties.Contains("ShapeBulkRadius"))
		{
			tool.Properties.ParseFloat("ShapeBulkRadius", ref optionalValue);
		}
		return Mathf.Clamp(optionalValue, 1f, 32f);
	}

	public static bool MatchesMaterial(ItemClass tool)
	{
		return tool?.Properties != null && tool.Properties.Contains("ShapeBulkMatch") && string.Equals(tool.Properties.GetString("ShapeBulkMatch"), "SameMaterial", StringComparison.OrdinalIgnoreCase);
	}

	public static bool IsCandidate(ItemClass tool, BlockValue value)
	{
		if (value.isair || value.ischild)
		{
			return false;
		}
		Block block = value.Block;
		return block != null && block.GetAutoShapeType() == EAutoShapeType.Shape && !block.isMultiBlock && MassUpgradeConfig.IsShapeEligible(tool, block);
	}

	public static int GetHitFace(WorldRayHitInfo hit)
	{
		if (hit == null)
		{
			return -1;
		}
		Vector3i blockPos = hit.hit.blockPos;
		Vector3 lhs = Vector3.zero;
		if (hit.hitCollider != null && hit.hitTriangleIdx >= 0)
		{
			lhs = GameUtils.GetNormalFromHitInfo(blockPos, hit.hitCollider, hit.hitTriangleIdx, out var _);
		}
		if (lhs.sqrMagnitude < 0.0001f)
		{
			lhs = hit.hit.pos - new Vector3((float)blockPos.x + 0.5f, (float)blockPos.y + 0.5f, (float)blockPos.z + 0.5f);
		}
		Vector3 direction = hit.ray.direction;
		if (lhs.sqrMagnitude < 0.0001f && direction.sqrMagnitude < 0.0001f)
		{
			return -1;
		}
		if (lhs.sqrMagnitude > 0.0001f)
		{
			lhs.Normalize();
		}
		if (direction.sqrMagnitude > 0.0001f)
		{
			direction.Normalize();
		}
		int result = -1;
		float num = float.NegativeInfinity;
		for (int i = 0; i < 6; i++)
		{
			Vector3 rhs = new Vector3(FaceOffsets[i].x, FaceOffsets[i].y, FaceOffsets[i].z);
			float num2 = 0f;
			if (direction.sqrMagnitude > 0.0001f)
			{
				num2 += 2f * (0f - Vector3.Dot(direction, rhs));
			}
			if (lhs.sqrMagnitude > 0.0001f)
			{
				num2 += Vector3.Dot(lhs, rhs);
			}
			if (num2 > num)
			{
				num = num2;
				result = i;
			}
		}
		return result;
	}

	public static PipeBulkService.Plan BuildPlan(WorldBase world, Vector3i start, int face, EntityPlayer player, int cap, int budget, UpgradeScope scope)
	{
		PipeBulkService.Plan result = new PipeBulkService.Plan
		{
			ItemName = string.Empty
		};
		picked.Clear();
		pickedCost.Clear();
		ItemClass tool = player?.inventory?.holdingItem;
		if (world == null || player == null || face < 0 || face > 5)
		{
			result.Status = PipeBulkService.Status.Rejected;
			return result;
		}
		BlockValue block = world.GetBlock(start);
		if (!IsCandidate(tool, block))
		{
			result.Status = PipeBulkService.Status.Rejected;
			return result;
		}
		Collect(world, start, face, block, tool, ClampScope(scope));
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
		result.Mode = (flag ? PipeBulkService.Mode.Repair : PipeBulkService.Mode.Upgrade);
		int num = 0;
		bool flag2 = false;
		for (int j = 0; j < bfs.Count; j++)
		{
			Vector3i vector3i = bfs[j];
			BlockValue block2 = world.GetBlock(vector3i);
			Block block3 = block2.Block;
			string text;
			int num2;
			if (result.Mode == PipeBulkService.Mode.Repair)
			{
				if (block2.damage <= 0)
				{
					continue;
				}
				text = PipeBulkService.GetRepairItemName(block3);
				if (text == null)
				{
					continue;
				}
				num2 = PipeBulkService.GetRepairCost(block2);
			}
			else
			{
				text = PipeBulkService.GetUpgradeItemName(block3);
				if (text == null)
				{
					continue;
				}
				num2 = PipeBulkService.GetUpgradeItemCount(block3);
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
			result.Status = ((!flag2) ? PipeBulkService.Status.Nothing : PipeBulkService.Status.OutOfItems);
		}
		else
		{
			result.Status = (flag2 ? PipeBulkService.Status.OutOfItems : PipeBulkService.Status.Ok);
		}
		return result;
	}

	private static void Collect(WorldBase world, Vector3i start, int face, BlockValue startValue, ItemClass tool, UpgradeScope scope)
	{
		bfs.Clear();
		visited.Clear();
		bfs.Add(start);
		visited.Add(start);
		float radius = GetRadius(tool);
		float num = radius * radius;
		bool flag = scope == UpgradeScope.Block;
		Block block = startValue.Block;
		Block autoShapeHelperBlock = block.GetAutoShapeHelperBlock();
		int num2 = face >> 1;
		for (int i = 0; i < bfs.Count; i++)
		{
			if (bfs.Count >= 512)
			{
				break;
			}
			Vector3i vector3i = bfs[i];
			for (int j = 0; j < 6; j++)
			{
				if (!flag && j >> 1 == num2)
				{
					continue;
				}
				Vector3i vector3i2 = vector3i + FaceOffsets[j];
				if (visited.Contains(vector3i2))
				{
					continue;
				}
				visited.Add(vector3i2);
				int num3 = vector3i2.x - start.x;
				int num4 = vector3i2.y - start.y;
				int num5 = vector3i2.z - start.z;
				if ((float)(num3 * num3 + num4 * num4 + num5 * num5) > num || world.GetChunkFromWorldPos(vector3i2) == null)
				{
					continue;
				}
				BlockValue block2 = world.GetBlock(vector3i2);
				if (flag)
				{
					if (block2.isair || block2.Block == null || autoShapeHelperBlock == null || block2.Block.GetAutoShapeHelperBlock() != autoShapeHelperBlock)
					{
						continue;
					}
				}
				else if (block2.type != startValue.type)
				{
					continue;
				}
				if (IsCandidate(tool, block2))
				{
					bfs.Add(vector3i2);
					if (bfs.Count >= 512)
					{
						break;
					}
				}
			}
		}
	}

	public static PipeBulkService.Result ServerExecute(World world, EntityPlayer player, int requestId, Vector3i start, int startType, int face, PipeBulkService.Mode clientMode, string clientItem, int held, UpgradeScope scope)
	{
		PipeBulkService.Result result = new PipeBulkService.Result
		{
			RequestId = requestId,
			Mode = clientMode,
			ItemName = (clientItem ?? string.Empty)
		};
		scope = ClampScope(scope);
		resultPositions.Clear();
		resultOldTypes.Clear();
		result.Positions = resultPositions;
		result.OldTypes = resultOldTypes;
		if (world == null || player == null || player.IsDead() || held < 0 || face < 0 || face > 5)
		{
			result.Status = PipeBulkService.Status.Rejected;
			return result;
		}
		ItemClass itemClass = player.inventory?.holdingItem;
		if (!PipeBulkService.IsBulkTool(itemClass))
		{
			result.Status = PipeBulkService.Status.Rejected;
			return result;
		}
		Vector3 vector = new Vector3((float)start.x + 0.5f, (float)start.y + 0.5f, (float)start.z + 0.5f);
		if ((vector - player.GetPosition()).sqrMagnitude > 64f || world.GetChunkFromWorldPos(start) == null)
		{
			result.Status = PipeBulkService.Status.Rejected;
			return result;
		}
		BlockValue block = world.GetBlock(start);
		if (block.type != startType || !IsCandidate(itemClass, block))
		{
			result.Status = PipeBulkService.Status.Changed;
			return result;
		}
		int cap = GetCap(itemClass);
		PipeBulkService.Plan plan = BuildPlan(world, start, face, player, cap, held, scope);
		result.SkippedClaim = plan.SkippedClaim;
		result.MoreBeyondCap = plan.MoreBeyondCap;
		if (plan.Mode != clientMode || (plan.ItemName.Length > 0 && !string.Equals(plan.ItemName, clientItem, StringComparison.Ordinal)))
		{
			result.Status = PipeBulkService.Status.Changed;
			return result;
		}
		if (plan.Mode == PipeBulkService.Mode.Upgrade && plan.ItemName.Length > 0 && !PipeBulkService.ToolAllowsUpgradeItem(PipeBulkService.GetRepairAction(itemClass), plan.ItemName))
		{
			result.Status = PipeBulkService.Status.NotAllowed;
			return result;
		}
		int taken = 0;
		if (plan.Status == PipeBulkService.Status.OutOfItems && plan.ItemName.Length > 0)
		{
			plan = TopUpFromNetwork(world, player, start, face, cap, held, plan, scope, out taken);
			result.SkippedClaim = plan.SkippedClaim;
			result.MoreBeyondCap = plan.MoreBeyondCap;
		}
		result.OutOfItems = plan.Status == PipeBulkService.Status.OutOfItems;
		if (picked.Count == 0)
		{
			if (taken > 0)
			{
				AutoPull.ServerReturn(world, player, AutoPull.GetItemCached(plan.ItemName), taken);
			}
			result.Status = plan.Status;
			return result;
		}
		int num = 0;
		for (int i = 0; i < picked.Count; i++)
		{
			Vector3i vector3i = picked[i];
			BlockValue block2 = world.GetBlock(vector3i);
			Block block3 = block2.Block;
			if (block3 == null)
			{
				continue;
			}
			bool flag;
			if (plan.Mode == PipeBulkService.Mode.Repair)
			{
				if (block2.damage <= 0)
				{
					continue;
				}
				block3.DamageBlock(world, vector3i, block2, -block2.damage, player.entityId);
				BlockValue block4 = world.GetBlock(vector3i);
				flag = block4.type == block2.type && block4.damage == 0;
			}
			else
			{
				if (block2.damage != 0 || block3.UpgradeBlock.isair)
				{
					continue;
				}
				block3.DamageBlock(world, vector3i, block2, -1, player.entityId);
				flag = world.GetBlock(vector3i).type != block2.type;
			}
			if (flag)
			{
				num += pickedCost[i];
				resultPositions.Add(vector3i);
				resultOldTypes.Add(block2.type);
			}
		}
		int num2 = Math.Max(0, num - held);
		if (taken > num2)
		{
			AutoPull.ServerReturn(world, player, AutoPull.GetItemCached(plan.ItemName), taken - num2);
		}
		result.Status = ((resultPositions.Count <= 0) ? PipeBulkService.Status.Changed : PipeBulkService.Status.Ok);
		result.ItemsUsed = ((resultPositions.Count > 0) ? num : 0);
		return result;
	}

	private static PipeBulkService.Plan TopUpFromNetwork(World world, EntityPlayer player, Vector3i start, int face, int cap, int held, PipeBulkService.Plan plan, UpgradeScope scope, out int taken)
	{
		taken = 0;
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
		PipeBulkService.Plan result = BuildPlan(world, start, face, player, cap, held + num, scope);
		int num2 = result.ItemsNeeded - held;
		if (num2 <= 0)
		{
			return result;
		}
		int num3 = (taken = AutoPull.ServerTake(world, itemCached, num2));
		if (num3 >= num2)
		{
			return result;
		}
		PipeBulkService.Plan result2 = BuildPlan(world, start, face, player, cap, held + num3, scope);
		int num4 = Math.Min(num3, held + num3 - result2.ItemsNeeded);
		if (num4 > 0)
		{
			AutoPull.ServerReturn(world, player, itemCached, num4);
			taken -= num4;
		}
		return result2;
	}
}
