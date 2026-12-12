using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

public static class ResearchProgress
{
	private sealed class WeaponBucket
	{
		public readonly float[] Tokens = new float[4];

		public readonly float[] Last = new float[4];
	}

	public const string CvarPrefix = "rsch.";

	public const string EpochCvar = "rsch.epoch";

	private const string EpochFile = "7dta_research.txt";

	private const int TypeCount = 55;

	private const int CascadeGuard = 256;

	public const int NotifyMaxIds = 8;

	private static int indexVersion = int.MinValue;

	private static readonly List<ResearchTrigger>[] byType = new List<ResearchTrigger>[55];

	private static int sweptVersion = int.MinValue;

	private static readonly ResearchEventData ev = new ResearchEventData();

	private static readonly MinEventParams mp = new MinEventParams();

	private static readonly List<ResearchRegistry.Node> learnedScratch = new List<ResearchRegistry.Node>();

	private static readonly List<string> keyScratch = new List<string>();

	private static readonly string[] notifyIds = new string[8];

	private static World epochWorld;

	private static int epoch;

	private static bool editorOn;

	private static World editorWorld;

	private const float CarryThrottle = 0.25f;

	private static readonly WaitForSeconds carryWait = new WaitForSeconds(0.25f);

	private static readonly List<int> carryDirty = new List<int>(16);

	private static readonly List<int> carryWork = new List<int>(16);

	private static bool carryScheduled;

	private static readonly Dictionary<string, List<ResearchRegistry.Node>> ownNodes = new Dictionary<string, List<ResearchRegistry.Node>>(StringComparer.Ordinal);

	private static readonly List<List<ResearchRegistry.Node>> ownNodePool = new List<List<ResearchRegistry.Node>>(16);

	private static int ownNodesVersion = int.MinValue;

	private static bool lastEventCounted;

	private static string pendingExtra = "";

	private static bool pendingPowered;

	private const int WireKeep = 256;

	private const string WirePrefix = "rsch.wire1|";

	private static readonly string WireNextCvar = "rsch.wire1|#n";

	private static string[] wireCvars;

	private static readonly Dictionary<int, float> lastBlockHit = new Dictionary<int, float>();

	private const float EntityHitRange = 300f;

	private static readonly Dictionary<int, float> lastEntityHit = new Dictionary<int, float>();

	private static readonly float[] WeaponRate = new float[4] { 30f, 4f, 3f, 1f };

	private static readonly Dictionary<int, WeaponBucket> weaponBuckets = new Dictionary<int, WeaponBucket>();

	public const float DropRadiusMin = 1f;

	public const float DropRadiusMax = 16f;

	public const float DropRadiusDefault = 4f;

	private static readonly List<Entity> dropNear = new List<Entity>(32);

	private static BlockValue dropBlock = BlockValue.Air;

	private const float NoteReadInterval = 0.75f;

	private static readonly Dictionary<int, float> lastNoteRead = new Dictionary<int, float>();

	private static readonly List<EntityPlayer> passiveGrantPlayers = new List<EntityPlayer>();

	private static readonly List<ResearchRegistry.Node> passiveGrantNodes = new List<ResearchRegistry.Node>();

	private static readonly List<ResearchRegistry.Node> passiveNoLearned = new List<ResearchRegistry.Node>();

	private static EntityAlive svSelf;

	private static EntityAlive svInstigator;

	private static EntityAlive svOther;

	private static Vector3 svPosition;

	private static bool svIsLocal;

	private static FastTags<Global> svTags;

	private static ItemValue svItemValue;

	private static BlockValue svBlockValue;

	private static BiomeDefinition svBiome;

	private static readonly string[] EventOnlyReqs = new string[13]
	{
		"BlockHasTags", "EntityTagCompare", "IsAlive", "WasAlive", "IsCorpse", "IsSleeping", "NPCIsAlert", "HoldingItemHasTags", "ItemHasTags", "IsEquipped",
		"HoldingItemBroken", "RequirementItemTier", "RequirementItemModTier"
	};

	private static readonly List<ResearchRegistry.Node> learnClosure = new List<ResearchRegistry.Node>();

	public const byte QuestActionStart = 0;

	public const byte QuestActionAbandon = 1;

	private static readonly List<ResearchRegistry.Node> levelScratch = new List<ResearchRegistry.Node>();

	private static readonly List<ResearchRegistry.Node> hubRewardScratch = new List<ResearchRegistry.Node>();

	private static readonly string[] giveKeys = new string[64];

	private static readonly int[] giveCounts = new int[64];

	private static readonly int[] giveLeft = new int[64];

	public static bool IsServer => (Object)(object)SingletonMonoBehaviour<ConnectionManager>.Instance != (Object)null && SingletonMonoBehaviour<ConnectionManager>.Instance.IsServer;

	public static bool HasDropTriggers => HasTriggers(ResearchTriggerType.DropNearEntity) || HasTriggers(ResearchTriggerType.DropOnBlock);

	public static bool EditorActive
	{
		get
		{
			if (!editorOn)
			{
				return false;
			}
			World val = (((Object)(object)GameManager.Instance != (Object)null) ? GameManager.Instance.World : null);
			if (val != null && val == editorWorld)
			{
				return true;
			}
			editorOn = false;
			editorWorld = null;
			return false;
		}
	}

	private static int Epoch
	{
		get
		{
			World val = (((Object)(object)GameManager.Instance != (Object)null) ? GameManager.Instance.World : null);
			if (val != epochWorld)
			{
				epochWorld = val;
				epoch = ReadEpoch();
			}
			return epoch;
		}
	}

	public static bool LevelTracking => ResearchLevelRewards.Count > 0 || HasTriggers(ResearchTriggerType.ReachLevel);

	public static bool IsLearned(EntityAlive p, ResearchRegistry.Node n)
	{
		if (n == null)
		{
			return false;
		}
		if (ResearchRegistry.IsAlwaysUnlocked(n))
		{
			return true;
		}
		return (Object)(object)p != (Object)null && p.Buffs != null && p.Buffs.GetCustomVar(n.LearnedCvar) >= 0.5f;
	}

	public static bool ParentsLearned(EntityAlive p, ResearchRegistry.Node n)
	{
		if (n == null)
		{
			return false;
		}
		for (int i = 0; i < n.Prereqs.Count; i++)
		{
			ResearchRegistry.Node target = n.Prereqs[i].Target;
			if (target != null && !ResearchRegistry.IsAlwaysUnlocked(target) && !IsLearned(p, target))
			{
				return false;
			}
		}
		return true;
	}

	public static List<ResearchRegistry.Node> OwnNodes(string item)
	{
		if (string.IsNullOrEmpty(item))
		{
			return null;
		}
		if (ownNodesVersion != ResearchRegistry.Version)
		{
			ownNodesVersion = ResearchRegistry.Version;
			foreach (KeyValuePair<string, List<ResearchRegistry.Node>> ownNode in ownNodes)
			{
				ownNode.Value.Clear();
				ownNodePool.Add(ownNode.Value);
			}
			ownNodes.Clear();
			List<ResearchRegistry.Node> nodes = ResearchRegistry.Nodes;
			for (int i = 0; i < nodes.Count; i++)
			{
				ResearchRegistry.Node node = nodes[i];
				if (node == null || node.UKind != 0 || node.Hidden || string.IsNullOrEmpty(node.Icon) || ResearchRegistry.IsAlwaysUnlocked(node) || ResearchRegistry.IsQuestNode(node))
				{
					continue;
				}
				if (!ownNodes.TryGetValue(node.Icon, out var value))
				{
					int num = ownNodePool.Count - 1;
					if (num >= 0)
					{
						value = ownNodePool[num];
						ownNodePool.RemoveAt(num);
					}
					else
					{
						value = new List<ResearchRegistry.Node>(2);
					}
					ownNodes[node.Icon] = value;
				}
				value.Add(node);
			}
		}
		List<ResearchRegistry.Node> value2;
		return ownNodes.TryGetValue(item, out value2) ? value2 : null;
	}

	public static bool CountBlocked(EntityAlive p, ResearchRegistry.Node n)
	{
		return n != null && (n.QuestStart || SampleLocked(p, n));
	}

	public static bool IsRevealed(EntityAlive p, ResearchRegistry.Node n)
	{
		if (n == null || n.Hidden)
		{
			return false;
		}
		byte b = ResearchRegistry.EffectiveReveal(n);
		if (b == 1 || ResearchRegistry.IsAlwaysUnlocked(n))
		{
			return true;
		}
		if (IsLearned(p, n))
		{
			return true;
		}
		if (!ParentsLearned(p, n))
		{
			return false;
		}
		return b != 3 || ReadyRequirementsPass((EntityPlayer)(object)((p is EntityPlayer) ? p : null), n);
	}

	public static bool StartRequirementsPass(EntityPlayer p, ResearchRegistry.Node n)
	{
		if (n == null || n.Triggers.Count == 0)
		{
			return true;
		}
		if ((Object)(object)p == (Object)null)
		{
			return false;
		}
		SaveParams();
		FillParams(p, ResearchTriggerType.None, "", 0);
		bool flag = true;
		for (int i = 0; i < n.Triggers.Count && flag; i++)
		{
			if (n.Triggers[i] != null && !ResearchUnlock.IsRetired(n.Triggers[i]) && !RequirementsPass(n.Triggers[i]))
			{
				flag = false;
			}
		}
		RestoreParams();
		return flag;
	}

	private static bool ReadyRequirementsPass(EntityPlayer p, ResearchRegistry.Node n)
	{
		if (n.QuestStart)
		{
			return StartRequirementsPass(p, n);
		}
		if (n.Triggers.Count == 0)
		{
			return true;
		}
		if ((Object)(object)p == (Object)null)
		{
			return false;
		}
		SaveParams();
		FillParams(p, ResearchTriggerType.None, "", 0);
		bool flag = false;
		for (int i = 0; i < n.Triggers.Count; i++)
		{
			if (flag)
			{
				break;
			}
			if (n.Triggers[i] != null && !ResearchUnlock.IsRetired(n.Triggers[i]) && RequirementsPass(n.Triggers[i]))
			{
				flag = true;
			}
		}
		RestoreParams();
		return flag;
	}

	public static bool QuestDone(EntityAlive p, ResearchRegistry.Node start)
	{
		if (start == null || !start.QuestStart || !IsLearned(p, start))
		{
			return false;
		}
		List<ResearchRegistry.Node> list = ResearchRegistry.QuestSteps(start);
		for (int i = 0; i < list.Count; i++)
		{
			if (!IsLearned(p, list[i]))
			{
				return false;
			}
		}
		return true;
	}

	public static bool QuestActive(EntityAlive p, ResearchRegistry.Node start)
	{
		return start != null && start.QuestStart && IsLearned(p, start) && !QuestDone(p, start);
	}

	public static int ActiveQuestCount(EntityAlive p)
	{
		int num = 0;
		List<ResearchRegistry.Node> nodes = ResearchRegistry.Nodes;
		for (int i = 0; i < nodes.Count; i++)
		{
			ResearchRegistry.Node node = nodes[i];
			if (node != null && node.QuestStart && !node.Hidden && node.UKind == 0 && QuestActive(p, node))
			{
				num++;
			}
		}
		return num;
	}

	public static string QuestStartRefusal(EntityPlayer p, ResearchRegistry.Node n)
	{
		if (n == null || !n.QuestStart || n.Hidden || n.UKind != 0)
		{
			return "researchQuestErrNotQuest";
		}
		if (IsLearned((EntityAlive)(object)p, n))
		{
			return QuestDone((EntityAlive)(object)p, n) ? "researchQuestErrDone" : "researchQuestErrActive";
		}
		if (!ParentsLearned((EntityAlive)(object)p, n))
		{
			return "researchQuestErrParents";
		}
		if (!StartRequirementsPass(p, n))
		{
			return "researchQuestErrReqs";
		}
		if (ActiveQuestCount((EntityAlive)(object)p) >= 3)
		{
			return "researchQuestErrLimit";
		}
		return "";
	}

	public static bool SampleLocked(EntityAlive p, ResearchRegistry.Node n)
	{
		if (n == null || n.UKind == 0)
		{
			return false;
		}
		List<ResearchRegistry.Node> list = OwnNodes(n.UItem);
		if (list == null || list.Count == 0)
		{
			return false;
		}
		for (int i = 0; i < list.Count; i++)
		{
			if (IsLearned(p, list[i]))
			{
				return false;
			}
		}
		return true;
	}

	public static int GetProgress(EntityAlive p, ResearchTrigger t)
	{
		if ((Object)(object)p == (Object)null || p.Buffs == null || t == null)
		{
			return 0;
		}
		int entryCount = t.EntryCount;
		if (entryCount > 0)
		{
			int num = t.Count;
			for (int i = 0; i < entryCount; i++)
			{
				int num2 = EntryProgress(p, t, i);
				if (num2 < num)
				{
					num = num2;
				}
			}
			return num;
		}
		int num3 = (int)(p.Buffs.GetCustomVar(t.CvarKey) + 0.001f);
		return (num3 >= 0) ? ((num3 > t.Count) ? t.Count : num3) : 0;
	}

