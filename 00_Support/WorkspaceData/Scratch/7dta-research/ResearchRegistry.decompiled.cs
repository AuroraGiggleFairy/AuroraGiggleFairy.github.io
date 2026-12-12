using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security;
using System.Text;
using UnityEngine;

public static class ResearchRegistry
{
	public sealed class Age
	{
		public string Id;

		public string NameKey;

		public string SubKey;

		public string State;

		public int Index;

		public string Name;

		public int Order;

		public string ViewState = "";

		public bool HasColor;

		public Color32 Color = new Color32((byte)160, (byte)160, (byte)160, byte.MaxValue);
	}

	public sealed class Category
	{
		public string Id;

		public string NameKey;

		public string Name;

		public string Icon;

		public int Order;

		public int HubCol;

		public int HubRow;

		public string Desc;

		public bool NoHub;

		public bool Quest;

		public int GridCols = 100;

		public int GridRows = 100;

		private Node rewardNode;

		public string MsLadder = "";

		public Node RewardNode
		{
			get
			{
				Node node = rewardNode;
				if (node == null)
				{
					Node obj = new Node
					{
						Id = "cathub." + Id,
						Category = Id,
						Icon = "",
						Name = "",
						Hidden = true
					};
					Node node2 = obj;
					rewardNode = obj;
					node = node2;
				}
				return node;
			}
		}

		public bool HasRewards => rewardNode != null && rewardNode.Rewards.Count > 0;
	}

	public sealed class Prereq
	{
		public string NodeId;

		public bool Linked;

		public bool LinkedExplicit;

		public bool LinkedWant = true;

		public bool CrossCategory;

		public Node Target;
	}

	public sealed class Node
	{
		public string Id;

		public string Category;

		public string AgeId;

		public string Icon;

		public string NameKey;

		public string DescKey;

		public int Col;

		public int Row;

		public bool Hidden;

		public bool UnlockWithParent;

		public bool NoSamples;

		public bool SamplesOn;

		public byte Reveal;

		public bool QuestStart;

		public sbyte AutoRewards = -1;

		public int Size = 64;

		public string Desc;

		public string Name;

		public Age Age;

		public readonly List<Prereq> Prereqs = new List<Prereq>();

		public readonly List<ResearchTrigger> Triggers = new List<ResearchTrigger>();

		public int TriggerUidHigh;

		public readonly List<ResearchReward> Rewards = new List<ResearchReward>();

		public readonly List<string> Recipes = new List<string>();

		private string learnedCvar;

		private string hubDoneCvar;

		public string UItem;

		public byte UKind;

		public int ULevel;

		public string Note = "";

		public int NoteProgress;

		public string RowText = "";

		public int Tier;

		public ResearchPassive Passive;

		public string LearnedCvar => learnedCvar ?? (learnedCvar = "rsch." + Id);

		public string HubDoneCvar => hubDoneCvar ?? (hubDoneCvar = "rsch.hubdone." + Id);
	}

	public const string HubId = "hub";

	public const string MsLadderDefault = "10,20,30,40,50,60,70,80,90,100";

	public static readonly string[] MilestoneTitles = new string[10] { "Novice", "Apprentice", "Adept", "Skilled", "Expert", "Veteran", "Elite", "Champion", "Paragon", "Master" };

	public static readonly Color32[] MilestoneColors = (Color32[])(object)new Color32[10]
	{
		new Color32((byte)150, (byte)150, (byte)150, byte.MaxValue),
		new Color32((byte)200, (byte)200, (byte)200, byte.MaxValue),
		new Color32((byte)120, (byte)190, (byte)90, byte.MaxValue),
		new Color32((byte)90, (byte)170, (byte)220, byte.MaxValue),
		new Color32((byte)70, (byte)120, (byte)230, byte.MaxValue),
		new Color32((byte)150, (byte)90, (byte)220, byte.MaxValue),
		new Color32((byte)210, (byte)80, (byte)200, byte.MaxValue),
		new Color32((byte)230, (byte)90, (byte)70, byte.MaxValue),
		new Color32((byte)240, (byte)140, (byte)40, byte.MaxValue),
		new Color32((byte)230, (byte)190, (byte)60, byte.MaxValue)
	};

	public static readonly string[] MilestoneRewardAmounts = new string[10] { "", "", "", "", "2500", "", "", "", "", "10000" };

	public const string CatHubPrefix = "cathub.";

	public const string HubDonePrefix = "rsch.hubdone.";

	public const int GridSizeDefault = 100;

	public const int GridSizeMin = 16;

	public const int GridSizeMax = 300;

	public const int GridSizeStep = 10;

	public const int CellLimit = 400;

	public const int NodeSizeDefault = 64;

	public const int NodeSizeMin = 32;

	public const int NodeSizeMax = 128;

	public const int NodeSizeStep = 8;

	public const string UiIconPrefix = "ui_game_symbol_";

	public const byte RevealDefault = 0;

	public const byte RevealAlways = 1;

	public const byte RevealParent = 2;

	public const byte RevealReady = 3;

	public const int QuestActiveMax = 3;

	public const string QuestPaidPrefix = "rsch.qpaid.";

