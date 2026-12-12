using System;
using System.Collections.Generic;
using UnityEngine;

public static class ResearchRecipeGate
{
	private static readonly Dictionary<string, List<ResearchRegistry.Node>> byRecipe = new Dictionary<string, List<ResearchRegistry.Node>>(StringComparer.OrdinalIgnoreCase);

	private static readonly List<List<ResearchRegistry.Node>> pool = new List<List<ResearchRegistry.Node>>();

	private static readonly Dictionary<string, List<string>> markBy = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

	private static readonly List<List<string>> markPool = new List<List<string>>();

	private static readonly List<ResearchRegistry.Node> none = new List<ResearchRegistry.Node>(0);

	private static int builtVersion = int.MinValue;

	private static int editEpoch;

	private static int builtEpoch = int.MinValue;

	public static bool Active => !ResearchRegistry.VanillaProgression || (ResearchRegistry.RecipeGate && ResearchRegistry.Nodes.Count > 0);

	public static int GatedCount
	{
		get
		{
			Ensure();
			return byRecipe.Count;
		}
	}

	public static void Invalidate()
	{
		editEpoch++;
	}

	private static void Ensure()
	{
		if (builtVersion == ResearchRegistry.Version && builtEpoch == editEpoch)
		{
			return;
		}
		builtVersion = ResearchRegistry.Version;
		builtEpoch = editEpoch;
		foreach (KeyValuePair<string, List<ResearchRegistry.Node>> item in byRecipe)
		{
			item.Value.Clear();
			pool.Add(item.Value);
		}
		byRecipe.Clear();
		foreach (KeyValuePair<string, List<string>> item2 in markBy)
		{
			item2.Value.Clear();
			markPool.Add(item2.Value);
		}
		markBy.Clear();
		List<ResearchRegistry.Node> nodes = ResearchRegistry.Nodes;
		for (int i = 0; i < nodes.Count; i++)
		{
			ResearchRegistry.Node node = nodes[i];
			for (int j = 0; j < node.Recipes.Count; j++)
			{
				Add(node.Recipes[j], node, null);
			}
			for (int k = 0; k < node.Rewards.Count; k++)
			{
				if (node.Rewards[k].Type == ResearchRewardType.Recipe && !string.IsNullOrEmpty(node.Rewards[k].Id))
				{
					Add(node.Rewards[k].Id, node, ResearchRewards.MarkKey(node.Id, 'r', node.Rewards[k].Id));
				}
			}
		}
		List<ResearchRegistry.Category> categories = ResearchRegistry.Categories;
		for (int l = 0; l < categories.Count; l++)
		{
			if (!categories[l].HasRewards)
			{
				continue;
			}
			ResearchRegistry.Node rewardNode = categories[l].RewardNode;
			for (int m = 0; m < rewardNode.Rewards.Count; m++)
			{
				if (rewardNode.Rewards[m].Type == ResearchRewardType.Recipe && !string.IsNullOrEmpty(rewardNode.Rewards[m].Id))
				{
					Add(rewardNode.Rewards[m].Id, rewardNode, ResearchRewards.MarkKey(rewardNode.Id, 'r', rewardNode.Rewards[m].Id));
				}
			}
		}
	}

	private static void Add(string recipe, ResearchRegistry.Node n, string mark)
	{
		if (string.IsNullOrEmpty(recipe))
		{
			return;
		}
		if (!byRecipe.TryGetValue(recipe, out var value))
		{
			if (pool.Count > 0)
			{
				value = pool[pool.Count - 1];
				pool.RemoveAt(pool.Count - 1);
			}
			else
			{
				value = new List<ResearchRegistry.Node>(2);
			}
			byRecipe[recipe] = value;
			List<string> value2;
			if (markPool.Count > 0)
			{
				value2 = markPool[markPool.Count - 1];
				markPool.RemoveAt(markPool.Count - 1);
			}
			else
			{
				value2 = new List<string>(2);
			}
			markBy[recipe] = value2;
		}
		List<string> list = markBy[recipe];
		int num = value.IndexOf(n);
		if (num < 0)
		{
			value.Add(n);
			list.Add(mark);
		}
		else if (mark == null)
		{
			list[num] = null;
		}
	}

	private static bool Counts(EntityAlive player, ResearchRegistry.Node n, string mark)
	{
		if (!ResearchProgress.IsLearned(player, n))
		{
			return false;
		}
		if (mark != null && ResearchRegistry.IsCustomHub(n) && !ResearchCustomHubRewards.IsDone(player, n))
		{
			return false;
		}
		return mark == null || (Object)(object)player == (Object)null || player.Buffs == null || player.Buffs.GetCustomVar(mark) < 0.5f;
	}

	public static bool IsGated(string recipe)
	{
		if (string.IsNullOrEmpty(recipe) || !ResearchRegistry.RecipeGate)
		{
			return false;
		}
		Ensure();
		return byRecipe.ContainsKey(recipe);
	}

	public static List<ResearchRegistry.Node> NodesFor(string recipe)
	{
		if (string.IsNullOrEmpty(recipe))
		{
			return none;
		}
		Ensure();
		List<ResearchRegistry.Node> value;
		return byRecipe.TryGetValue(recipe, out value) ? value : none;
	}

	public static int TierFor(EntityAlive player, string recipe)
	{
		if (string.IsNullOrEmpty(recipe))
		{
			return 1;
		}
		Ensure();
		if (!byRecipe.TryGetValue(recipe, out var value))
		{
			return 1;
		}
		List<string> list = markBy[recipe];
		int num = 1;
		for (int i = 0; i < value.Count; i++)
		{
			ResearchRegistry.Node node = value[i];
			if (node.Tier > num && Counts(player, node, list[i]))
			{
				num = node.Tier;
			}
		}
		return num;
	}

	public static bool IsUnlocked(EntityAlive player, string recipe)
	{
		if (string.IsNullOrEmpty(recipe) || !ResearchRegistry.RecipeGate)
		{
			return true;
		}
		Ensure();
		if (!byRecipe.TryGetValue(recipe, out var value))
		{
			return true;
		}
		List<string> list = markBy[recipe];
		for (int i = 0; i < value.Count; i++)
		{
			if (Counts(player, value[i], list[i]))
			{
				return true;
			}
		}
		return false;
	}
}