	public static int EntryProgress(EntityAlive p, ResearchTrigger t, int k)
	{
		if ((Object)(object)p == (Object)null || p.Buffs == null || t == null)
		{
			return 0;
		}
		string text = t.EntryKey(k);
		if (text == null)
		{
			return 0;
		}
		int num = (int)(p.Buffs.GetCustomVar(text) + 0.001f);
		return (num >= 0) ? ((num > t.Count) ? t.Count : num) : 0;
	}

	private static int CreditEntries(EntityPlayer player, ResearchTrigger t, int amount, bool matching, ref bool changed)
	{
		int entryCount = t.EntryCount;
		int num = t.Count;
		for (int i = 0; i < entryCount; i++)
		{
			int num2 = EntryProgress((EntityAlive)(object)player, t, i);
			int num3 = num2;
			if (!matching || t.EntryMatches(i, ev))
			{
				num3 = num2 + amount;
				if (num3 > t.Count)
				{
					num3 = t.Count;
				}
				if (num3 != num2)
				{
					((EntityAlive)player).Buffs.SetCustomVar(t.EntryKey(i), (float)num3, true, (CVarOperation)0, false);
					changed = true;
				}
			}
			if (num3 < num)
			{
				num = num3;
			}
		}
		SetMain(player, t, num, ref changed);
		return num;
	}

	private static void SetMain(EntityPlayer player, ResearchTrigger t, int v, ref bool changed)
	{
		int num = (int)(((EntityAlive)player).Buffs.GetCustomVar(t.CvarKey) + 0.001f);
		if (num != v)
		{
			((EntityAlive)player).Buffs.SetCustomVar(t.CvarKey, (float)v, true, (CVarOperation)0, false);
			changed = true;
		}
	}

	public static void ZeroTrigger(EntityPlayer player, ResearchTrigger t)
	{
		if (!((Object)(object)player == (Object)null) && ((EntityAlive)player).Buffs != null && t != null)
		{
			((EntityAlive)player).Buffs.SetCustomVar(t.CvarKey, 0f, true, (CVarOperation)0, false);
			int entryCount = t.EntryCount;
			for (int i = 0; i < entryCount; i++)
			{
				((EntityAlive)player).Buffs.SetCustomVar(t.EntryKey(i), 0f, true, (CVarOperation)0, false);
			}
		}
	}

	public static bool HasTriggers(ResearchTriggerType type)
	{
		EnsureIndex();
		return (int)type > 0 && (int)type < 55 && byType[(uint)type] != null && byType[(uint)type].Count > 0;
	}

	public static bool HasLootItemTriggers()
	{
		EnsureIndex();
		List<ResearchTrigger> list = byType[31];
		if (list == null)
		{
			return false;
		}
		for (int i = 0; i < list.Count; i++)
		{
			if (list[i].HasLootItem)
			{
				return true;
			}
		}
		return false;
	}

	public static int ExplosionFilterKinds()
	{
		EnsureIndex();
		List<ResearchTrigger> list = byType[30];
		if (list == null)
		{
			return 0;
		}
		int num = 0;
		for (int i = 0; i < list.Count; i++)
		{
			switch (list[i].ExplosionKind)
			{
			case 1:
				num |= 1;
				break;
			case 2:
				num |= 2;
				break;
			}
		}
		return num;
	}

	private static void EnsureIndex()
	{
		if (indexVersion == ResearchRegistry.Version)
		{
			return;
		}
		indexVersion = ResearchRegistry.Version;
		for (int i = 0; i < 55; i++)
		{
			byType[i]?.Clear();
		}
		List<ResearchRegistry.Node> nodes = ResearchRegistry.Nodes;
		for (int j = 0; j < nodes.Count; j++)
		{
			ResearchRegistry.Node node = nodes[j];
			if (ResearchRegistry.IsAlwaysUnlocked(node))
			{
				continue;
			}
			for (int k = 0; k < node.Triggers.Count; k++)
			{
				ResearchTrigger researchTrigger = node.Triggers[k];
				researchTrigger.Node = node;
				researchTrigger.Invalidate();
				if (ResearchUnlock.IsRetired(researchTrigger))
				{
					continue;
				}
				int type = (int)researchTrigger.Type;
				if (type > 0 && type < 55)
				{
					if (byType[type] == null)
					{
						byType[type] = new List<ResearchTrigger>();
					}
					byType[type].Add(researchTrigger);
				}
			}
		}
		List<ResearchSamples.Entry> all = ResearchSamples.All;
		for (int l = 0; l < all.Count; l++)
		{
			if (!ResearchSamples.NoSamples(all[l].Item))
			{
				IndexLevels(all[l].Tiers);
			}
			IndexLevels(all[l].Use);
		}
		ResearchStats.ForEachLevelArray(IndexLevels);
	}

	private static void IndexLevels(ResearchRegistry.Node[] arr)
	{
		IndexLevels(arr, arr.Length);
	}

	private static void IndexLevels(ResearchRegistry.Node[] arr, int count)
	{
		for (int i = 0; i < arr.Length && i < count; i++)
		{
			ResearchRegistry.Node node = arr[i];
			if (node == null)
			{
				continue;
			}
			for (int j = 0; j < node.Triggers.Count; j++)
			{
				ResearchTrigger researchTrigger = node.Triggers[j];
				researchTrigger.Node = node;
				researchTrigger.Invalidate();
				if (ResearchUnlock.IsRetired(researchTrigger))
				{
					continue;
				}
				int type = (int)researchTrigger.Type;
				if (type > 0 && type < 55)
				{
					if (byType[type] == null)
					{
						byType[type] = new List<ResearchTrigger>();
					}
					byType[type].Add(researchTrigger);
				}
			}
		}
	}

	public static void ServerHandleEvent(EntityPlayer player, ResearchTriggerType type, string primary, string secondary, string tool, int amount, int otherId, string extraTags)
	{
		//IL_020f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0214: Unknown result type (might be due to invalid IL or missing references)
		//IL_021e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0223: Unknown result type (might be due to invalid IL or missing references)
		//IL_0208: Unknown result type (might be due to invalid IL or missing references)
		lastEventCounted = false;
		if ((Object)(object)player == (Object)null || ((EntityAlive)player).Buffs == null || !IsServer)
		{
			return;
		}
		switch (type)
		{
		case ResearchTriggerType.Carry:
			return;
		case ResearchTriggerType.Kill:
			if (ResearchTrapPower.WasTrapKill(otherId))
			{
				return;
			}
			break;
		}
		MarkCarryAfterItemEvent(type, ((Entity)player).entityId);
		EnsureIndex();
		bool flag = CheckEpoch(player);
		if (sweptVersion != ResearchRegistry.Version && !EditorActive)
		{
			SweepAllInternal(player, flag);
		}
		else if (flag)
		{
			Sweep(player, forceNotify: true);
		}
		if ((int)type <= 0 || (int)type >= 55)
		{
			return;
		}
		List<ResearchTrigger> list = byType[(uint)type];
		if (list == null || list.Count == 0)
		{
			return;
		}
		ev.Type = type;
		ev.Primary = primary ?? "";
		ev.Secondary = secondary ?? "";
		ev.Tool = tool ?? "";
		ev.Recipe = null;
		if (type == ResearchTriggerType.Craft)
		{
			ev.Recipe = ResearchSamples.ResolveCraftRecipe(ev.Primary, ev.Secondary);
			ev.Secondary = "";
		}
		ev.Amount = ((amount < 1) ? 1 : amount);
		ev.Extra = ((type == ResearchTriggerType.EffectEvent || type == ResearchTriggerType.Harvest) ? (extraTags ?? "") : "");
		if (type == ResearchTriggerType.KillWithTrap)
		{
			ev.Extra = pendingExtra;
		}
		ev.Powered = type == ResearchTriggerType.ConnectPower && pendingPowered;
		ev.Tags = ((type == ResearchTriggerType.EffectEvent) ? FastTags<Global>.none : ResolveTags(type, (type == ResearchTriggerType.Explosion) ? ev.Secondary : ev.Primary, extraTags));
		ev.ToolTags = FastTags<Global>.none;
		if (type == ResearchTriggerType.DamageBlock)
		{
			DamageBlockFields();
		}
		if ((type != ResearchTriggerType.DamageEntity || DamageEntityFields(player, otherId)) && (type != ResearchTriggerType.WeaponUse || WeaponUseFields()))
		{
			learnedScratch.Clear();
			ResearchRewards.BeginBatch();
			bool changed = false;
			bool paramsReady = false;
			RunTriggers(player, list, type, otherId, ref changed, ref paramsReady);
			lastEventCounted = changed || learnedScratch.Count > 0;
			if (learnedScratch.Count > 0 && Settle(player, learnedScratch))
			{
				changed = true;
			}
			if (learnedScratch.Count > 0 || changed)
			{
				Notify(player, learnedScratch);
			}
			PassiveFlushGrants(player);
			ClearParams();
		}
	}

	public static void ServerTrapKill(EntityPlayer owner, string entityClass, string trap, bool robot, int killedId)
	{
		pendingExtra = (robot ? "robot" : "");
		try
		{
			ServerHandleEvent(owner, ResearchTriggerType.KillWithTrap, entityClass, "", trap, 1, killedId, null);
		}
		finally
		{
			pendingExtra = "";
		}
	}

	public static void ServerConnectPower(EntityPlayer player, string child, string parent, bool powered, Vector3i childPos, Vector3i parentPos)
	{
		//IL_0074: Unknown result type (might be due to invalid IL or missing references)
		//IL_0076: Unknown result type (might be due to invalid IL or missing references)
		if ((Object)(object)player == (Object)null || ((EntityAlive)player).Buffs == null)
		{
			return;
		}
		if (wireCvars == null)
		{
			wireCvars = new string[256];
			for (int i = 0; i < 256; i++)
			{
				wireCvars[i] = "rsch.wire1|" + i.ToString(CultureInfo.InvariantCulture);
			}
		}
		float num = WirePairKey(childPos, parentPos);
		for (int j = 0; j < 256; j++)
		{
			if (((EntityAlive)player).Buffs.GetCustomVar(wireCvars[j]) == num)
			{
				return;
			}
		}
		pendingPowered = powered;
		try
		{
			ServerHandleEvent(player, ResearchTriggerType.ConnectPower, child, parent, "", 1, -1, null);
		}
		finally
		{
			pendingPowered = false;
		}
		if (lastEventCounted)
		{
			int num2 = (int)(((EntityAlive)player).Buffs.GetCustomVar(WireNextCvar) + 0.001f);
			if (num2 < 0 || num2 >= 256)
			{
				num2 = 0;
			}
			((EntityAlive)player).Buffs.SetCustomVar(wireCvars[num2], num, true, (CVarOperation)0, false);
			((EntityAlive)player).Buffs.SetCustomVar(WireNextCvar, (float)((num2 + 1 < 256) ? (num2 + 1) : 0), true, (CVarOperation)0, false);
		}
	}

	private static float WirePairKey(Vector3i a, Vector3i b)
	{
		//IL_0008: Unknown result type (might be due to invalid IL or missing references)
		//IL_0017: Unknown result type (might be due to invalid IL or missing references)
		//IL_0026: Unknown result type (might be due to invalid IL or missing references)
		//IL_0035: Unknown result type (might be due to invalid IL or missing references)
		//IL_0044: Unknown result type (might be due to invalid IL or missing references)
		//IL_0053: Unknown result type (might be due to invalid IL or missing references)
		uint num = 2166136261u;
		num = (num ^ (uint)a.x) * 16777619;
		num = (num ^ (uint)a.y) * 16777619;
		num = (num ^ (uint)a.z) * 16777619;
		num = (num ^ (uint)b.x) * 16777619;
		num = (num ^ (uint)b.y) * 16777619;
		num = (num ^ (uint)b.z) * 16777619;
		return (float)((num ^ (num >> 24)) & 0xFFFFFF) + 1f;
	}

	private static void DamageBlockFields()
	{
		//IL_0015: Unknown result type (might be due to invalid IL or missing references)
		//IL_001a: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ab: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b0: Unknown result type (might be due to invalid IL or missing references)
		ev.Extra = "";
		ev.Tags = FastTags<Global>.none;
		try
		{
			Block val = ((ev.Primary.Length > 0) ? Block.GetBlockByName(ev.Primary, true) : null);
			if (val != null && val.blockMaterial != null)
			{
				ev.Extra = val.blockMaterial.id ?? "";
			}
			ItemClass val2 = ((ev.Tool.Length > 0) ? ItemClass.GetItemClass(ev.Tool, true) : null);
			if (val2 != null)
			{
				ev.Tags = val2.ItemTags;
			}
		}
		catch (Exception)
		{
		}
	}

