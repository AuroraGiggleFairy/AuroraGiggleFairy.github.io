using System;
using System.Diagnostics;
using System.Text;
using HarmonyLib;

namespace CoopTrace
{
	public class CoopTraceInit : IModApi
	{
		public void InitMod(Mod _modInstance)
		{
			var harmony = new Harmony("CoopTrace.Temp");
			foreach (Type type in typeof(CoopTraceInit).Assembly.GetTypes())
			{
				if (type.GetCustomAttributes(typeof(HarmonyPatch), false).Length == 0)
				{
					continue;
				}
				try
				{
					harmony.CreateClassProcessor(type).Patch();
				}
				catch (Exception ex)
				{
					Log.Out("[CoopTrace] patch failed " + type.Name + " " + ex.GetType().Name);
				}
			}

			CoopLog.Write("ready", null, null);
		}
	}

	internal static class CoopLog
	{
		public static void Write(string ev, TileEntity te, string extra)
		{
			try
			{
				string side = "client";
				try
				{
					if (SingletonMonoBehaviour<ConnectionManager>.Instance != null
						&& SingletonMonoBehaviour<ConnectionManager>.Instance.IsServer)
					{
						side = "server";
					}
				}
				catch (Exception)
				{
				}

				Log.Out("[CoopTrace] " + side + " " + ev + " " + Describe(te) + (string.IsNullOrEmpty(extra) ? "" : " " + extra));
			}
			catch (Exception)
			{
			}
		}

		public static bool IsChicken(TileEntity te)
		{
			try
			{
				return te is TileEntityCollector && IsChickenName(BlockName(te));
			}
			catch (Exception)
			{
				return false;
			}
		}

		public static bool IsChickenName(string name)
		{
			return !string.IsNullOrEmpty(name)
				&& name.IndexOf("Chicken", StringComparison.OrdinalIgnoreCase) >= 0;
		}

		public static string BlockName(TileEntity te)
		{
			try
			{
				Block block = te?.blockValue.Block;
				return block == null ? "" : block.GetBlockName();
			}
			catch (Exception)
			{
				return "";
			}
		}

		public static string Describe(TileEntity te)
		{
			if (!(te is TileEntityCollector coop))
			{
				return "-";
			}

			string pos = "?";
			try
			{
				Vector3i at = te.ToWorldPos();
				pos = at.x + "," + at.y + "," + at.z;
			}
			catch (Exception)
			{
			}

			return BlockName(te)
				+ " " + pos
				+ " empty=" + SafeEmpty(coop)
				+ " access=" + SafeAccess(te)
				+ " wait=" + SafeWait(te)
				+ " removing=" + SafeRemoving(te)
				+ " items=" + Slots(coop.Items)
				+ " mods=" + Slots(coop.ModSlots)
				+ " fuel=" + Slots(coop.FuelSlots)
				+ " catalyst=" + Slots(coop.CatalystSlots);
		}

		public static string Caller()
		{
			try
			{
				StackTrace trace = new StackTrace(2, false);
				for (int i = 0; i < trace.FrameCount && i < 14; i++)
				{
					var method = trace.GetFrame(i)?.GetMethod();
					Type type = method?.DeclaringType;
					if (type == null)
					{
						continue;
					}

					string typeName = type.Name;
					if (typeName.StartsWith("Coop", StringComparison.Ordinal)
						|| typeName.IndexOf("Harmony", StringComparison.Ordinal) >= 0
						|| typeName.IndexOf("Patch", StringComparison.Ordinal) >= 0)
					{
						continue;
					}

					return typeName + "." + method.Name;
				}
			}
			catch (Exception)
			{
			}

			return "?";
		}

		private static string SafeEmpty(TileEntityCollector coop)
		{
			try
			{
				return coop.IsEmpty() ? "yes" : "no";
			}
			catch (Exception)
			{
				return "?";
			}
		}

		private static string SafeAccess(TileEntity te)
		{
			try
			{
				return te.IsUserAccessing() ? "yes" : "no";
			}
			catch (Exception)
			{
				return "?";
			}
		}

		private static string SafeWait(TileEntity te)
		{
			try
			{
				return te.bWaitingForServerResponse ? "yes" : "no";
			}
			catch (Exception)
			{
				return "?";
			}
		}

		private static string SafeRemoving(TileEntity te)
		{
			try
			{
				return te.IsRemoving ? "yes" : "no";
			}
			catch (Exception)
			{
				return "?";
			}
		}

		private static string Slots(ItemStack[] slots)
		{
			if (slots == null)
			{
				return "-";
			}

			var text = new StringBuilder();
			int shown = 0;
			for (int i = 0; i < slots.Length; i++)
			{
				ItemStack stack = slots[i];
				if (stack == null || stack.IsEmpty())
				{
					continue;
				}

				if (shown > 0)
				{
					text.Append(',');
				}

				string name = "?";
				try
				{
					name = stack.itemValue?.ItemClass?.GetItemName() ?? "?";
				}
				catch (Exception)
				{
				}

				text.Append(name).Append('x').Append(stack.count);
				shown++;
				if (shown >= 8)
				{
					break;
				}
			}

			return shown == 0 ? "none" : text.ToString();
		}
	}