	private static readonly Dictionary<Node, List<Node>> questSteps = new Dictionary<Node, List<Node>>();

	private static readonly Dictionary<Node, Node> questOwner = new Dictionary<Node, Node>();

	private static int questOwnerVersion = int.MinValue;

	public static int CellWidth = 168;

	public static int CellHeight = 104;

	public static readonly List<Age> Ages = new List<Age>();

	public static readonly List<Category> Categories = new List<Category>();

	public static readonly List<Node> Nodes = new List<Node>();

	private static readonly Dictionary<string, Node> byId = new Dictionary<string, Node>(StringComparer.OrdinalIgnoreCase);

	public static int Version;

	public static bool RecipeGate = true;

	public static bool VanillaProgression = false;

	public const int TierMax = 6;

	public const int MaxRecipesPerNode = 256;

	private static readonly Dictionary<string, List<Node>> hubMembers = new Dictionary<string, List<Node>>(StringComparer.OrdinalIgnoreCase);

	private static readonly List<List<Node>> hubMemberPool = new List<List<Node>>();

	private static readonly List<Node> hubWalk = new List<Node>();

	private static readonly HashSet<Node> hubSeen = new HashSet<Node>();

	private static readonly List<Node> noNodes = new List<Node>(0);

	private static int hubMembersVersion = int.MinValue;

	private static readonly Dictionary<Node, List<Node>> customHubMembers = new Dictionary<Node, List<Node>>();

	public static int MilestoneRung(int rank)
	{
		int num = ((rank < 1) ? 1 : ((rank > 100) ? 100 : rank));
		return Math.Max(0, Math.Min(MilestoneTitles.Length - 1, (num - 1) / 10));
	}

	public static int[] ParseLadder(string text)
	{
		string text2 = (text ?? "").Trim();
		if (text2.Length == 0)
		{
			text2 = "10,20,30,40,50,60,70,80,90,100";
		}
		List<int> list = new List<int>();
		string[] array = text2.Split(',', StringSplitOptions.None);
		for (int i = 0; i < array.Length; i++)
		{
			if (int.TryParse(array[i].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var result) && result >= 1 && result <= 100 && !list.Contains(result))
			{
				list.Add(result);
			}
		}
		if (list.Count == 0)
		{
			return ParseLadder("10,20,30,40,50,60,70,80,90,100");
		}
		list.Sort();
		return list.ToArray();
	}

	public static string LadderText(int[] ranks)
	{
		if (ranks == null || ranks.Length == 0)
		{
			return "10,20,30,40,50,60,70,80,90,100";
		}
		StringBuilder stringBuilder = new StringBuilder();
		for (int i = 0; i < ranks.Length; i++)
		{
			if (i > 0)
			{
				stringBuilder.Append(',');
			}
			stringBuilder.Append(ranks[i].ToString(CultureInfo.InvariantCulture));
		}
		return stringBuilder.ToString();
	}

	public static void ApplyLadder(ResearchPassive p, int[] ladder)
	{
		//IL_0087: Unknown result type (might be due to invalid IL or missing references)
		//IL_008c: Unknown result type (might be due to invalid IL or missing references)
		if (p == null)
		{
			return;
		}
		int[] array = ((ladder != null && ladder.Length != 0) ? ladder : ParseLadder("10,20,30,40,50,60,70,80,90,100"));
		p.Milestones.Clear();
		for (int i = 0; i < array.Length; i++)
		{
			int num = array[i];
			if (num >= 1 && num <= p.MaxRank)
			{
				int num2 = MilestoneRung(num);
				ResearchPassiveMilestone researchPassiveMilestone = new ResearchPassiveMilestone
				{
					Rank = num,
					Title = MilestoneTitles[num2],
					HasColor = true,
					Color = MilestoneColors[num2],
					RewardNode = new Node
					{
						Id = "pasms." + p.NodeId + "." + num.ToString(CultureInfo.InvariantCulture),
						Category = "",
						Icon = "",
						Name = "",
						Hidden = true
					}
				};
				string text = MilestoneRewardAmounts[num2];
				if (!string.IsNullOrEmpty(text))
				{
					researchPassiveMilestone.RewardNode.Rewards.Add(new ResearchReward
					{
						Type = ResearchRewardType.Xp,
						Amount = int.Parse(text, CultureInfo.InvariantCulture)
					});
				}
				p.Milestones.Add(researchPassiveMilestone);
			}
		}
		p.Milestones.Sort((ResearchPassiveMilestone a, ResearchPassiveMilestone b) => a.Rank.CompareTo(b.Rank));
	}

	public static int[] CategoryLadder(Category c)
	{
		return ParseLadder(c?.MsLadder);
	}

	public static int ClampGridSize(int v)
	{
		return (v < 16) ? 16 : ((v > 300) ? 300 : v);
	}

	public static int ClampCell(int v)
	{
		return (v < -400) ? (-400) : ((v > 400) ? 400 : v);
	}

	public static bool HasHub(Category c)
	{
		return c != null && !c.NoHub;
	}

	public static int ClampNodeSize(int v)
	{
		return (v < 32) ? 32 : ((v > 128) ? 128 : v);
	}