	public static bool ServerAcceptBlockHit(int entityId)
	{
		float unscaledTime = Time.unscaledTime;
		if (lastBlockHit.TryGetValue(entityId, out var value) && unscaledTime - value < 0.05f && unscaledTime >= value)
		{
			return false;
		}
		if (lastBlockHit.Count > 256)
		{
			lastBlockHit.Clear();
		}
		lastBlockHit[entityId] = unscaledTime;
		return true;
	}

	private static bool DamageEntityFields(EntityPlayer player, int otherId)
	{
		//IL_0063: Unknown result type (might be due to invalid IL or missing references)
		//IL_0069: Unknown result type (might be due to invalid IL or missing references)
		//IL_006e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0073: Unknown result type (might be due to invalid IL or missing references)
		//IL_00da: Unknown result type (might be due to invalid IL or missing references)
		//IL_00df: Unknown result type (might be due to invalid IL or missing references)
		//IL_015c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0161: Unknown result type (might be due to invalid IL or missing references)
		World val = (((Object)(object)GameManager.Instance != (Object)null) ? GameManager.Instance.World : null);
		object obj;
		if (otherId <= 0 || val == null)
		{
			obj = null;
		}
		else
		{
			Entity entity = ((WorldBase)val).GetEntity(otherId);
			obj = ((entity is EntityAlive) ? entity : null);
		}
		EntityAlive val2 = (EntityAlive)obj;
		if ((Object)(object)val2 == (Object)null || (Object)(object)val2 == (Object)(object)player || ((Entity)val2).entityId == ((Entity)player).entityId)
		{
			return false;
		}
		Vector3 val3 = ((Entity)val2).position - ((Entity)player).position;
		if (((Vector3)(ref val3)).sqrMagnitude > 90000f)
		{
			return false;
		}
		EntityClass val4 = default(EntityClass);
		if (!EntityClass.list.TryGetValue(((Entity)val2).entityClass, ref val4) || val4 == null || string.IsNullOrEmpty(val4.entityClassName))
		{
			return false;
		}
		ev.Primary = val4.entityClassName;
		ev.Tags = val4.Tags;
		ev.Secondary = (string.Equals(ev.Secondary, "head", StringComparison.Ordinal) ? "head" : "");
		try
		{
			ItemClass val5 = ((ev.Tool.Length > 0) ? ItemClass.GetItemClass(ev.Tool, true) : null);
			if (val5 == null)
			{
				ev.Tool = "";
			}
			else
			{
				ev.ToolTags = val5.ItemTags;
			}
		}
		catch (Exception)
		{
			ev.Tool = "";
		}
		return true;
	}

	public static bool ServerAcceptEntityHit(int entityId)
	{
		float unscaledTime = Time.unscaledTime;
		if (lastEntityHit.TryGetValue(entityId, out var value) && unscaledTime - value < 0.05f && unscaledTime >= value)
		{
			return false;
		}
		if (lastEntityHit.Count > 256)
		{
			lastEntityHit.Clear();
		}
		lastEntityHit[entityId] = unscaledTime;
		return true;
	}

	private static bool WeaponUseFields()
	{
		//IL_0089: Unknown result type (might be due to invalid IL or missing references)
		//IL_008e: Unknown result type (might be due to invalid IL or missing references)
		if (!ResearchUnlock.IsWeaponAction(ev.Secondary))
		{
			return false;
		}
		ItemClass val = null;
		try
		{
			val = ((ev.Primary.Length > 0) ? ItemClass.GetItemClass(ev.Primary, true) : null);
		}
		catch (Exception)
		{
			val = null;
		}
		if (val == null || !WeaponActionFits(val, ev.Secondary))
		{
			return false;
		}
		ev.Tool = ev.Primary;
		ev.ToolTags = val.ItemTags;
		return true;
	}

	public static bool WeaponActionFits(ItemClass ic, string action)
	{
		if (ic == null || ic.Actions == null)
		{
			return false;
		}
		for (int i = 0; i < ic.Actions.Length; i++)
		{
			ItemAction val = ic.Actions[i];
			if (val == null)
			{
				continue;
			}
			switch (action)
			{
			case "shot":
			case "empty":
			case "reload":
				if (val is ItemActionRanged)
				{
					return true;
				}
				break;
			case "draw":
				if (val is ItemActionCatapult)
				{
					return true;
				}
				break;
			case "swing":
				if (val is ItemActionDynamicMelee || val is ItemActionMelee)
				{
					return true;
				}
				break;
			}
		}
		return false;
	}

	public static int ServerAcceptWeaponUse(int entityId, string action, int amount)
	{
		int num;
		switch (action)
		{
		default:
			num = -1;
			break;
		case "empty":
			num = 3;
			break;
		case "reload":
			num = 2;
			break;
		case "swing":
			num = 1;
			break;
		case "shot":
		case "draw":
			num = 0;
			break;
		}
		int num2 = num;
		if (num2 < 0 || amount < 1)
		{
			return 0;
		}
		float unscaledTime = Time.unscaledTime;
		if (!weaponBuckets.TryGetValue(entityId, out var value))
		{
			if (weaponBuckets.Count > 256)
			{
				weaponBuckets.Clear();
			}
			value = new WeaponBucket();
			for (int i = 0; i < 4; i++)
			{
				value.Tokens[i] = WeaponRate[i] * 2f;
				value.Last[i] = unscaledTime;
			}
			weaponBuckets[entityId] = value;
		}
		float num3 = unscaledTime - value.Last[num2];
		if (num3 < 0f)
		{
			num3 = 0f;
		}
		value.Last[num2] = unscaledTime;
		float num4 = value.Tokens[num2] + num3 * WeaponRate[num2];
		float num5 = WeaponRate[num2] * 2f;
		if (num4 > num5)
		{
			num4 = num5;
		}
		int num6 = ((amount < (int)num4) ? amount : ((int)num4));
		value.Tokens[num2] = num4 - (float)num6;
		return num6;
	}

	public static float DropRadius(ResearchTrigger t)
	{
		float num = t.ParamValue("radius", 4f);
		return (num < 1f) ? 1f : ((num > 16f) ? 16f : num);
	}

	public static bool ServerHandleDropLanded(EntityPlayer player, EntityItem item)
	{
		//IL_01d0: Unknown result type (might be due to invalid IL or missing references)
		//IL_01d5: Unknown result type (might be due to invalid IL or missing references)
		if ((Object)(object)player == (Object)null || ((EntityAlive)player).Buffs == null || (Object)(object)item == (Object)null || !IsServer)
		{
			return false;
		}
		ItemStack itemStack = item.itemStack;
		if (itemStack == null || itemStack.IsEmpty() || itemStack.itemValue == null || itemStack.itemValue.ItemClass == null)
		{
			return false;
		}
		World val = (((Object)(object)GameManager.Instance != (Object)null) ? GameManager.Instance.World : null);
		if (val == null)
		{
			return false;
		}
		EnsureIndex();
		bool flag = CheckEpoch(player);
		if (sweptVersion != ResearchRegistry.Version && !EditorActive)
		{
			SweepAllInternal(player, flag);
		}
		else if (flag)
		{
			Sweep(player, forceNotify: true);
		}
		List<ResearchTrigger> list = byType[44];
		List<ResearchTrigger> list2 = byType[45];
		bool flag2 = list != null && list.Count > 0;
		bool flag3 = list2 != null && list2.Count > 0;
		if (!flag2 && !flag3)
		{
			return false;
		}
		string itemName = itemStack.itemValue.ItemClass.GetItemName();
		int amount = ((itemStack.count <= 0) ? 1 : itemStack.count);
		learnedScratch.Clear();
		ResearchRewards.BeginBatch();
		bool changed = false;
		bool flag4 = false;
		try
		{
			if (flag2)
			{
				flag4 |= DropNear(player, val, item, list, itemName, amount, ref changed);
			}
			if (flag3)
			{
				flag4 |= DropOn(player, val, item, list2, itemName, amount, ref changed);
			}
		}
		catch (Exception ex)
		{
			Log.Warning("[Research] drop landing: " + ex.Message);
		}
		dropNear.Clear();
		dropBlock = BlockValue.Air;
		if (learnedScratch.Count > 0 && Settle(player, learnedScratch))
		{
			changed = true;
		}
		if (learnedScratch.Count > 0 || changed)
		{
			Notify(player, learnedScratch);
		}
		ClearParams();
		return flag4;
	}

	private static void DropEvent(ResearchTriggerType type, string itemName, string secondary, FastTags<Global> tags, int amount)
	{
		//IL_0059: Unknown result type (might be due to invalid IL or missing references)
		//IL_005a: Unknown result type (might be due to invalid IL or missing references)
		ev.Type = type;
		ev.Primary = itemName;
		ev.Secondary = secondary ?? "";
		ev.Tool = "";
		ev.Extra = "";
		ev.Recipe = null;
		ev.Tags = tags;
		ev.Amount = amount;
	}

	private static bool DropNear(EntityPlayer player, World world, EntityItem item, List<ResearchTrigger> list, string itemName, int amount, ref bool changed)
	{
		//IL_003d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0042: Unknown result type (might be due to invalid IL or missing references)
		//IL_0059: Unknown result type (might be due to invalid IL or missing references)
		//IL_006f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0074: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ff: Unknown result type (might be due to invalid IL or missing references)
		//IL_0104: Unknown result type (might be due to invalid IL or missing references)
		//IL_0105: Unknown result type (might be due to invalid IL or missing references)
		//IL_010a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0145: Unknown result type (might be due to invalid IL or missing references)
		float num = 0f;
		for (int i = 0; i < list.Count; i++)
		{
			float num2 = DropRadius(list[i]);
			if (num2 > num)
			{
				num = num2;
			}
		}
		Vector3 position = ((Entity)item).position;
		dropNear.Clear();
		world.GetEntitiesInBounds(typeof(EntityAlive), new Bounds(position, new Vector3(num * 2f, num * 2f, num * 2f)), dropNear);
		if (dropNear.Count == 0)
		{
			return false;
		}
		bool result = false;
		for (int j = 0; j < list.Count; j++)
		{
			ResearchTrigger t = list[j];
			float num3 = DropRadius(t);
			float num4 = num3 * num3;
			for (int k = 0; k < dropNear.Count; k++)
			{
				Entity obj = dropNear[k];
				EntityAlive val = (EntityAlive)(object)((obj is EntityAlive) ? obj : null);
				if ((Object)(object)val == (Object)null || (Object)(object)val == (Object)(object)player || ((Entity)val).IsDead())
				{
					continue;
				}
				Vector3 val2 = ((Entity)val).position - position;
				if (((Vector3)(ref val2)).sqrMagnitude > num4)
				{
					continue;
				}
				EntityClass entityClass = ((Entity)val).EntityClass;
				if (entityClass != null)
				{
					DropEvent(ResearchTriggerType.DropNearEntity, itemName, entityClass.entityClassName, entityClass.Tags, amount);
					bool paramsReady = false;
					if (CreditTrigger(player, t, ResearchTriggerType.DropNearEntity, ((Entity)val).entityId, ref changed, ref paramsReady))
					{
						result = true;
						break;
					}
				}
			}
		}
		return result;
	}