	[HarmonyPatch(typeof(TileEntity), "setModified")]
	public static class Patch_SetModified
	{
		public static void Postfix(TileEntity __instance)
		{
			if (CoopLog.IsChicken(__instance))
			{
				CoopLog.Write("setModified", __instance, "caller=" + CoopLog.Caller());
			}
		}
	}

	[HarmonyPatch(typeof(TileEntity), nameof(TileEntity.SetUserAccessing))]
	public static class Patch_SetUserAccessing
	{
		public static void Postfix(TileEntity __instance, bool _bUserAccessing)
		{
			if (CoopLog.IsChicken(__instance))
			{
				CoopLog.Write("setAccess", __instance, "to=" + (_bUserAccessing ? "yes" : "no") + " caller=" + CoopLog.Caller());
			}
		}
	}

	[HarmonyPatch(typeof(TileEntityCollector), nameof(TileEntityCollector.read))]
	public static class Patch_Read
	{
		public static void Postfix(TileEntityCollector __instance, StreamModeRead _eStreamMode)
		{
			if (CoopLog.IsChicken(__instance))
			{
				CoopLog.Write("read", __instance, "mode=" + _eStreamMode);
			}
		}

		public static Exception Finalizer(TileEntityCollector __instance, StreamModeRead _eStreamMode, Exception __exception)
		{
			if (__exception != null && CoopLog.IsChicken(__instance))
			{
				CoopLog.Write("read-failed", __instance, "mode=" + _eStreamMode + " " + __exception.GetType().Name);
			}

			return __exception;
		}
	}

	[HarmonyPatch(typeof(TileEntityCollector), nameof(TileEntityCollector.SetEmpty))]
	public static class Patch_SetEmpty
	{
		public static void Prefix(TileEntityCollector __instance)
		{
			if (CoopLog.IsChicken(__instance))
			{
				CoopLog.Write("setEmpty", __instance, "caller=" + CoopLog.Caller());
			}
		}
	}

	[HarmonyPatch(typeof(TileEntity), nameof(TileEntity.OnLockRequestServer))]
	public static class Patch_Lock
	{
		public static void Postfix(TileEntity __instance, int _lockingPlayerID, bool __result)
		{
			if (CoopLog.IsChicken(__instance))
			{
				CoopLog.Write("lock", __instance, "player=" + _lockingPlayerID + " allowed=" + (__result ? "yes" : "no"));
			}
		}
	}

	[HarmonyPatch(typeof(TileEntity), nameof(TileEntity.OnUnlockedServer))]
	public static class Patch_Unlock
	{
		public static void Postfix(TileEntity __instance, int _unlockingPlayerID)
		{
			if (CoopLog.IsChicken(__instance))
			{
				CoopLog.Write("unlock", __instance, "player=" + _unlockingPlayerID + " caller=" + CoopLog.Caller());
			}
		}
	}

	[HarmonyPatch(typeof(BlockCollector), nameof(BlockCollector.OnBlockActivated), typeof(string), typeof(WorldBase), typeof(Vector3i), typeof(BlockValue), typeof(EntityPlayerLocal))]
	public static class Patch_UseCommand
	{
		public static void Postfix(string _commandName, ref Vector3i _blockPos, ref BlockValue _blockValue, EntityPlayerLocal _player, bool __result)
		{
			if (!CoopLog.IsChickenName(_blockValue.Block?.GetBlockName()))
			{
				return;
			}

			CoopLog.Write("use", TileAtHolder.TileAt(_blockPos), "cmd=" + _commandName + " player=" + (_player == null ? -1 : _player.entityId) + " result=" + (__result ? "yes" : "no"));
		}
	}

	[HarmonyPatch(typeof(BlockCollector), nameof(BlockCollector.OnBlockActivated), typeof(WorldBase), typeof(Vector3i), typeof(BlockValue), typeof(EntityPlayerLocal))]
	public static class Patch_UseOpen
	{
		public static void Postfix(ref Vector3i _blockPos, ref BlockValue _blockValue, EntityPlayerLocal _player, bool __result)
		{
			if (!CoopLog.IsChickenName(_blockValue.Block?.GetBlockName()))
			{
				return;
			}

			CoopLog.Write("open", TileAtHolder.TileAt(_blockPos), "player=" + (_player == null ? -1 : _player.entityId) + " result=" + (__result ? "yes" : "no"));
		}
	}

	[HarmonyPatch(typeof(GameManager), nameof(GameManager.CheckDestroyTileEntity))]
	public static class Patch_DestroyCheck
	{
		public static void Prefix(ITileEntity _te)
		{
			if (_te is TileEntity te && CoopLog.IsChicken(te))
			{
				CoopLog.Write("destroyCheck", te, "caller=" + CoopLog.Caller());
			}
		}
	}

	internal static class TileAtHolder
	{
		public static TileEntity TileAt(Vector3i pos)
		{
			try
			{
				return GameManager.Instance?.World?.GetTileEntity(pos);
			}
			catch (Exception)
			{
				return null;
			}
		}
	}
}