	public static bool IsUiIcon(string icon)
	{
		return icon != null && icon.Length > "ui_game_symbol_".Length && icon.StartsWith("ui_game_symbol_", StringComparison.Ordinal);
	}

	public static bool IsAlwaysUnlocked(Node n)
	{
		return n != null && IsUiIcon(n.Icon) && !n.QuestStart && n.Passive == null;
	}

	public static string RevealName(byte r)
	{
		return r switch
		{
			3 => "ready", 
			2 => "parent", 
			1 => "always", 
			_ => "", 
		};
	}

	public static byte ParseReveal(string v)
	{
		if (string.IsNullOrEmpty(v))
		{
			return 0;
		}
		if (string.Equals(v, "always", StringComparison.OrdinalIgnoreCase))
		{
			return 1;
		}
		if (string.Equals(v, "parent", StringComparison.OrdinalIgnoreCase))
		{
			return 2;
		}
		if (string.Equals(v, "ready", StringComparison.OrdinalIgnoreCase))
		{
			return 3;
		}
		return 0;
	}

	public static bool IsQuestCategory(string catId)
	{
		return GetCategory(catId)?.Quest ?? false;
	}

	public static bool IsQuestNode(Node n)
	{
		return n != null && n.UKind == 0 && (IsQuestCategory(n.Category) || n.Passive != null);
	}

	public static byte EffectiveReveal(Node n)
	{
		if (n == null)
		{
			return 1;
		}
		if (n.Reveal != 0)
		{
			return n.Reveal;
		}
		return (byte)((n.UKind != 0 || !IsQuestCategory(n.Category)) ? 1 : 2);
	}

	public static bool EffectiveAutoRewards(Node n)
	{
		if (n == null)
		{
			return false;
		}
		if (n.AutoRewards >= 0)
		{
			return n.AutoRewards > 0;
		}
		return n.UKind == 0 && IsQuestCategory(n.Category);
	}

	public static List<Node> QuestSteps(Node start)
	{
		if (start == null || !start.QuestStart || start.UKind != 0 || start.Hidden)
		{
			return noNodes;
		}
		HubMembersVersionCheck();
		if (questSteps.TryGetValue(start, out var value))
		{
			return value;
		}
		value = PooledNodeList();
		WalkMembers(start.Category ?? "", start, value, quest: true);
		questSteps[start] = value;
		return value;
	}

	public static Node QuestOf(Node n)
	{
		if (n == null || n.UKind != 0)
		{
			return null;
		}
		if (n.QuestStart)
		{
			return n.Hidden ? null : n;
		}
		if (questOwnerVersion != Version)
		{
			questOwnerVersion = Version;
			questOwner.Clear();
			for (int i = 0; i < Nodes.Count; i++)
			{
				Node node = Nodes[i];
				if (node == null || !node.QuestStart || node.Hidden || node.UKind != 0)
				{
					continue;
				}
				List<Node> list = QuestSteps(node);
				for (int j = 0; j < list.Count; j++)
				{
					if (!questOwner.ContainsKey(list[j]))
					{
						questOwner[list[j]] = node;
					}
				}
			}
		}
		Node value;
		return questOwner.TryGetValue(n, out value) ? value : null;
	}

	public static string DisplayName(Category c)
	{
		return (c == null) ? "" : ((!string.IsNullOrEmpty(c.Name)) ? c.Name : ((!string.IsNullOrEmpty(c.NameKey)) ? Localization.Get(c.NameKey, false, (string)null) : c.Id));
	}

	public static string DisplayName(Age a)
	{
		return (a == null) ? "" : ((!string.IsNullOrEmpty(a.Name)) ? a.Name : ((!string.IsNullOrEmpty(a.NameKey)) ? Localization.Get(a.NameKey, false, (string)null) : a.Id));
	}

	public static void Clear()
	{
		Ages.Clear();
		Categories.Clear();
		Nodes.Clear();
		byId.Clear();
		ResearchSamples.Clear();
		ResearchRegions.Clear();
		ResearchLevelRewards.Clear();
		RecipeGate = true;
		VanillaProgression = false;
		CellWidth = 168;
		CellHeight = 104;
		Version++;
	}

	public static void AddAge(Age age)
	{
		for (int i = 0; i < Ages.Count; i++)
		{
			if (string.Equals(Ages[i].Id, age.Id, StringComparison.OrdinalIgnoreCase))
			{
				age.Index = i;
				Ages[i] = age;
				return;
			}
		}
		age.Index = Ages.Count;
		Ages.Add(age);
	}

	public static void SortAges()
	{
		for (int i = 1; i < Ages.Count; i++)
		{
			Age age = Ages[i];
			int num = i - 1;
			while (num >= 0 && Ages[num].Order > age.Order)
			{
				Ages[num + 1] = Ages[num];
				num--;
			}
			Ages[num + 1] = age;
		}
		ReindexAges();
	}

	private static void ReindexAges()
	{
		for (int i = 0; i < Ages.Count; i++)
		{
			Ages[i].Index = i;
			Ages[i].Order = i;
		}
	}