	private static bool DropOn(EntityPlayer player, World world, EntityItem item, List<ResearchTrigger> list, string itemName, int amount, ref bool changed)
	{
		//IL_0002: Unknown result type (might be due to invalid IL or missing references)
		//IL_0007: Unknown result type (might be due to invalid IL or missing references)
		//IL_000c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0035: Unknown result type (might be due to invalid IL or missing references)
		//IL_001a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0020: Unknown result type (might be due to invalid IL or missing references)
		//IL_0028: Unknown result type (might be due to invalid IL or missing references)
		//IL_002e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0036: Unknown result type (might be due to invalid IL or missing references)
		//IL_0038: Unknown result type (might be due to invalid IL or missing references)
		//IL_0039: Unknown result type (might be due to invalid IL or missing references)
		//IL_003e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0050: Unknown result type (might be due to invalid IL or missing references)
		//IL_005e: Unknown result type (might be due to invalid IL or missing references)
		//IL_006c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0080: Unknown result type (might be due to invalid IL or missing references)
		//IL_0081: Unknown result type (might be due to invalid IL or missing references)
		//IL_0086: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c1: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c2: Unknown result type (might be due to invalid IL or missing references)
		//IL_00dc: Unknown result type (might be due to invalid IL or missing references)
		//IL_0118: Unknown result type (might be due to invalid IL or missing references)
		//IL_011a: Unknown result type (might be due to invalid IL or missing references)
		Vector3i val = World.worldToBlockPos(((Entity)item).position);
		bool flag = false;
		for (int i = 0; i < 2; i++)
		{
			Vector3i val2 = (Vector3i)((i == 0) ? val : new Vector3i(val.x, val.y - 1, val.z));
			BlockValue block = ((WorldBase)world).GetBlock(val2);
			if (((BlockValue)(ref block)).ischild)
			{
				((Vector3i)(ref val2))..ctor(val2.x + ((BlockValue)(ref block)).parentx, val2.y + ((BlockValue)(ref block)).parenty, val2.z + ((BlockValue)(ref block)).parentz);
				block = ((WorldBase)world).GetBlock(val2);
			}
			if (((BlockValue)(ref block)).isair || ((BlockValue)(ref block)).ischild)
			{
				continue;
			}
			Block block2 = ((BlockValue)(ref block)).Block;
			if (block2 == null)
			{
				continue;
			}
			bool isOn;
			bool flag2 = BlockOnState(world, val2, block, block2, out isOn);
			DropEvent(ResearchTriggerType.DropOnBlock, itemName, block2.GetBlockName(), block2.Tags, amount);
			ev.Extra = ((block2.blockMaterial != null) ? (block2.blockMaterial.id ?? "") : "");
			dropBlock = block;
			for (int j = 0; j < list.Count; j++)
			{
				ResearchTrigger researchTrigger = list[j];
				if (!flag2 || isOn || !researchTrigger.ParamOn("turned_on"))
				{
					bool paramsReady = false;
					if (CreditTrigger(player, researchTrigger, ResearchTriggerType.DropOnBlock, -1, ref changed, ref paramsReady))
					{
						flag = true;
					}
				}
			}
			if (flag)
			{
				break;
			}
		}
		return flag;
	}

	public static bool BlockOnState(World world, Vector3i pos, BlockValue bv, Block b, out bool isOn)
	{
		//IL_0014: Unknown result type (might be due to invalid IL or missing references)
		//IL_0074: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c8: Unknown result type (might be due to invalid IL or missing references)
		isOn = false;
		if (b is BlockWorkstation)
		{
			TileEntity tileEntity = ((WorldBase)world).GetTileEntity(pos);
			TileEntityWorkstation val = (TileEntityWorkstation)(object)((tileEntity is TileEntityWorkstation) ? tileEntity : null);
			if (val != null && val.isModuleUsed != null && val.isModuleUsed.Length > 3 && val.isModuleUsed[3])
			{
				isOn = val.IsBurning;
				return true;
			}
			return false;
		}
		BlockLight val2 = (BlockLight)(object)((b is BlockLight) ? b : null);
		if (val2 != null)
		{
			isOn = val2.IsLightOn(bv);
			return true;
		}
		if (b is BlockPoweredLight || b is BlockSpotlight || b is BlockPowerSource)
		{
			isOn = (((BlockValue)(ref bv)).meta & 2) != 0;
			return true;
		}
		if (b is BlockPowered)
		{
			TileEntity tileEntity2 = ((WorldBase)world).GetTileEntity(pos);
			TileEntityPowered val3 = (TileEntityPowered)(object)((tileEntity2 is TileEntityPowered) ? tileEntity2 : null);
			if (val3 != null)
			{
				isOn = val3.IsPowered;
				return true;
			}
			return false;
		}
		return false;
	}

	public static void ServerHandleReadNote(EntityPlayer player)
	{
		if ((Object)(object)player == (Object)null || ((EntityAlive)player).Buffs == null || !IsServer)
		{
			return;
		}
		float unscaledTime = Time.unscaledTime;
		if (lastNoteRead.TryGetValue(((Entity)player).entityId, out var value) && unscaledTime - value >= 0f && unscaledTime - value < 0.75f)
		{
			ReplyNote(player, "#busy", 0);
			return;
		}
		lastNoteRead[((Entity)player).entityId] = unscaledTime;
		EnsureIndex();
		bool flag = CheckEpoch(player);
		if (sweptVersion != ResearchRegistry.Version && !EditorActive)
		{
			SweepAllInternal(player, flag);
		}
		else if (flag)
		{
			Sweep(player, forceNotify: true);
		}
		ResearchNotes.Def def = ResearchNotes.ServerPick(player);
		if (def == null)
		{
			ReplyNote(player, "", 0);
			CreditNoteRead(player);
			return;
		}
		int num = (int)(((EntityAlive)player).Buffs.GetCustomVar("rsch.note|#seq") + 0.001f) + 1;
		if (num < 1)
		{
			num = 1;
		}
		((EntityAlive)player).Buffs.SetCustomVar("rsch.note|#seq", (float)num, true, (CVarOperation)0, false);
		((EntityAlive)player).Buffs.SetCustomVar(def.Cvar, (float)num, true, (CVarOperation)0, false);
		learnedScratch.Clear();
		ResearchRewards.BeginBatch();
		bool flag2 = true;
		int progress = def.Progress;
		if (progress > 0)
		{
			if (def.Trigger != null)
			{
				NoteBonus(player, def.Trigger, progress);
			}
			else
			{
				for (int i = 0; i < def.Node.Triggers.Count; i++)
				{
					NoteBonus(player, def.Node.Triggers[i], progress);
				}
			}
		}
		if (Settle(player, learnedScratch))
		{
			flag2 = true;
		}
		if (learnedScratch.Count > 0 || flag2)
		{
			Notify(player, learnedScratch);
		}
		ClearParams();
		ReplyNote(player, def.Key, num);
		CreditNoteRead(player);
	}

	public static void ServerAwardHint(EntityPlayer player, ResearchNotes.Def d)
	{
		if ((Object)(object)player == (Object)null || ((EntityAlive)player).Buffs == null || !IsServer || d == null)
		{
			return;
		}
		EnsureIndex();
		bool flag = CheckEpoch(player);
		if (sweptVersion != ResearchRegistry.Version && !EditorActive)
		{
			SweepAllInternal(player, flag);
		}
		else if (flag)
		{
			Sweep(player, forceNotify: true);
		}
		int num = (int)(((EntityAlive)player).Buffs.GetCustomVar("rsch.note|#seq") + 0.001f) + 1;
		if (num < 1)
		{
			num = 1;
		}
		((EntityAlive)player).Buffs.SetCustomVar("rsch.note|#seq", (float)num, true, (CVarOperation)0, false);
		((EntityAlive)player).Buffs.SetCustomVar(d.Cvar, (float)num, true, (CVarOperation)0, false);
		learnedScratch.Clear();
		ResearchRewards.BeginBatch();
		bool flag2 = true;
		int progress = d.Progress;
		if (progress > 0)
		{
			if (d.Trigger != null)
			{
				NoteBonus(player, d.Trigger, progress);
			}
			else if (d.Node != null)
			{
				for (int i = 0; i < d.Node.Triggers.Count; i++)
				{
					NoteBonus(player, d.Node.Triggers[i], progress);
				}
			}
		}
		if (Settle(player, learnedScratch))
		{
			flag2 = true;
		}
		if (learnedScratch.Count > 0 || flag2)
		{
			Notify(player, learnedScratch);
		}
		ClearParams();
		ReplyNote(player, d.Key, num);
	}

	private static void CreditNoteRead(EntityPlayer player)
	{
		ServerHandleEvent(player, ResearchTriggerType.ReadItem, "researchNote", "", "", 1, -1, null);
	}

	private static void NoteBonus(EntityPlayer player, ResearchTrigger t, int amount)
	{
		//IL_00f6: Unknown result type (might be due to invalid IL or missing references)
		//IL_00fb: Unknown result type (might be due to invalid IL or missing references)
		ResearchRegistry.Node node = t?.Node;
		if (node == null || t.Type == ResearchTriggerType.Carry || IsLearned((EntityAlive)(object)player, node) || !ParentsLearned((EntityAlive)(object)player, node) || CountBlocked((EntityAlive)(object)player, node) || node.Passive != null || learnedScratch.Contains(node) || ResearchUnlock.IsRetired(t))
		{
			return;
		}
		int num;
		if (t.EntryCount > 0)
		{
			bool changed = false;
			num = CreditEntries(player, t, amount, matching: false, ref changed);
		}
		else
		{
			int progress = GetProgress((EntityAlive)(object)player, t);
			num = progress + amount;
			if (num > t.Count)
			{
				num = t.Count;
			}
			if (num != progress)
			{
				((EntityAlive)player).Buffs.SetCustomVar(t.CvarKey, (float)num, true, (CVarOperation)0, false);
			}
		}
		if (num >= t.Count)
		{
			ev.Tags = FastTags<Global>.none;
			ev.Secondary = "";
			FillParams(player, t.Type, "", -1);
			if (RequirementsPass(t))
			{
				Learn(player, node);
				learnedScratch.Add(node);
			}
		}
	}

	internal static void ReplyNote(EntityPlayer player, string key, int seq)
	{
		if (player is EntityPlayerLocal)
		{
			ResearchNotes.OnReadResult(key, seq);
			return;
		}
		ClientInfoCollection clients = SingletonMonoBehaviour<ConnectionManager>.Instance.Clients;
		ClientInfo val = ((clients != null) ? clients.ForEntityId(((Entity)player).entityId) : null);
		if (val != null)
		{
			val.SendPackage((NetPackage)(object)NetPackageManager.GetPackage<NetPackageResearch>().SetupNoteResult(key, seq));
		}
	}

	private static void RunTriggers(EntityPlayer player, List<ResearchTrigger> list, ResearchTriggerType paramType, int otherId, ref bool changed, ref bool paramsReady)
	{
		for (int i = 0; i < list.Count; i++)
		{
			CreditTrigger(player, list[i], paramType, otherId, ref changed, ref paramsReady);
		}
	}

	private static bool CreditTrigger(EntityPlayer player, ResearchTrigger t, ResearchTriggerType paramType, int otherId, ref bool changed, ref bool paramsReady)
	{
		ResearchRegistry.Node node = t.Node;
		if (node != null && node.Passive != null)
		{
			return CreditPassive(player, t, paramType, otherId, ref changed, ref paramsReady);
		}
		if (ev.Type == ResearchTriggerType.Scrap)
		{
			Log.Out("[ResearchDiag] scrap '" + ev.Primary + "' vs " + ((node != null) ? node.Id : "null") + " learned=" + (node != null && IsLearned((EntityAlive)(object)player, node)) + " parents=" + (node != null && ParentsLearned((EntityAlive)(object)player, node)) + " blocked=" + (node != null && CountBlocked((EntityAlive)(object)player, node)) + " match=" + t.Matches(ev) + " bone=" + ResearchSamples.IsMadeFrom(ev.Primary, "resourceBone"));
		}
		if (ev.Type == ResearchTriggerType.Harvest && ev.Primary == "ammoGasCan")
		{
			bool flag = true;
			if (node != null && t.Requirements.Count > 0)
			{
				if (!paramsReady)
				{
					FillParams(player, paramType, ev.Primary, otherId);
					paramsReady = true;
				}
				flag = RequirementsPass(t);
			}
			Log.Out("[ResearchDiag] gas harvest x" + ev.Amount + " from '" + ev.Secondary + "' vs " + ((node != null) ? node.Id : "null") + " learned=" + (node != null && IsLearned((EntityAlive)(object)player, node)) + " parents=" + (node != null && ParentsLearned((EntityAlive)(object)player, node)) + " blocked=" + (node != null && CountBlocked((EntityAlive)(object)player, node)) + " match=" + t.Matches(ev) + " reqs=" + flag + " progress=" + ((node != null) ? GetProgress((EntityAlive)(object)player, t) : (-1)) + "/" + t.Count);
		}
		if (node == null || IsLearned((EntityAlive)(object)player, node) || !ParentsLearned((EntityAlive)(object)player, node) || CountBlocked((EntityAlive)(object)player, node))
		{
			return false;
		}
		if (!t.Matches(ev))
		{
			return false;
		}
		if (t.Requirements.Count > 0)
		{
			if (!paramsReady)
			{
				FillParams(player, paramType, ev.Primary, otherId);
				paramsReady = true;
			}
			if (!RequirementsPass(t))
			{
				return false;
			}
		}
		int num = ((!t.CountsItems && ev.Type != ResearchTriggerType.LootContainer && ev.Type != ResearchTriggerType.Explosion && ev.Type != ResearchTriggerType.WeaponUse) ? 1 : ev.Amount);
		int num2;
		if (t.EntryCount > 0)
		{
			num2 = CreditEntries(player, t, num, matching: true, ref changed);
		}
		else
		{
			int progress = GetProgress((EntityAlive)(object)player, t);
			num2 = progress + num;
			if (num2 > t.Count)
			{
				num2 = t.Count;
			}
			if (num2 != progress)
			{
				((EntityAlive)player).Buffs.SetCustomVar(t.CvarKey, (float)num2, true, (CVarOperation)0, false);
				changed = true;
			}
		}
		if (num2 < t.Count)
		{
			return true;
		}
		Learn(player, node);
		learnedScratch.Add(node);
		return true;
	}

