using System;
using System.Collections.Generic;
using UnityEngine;

public static class PipeBulkClient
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

	private const float MinSecondsBetweenPresses = 0.5f;

	private const int MaxPending = 8;

	private static readonly List<Pending> pending = new List<Pending>(8);

	private static int nextId = 1;

	private static float lastPressTime = -10f;

	private static bool waitForRelease;

	private static float lastSwallowTime = -10f;

	private const float StaleReleaseSeconds = 0.3f;

	public static bool HandleExecute(ItemActionData actionData, bool released)
	{
		if (released)
		{
			waitForRelease = false;
			return false;
		}
		if (waitForRelease)
		{
			if (Time.time - lastSwallowTime <= 0.3f)
			{
				lastSwallowTime = Time.time;
				return true;
			}
			waitForRelease = false;
		}
		if (!InputUtils.ShiftKeyPressed)
		{
			return false;
		}
		EntityPlayerLocal entityPlayerLocal = actionData?.invData?.holdingEntity as EntityPlayerLocal;
		if (entityPlayerLocal == null || !PipeBulkService.IsBulkTool(actionData.invData.item))
		{
			return false;
		}
		WorldRayHitInfo hitInfo = entityPlayerLocal.HitInfo;
		if (hitInfo == null || !hitInfo.bHitValid || !GameUtils.IsBlockOrTerrain(hitInfo.tag) || hitInfo.hit.distanceSq > Constants.cDigAndBuildDistance * Constants.cDigAndBuildDistance)
		{
			return false;
		}
		World world = actionData.invData.world;
		if (world == null)
		{
			return false;
		}
		Vector3i blockPos = hitInfo.hit.blockPos;
		BlockValue block = world.GetBlock(blockPos);
		if (!PipeBulkService.IsBulkPipeFor(actionData.invData.item, block))
		{
			return HandleStoragePress(world, entityPlayerLocal, actionData.invData.item, blockPos, block);
		}
		LocalPlayerUI uIForPlayer = LocalPlayerUI.GetUIForPlayer(entityPlayerLocal);
		if ((object)uIForPlayer != null && uIForPlayer.windowManager?.IsModalWindowOpen() == true)
		{
			return true;
		}
		waitForRelease = true;
		lastSwallowTime = Time.time;
		if (Time.time - lastPressTime < 0.5f)
		{
			return true;
		}
		lastPressTime = Time.time;
		try
		{
			StartPress(world, entityPlayerLocal, actionData.invData.item, blockPos, block);
		}
		catch (Exception arg)
		{
			Log.Error($"[PipeBulk] press failed: {arg}");
		}
		return true;
	}

	private static bool HandleStoragePress(World world, EntityPlayerLocal player, ItemClass tool, Vector3i start, BlockValue startValue)
	{
		if (!StorageBulkService.IsCandidateBlock(tool, startValue) || StorageBulkClient.ShouldFallThrough(start, startValue.type))
		{
			return HandleShapePress(world, player, tool, start, startValue);
		}
		LocalPlayerUI uIForPlayer = LocalPlayerUI.GetUIForPlayer(player);
		if ((object)uIForPlayer != null && uIForPlayer.windowManager?.IsModalWindowOpen() == true)
		{
			return true;
		}
		waitForRelease = true;
		lastSwallowTime = Time.time;
		bool flag = true;
		try
		{
			flag = StorageBulkClient.Press(world, player, tool, start, startValue);
		}
		catch (Exception arg)
		{
			Log.Error($"[StorageBulk] press failed: {arg}");
		}
		if (!flag)
		{
			waitForRelease = false;
		}
		return flag;
	}

	private static bool HandleShapePress(World world, EntityPlayerLocal player, ItemClass tool, Vector3i start, BlockValue startValue)
	{
		if (!ShapeBulkService.IsCandidate(tool, startValue))
		{
			return false;
		}
		int hitFace = ShapeBulkService.GetHitFace(player.HitInfo);
		if (hitFace < 0)
		{
			return false;
		}
		LocalPlayerUI uIForPlayer = LocalPlayerUI.GetUIForPlayer(player);
		if ((object)uIForPlayer != null && uIForPlayer.windowManager?.IsModalWindowOpen() == true)
		{
			return true;
		}
		waitForRelease = true;
		lastSwallowTime = Time.time;
		if (Time.time - lastPressTime < 0.5f)
		{
			return true;
		}
		lastPressTime = Time.time;
		try
		{
			ShapeBulkClient.Press(world, player, tool, start, startValue, hitFace);
		}
		catch (Exception arg)
		{
			Log.Error($"[ShapeBulk] press failed: {arg}");
		}
		return true;
	}

	public static void EndSwallow()
	{
		waitForRelease = false;
	}

	private static void StartPress(World world, EntityPlayerLocal player, ItemClass tool, Vector3i start, BlockValue startValue)
	{
		int cap = PipeBulkService.GetCap(tool);
		PipeBulkService.Plan plan = PipeBulkService.BuildPlan(world, start, player, cap, -1);
		if (plan.Status == PipeBulkService.Status.Nothing || plan.Candidates == 0)
		{
			string key = ((plan.SkippedClaim > 0) ? "pipeBulkAllClaimed" : ((plan.Mode == PipeBulkService.Mode.Upgrade) ? "pipeBulkMaxTier" : "pipeBulkNothing"));
			Tooltip(player, Localization.Get(key));
			return;
		}
		if (plan.Mode == PipeBulkService.Mode.Upgrade && !PipeBulkService.ToolAllowsUpgradeItem(PipeBulkService.GetRepairAction(tool), plan.ItemName))
		{
			Tooltip(player, Localization.Get("pipeBulkNotAllowed"));
			return;
		}
		ItemValue item = ItemClass.GetItem(plan.ItemName);
		if (item == null || item.IsEmpty())
		{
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
				Swing(player);
			}
			if (SingletonMonoBehaviour<ConnectionManager>.Instance.IsServer)
			{
				PipeBulkService.Result result = PipeBulkService.ServerExecute(world, player, num3, start, startValue.type, plan.Mode, plan.ItemName, num2);
				ApplyResult(result.RequestId, result.Mode, result.Status, result.ItemName, result.ItemsUsed, result.SkippedClaim, result.MoreBeyondCap, result.OutOfItems, result.ToTier, result.Positions, result.OldTypes);
			}
			else
			{
				SingletonMonoBehaviour<ConnectionManager>.Instance.SendToServer(NetPackageManager.GetPackage<NetPackagePipeBulk>().SetupRequest(num3, start, startValue.type, plan.Mode, plan.ItemName, num2));
			}
		}
	}

	public static void ApplyResult(int requestId, PipeBulkService.Mode mode, PipeBulkService.Status status, string itemName, int itemsUsed, int skippedClaim, int moreBeyondCap, bool outOfItems, int toTier, List<Vector3i> positions, List<int> oldTypes)
	{
		int num = -1;
		for (int i = 0; i < PipeBulkClient.pending.Count; i++)
		{
			if (PipeBulkClient.pending[i].Id == requestId)
			{
				num = i;
				break;
			}
		}
		if (num < 0)
		{
			return;
		}
		Pending pending = PipeBulkClient.pending[num];
		PipeBulkClient.pending.RemoveAt(num);
		EntityPlayerLocal entityPlayerLocal = GameManager.Instance?.World?.GetPrimaryPlayer();
		if (entityPlayerLocal == null)
		{
			return;
		}
		ItemValue item = ItemClass.GetItem(pending.ItemName);
		int num2 = ((status == PipeBulkService.Status.Ok) ? Math.Max(0, itemsUsed) : 0);
		int num3 = Mathf.Clamp(num2, 0, pending.Held);
		int num4 = num2 - num3;
		int num5 = pending.Held - num3;
		if (num5 > 0 && item != null && !item.IsEmpty())
		{
			GiveBack(entityPlayerLocal, item, num5);
		}
		if (num3 > 0 && item != null && !item.IsEmpty())
		{
			entityPlayerLocal.AddUIHarvestingItem(new ItemStack(item, -num3));
		}
		int num6 = positions?.Count ?? 0;
		if (status != PipeBulkService.Status.Ok || num6 == 0)
		{
			if (status == PipeBulkService.Status.OutOfItems && num6 == 0 && item != null && !item.IsEmpty())
			{
				entityPlayerLocal.AddUIHarvestingItem(new ItemStack(item, 0), _bAddOnlyIfNotExisting: true);
				return;
			}
			string text = Localization.Get(status switch
			{
				PipeBulkService.Status.Changed => "pipeBulkChanged", 
				PipeBulkService.Status.NotAllowed => "pipeBulkNotAllowed", 
				PipeBulkService.Status.OutOfItems => "pipeBulkOutOfItemsNone", 
				PipeBulkService.Status.Rejected => "pipeBulkRejected", 
				_ => (skippedClaim > 0) ? "pipeBulkAllClaimed" : "pipeBulkNothing", 
			});
			if (status == PipeBulkService.Status.OutOfItems && item != null)
			{
				text = string.Format(text, ItemName(item), Math.Max(1, pending.Needed - num2));
			}
			Tooltip(entityPlayerLocal, text);
			return;
		}
		if (!pending.Swung)
		{
			Swing(entityPlayerLocal);
		}
		int num7 = 0;
		if (mode == PipeBulkService.Mode.Repair)
		{
			if (item?.ItemClass?.MadeOfMaterial != null)
			{
				num7 = (int)(item.ItemClass.MadeOfMaterial.Experience * (float)num2);
			}
			if (num7 > 0)
			{
				entityPlayerLocal.Progression.AddLevelExp(num7, "_xpFromRepairBlock", Progression.XPTypes.Repairing);
			}
		}
		else
		{
			string text2 = null;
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
				Block block = Block.list[oldTypes[j]];
				if (block != null)
				{
					Block block2 = block.UpgradeBlock.Block;
					if (block2?.blockMaterial != null)
					{
						num7 += (int)(block2.blockMaterial.Experience * (float)PipeBulkService.GetUpgradeItemCount(block));
					}
					if (text2 == null)
					{
						text2 = block.UpgradeSound;
					}
					QuestEventManager.Current?.BlockUpgraded(block.GetBlockName(), positions[j]);
				}
			}
			if (num7 > 0)
			{
				entityPlayerLocal.Progression.AddLevelExp(num7, "_xpFromUpgradeBlock", Progression.XPTypes.Upgrading);
			}
			if (!string.IsNullOrEmpty(text2))
			{
				entityPlayerLocal.PlayOneShot(text2);
			}
		}
		string text3 = ((mode == PipeBulkService.Mode.Repair) ? string.Format(Localization.Get("pipeBulkRepaired"), num6) : string.Format(Localization.Get("pipeBulkUpgraded"), num6, (toTier > 0) ? toTier.ToString() : "?"));
		if (outOfItems && item != null)
		{
			text3 += string.Format(Localization.Get("pipeBulkNoteOutOf"), ItemName(item), Math.Max(1, pending.Needed - num2));
		}
		if (num4 > 0)
		{
			text3 += AutoPull.NetworkNote(item, num4);
		}
		if (skippedClaim > 0)
		{
			text3 += string.Format(Localization.Get("pipeBulkNoteClaim"), skippedClaim);
		}
		if (moreBeyondCap > 0)
		{
			text3 += string.Format(Localization.Get("pipeBulkNoteMore"), moreBeyondCap);
		}
		Tooltip(entityPlayerLocal, text3);
	}

	internal static void Swing(EntityPlayerLocal player)
	{
		player.RightArmAnimationUse = true;
		player.PlayOneShot("nailgun_fire");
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

	private static void Tooltip(EntityPlayerLocal player, string text)
	{
		if (!string.IsNullOrEmpty(text))
		{
			GameManager.ShowTooltip(player, text);
		}
	}
}