	public static string NewAgeId()
	{
		for (int i = Ages.Count + 1; i < 10000; i++)
		{
			string text = "age" + i.ToString(CultureInfo.InvariantCulture);
			if (GetAge(text) == null)
			{
				return text;
			}
		}
		return "age_" + Guid.NewGuid().ToString("N").Substring(0, 6);
	}

	public static Age CreateAge(string name)
	{
		Age age = new Age
		{
			Id = NewAgeId(),
			NameKey = "",
			SubKey = "",
			State = "",
			Name = name
		};
		age.Order = Ages.Count;
		AddAge(age);
		Version++;
		return age;
	}

	public static int CountInAge(Age a)
	{
		int num = 0;
		if (a == null)
		{
			return 0;
		}
		for (int i = 0; i < Nodes.Count; i++)
		{
			if (Nodes[i].Age == a || string.Equals(Nodes[i].AgeId, a.Id, StringComparison.OrdinalIgnoreCase))
			{
				num++;
			}
		}
		return num;
	}

	public static int RemoveAge(Age a)
	{
		if (a == null || !Ages.Remove(a))
		{
			return 0;
		}
		int num = 0;
		for (int i = 0; i < Nodes.Count; i++)
		{
			Node node = Nodes[i];
			if (node.Age == a || string.Equals(node.AgeId, a.Id, StringComparison.OrdinalIgnoreCase))
			{
				node.Age = null;
				node.AgeId = "";
				num++;
			}
		}
		ReindexAges();
		Version++;
		return num;
	}

	public static bool MoveAge(Age a, int dir)
	{
		if (a == null)
		{
			return false;
		}
		int num = Ages.IndexOf(a);
		int num2 = num + dir;
		if (num < 0 || num2 < 0 || num2 >= Ages.Count)
		{
			return false;
		}
		Ages[num] = Ages[num2];
		Ages[num2] = a;
		ReindexAges();
		Version++;
		return true;
	}

	public static void AddCategory(Category cat)
	{
		for (int i = 0; i < Categories.Count; i++)
		{
			if (string.Equals(Categories[i].Id, cat.Id, StringComparison.OrdinalIgnoreCase))
			{
				Categories[i] = cat;
				return;
			}
		}
		Categories.Add(cat);
	}

	public static void SortCategories()
	{
		for (int i = 1; i < Categories.Count; i++)
		{
			Category category = Categories[i];
			int num = i - 1;
			while (num >= 0 && Categories[num].Order > category.Order)
			{
				Categories[num + 1] = Categories[num];
				num--;
			}
			Categories[num + 1] = category;
		}
		ReindexCategories();
	}

	private static void ReindexCategories()
	{
		for (int i = 0; i < Categories.Count; i++)
		{
			Categories[i].Order = i;
		}
	}

	public static int NormalizeNodeCategories()
	{
		int num = 0;
		for (int i = 0; i < Nodes.Count; i++)
		{
			Node node = Nodes[i];
			if (string.IsNullOrEmpty(node.Category))
			{
				node.Category = "";
			}
			else if (GetCategory(node.Category) == null)
			{
				Log.Warning("[Research] Node '" + node.Id + "' has unknown category '" + node.Category + "'; shown under 'No category'.");
				node.Category = "";
				num++;
			}
		}
		return num;
	}

	public static string NewCategoryId()
	{
		for (int i = 1; i < 10000; i++)
		{
			string text = "cat" + i.ToString(CultureInfo.InvariantCulture);
			if (GetCategory(text) == null)
			{
				return text;
			}
		}
		return "cat_" + Guid.NewGuid().ToString("N").Substring(0, 6);
	}

	public static Category CreateCategory(string name, string icon)
	{
		Category category = new Category
		{
			Id = NewCategoryId(),
			NameKey = "",
			Name = name,
			Icon = (icon ?? ""),
			Desc = "",
			NoHub = true
		};
		category.Order = Categories.Count;
		Categories.Add(category);
		Version++;
		return category;
	}

	public static int RemoveCategory(Category c)
	{
		if (c == null || !Categories.Remove(c))
		{
			return 0;
		}
		ResearchRegions.RemoveCategory(c.Id);
		int num = 0;
		for (int i = 0; i < Nodes.Count; i++)
		{
			Node node = Nodes[i];
			if (string.Equals(node.Category, c.Id, StringComparison.OrdinalIgnoreCase))
			{
				node.Category = "";
				num++;
			}
		}
		ReindexCategories();
		Resolve();
		return num;
	}

	public static bool MoveCategory(Category c, int dir)
	{
		if (c == null)
		{
			return false;
		}
		int num = Categories.IndexOf(c);
		int num2 = num + dir;
		if (num < 0 || num2 < 0 || num2 >= Categories.Count)
		{
			return false;
		}
		Categories[num] = Categories[num2];
		Categories[num2] = c;
		ReindexCategories();
		Version++;
		return true;
	}

	public static bool AddNode(Node node)
	{
		if (byId.ContainsKey(node.Id))
		{
			Log.Warning("[Research] Duplicate research node '" + node.Id + "' ignored.");
			return false;
		}
		byId[node.Id] = node;
		Nodes.Add(node);
		return true;
	}