	private static bool CreditPassive(EntityPlayer player, ResearchTrigger t, ResearchTriggerType paramType, int otherId, ref bool changed, ref bool paramsReady)
	{
		ResearchRegistry.Node node = t.Node;
		ResearchPassive passive = node.Passive;
		if (!ParentsLearned((EntityAlive)(object)player, node) || CountBlocked((EntityAlive)(object)player, node))
		{
			return false;
		}
		if (ResearchPassives.Rank((EntityAlive)(object)player, passive) >= passive.MaxRank)
		{
			return false;
		}
		if (!t.Matches(ev))
		{
			return false;
		}
		if (t.Requirements.Count > 0)
		{
			if (!paramsReady)
			{
				FillParams(player, paramType, ev.Primary, otherId);
				paramsReady = true;
			}
			if (!RequirementsPass(t))
			{
				return false;
			}
		}
		int num = ((!t.CountsItems && ev.Type != ResearchTriggerType.LootContainer && ev.Type != ResearchTriggerType.Explosion && ev.Type != ResearchTriggerType.WeaponUse && ev.Type != ResearchTriggerType.Travel) ? 1 : ev.Amount);
		if (num < 1)
		{
			return false;
		}
		int num2 = (int)(((EntityAlive)player).Buffs.GetCustomVar(t.CvarKey) + 0.001f);
		if (num2 < 0 || num2 >= t.Count)
		{
			num2 = 0;
		}
		long num3 = (long)num2 + (long)num;
		int num4 = (int)Math.Min(2147483647L, num3 / t.Count);
		int num5 = (int)(num3 % t.Count);
		if (num5 != num2)
		{
			((EntityAlive)player).Buffs.SetCustomVar(t.CvarKey, (float)num5, true, (CVarOperation)0, false);
			changed = true;
		}
		if (num4 > 0 && ResearchPassives.ServerAddXp(player, node, (long)num4 * (long)((t.Xp == 0) ? 1 : t.Xp)))
		{
			changed = true;
		}
		return true;
	}

	internal static void PassiveQueueGrant(EntityPlayer player, ResearchRegistry.Node rewardNode)
	{
		if (!((Object)(object)player == (Object)null) && rewardNode != null && rewardNode.Rewards.Count != 0)
		{
			passiveGrantPlayers.Add(player);
			passiveGrantNodes.Add(rewardNode);
		}
	}

	internal static void PassiveFlushGrants(EntityPlayer player)
	{
		for (int i = 0; i < 64; i++)
		{
			if (passiveGrantNodes.Count <= 0)
			{
				break;
			}
			EntityPlayer val = player ?? passiveGrantPlayers[0];
			bool flag = false;
			ResearchRewards.BeginBatch();
			for (int j = 0; j < passiveGrantNodes.Count; j++)
			{
				if (!((Object)(object)passiveGrantPlayers[j] != (Object)(object)val))
				{
					if ((Object)(object)val != (Object)null && ((EntityAlive)val).Buffs != null)
					{
						ResearchRewards.ServerGrant(val, passiveGrantNodes[j]);
					}
					flag = true;
				}
			}
			for (int num = passiveGrantNodes.Count - 1; num >= 0; num--)
			{
				if ((Object)(object)passiveGrantPlayers[num] == (Object)(object)val)
				{
					passiveGrantPlayers.RemoveAt(num);
					passiveGrantNodes.RemoveAt(num);
				}
			}
			passiveNoLearned.Clear();
			if (flag && (Object)(object)val != (Object)null && ((EntityAlive)val).Buffs != null)
			{
				SendNotify(val, passiveNoLearned);
			}
			else
			{
				ResearchRewards.BeginBatch();
			}
			if ((Object)(object)player != (Object)null)
			{
				break;
			}
		}
		if ((Object)(object)player == (Object)null)
		{
			passiveGrantPlayers.Clear();
			passiveGrantNodes.Clear();
		}
	}

	internal static void PassiveNotify(EntityPlayer player)
	{
		if (!((Object)(object)player == (Object)null) && ((EntityAlive)player).Buffs != null && IsServer)
		{
			passiveNoLearned.Clear();
			SendNotify(player, passiveNoLearned);
		}
	}

	internal static void PassiveLearn(EntityPlayer player, ResearchRegistry.Node n)
	{
		if (!((Object)(object)player == (Object)null) && n != null && !IsLearned((EntityAlive)(object)player, n))
		{
			Learn(player, n);
		}
	}

	internal static void PassiveUnlearn(EntityPlayer player, ResearchRegistry.Node n)
	{
		if ((Object)(object)player != (Object)null && n != null)
		{
			((EntityAlive)player).Buffs.SetCustomVar(n.LearnedCvar, 0f, true, (CVarOperation)0, false);
		}
	}

	private static FastTags<Global> ResolveTags(ResearchTriggerType type, string primary, string extraTags)
	{
		//IL_01e7: Unknown result type (might be due to invalid IL or missing references)
		//IL_01ec: Unknown result type (might be due to invalid IL or missing references)
		//IL_01ef: Unknown result type (might be due to invalid IL or missing references)
		//IL_01d7: Unknown result type (might be due to invalid IL or missing references)
		//IL_01d0: Unknown result type (might be due to invalid IL or missing references)
		//IL_01dc: Unknown result type (might be due to invalid IL or missing references)
		//IL_01b0: Unknown result type (might be due to invalid IL or missing references)
		//IL_01b5: Unknown result type (might be due to invalid IL or missing references)
		//IL_01a8: Unknown result type (might be due to invalid IL or missing references)
		//IL_01ad: Unknown result type (might be due to invalid IL or missing references)
		//IL_0106: Unknown result type (might be due to invalid IL or missing references)
		//IL_00fe: Unknown result type (might be due to invalid IL or missing references)
		//IL_0133: Unknown result type (might be due to invalid IL or missing references)
		//IL_012a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0173: Unknown result type (might be due to invalid IL or missing references)
		//IL_0178: Unknown result type (might be due to invalid IL or missing references)
		//IL_016b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0170: Unknown result type (might be due to invalid IL or missing references)
		//IL_010b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0138: Unknown result type (might be due to invalid IL or missing references)
		try
		{
			switch (type)
			{
			case ResearchTriggerType.BreakBlock:
			case ResearchTriggerType.PlaceBlock:
			case ResearchTriggerType.UpgradeBlock:
			case ResearchTriggerType.PickupBlock:
			case ResearchTriggerType.Explosion:
			case ResearchTriggerType.LootContainer:
			case ResearchTriggerType.StandingNear:
			case ResearchTriggerType.ConnectPower:
			case ResearchTriggerType.LockpickSuccess:
			case ResearchTriggerType.LockpickBreak:
				return (string.IsNullOrEmpty(primary) ? null : Block.GetBlockByName(primary, true))?.Tags ?? FastTags<Global>.none;
			case ResearchTriggerType.Pickup:
			case ResearchTriggerType.Craft:
			case ResearchTriggerType.Scrap:
			case ResearchTriggerType.Repair:
			case ResearchTriggerType.Wear:
			case ResearchTriggerType.InWater:
			case ResearchTriggerType.ScrapYield:
			case ResearchTriggerType.UseItem:
			case ResearchTriggerType.HoldItem:
			case ResearchTriggerType.Assemble:
			case ResearchTriggerType.Exchange:
			case ResearchTriggerType.ReadItem:
			case ResearchTriggerType.Buy:
			case ResearchTriggerType.Sell:
			case ResearchTriggerType.MeltItem:
				return (string.IsNullOrEmpty(primary) ? null : ItemClass.GetItemClass(primary, true))?.ItemTags ?? FastTags<Global>.none;
			case ResearchTriggerType.Kill:
			case ResearchTriggerType.MeetTrader:
			case ResearchTriggerType.TalkNpc:
			case ResearchTriggerType.KillWithTrap:
			case ResearchTriggerType.GiveBuff:
			{
				EntityClass val = default(EntityClass);
				if (!string.IsNullOrEmpty(primary) && EntityClass.list.TryGetValue(EntityClass.FromString(primary), ref val) && val != null)
				{
					return val.Tags;
				}
				return FastTags<Global>.none;
			}
			case ResearchTriggerType.Harvest:
			{
				EntityClass val2 = default(EntityClass);
				if (!string.IsNullOrEmpty(extraTags) && EntityClass.list.TryGetValue(EntityClass.FromString(extraTags), ref val2) && val2 != null)
				{
					return val2.Tags;
				}
				return FastTags<Global>.none;
			}
			case ResearchTriggerType.FinishQuest:
				return string.IsNullOrEmpty(extraTags) ? FastTags<Global>.none : FastTags<Global>.Parse(extraTags.Replace(" ", ""));
			case ResearchTriggerType.EnterBiome:
			case ResearchTriggerType.Carry:
			case (ResearchTriggerType)15:
			case ResearchTriggerType.EffectEvent:
			case ResearchTriggerType.SurviveBloodMoon:
			case ResearchTriggerType.SpendSkillPoint:
			case ResearchTriggerType.AwardStat:
			case ResearchTriggerType.LevelUp:
			case ResearchTriggerType.ClearPoi:
			case ResearchTriggerType.SurviveTime:
			case ResearchTriggerType.CompleteChallenge:
			case ResearchTriggerType.CureDebuff:
			case ResearchTriggerType.GainBuff:
			case ResearchTriggerType.EnterVehicle:
			case ResearchTriggerType.TimeInBiome:
			case ResearchTriggerType.ReachLevel:
			case ResearchTriggerType.DropNearEntity:
			case ResearchTriggerType.DropOnBlock:
			case ResearchTriggerType.DamageBlock:
			case ResearchTriggerType.DamageEntity:
			case ResearchTriggerType.WeaponUse:
				break;
			}
		}
		catch (Exception)
		{
		}
		return FastTags<Global>.none;
	}

	private static void FillParams(EntityPlayer player, ResearchTriggerType type, string primary, int otherId)
	{
		//IL_0058: Unknown result type (might be due to invalid IL or missing references)
		//IL_005d: Unknown result type (might be due to invalid IL or missing references)
		//IL_007f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0084: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b2: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b7: Unknown result type (might be due to invalid IL or missing references)
		//IL_02aa: Unknown result type (might be due to invalid IL or missing references)
		//IL_02af: Unknown result type (might be due to invalid IL or missing references)
		//IL_0259: Unknown result type (might be due to invalid IL or missing references)
		//IL_025e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0214: Unknown result type (might be due to invalid IL or missing references)
		//IL_0219: Unknown result type (might be due to invalid IL or missing references)
		//IL_02cf: Unknown result type (might be due to invalid IL or missing references)
		//IL_02d4: Unknown result type (might be due to invalid IL or missing references)
		//IL_02d9: Unknown result type (might be due to invalid IL or missing references)
		//IL_02e1: Unknown result type (might be due to invalid IL or missing references)
		//IL_02e8: Unknown result type (might be due to invalid IL or missing references)
		World val = (((Object)(object)GameManager.Instance != (Object)null) ? GameManager.Instance.World : null);
		mp.Self = (EntityAlive)(object)player;
		mp.Instigator = (EntityAlive)(object)player;
		MinEventParams obj = mp;
		object other;
		if (otherId <= 0 || val == null)
		{
			other = null;
		}
		else
		{
			Entity entity = ((WorldBase)val).GetEntity(otherId);
			other = ((entity is EntityAlive) ? entity : null);
		}
		obj.Other = (EntityAlive)other;
		mp.Position = ((Entity)player).position;
		mp.IsLocal = player is EntityPlayerLocal;
		mp.Tags = ev.Tags;
		mp.ItemValue = ((((EntityAlive)player).inventory != null) ? ((EntityAlive)player).inventory.holdingItemItemValue : ItemValue.None);
		mp.BlockValue = BlockValue.Air;
		mp.Biome = null;
		try
		{
			switch (type)
			{
			case ResearchTriggerType.Pickup:
			case ResearchTriggerType.Craft:
			case ResearchTriggerType.Scrap:
			case ResearchTriggerType.Repair:
			case ResearchTriggerType.Wear:
			case ResearchTriggerType.InWater:
			case ResearchTriggerType.ScrapYield:
			case ResearchTriggerType.UseItem:
			case ResearchTriggerType.HoldItem:
			case ResearchTriggerType.Assemble:
			case ResearchTriggerType.Exchange:
			case ResearchTriggerType.ReadItem:
			case ResearchTriggerType.Buy:
			case ResearchTriggerType.Sell:
			case ResearchTriggerType.MeltItem:
			case ResearchTriggerType.DropNearEntity:
			case ResearchTriggerType.DropOnBlock:
				if (!string.IsNullOrEmpty(primary))
				{
					ItemValue item = ItemClass.GetItem(primary, true);
					if (item != null && !item.IsEmpty())
					{
						mp.ItemValue = item;
					}
				}
				break;
			case ResearchTriggerType.BreakBlock:
			case ResearchTriggerType.PlaceBlock:
			case ResearchTriggerType.UpgradeBlock:
			case ResearchTriggerType.PickupBlock:
			case ResearchTriggerType.LootContainer:
			case ResearchTriggerType.StandingNear:
			case ResearchTriggerType.DamageBlock:
			case ResearchTriggerType.ConnectPower:
			case ResearchTriggerType.LockpickSuccess:
			case ResearchTriggerType.LockpickBreak:
			{
				Block val3 = (string.IsNullOrEmpty(primary) ? null : Block.GetBlockByName(primary, true));
				if (val3 != null)
				{
					mp.BlockValue = val3.ToBlockValue();
				}
				break;
			}
			case ResearchTriggerType.Harvest:
			{
				Block val2 = (string.IsNullOrEmpty(ev.Secondary) ? null : Block.GetBlockByName(ev.Secondary, true));
				if (val2 != null)
				{
					mp.BlockValue = val2.ToBlockValue();
				}
				break;
			}
			case ResearchTriggerType.EnterBiome:
			case ResearchTriggerType.TimeInBiome:
				if (val != null && val.Biomes != null && !string.IsNullOrEmpty(primary))
				{
					mp.Biome = val.Biomes.GetBiome(primary);
				}
				break;
			}
			if (type == ResearchTriggerType.DropOnBlock)
			{
				mp.BlockValue = dropBlock;
			}
			if (mp.Biome == null && val != null)
			{
				Vector3i val4 = World.worldToBlockPos(((Entity)player).position);
				mp.Biome = val.GetBiome(val4.x, val4.z);
			}
		}
		catch (Exception)
		{
		}
	}

