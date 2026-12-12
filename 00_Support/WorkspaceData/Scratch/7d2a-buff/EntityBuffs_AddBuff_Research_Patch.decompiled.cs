using System;
using HarmonyLib;

[HarmonyPatch(typeof(EntityBuffs), "AddBuff", new Type[]
{
	typeof(string),
	typeof(Vector3i),
	typeof(int),
	typeof(bool),
	typeof(bool),
	typeof(float)
})]
public static class EntityBuffs_AddBuff_Research_Patch
{
	private static void Postfix(EntityBuffs __instance, string _name, BuffStatus __result)
	{
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		if ((int)__result != 0 || !ResearchProgress.IsServer)
		{
			return;
		}
		EntityAlive parent = __instance.parent;
		EntityPlayer val = (EntityPlayer)(object)((parent is EntityPlayer) ? parent : null);
		if (val == null || string.IsNullOrEmpty(_name) || !ResearchProgress.HasTriggers(ResearchTriggerType.GainBuff))
		{
			return;
		}
		try
		{
			ResearchProgress.ServerHandleEvent(val, ResearchTriggerType.GainBuff, _name, "", "", 1, -1, null);
		}
		catch (Exception ex)
		{
			Log.Warning("[Research] gain_buff hook: " + ex.Message);
		}
	}
}