	public static Node GetNode(string id)
	{
		if (string.IsNullOrEmpty(id))
		{
			return null;
		}
		byId.TryGetValue(id, out var value);
		return value;
	}

	public static Age GetAge(string id)
	{
		if (string.IsNullOrEmpty(id))
		{
			return null;
		}
		for (int i = 0; i < Ages.Count; i++)
		{
			if (string.Equals(Ages[i].Id, id, StringComparison.OrdinalIgnoreCase))
			{
				return Ages[i];
			}
		}
		return null;
	}

	public static Node GetPassiveMilestoneNode(string id)
	{
		if (string.IsNullOrEmpty(id) || !id.StartsWith("pasms.", StringComparison.Ordinal))
		{
			return null;
		}
		int num = id.LastIndexOf('.');
		if (num <= "pasms.".Length)
		{
			return null;
		}
		Node node = GetNode(id.Substring("pasms.".Length, num - "pasms.".Length));
		if (node == null || node.Passive == null)
		{
			return null;
		}
		if (!int.TryParse(id.Substring(num + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out var result))
		{
			return null;
		}
		return node.Passive.MilestoneAt(result)?.RewardNode;
	}

	public static Category CategoryForRewardId(string id)
	{
		if (string.IsNullOrEmpty(id) || id.Length <= "cathub.".Length || !id.StartsWith("cathub.", StringComparison.OrdinalIgnoreCase))
		{
			return null;
		}
		int num = id.Length - "cathub.".Length;
		for (int i = 0; i < Categories.Count; i++)
		{
			Category category = Categories[i];
			if (category.Id != null && category.Id.Length == num && string.Compare(id, "cathub.".Length, category.Id, 0, num, StringComparison.OrdinalIgnoreCase) == 0)
			{
				return category;
			}
		}
		return null;
	}

	public static Node GetCategoryRewardNode(string id)
	{
		return CategoryForRewardId(id)?.RewardNode;
	}

	private static void HubMembersVersionCheck()
	{
		if (hubMembersVersion == Version)
		{
			return;
		}
		hubMembersVersion = Version;
		foreach (KeyValuePair<string, List<Node>> hubMember in hubMembers)
		{
			hubMember.Value.Clear();
			hubMemberPool.Add(hubMember.Value);
		}
		hubMembers.Clear();
		foreach (KeyValuePair<Node, List<Node>> customHubMember in customHubMembers)
		{
			customHubMember.Value.Clear();
			hubMemberPool.Add(customHubMember.Value);
		}
		customHubMembers.Clear();
		foreach (KeyValuePair<Node, List<Node>> questStep in questSteps)
		{
			questStep.Value.Clear();
			hubMemberPool.Add(questStep.Value);
		}
		questSteps.Clear();
	}

	private static List<Node> PooledNodeList()
	{
		if (hubMemberPool.Count == 0)
		{
			return new List<Node>();
		}
		List<Node> result = hubMemberPool[hubMemberPool.Count - 1];
		hubMemberPool.RemoveAt(hubMemberPool.Count - 1);
		return result;
	}

	public static bool IsCustomHub(Node n)
	{
		return n != null && n.UKind == 0 && IsAlwaysUnlocked(n);
	}

	public static List<Node> HubMembers(Category cat)
	{
		if (cat == null || string.IsNullOrEmpty(cat.Id) || !HasHub(cat))
		{
			return noNodes;
		}
		HubMembersVersionCheck();
		if (hubMembers.TryGetValue(cat.Id, out var value))
		{
			return value;
		}
		value = PooledNodeList();
		WalkMembers(cat.Id, null, value, quest: false);
		hubMembers[cat.Id] = value;
		return value;
	}

	public static List<Node> CustomHubMembers(Node hub)
	{
		if (!IsCustomHub(hub) || hub.Hidden)
		{
			return noNodes;
		}
		HubMembersVersionCheck();
		if (customHubMembers.TryGetValue(hub, out var value))
		{
			return value;
		}
		value = PooledNodeList();
		WalkMembers(hub.Category ?? "", hub, value, quest: false);
		customHubMembers[hub] = value;
		return value;
	}

	private static void WalkMembers(string catId, Node start, List<Node> list, bool quest)
	{
		hubWalk.Clear();
		hubSeen.Clear();
		hubWalk.Add(start);
		if (start != null)
		{
			hubSeen.Add(start);
		}
		while (hubWalk.Count > 0)
		{
			Node node = hubWalk[hubWalk.Count - 1];
			hubWalk.RemoveAt(hubWalk.Count - 1);
			for (int i = 0; i < Nodes.Count; i++)
			{
				Node node2 = Nodes[i];
				if (node2.Hidden || node2.UKind != 0 || hubSeen.Contains(node2) || !string.Equals(node2.Category ?? "", catId, StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}
				bool flag = false;
				for (int j = 0; j < node2.Prereqs.Count; j++)
				{
					if (flag)
					{
						break;
					}
					Prereq prereq = node2.Prereqs[j];
					if (!prereq.CrossCategory && prereq.Target == node)
					{
						flag = node != null || string.Equals(prereq.NodeId, "hub", StringComparison.OrdinalIgnoreCase);
					}
				}
				if (!flag)
				{
					continue;
				}
				hubSeen.Add(node2);
				if (!quest || !node2.QuestStart)
				{
					hubWalk.Add(node2);
					if (!IsAlwaysUnlocked(node2))
					{
						list.Add(node2);
					}
				}
			}
		}
		hubWalk.Clear();
		hubSeen.Clear();
	}

	public static Category GetCategory(string id)
	{
		if (string.IsNullOrEmpty(id))
		{
			return null;
		}
		for (int i = 0; i < Categories.Count; i++)
		{
			if (string.Equals(Categories[i].Id, id, StringComparison.OrdinalIgnoreCase))
			{
				return Categories[i];
			}
		}
		return null;
	}

	public static void Resolve()
	{
		int num = 0;
		for (int i = 0; i < Nodes.Count; i++)
		{
			Node node = Nodes[i];
			node.Age = GetAge(node.AgeId);
			for (int j = 0; j < node.Prereqs.Count; j++)
			{
				Prereq prereq = node.Prereqs[j];
				if (string.Equals(prereq.NodeId, "hub", StringComparison.OrdinalIgnoreCase))
				{
					prereq.Target = null;
					prereq.CrossCategory = false;
					continue;
				}
				prereq.Target = GetNode(prereq.NodeId);
				if (prereq.Target == null)
				{
					num++;
					Log.Warning("[Research] Node '" + node.Id + "' has unknown prereq '" + prereq.NodeId + "'.");
					prereq.Linked = false;
				}
				else
				{
					prereq.CrossCategory = !string.Equals(prereq.Target.Category, node.Category, StringComparison.OrdinalIgnoreCase);
					if (prereq.CrossCategory)
					{
						prereq.Linked = false;
					}
					else
					{
						prereq.Linked = prereq.LinkedWant;
					}
				}
			}
		}
		Version++;
	}

	public static Node NodeAt(string category, int col, int row, Node ignore = null)
	{
		for (int i = 0; i < Nodes.Count; i++)
		{
			Node node = Nodes[i];
			if (node != ignore && node.Col == col && node.Row == row && string.Equals(node.Category, category, StringComparison.OrdinalIgnoreCase))
			{
				return node;
			}
		}
		return null;
	}

	public static int CountInCategory(string category)
	{
		int num = 0;
		for (int i = 0; i < Nodes.Count; i++)
		{
			if (string.Equals(Nodes[i].Category, category, StringComparison.OrdinalIgnoreCase))
			{
				num++;
			}
		}
		return num;
	}

	public static string CategoryPrefix(string category)
	{
		if (string.IsNullOrEmpty(category))
		{
			return "node";
		}
		string[] array = category.Split('_', StringSplitOptions.None);
		if (array.Length > 1)
		{
			StringBuilder stringBuilder = new StringBuilder(array.Length);
			for (int i = 0; i < array.Length; i++)
			{
				if (array[i].Length > 0)
				{
					stringBuilder.Append(char.ToLowerInvariant(array[i][0]));
				}
			}
			return stringBuilder.ToString();
		}
		return (category.Length <= 3) ? category.ToLowerInvariant() : category.Substring(0, 3).ToLowerInvariant();
	}

	public static string UniqueId(string category, string itemName)
	{
		string text = CategoryPrefix(category) + "_" + itemName;
		if (GetNode(text) == null && !string.Equals(text, "hub", StringComparison.OrdinalIgnoreCase))
		{
			return text;
		}
		for (int i = 2; i < 1000; i++)
		{
			string text2 = text + "_" + i.ToString(CultureInfo.InvariantCulture);
			if (GetNode(text2) == null)
			{
				return text2;
			}
		}
		return text + "_" + Guid.NewGuid().ToString("N").Substring(0, 6);
	}

	public static void Touch()
	{
		Version++;
	}

	public static void RemoveNode(Node node)
	{
		if (node == null)
		{
			return;
		}
		Nodes.Remove(node);
		byId.Remove(node.Id);
		for (int i = 0; i < Nodes.Count; i++)
		{
			List<Prereq> prereqs = Nodes[i].Prereqs;
			for (int num = prereqs.Count - 1; num >= 0; num--)
			{
				if (prereqs[num].Target == node || string.Equals(prereqs[num].NodeId, node.Id, StringComparison.OrdinalIgnoreCase))
				{
					prereqs.RemoveAt(num);
				}
			}
		}
		Version++;
	}

	public static Prereq FindPrereq(Node child, string parentId)
	{
		for (int i = 0; i < child.Prereqs.Count; i++)
		{
			if (string.Equals(child.Prereqs[i].NodeId, parentId, StringComparison.OrdinalIgnoreCase))
			{
				return child.Prereqs[i];
			}
		}
		return null;
	}

	public static bool DependsOn(Node from, Node target, List<Node> scratch)
	{
		scratch.Clear();
		scratch.Add(from);
		for (int i = 0; i < scratch.Count && i < 4096; i++)
		{
			Node node = scratch[i];
			if (node == target)
			{
				return true;
			}
			for (int j = 0; j < node.Prereqs.Count; j++)
			{
				Node target2 = node.Prereqs[j].Target;
				if (target2 != null && !scratch.Contains(target2))
				{
					scratch.Add(target2);
				}
			}
		}
		return false;
	}

	public static string ExportXml()
	{
		//IL_01b2: Unknown result type (might be due to invalid IL or missing references)
		StringBuilder stringBuilder = new StringBuilder(8192);
		stringBuilder.Append("<!-- research_export.xml: written by 'research edit' (Save). Replace the <research> block in Config/progression.xml with this.\n");
		stringBuilder.Append("     Hand comments from progression.xml are not kept. Generated ").Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)).Append(" -->\n");
		stringBuilder.Append("\t\t<research cell_width=\"").Append(CellWidth.ToString(CultureInfo.InvariantCulture)).Append("\" cell_height=\"")
			.Append(CellHeight.ToString(CultureInfo.InvariantCulture))
			.Append("\" recipe_gate=\"")
			.Append(RecipeGate ? "true" : "false")
			.Append("\" vanilla_progression=\"")
			.Append(VanillaProgression ? "on" : "off")
			.Append("\">\n");
		for (int i = 0; i < Ages.Count; i++)
		{
			Age age = Ages[i];
			stringBuilder.Append("\t\t\t<age");
			Attr(stringBuilder, "id", age.Id);
			if (!string.IsNullOrEmpty(age.NameKey))
			{
				Attr(stringBuilder, "name_key", age.NameKey);
			}
			if (!string.IsNullOrEmpty(age.Name))
			{
				Attr(stringBuilder, "name", age.Name);
			}
			Attr(stringBuilder, "order", i.ToString(CultureInfo.InvariantCulture));
			if (!string.IsNullOrEmpty(age.SubKey))
			{
				Attr(stringBuilder, "sub_key", age.SubKey);
			}
			if (age.HasColor)
			{
				Attr(stringBuilder, "color", ResearchRegions.ColorText(age.Color));
			}
			stringBuilder.Append(" />\n");
		}
		stringBuilder.Append('\n');
		List<Category> list = new List<Category>(Categories);
		list.Sort((Category x, Category y) => x.Order.CompareTo(y.Order));
		for (int num = 0; num < list.Count; num++)
		{
			Category category = list[num];
			stringBuilder.Append("\t\t\t<category");
			Attr(stringBuilder, "id", category.Id);
			if (!string.IsNullOrEmpty(category.NameKey))
			{
				Attr(stringBuilder, "name_key", category.NameKey);
			}
			Attr(stringBuilder, "icon", category.Icon);
			if (!string.IsNullOrEmpty(category.Name))
			{
				Attr(stringBuilder, "name", category.Name);
			}
			Attr(stringBuilder, "order", category.Order.ToString(CultureInfo.InvariantCulture));
			Attr(stringBuilder, "hub_col", category.HubCol.ToString(CultureInfo.InvariantCulture));
			Attr(stringBuilder, "hub_row", category.HubRow.ToString(CultureInfo.InvariantCulture));
			if (category.NoHub)
			{
				Attr(stringBuilder, "hub", "false");
			}
			if (category.Quest)
			{
				Attr(stringBuilder, "quest", "true");
			}
			if (category.GridCols != 100)
			{
				Attr(stringBuilder, "grid_cols", category.GridCols.ToString(CultureInfo.InvariantCulture));
			}
			if (category.GridRows != 100)
			{
				Attr(stringBuilder, "grid_rows", category.GridRows.ToString(CultureInfo.InvariantCulture));
			}
			if (!string.IsNullOrEmpty(category.MsLadder) && !string.Equals(category.MsLadder.Trim(), "10,20,30,40,50,60,70,80,90,100", StringComparison.Ordinal))
			{
				Attr(stringBuilder, "ms_ladder", category.MsLadder.Trim());
			}
			if (!string.IsNullOrEmpty(category.Desc))
			{
				DescAttr(stringBuilder, category.Desc);
			}
			if (category.HasRewards)
			{
				stringBuilder.Append('>');
				ResearchRewards.Write(stringBuilder, category.RewardNode);
				stringBuilder.Append("\n\t\t\t</category>\n");
			}
			else
			{
				stringBuilder.Append(" />\n");
			}
		}
		ResearchRegions.Write(stringBuilder);
		List<Node> list2 = new List<Node>();
		HashSet<Node> hashSet = new HashSet<Node>();
		for (int num2 = 0; num2 <= list.Count; num2++)
		{
			list2.Clear();
			for (int num3 = 0; num3 < Nodes.Count; num3++)
			{
				Node node = Nodes[num3];
				if (!hashSet.Contains(node) && (num2 >= list.Count || string.Equals(node.Category, list[num2].Id, StringComparison.OrdinalIgnoreCase)))
				{
					list2.Add(node);
				}
			}
			if (list2.Count != 0)
			{
				list2.Sort((Node x, Node y) => (x.Col != y.Col) ? x.Col.CompareTo(y.Col) : x.Row.CompareTo(y.Row));
				stringBuilder.Append("\n\t\t\t<!-- ================= ").Append((num2 < list.Count) ? SecurityElement.Escape(DisplayName(list[num2])) : "No category").Append(" ================= -->\n");
				for (int num4 = 0; num4 < list2.Count; num4++)
				{
					WriteNode(stringBuilder, list2[num4]);
					hashSet.Add(list2[num4]);
				}
			}
		}
		ResearchSamples.Write(stringBuilder);
		ResearchLevelRewards.Write(stringBuilder);
		stringBuilder.Append("\t\t</research>\n");
		return stringBuilder.ToString();
	}