	private static void SaveParams()
	{
		//IL_0033: Unknown result type (might be due to invalid IL or missing references)
		//IL_0038: Unknown result type (might be due to invalid IL or missing references)
		//IL_0051: Unknown result type (might be due to invalid IL or missing references)
		//IL_0056: Unknown result type (might be due to invalid IL or missing references)
		//IL_006f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0074: Unknown result type (might be due to invalid IL or missing references)
		svSelf = mp.Self;
		svInstigator = mp.Instigator;
		svOther = mp.Other;
		svPosition = mp.Position;
		svIsLocal = mp.IsLocal;
		svTags = mp.Tags;
		svItemValue = mp.ItemValue;
		svBlockValue = mp.BlockValue;
		svBiome = mp.Biome;
	}

	private static void RestoreParams()
	{
		//IL_0033: Unknown result type (might be due to invalid IL or missing references)
		//IL_0038: Unknown result type (might be due to invalid IL or missing references)
		//IL_0051: Unknown result type (might be due to invalid IL or missing references)
		//IL_0056: Unknown result type (might be due to invalid IL or missing references)
		//IL_006f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0074: Unknown result type (might be due to invalid IL or missing references)
		mp.Self = svSelf;
		mp.Instigator = svInstigator;
		mp.Other = svOther;
		mp.Position = svPosition;
		mp.IsLocal = svIsLocal;
		mp.Tags = svTags;
		mp.ItemValue = svItemValue;
		mp.BlockValue = svBlockValue;
		mp.Biome = svBiome;
		svSelf = null;
		svInstigator = null;
		svOther = null;
		svItemValue = null;
		svBiome = null;
	}

	private static void ClearParams()
	{
		mp.Self = null;
		mp.Instigator = null;
		mp.Other = null;
		mp.Biome = null;
	}

	private static bool RequirementsPass(ResearchTrigger t)
	{
		for (int i = 0; i < t.Requirements.Count; i++)
		{
			if (!t.Requirements[i].Retired && !RequirementHolds(t.Requirements[i]))
			{
				return false;
			}
		}
		return true;
	}

	private static bool RequirementHolds(ResearchRequirement req)
	{
		if (req == null)
		{
			return false;
		}
		IRequirement instance = req.Instance;
		if (instance == null)
		{
			return false;
		}
		bool flag = false;
		try
		{
			flag = instance.IsValid(mp);
		}
		catch (Exception)
		{
			flag = false;
		}
		if (flag)
		{
			return true;
		}
		if (!req.Invert && string.Equals(req.Name, "IsIndoors", StringComparison.OrdinalIgnoreCase))
		{
			return ResearchIndoorsProbe.Enclosed((mp != null) ? mp.Self : null);
		}
		return false;
	}

	public static bool RequirementPass(EntityPlayer p, ResearchRequirement r)
	{
		if (r == null)
		{
			return false;
		}
		if (r.Retired)
		{
			return true;
		}
		if ((Object)(object)p == (Object)null)
		{
			return false;
		}
		SaveParams();
		FillParams(p, ResearchTriggerType.None, "", 0);
		bool result;
		try
		{
			result = RequirementHolds(r);
		}
		catch (Exception)
		{
			result = false;
		}
		RestoreParams();
		return result;
	}

	public static bool RequirementAnswerable(ResearchRequirement r)
	{
		if (r == null)
		{
			return false;
		}
		if (string.Equals(r.Name, "Chance", StringComparison.OrdinalIgnoreCase))
		{
			return false;
		}
		for (int i = 0; i < EventOnlyReqs.Length; i++)
		{
			if (string.Equals(r.Name, EventOnlyReqs[i], StringComparison.OrdinalIgnoreCase))
			{
				return false;
			}
		}
		return true;
	}

	private static void Learn(EntityPlayer player, ResearchRegistry.Node n)
	{
		((EntityAlive)player).Buffs.SetCustomVar(n.LearnedCvar, 1f, true, (CVarOperation)0, false);
		if (n.Passive != null)
		{
			ResearchPassives.ServerOnLearned(player, n);
		}
		if (n.Rewards.Count == 0)
		{
			return;
		}
		if (ResearchRegistry.QuestOf(n) != null)
		{
			string text = "rsch.qpaid." + n.Id;
			if (((EntityAlive)player).Buffs.GetCustomVar(text) >= 0.5f)
			{
				return;
			}
			((EntityAlive)player).Buffs.SetCustomVar(text, 1f, true, (CVarOperation)0, false);
		}
		ResearchRewards.ServerGrant(player, n);
	}

	private static void Cascade(EntityPlayer player, List<ResearchRegistry.Node> learned)
	{
		if (EditorActive)
		{
			return;
		}
		List<ResearchRegistry.Node> nodes = ResearchRegistry.Nodes;
		for (int i = 0; i < 256; i++)
		{
			bool flag = false;
			for (int j = 0; j < nodes.Count; j++)
			{
				ResearchRegistry.Node node = nodes[j];
				if (node.UnlockWithParent && !node.QuestStart && !ResearchRegistry.IsAlwaysUnlocked(node) && !IsLearned((EntityAlive)(object)player, node) && ParentsLearned((EntityAlive)(object)player, node))
				{
					Learn(player, node);
					learned.Add(node);
					flag = true;
				}
			}
			if (!flag)
			{
				break;
			}
		}
	}

	private static bool Settle(EntityPlayer player, List<ResearchRegistry.Node> learned)
	{
		bool result = false;
		for (int i = 0; i < 256; i++)
		{
			int count = learned.Count;
			Cascade(player, learned);
			if (EvalCarry(player, learned))
			{
				result = true;
			}
			if (learned.Count == count)
			{
				break;
			}
		}
		return result;
	}

	private static bool EvalCarry(EntityPlayer player, List<ResearchRegistry.Node> learned)
	{
		//IL_0209: Unknown result type (might be due to invalid IL or missing references)
		//IL_021c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0217: Unknown result type (might be due to invalid IL or missing references)
		if (EditorActive)
		{
			return false;
		}
		List<ResearchTrigger> list = byType[12];
		if (list == null || list.Count == 0)
		{
			return false;
		}
		bool changed = false;
		for (int i = 0; i < list.Count; i++)
		{
			ResearchTrigger researchTrigger = list[i];
			ResearchRegistry.Node node = researchTrigger.Node;
			if (node == null || IsLearned((EntityAlive)(object)player, node) || !ParentsLearned((EntityAlive)(object)player, node) || CountBlocked((EntityAlive)(object)player, node))
			{
				continue;
			}
			ItemValue first = null;
			int entryCount = researchTrigger.EntryCount;
			int num;
			if (entryCount > 0)
			{
				num = researchTrigger.Count;
				bool flag = true;
				for (int j = 0; j < entryCount; j++)
				{
					ItemValue first2;
					int num2 = CountCarried(player, researchTrigger, j, out first2);
					if (num2 < 0)
					{
						flag = false;
						break;
					}
					if (num2 > researchTrigger.Count)
					{
						num2 = researchTrigger.Count;
					}
					if (first == null)
					{
						first = first2;
					}
					if (num2 != EntryProgress((EntityAlive)(object)player, researchTrigger, j))
					{
						((EntityAlive)player).Buffs.SetCustomVar(researchTrigger.EntryKey(j), (float)num2, true, (CVarOperation)0, false);
						changed = true;
					}
					if (num2 < num)
					{
						num = num2;
					}
				}
				if (!flag)
				{
					continue;
				}
				SetMain(player, researchTrigger, num, ref changed);
			}
			else
			{
				num = CountCarried(player, researchTrigger, -1, out first);
				if (num < 0)
				{
					continue;
				}
				if (num > researchTrigger.Count)
				{
					num = researchTrigger.Count;
				}
				if (num != GetProgress((EntityAlive)(object)player, researchTrigger))
				{
					((EntityAlive)player).Buffs.SetCustomVar(researchTrigger.CvarKey, (float)num, true, (CVarOperation)0, false);
					changed = true;
				}
			}
			if (num >= researchTrigger.Count)
			{
				ev.Tags = ((first != null && first.ItemClass != null) ? first.ItemClass.ItemTags : FastTags<Global>.none);
				FillParams(player, ResearchTriggerType.Carry, "", -1);
				if (first != null && !first.IsEmpty())
				{
					mp.ItemValue = first;
				}
				if (RequirementsPass(researchTrigger))
				{
					Learn(player, node);
					learned.Add(node);
				}
			}
		}
		return changed;
	}

	private static int CountCarried(EntityPlayer player, ResearchTrigger t, int entry, out ItemValue first)
	{
		first = null;
		int num = 0;
		if (player is EntityPlayerLocal)
		{
			ItemStack[] array = ((((EntityAlive)player).inventory == null) ? null : ((EntityAlive)player).inventory.ItemGrid?.items);
			if (array != null)
			{
				for (int i = 0; i < array.Length; i++)
				{
					if (num >= t.Count)
					{
						break;
					}
					if (array[i] != null)
					{
						num += CountStack(array[i], t, entry, ref first);
					}
				}
			}
			ItemStack[] array2 = ((((Entity)player).bag == null) ? null : ((Entity)player).bag.ItemGrid?.items);
			if (array2 != null)
			{
				for (int j = 0; j < array2.Length; j++)
				{
					if (num >= t.Count)
					{
						break;
					}
					num += CountStack(array2[j], t, entry, ref first);
				}
			}
			return num;
		}
		ClientInfoCollection clients = SingletonMonoBehaviour<ConnectionManager>.Instance.Clients;
		PlayerDataFile val = ((clients != null) ? clients.ForEntityId(((Entity)player).entityId) : null)?.latestPlayerData;
		if (val == null)
		{
			return -1;
		}
		ItemStack[] array3 = ItemGridCompat.DecodeToolbelt(val.inventoryData);
		if (array3 != null)
		{
			for (int k = 0; k < array3.Length; k++)
			{
				if (num >= t.Count)
				{
					break;
				}
				num += CountStack(array3[k], t, entry, ref first);
			}
		}
		ItemStack[] array4 = ItemGridCompat.DecodeBag(val.bagData);
		if (array4 != null)
		{
			for (int l = 0; l < array4.Length; l++)
			{
				if (num >= t.Count)
				{
					break;
				}
				num += CountStack(array4[l], t, entry, ref first);
			}
		}
		return num;
	}

	private static int CountStack(ItemStack s, ResearchTrigger t, int entry, ref ItemValue first)
	{
		if (s == null || s.count < 1 || s.itemValue == null || s.itemValue.type == 0)
		{
			return 0;
		}
		if (!t.MatchesItem(s.itemValue.ItemClass))
		{
			return 0;
		}
		if (entry >= 0 && !t.EntryMatchesItem(entry, s.itemValue.ItemClass))
		{
			return 0;
		}
		if (first == null)
		{
			first = s.itemValue;
		}
		return s.count;
	}

