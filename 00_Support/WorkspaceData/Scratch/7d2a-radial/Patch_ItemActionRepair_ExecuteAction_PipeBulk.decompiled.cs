using System;
using HarmonyLib;

[HarmonyPatch(typeof(ItemActionRepair), "ExecuteAction")]
public static class Patch_ItemActionRepair_ExecuteAction_PipeBulk
{
	private static bool Prepare()
	{
		return AccessTools.Method(typeof(ItemActionRepair), "ExecuteAction", new Type[2]
		{
			typeof(ItemActionData),
			typeof(bool)
		}, (Type[])null) != null;
	}

	private static bool Prefix(ItemActionData _actionData, bool _bReleased)
	{
		if (GameManager.IsDedicatedServer)
		{
			return true;
		}
		if (PipeBulkClient.HandleExecute(_actionData, _bReleased))
		{
			return false;
		}
		return !AutoPull.HandleSingle(_actionData, _bReleased);
	}
}