	private static void WriteNode(StringBuilder sb, Node n)
	{
		sb.Append("\t\t\t<node");
		Attr(sb, "id", n.Id);
		if (!string.IsNullOrEmpty(n.Category))
		{
			Attr(sb, "category", n.Category);
		}
		if (!string.IsNullOrEmpty(n.AgeId))
		{
			Attr(sb, "age", n.AgeId);
		}
		Attr(sb, "icon", n.Icon);
		Attr(sb, "col", n.Col.ToString(CultureInfo.InvariantCulture));
		Attr(sb, "row", n.Row.ToString(CultureInfo.InvariantCulture));
		if (!string.IsNullOrEmpty(n.NameKey))
		{
			Attr(sb, "name_key", n.NameKey);
		}
		if (!string.IsNullOrEmpty(n.Name))
		{
			Attr(sb, "name", n.Name);
		}
		if (!string.IsNullOrEmpty(n.DescKey))
		{
			Attr(sb, "desc_key", n.DescKey);
		}
		if (n.Hidden)
		{
			Attr(sb, "hidden", "true");
		}
		if (n.UnlockWithParent)
		{
			Attr(sb, "unlock_with_parent", "true");
		}
		if (n.NoSamples)
		{
			Attr(sb, "no_samples", "true");
		}
		if (n.SamplesOn)
		{
			Attr(sb, "samples", "true");
		}
		if (n.Reveal != 0)
		{
			Attr(sb, "reveal", RevealName(n.Reveal));
		}
		if (n.QuestStart)
		{
			Attr(sb, "quest_start", "true");
		}
		if (n.AutoRewards >= 0)
		{
			Attr(sb, "auto_rewards", (n.AutoRewards > 0) ? "true" : "false");
		}
		if (n.Size != 64)
		{
			Attr(sb, "size", n.Size.ToString(CultureInfo.InvariantCulture));
		}
		if (n.Tier > 0)
		{
			Attr(sb, "tier", n.Tier.ToString(CultureInfo.InvariantCulture));
		}
		if (n.Passive != null)
		{
			Attr(sb, "kind", "passive");
		}
		if (!string.IsNullOrEmpty(n.Desc))
		{
			DescAttr(sb, n.Desc);
		}
		if (n.Prereqs.Count == 0 && n.Triggers.Count == 0 && n.Rewards.Count == 0 && n.Recipes.Count == 0 && n.Passive == null)
		{
			sb.Append(" />\n");
			return;
		}
		sb.Append('>');
		bool flag = n.Prereqs.Count > 1 || n.Triggers.Count > 0 || n.Rewards.Count > 0 || n.Recipes.Count > 0 || n.Passive != null;
		for (int i = 0; i < n.Prereqs.Count; i++)
		{
			Prereq prereq = n.Prereqs[i];
			if (flag)
			{
				sb.Append("\n\t\t\t\t");
			}
			sb.Append("<prereq");
			Attr(sb, "node", prereq.NodeId);
			if ((prereq.Target == null) ? string.Equals(prereq.NodeId, "hub", StringComparison.OrdinalIgnoreCase) : (!prereq.CrossCategory))
			{
				if (!prereq.Linked)
				{
					Attr(sb, "linked", "false");
				}
			}
			else if (prereq.LinkedExplicit || !prereq.LinkedWant)
			{
				Attr(sb, "linked", prereq.LinkedWant ? "true" : "false");
			}
			sb.Append(" />");
		}
		ResearchUnlock.Write(sb, n);
		ResearchRewards.Write(sb, n);
		WriteRecipes(sb, n);
		ResearchPassive.Write(sb, n);
		if (flag)
		{
			sb.Append("\n\t\t\t");
		}
		sb.Append("</node>\n");
	}

	private static void WriteRecipes(StringBuilder sb, Node n)
	{
		if (n.Recipes.Count != 0)
		{
			sb.Append("\n\t\t\t\t<recipes>");
			for (int i = 0; i < n.Recipes.Count; i++)
			{
				sb.Append("\n\t\t\t\t\t<recipe");
				Attr(sb, "id", n.Recipes[i]);
				sb.Append(" />");
			}
			sb.Append("\n\t\t\t\t</recipes>");
		}
	}

	private static void Attr(StringBuilder sb, string name, string value)
	{
		sb.Append(' ').Append(name).Append("=\"")
			.Append(SecurityElement.Escape(value ?? ""))
			.Append('"');
	}

	private static void DescAttr(StringBuilder sb, string value)
	{
		string text = SecurityElement.Escape(value ?? "") ?? "";
		text = text.Replace("\r", "").Replace("\n", "&#10;").Replace("\t", "&#9;");
		sb.Append(" desc=\"").Append(text).Append('"');
	}
}