	public static void MarkCarryDirty(int entityId)
	{
		if (IsServer && !EditorActive && HasTriggers(ResearchTriggerType.Carry))
		{
			if (!carryDirty.Contains(entityId))
			{
				carryDirty.Add(entityId);
			}
			if (!carryScheduled && !((Object)(object)GameManager.Instance == (Object)null))
			{
				carryScheduled = true;
				((MonoBehaviour)GameManager.Instance).StartCoroutine(CarryFlush());
			}
		}
	}

	public static void MarkCarryAfterItemEvent(ResearchTriggerType type, int entityId)
	{
		if (type == ResearchTriggerType.Pickup || type == ResearchTriggerType.Harvest || type == ResearchTriggerType.Craft || type == ResearchTriggerType.Scrap)
		{
			MarkCarryDirty(entityId);
		}
	}

	private static IEnumerator CarryFlush()
	{
		yield return carryWait;
		carryScheduled = false;
		carryWork.Clear();
		carryWork.AddRange(carryDirty);
		carryDirty.Clear();
		World world = (((Object)(object)GameManager.Instance != (Object)null) ? GameManager.Instance.World : null);
		if (world == null)
		{
			carryWork.Clear();
			yield break;
		}
		for (int i = 0; i < carryWork.Count; i++)
		{
			try
			{
				Entity entity = ((WorldBase)world).GetEntity(carryWork[i]);
				EntityPlayer p = (EntityPlayer)(object)((entity is EntityPlayer) ? entity : null);
				if (p != null)
				{
					ServerCarryCheck(p);
				}
			}
			catch (Exception ex)
			{
				Log.Warning("[Research] carry check failed: " + ex.Message);
			}
		}
		carryWork.Clear();
	}

	public static void ServerCarryCheck(EntityPlayer player)
	{
		if ((Object)(object)player == (Object)null || ((EntityAlive)player).Buffs == null || !IsServer || EditorActive)
		{
			return;
		}
		EnsureIndex();
		bool flag = CheckEpoch(player);
		if (sweptVersion != ResearchRegistry.Version)
		{
			SweepAllInternal(player, flag);
			return;
		}
		learnedScratch.Clear();
		ResearchRewards.BeginBatch();
		bool flag2 = Settle(player, learnedScratch);
		if (learnedScratch.Count > 0 || flag2 || flag)
		{
			Notify(player, learnedScratch);
		}
		ClearParams();
	}

	public static void SetEditorActive(bool on)
	{
		if (on)
		{
			World val = (((Object)(object)GameManager.Instance != (Object)null) ? GameManager.Instance.World : null);
			editorOn = val != null;
			editorWorld = val;
			return;
		}
		bool editorActive = EditorActive;
		editorOn = false;
		editorWorld = null;
		if (editorActive)
		{
			FlushEdits();
		}
	}

	public static void FlushEdits()
	{
		if (!IsServer)
		{
			return;
		}
		bool flag = editorOn;
		editorOn = false;
		try
		{
			EnsureIndex();
			SweepAllInternal(null, forceExtra: false);
		}
		finally
		{
			editorOn = flag;
		}
	}

	public static void Sweep(EntityPlayer player, bool forceNotify)
	{
		if (!((Object)(object)player == (Object)null) && ((EntityAlive)player).Buffs != null && IsServer)
		{
			EnsureIndex();
			CheckEpoch(player);
			learnedScratch.Clear();
			ResearchRewards.BeginBatch();
			bool flag = Settle(player, learnedScratch);
			if (learnedScratch.Count > 0 || forceNotify || flag)
			{
				Notify(player, learnedScratch);
			}
			if (!EditorActive)
			{
				HubRewardCheck(player, null);
			}
			ClearParams();
		}
	}

	private static void SweepAllInternal(EntityPlayer extra, bool forceExtra)
	{
		sweptVersion = ResearchRegistry.Version;
		World val = (((Object)(object)GameManager.Instance != (Object)null) ? GameManager.Instance.World : null);
		if (val != null)
		{
			List<EntityPlayer> list = val.Players.list;
			for (int i = 0; i < list.Count; i++)
			{
				Sweep(list[i], forceExtra && (Object)(object)list[i] == (Object)(object)extra);
			}
		}
	}

	public static void OnDefinitionsEdited()
	{
		if (IsServer && sweptVersion != ResearchRegistry.Version && !EditorActive)
		{
			EnsureIndex();
			SweepAllInternal(null, forceExtra: false);
		}
	}

	public static void OnPlayerSpawned(EntityPlayer player)
	{
		if (!((Object)(object)player == (Object)null) && IsServer)
		{
			EnsureIndex();
			bool forceNotify = CheckEpoch(player);
			Sweep(player, forceNotify);
			ResearchPassives.ServerRefresh(player);
		}
	}

	private static string EpochPath()
	{
		try
		{
			string saveGameDir = GameIO.GetSaveGameDir();
			return string.IsNullOrEmpty(saveGameDir) ? null : Path.Combine(saveGameDir, "7dta_research.txt");
		}
		catch (Exception)
		{
			return null;
		}
	}

	private static int ReadEpoch()
	{
		try
		{
			string text = EpochPath();
			if (text != null && File.Exists(text) && int.TryParse(File.ReadAllText(text).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var result))
			{
				return result;
			}
		}
		catch (Exception ex)
		{
			Log.Warning("[Research] could not read 7dta_research.txt: " + ex.Message);
		}
		return 0;
	}

	private static void WriteEpoch(int v)
	{
		try
		{
			string text = EpochPath();
			if (text != null)
			{
				string text2 = text + ".tmp";
				File.WriteAllText(text2, v.ToString(CultureInfo.InvariantCulture));
				if (File.Exists(text))
				{
					File.Delete(text);
				}
				File.Move(text2, text);
			}
		}
		catch (Exception ex)
		{
			Log.Warning("[Research] could not write 7dta_research.txt: " + ex.Message);
		}
	}

	private static bool CheckEpoch(EntityPlayer player)
	{
		int num = Epoch;
		if ((int)(((EntityAlive)player).Buffs.GetCustomVar("rsch.epoch") + 0.001f) == num)
		{
			return false;
		}
		Wipe(player);
		((EntityAlive)player).Buffs.SetCustomVar("rsch.epoch", (float)num, true, (CVarOperation)0, false);
		return true;
	}

	private static int Wipe(EntityPlayer player)
	{
		keyScratch.Clear();
		foreach (KeyValuePair<string, float> item in (Dictionary<string, float>)(object)((EntityAlive)player).Buffs.CVars)
		{
			if (item.Value != 0f && item.Key.StartsWith("rsch.", StringComparison.OrdinalIgnoreCase) && !string.Equals(item.Key, "rsch.epoch", StringComparison.OrdinalIgnoreCase))
			{
				keyScratch.Add(item.Key);
			}
		}
		for (int i = 0; i < keyScratch.Count; i++)
		{
			((EntityAlive)player).Buffs.SetCustomVar(keyScratch[i], 0f, true, (CVarOperation)0, false);
		}
		int count = keyScratch.Count;
		keyScratch.Clear();
		return count;
	}

	public static string ResetPlayer(EntityPlayer player)
	{
		if ((Object)(object)player == (Object)null || !IsServer)
		{
			return Localization.Get("researchResetNoPlayer", false, (string)null);
		}
		EnsureIndex();
		CheckEpoch(player);
		int num = Wipe(player);
		Sweep(player, forceNotify: true);
		return string.Format(Localization.Get("researchResetDone", false, (string)null), num);
	}

	public static string ResetNode(EntityPlayer player, string nodeId)
	{
		if ((Object)(object)player == (Object)null || !IsServer)
		{
			return Localization.Get("researchResetNoPlayer", false, (string)null);
		}
		ResearchRegistry.Node node = ResearchRegistry.GetNode(nodeId) ?? ResearchSamples.GetVirtual(nodeId);
		if (node == null)
		{
			return string.Format(Localization.Get("researchResetUnknownNode", false, (string)null), nodeId);
		}
		EnsureIndex();
		CheckEpoch(player);
		((EntityAlive)player).Buffs.SetCustomVar(node.LearnedCvar, 0f, true, (CVarOperation)0, false);
		for (int i = 0; i < node.Triggers.Count; i++)
		{
			ZeroTrigger(player, node.Triggers[i]);
		}
		if (node.Passive != null)
		{
			ResearchPassives.ServerResetNode(player, node);
		}
		if (node.Passive == null)
		{
			ResearchSamples.ResetItem(player, (node.UKind != 0) ? node.UItem : node.Icon);
		}
		Sweep(player, forceNotify: true);
		return string.Format(Localization.Get("researchResetNodeDone", false, (string)null), node.Id);
	}

	public static string LearnNode(EntityPlayer player, string nodeId)
	{
		if ((Object)(object)player == (Object)null || !IsServer)
		{
			return Localization.Get("researchResetNoPlayer", false, (string)null);
		}
		ResearchRegistry.Node node = ResearchRegistry.GetNode(nodeId);
		if (node == null)
		{
			return string.Format(Localization.Get("researchResetUnknownNode", false, (string)null), nodeId);
		}
		EnsureIndex();
		CheckEpoch(player);
		learnClosure.Clear();
		learnClosure.Add(node);
		for (int i = 0; i < learnClosure.Count; i++)
		{
			if (learnClosure.Count >= 4096)
			{
				break;
			}
			ResearchRegistry.Node node2 = learnClosure[i];
			for (int j = 0; j < node2.Prereqs.Count; j++)
			{
				ResearchRegistry.Node target = node2.Prereqs[j].Target;
				if (target != null && !ResearchRegistry.IsAlwaysUnlocked(target) && !IsLearned((EntityAlive)(object)player, target) && !learnClosure.Contains(target))
				{
					learnClosure.Add(target);
				}
			}
		}
		learnedScratch.Clear();
		ResearchRewards.BeginBatch();
		for (int k = 0; k <= learnClosure.Count; k++)
		{
			bool flag = false;
			bool flag2 = false;
			for (int l = 0; l < learnClosure.Count; l++)
			{
				ResearchRegistry.Node node3 = learnClosure[l];
				if (!IsLearned((EntityAlive)(object)player, node3))
				{
					if (!ParentsLearned((EntityAlive)(object)player, node3))
					{
						flag2 = true;
						continue;
					}
					Learn(player, node3);
					learnedScratch.Add(node3);
					flag = true;
				}
			}
			if (!flag2)
			{
				break;
			}
			if (flag)
			{
				continue;
			}
			for (int m = 0; m < learnClosure.Count; m++)
			{
				if (!IsLearned((EntityAlive)(object)player, learnClosure[m]))
				{
					Learn(player, learnClosure[m]);
					learnedScratch.Add(learnClosure[m]);
				}
			}
			break;
		}
		int count = learnedScratch.Count;
		Settle(player, learnedScratch);
		Notify(player, learnedScratch);
		ClearParams();
		learnClosure.Clear();
		return string.Format(Localization.Get("researchLearnDone", false, (string)null), node.Id, count);
	}

	public static string ServerQuest(EntityPlayer player, byte action, string nodeId)
	{
		if ((Object)(object)player == (Object)null || ((EntityAlive)player).Buffs == null || !IsServer)
		{
			return "researchQuestErrNotQuest\n";
		}
		ResearchRegistry.Node node = ResearchRegistry.GetNode(nodeId);
		string text = ((node != null) ? QuestLabel(node) : (nodeId ?? ""));
		if (EditorActive)
		{
			return "researchQuestErrEditor\n" + text;
		}
		EnsureIndex();
		CheckEpoch(player);
		if (action == 1)
		{
			if (node == null || !node.QuestStart || node.Hidden || node.UKind != 0)
			{
				return "researchQuestErrNotQuest\n" + text;
			}
			if (!IsLearned((EntityAlive)(object)player, node))
			{
				return "researchQuestErrNotStarted\n" + text;
			}
			if (QuestDone((EntityAlive)(object)player, node))
			{
				return "researchQuestErrDone\n" + text;
			}
			((EntityAlive)player).Buffs.SetCustomVar(node.LearnedCvar, 0f, true, (CVarOperation)0, false);
			for (int i = 0; i < node.Triggers.Count; i++)
			{
				ZeroTrigger(player, node.Triggers[i]);
			}
			List<ResearchRegistry.Node> list = ResearchRegistry.QuestSteps(node);
			for (int j = 0; j < list.Count; j++)
			{
				ResearchRegistry.Node node2 = list[j];
				if (!ResearchRegistry.IsAlwaysUnlocked(node2))
				{
					((EntityAlive)player).Buffs.SetCustomVar(node2.LearnedCvar, 0f, true, (CVarOperation)0, false);
					for (int k = 0; k < node2.Triggers.Count; k++)
					{
						ZeroTrigger(player, node2.Triggers[k]);
					}
				}
			}
			Sweep(player, forceNotify: true);
			return "researchQuestAbandoned\n" + text;
		}
		string text2 = QuestStartRefusal(player, node);
		if (text2.Length > 0)
		{
			return (text2 == "researchQuestErrLimit") ? (text2 + "\n" + 3.ToString(CultureInfo.InvariantCulture)) : (text2 + "\n" + text);
		}
		learnedScratch.Clear();
		ResearchRewards.BeginBatch();
		Learn(player, node);
		learnedScratch.Add(node);
		Settle(player, learnedScratch);
		Notify(player, learnedScratch);
		ClearParams();
		return "";
	}

	private static string QuestLabel(ResearchRegistry.Node n)
	{
		if (!string.IsNullOrEmpty(n.Name))
		{
			return n.Name;
		}
		if (!string.IsNullOrEmpty(n.NameKey))
		{
			return Localization.Get(n.NameKey, false, (string)null);
		}
		return n.Id;
	}

	public static string LearnAll(EntityPlayer player)
	{
		if ((Object)(object)player == (Object)null || !IsServer)
		{
			return Localization.Get("researchResetNoPlayer", false, (string)null);
		}
		EnsureIndex();
		CheckEpoch(player);
		learnedScratch.Clear();
		ResearchRewards.BeginBatch();
		List<ResearchRegistry.Node> nodes = ResearchRegistry.Nodes;
		for (int i = 0; i < nodes.Count; i++)
		{
			ResearchRegistry.Node node = nodes[i];
			if (node != null && !ResearchRegistry.IsAlwaysUnlocked(node) && !IsLearned((EntityAlive)(object)player, node))
			{
				Learn(player, node);
				learnedScratch.Add(node);
			}
		}
		int count = learnedScratch.Count;
		Settle(player, learnedScratch);
		Notify(player, learnedScratch);
		ClearParams();
		return string.Format(Localization.Get("researchLearnAllDone", false, (string)null), count);
	}

	public static string ResetSamples(EntityPlayer player)
	{
		if ((Object)(object)player == (Object)null || !IsServer)
		{
			return Localization.Get("researchResetNoPlayer", false, (string)null);
		}
		EnsureIndex();
		CheckEpoch(player);
		int num = ResearchSamples.ResetAllItems(player);
		Sweep(player, forceNotify: true);
		return string.Format(Localization.Get("researchResetSamplesDone", false, (string)null), num);
	}

	public static string ResetAll()
	{
		if (!IsServer)
		{
			return Localization.Get("researchResetNoPlayer", false, (string)null);
		}
		WriteEpoch(epoch = Epoch + 1);
		EnsureIndex();
		int num = 0;
		World val = (((Object)(object)GameManager.Instance != (Object)null) ? GameManager.Instance.World : null);
		if (val != null)
		{
			List<EntityPlayer> list = val.Players.list;
			for (int i = 0; i < list.Count; i++)
			{
				if (!((Object)(object)list[i] == (Object)null) && ((EntityAlive)list[i]).Buffs != null)
				{
					CheckEpoch(list[i]);
					Sweep(list[i], forceNotify: true);
					num++;
				}
			}
		}
		return string.Format(Localization.Get("researchResetAllDone", false, (string)null), num);
	}

	public static List<ResearchTrigger> TriggersOf(ResearchTriggerType type)
	{
		EnsureIndex();
		return ((int)type > 0 && (int)type < 55) ? byType[(uint)type] : null;
	}

	public static void ServerTimedTick(EntityPlayer player, ResearchTriggerType type, int seconds, bool resetWhenOut, Func<ResearchTrigger, bool> inRange, Func<ResearchTrigger, string> primaryOf, bool notify)
	{
		//IL_0185: Unknown result type (might be due to invalid IL or missing references)
		//IL_018a: Unknown result type (might be due to invalid IL or missing references)
		if ((Object)(object)player == (Object)null || ((EntityAlive)player).Buffs == null || !IsServer || EditorActive)
		{
			return;
		}
		EnsureIndex();
		List<ResearchTrigger> list = byType[(uint)type];
		if (list == null || list.Count == 0 || sweptVersion != ResearchRegistry.Version)
		{
			return;
		}
		learnedScratch.Clear();
		ResearchRewards.BeginBatch();
		bool flag = false;
		for (int i = 0; i < list.Count; i++)
		{
			ResearchTrigger researchTrigger = list[i];
			ResearchRegistry.Node node = researchTrigger.Node;
			if (node == null || IsLearned((EntityAlive)(object)player, node) || !ParentsLearned((EntityAlive)(object)player, node) || CountBlocked((EntityAlive)(object)player, node) || learnedScratch.Contains(node))
			{
				continue;
			}
			int progress = GetProgress((EntityAlive)(object)player, researchTrigger);
			bool flag2 = inRange(researchTrigger);
			if (flag2 && researchTrigger.Requirements.Count > 0)
			{
				ev.Type = type;
				ev.Primary = primaryOf(researchTrigger) ?? "";
				ev.Secondary = "";
				ev.Tool = "";
				ev.Extra = "";
				ev.Recipe = null;
				ev.Amount = 1;
				ev.Tags = ResolveTags(type, ev.Primary, null);
				FillParams(player, type, ev.Primary, -1);
				flag2 = RequirementsPass(researchTrigger);
			}
			int num = (flag2 ? (progress + seconds) : ((!resetWhenOut) ? progress : 0));
			if (num > researchTrigger.Count)
			{
				num = researchTrigger.Count;
			}
			if (num != progress)
			{
				((EntityAlive)player).Buffs.SetCustomVar(researchTrigger.CvarKey, (float)num, true, (CVarOperation)0, false);
				if (notify || num == 0)
				{
					flag = true;
				}
			}
			if (flag2 && num >= researchTrigger.Count)
			{
				Learn(player, node);
				learnedScratch.Add(node);
			}
		}
		if (learnedScratch.Count > 0 && Settle(player, learnedScratch))
		{
			flag = true;
		}
		if (learnedScratch.Count > 0 || flag)
		{
			Notify(player, learnedScratch);
		}
		ClearParams();
	}

	public static void ServerLevelTick(EntityPlayer player)
	{
		//IL_034a: Unknown result type (might be due to invalid IL or missing references)
		//IL_034f: Unknown result type (might be due to invalid IL or missing references)
		if ((Object)(object)player == (Object)null || ((EntityAlive)player).Buffs == null || ((EntityAlive)player).Progression == null || !IsServer)
		{
			return;
		}
		int level = ((EntityAlive)player).Progression.Level;
		if (level < 1)
		{
			return;
		}
		List<ResearchLevelRewards.Milestone> all = ResearchLevelRewards.All;
		if (all.Count > 0)
		{
			int num = Mathf.FloorToInt(((EntityAlive)player).Buffs.GetCustomVar("rschl.level") + 0.001f);
			if (level > num)
			{
				((EntityAlive)player).Buffs.SetCustomVar("rschl.level", (float)level, true, (CVarOperation)0, false);
				levelScratch.Clear();
				ResearchRewards.BeginBatch();
				for (int i = 0; i < all.Count; i++)
				{
					ResearchLevelRewards.Milestone milestone = all[i];
					if (milestone.Level > num)
					{
						if (milestone.Level > level)
						{
							break;
						}
						ResearchRewards.ServerGrant(player, milestone.Node);
						levelScratch.Add(milestone.Node);
					}
				}
				if (levelScratch.Count > 0)
				{
					Log.Out("[Research] " + ((EntityAlive)player).EntityName + " reached level " + level + ": " + levelScratch.Count + " level reward(s) queued");
					Notify(player, levelScratch);
				}
				levelScratch.Clear();
			}
		}
		if (EditorActive)
		{
			return;
		}
		EnsureIndex();
		List<ResearchTrigger> list = byType[42];
		if (list == null || list.Count == 0 || sweptVersion != ResearchRegistry.Version)
		{
			return;
		}
		learnedScratch.Clear();
		ResearchRewards.BeginBatch();
		bool flag = false;
		for (int j = 0; j < list.Count; j++)
		{
			ResearchTrigger researchTrigger = list[j];
			ResearchRegistry.Node node = researchTrigger.Node;
			if (node == null || IsLearned((EntityAlive)(object)player, node) || !ParentsLearned((EntityAlive)(object)player, node) || CountBlocked((EntityAlive)(object)player, node) || learnedScratch.Contains(node))
			{
				continue;
			}
			int progress = GetProgress((EntityAlive)(object)player, researchTrigger);
			int num2 = ((level < researchTrigger.Count) ? level : researchTrigger.Count);
			if (num2 != progress)
			{
				((EntityAlive)player).Buffs.SetCustomVar(researchTrigger.CvarKey, (float)num2, true, (CVarOperation)0, false);
				flag = true;
			}
			if (num2 < researchTrigger.Count)
			{
				continue;
			}
			if (researchTrigger.Requirements.Count > 0)
			{
				ev.Type = ResearchTriggerType.ReachLevel;
				ev.Primary = "";
				ev.Secondary = "";
				ev.Tool = "";
				ev.Extra = "";
				ev.Recipe = null;
				ev.Amount = 1;
				ev.Tags = FastTags<Global>.none;
				FillParams(player, ResearchTriggerType.ReachLevel, "", -1);
				if (!RequirementsPass(researchTrigger))
				{
					continue;
				}
			}
			Learn(player, node);
			learnedScratch.Add(node);
		}
		if (learnedScratch.Count > 0 && Settle(player, learnedScratch))
		{
			flag = true;
		}
		if (learnedScratch.Count > 0 || flag)
		{
			Notify(player, learnedScratch);
		}
		ClearParams();
	}

	private static void Notify(EntityPlayer player, List<ResearchRegistry.Node> learned)
	{
		SendNotify(player, learned);
		if (!EditorActive && learned.Count > 0)
		{
			HubRewardCheck(player, learned);
		}
	}

	private static void HubRewardCheck(EntityPlayer player, List<ResearchRegistry.Node> learnedOrNull)
	{
		hubRewardScratch.Clear();
		bool flag = ResearchCustomHubRewards.ServerCheck(player, learnedOrNull, hubRewardScratch);
		if (ResearchCategoryRewards.ServerCheck(player, learnedOrNull, hubRewardScratch))
		{
			flag = true;
		}
		if (flag)
		{
			SendNotify(player, hubRewardScratch);
		}
		hubRewardScratch.Clear();
	}

	private static void SendNotify(EntityPlayer player, List<ResearchRegistry.Node> learned)
	{
		int count = learned.Count;
		int num = 0;
		for (int i = 0; i < count; i++)
		{
			if (num >= 8)
			{
				break;
			}
			if (learned[i] != null && learned[i].UKind != 0)
			{
				notifyIds[num++] = learned[i].Id;
			}
		}
		for (int j = 0; j < count; j++)
		{
			if (num >= 8)
			{
				break;
			}
			if (learned[j] != null && learned[j].UKind == 0)
			{
				notifyIds[num++] = learned[j].Id;
			}
		}
		ResearchRewardEntry[] entries = ResearchRewards.Entries;
		int entryCount = ResearchRewards.EntryCount;
		int entryTotal = ResearchRewards.EntryTotal;
		if (player is EntityPlayerLocal)
		{
			ResearchClient.OnNotify(notifyIds, num, count, entries, entryCount, entryTotal);
		}
		else
		{
			ClientInfoCollection clients = SingletonMonoBehaviour<ConnectionManager>.Instance.Clients;
			ClientInfo val = ((clients != null) ? clients.ForEntityId(((Entity)player).entityId) : null);
			if (val != null)
			{
				val.SendPackage((NetPackage)(object)NetPackageManager.GetPackage<NetPackageResearch>().SetupNotify(notifyIds, num, count, entries, entryCount, entryTotal));
			}
		}
		for (int k = 0; k < num; k++)
		{
			notifyIds[k] = null;
		}
		ResearchRewards.BeginBatch();
	}

	public static void ServerHandleClaim(EntityPlayer player, string[] items, int[] caps, int pairCount, string onlyKey, bool auto)
	{
		if ((Object)(object)player == (Object)null || ((EntityAlive)player).Buffs == null || !IsServer)
		{
			return;
		}
		int leftTotal;
		int num = ResearchRewards.ServerClaim(player, items, caps, pairCount, onlyKey, giveKeys, giveCounts, giveLeft, out leftTotal);
		if (player is EntityPlayerLocal)
		{
			ResearchClient.OnGive(giveKeys, giveCounts, giveLeft, num, leftTotal, auto);
		}
		else
		{
			ClientInfoCollection clients = SingletonMonoBehaviour<ConnectionManager>.Instance.Clients;
			ClientInfo val = ((clients != null) ? clients.ForEntityId(((Entity)player).entityId) : null);
			if (val != null)
			{
				val.SendPackage((NetPackage)(object)NetPackageManager.GetPackage<NetPackageResearch>().SetupGive(giveKeys, giveCounts, giveLeft, num, leftTotal, auto));
			}
		}
		for (int i = 0; i < num; i++)
		{
			giveKeys[i] = null;
		}
	}
}
