using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

// Sorting Cart unlock patch: sorts a cart when it is closed.
namespace SortingCart
{
	// Sorts the cart's items into nearby storage when the player closes it.
	[HarmonyPatch(typeof(LockManager), nameof(LockManager.UnlockRequestServer))]
	internal static class Patch_UnlockRequestServer
	{
		public static void Prefix(LockManager __instance, int _playerId, out List<Vector3i> __state)
		{
			__state = new List<Vector3i>();
			try
			{
				CaptureSortingBoxes(__instance, _playerId, __state);
			}
			catch (Exception ex)
			{
				Log.Error("UnlockRequestServer prefix", ex);
			}
		}

		public static bool BackpackSortBlocked(int playerId)
		{
			LockManager manager = LockManager.Instance;
			if (manager == null || playerId <= 0)
			{
				return false;
			}

			try
			{
				if (AnyBlocking(AccessTools.Field(typeof(LockManager), "singleLocks")?.GetValue(manager), playerId))
				{
					return true;
				}

				if (AnyBlocking(AccessTools.Field(typeof(LockManager), "sharedLocks")?.GetValue(manager), playerId))
				{
					return true;
				}
			}
			catch (Exception ex)
			{
				Log.Error("BackpackSortBlocked", ex);
			}

			return false;
		}

		private static bool AnyBlocking(object dict, int playerId)
		{
			foreach (object entry in GetLockEntries(dict, playerId))
			{
				if (BlocksBackpackSort(LockTarget(entry)))
				{
					return true;
				}
			}

			return false;
		}

		private static bool BlocksBackpackSort(object target)
		{
			if (target is EntityVehicle || target is EntityDrone)
			{
				return false;
			}

			TileEntity tile = target as TileEntity;
			if (tile == null && target is TEFeatureAbs feature)
			{
				tile = feature.Parent;
			}

			if (tile == null)
			{
				return target is TEFeatureStorage;
			}

			if (tile is TileEntityWorkstation)
			{
				return true;
			}

			Block block = tile.blockValue.Block;
			if (block is BlockWorkstation || block is BlockForge)
			{
				return true;
			}

			if (tile is TileEntityComposite composite && composite.GetFeature<TEFeatureStorage>() != null)
			{
				return true;
			}

			return target is TEFeatureStorage;
		}

		public static void Postfix(int _playerId, List<Vector3i> __state)
		{
			try
			{
				if (!StorageUtil.IsServer() || __state == null || __state.Count == 0)
				{
					return;
				}

				foreach (Vector3i pos in __state)
				{
					if (pos.Equals(lastSortPos) && Time.unscaledTime - lastSortAt < 0.25f)
					{
						continue;
					}

					lastSortPos = pos;
					lastSortAt = Time.unscaledTime;
					SortOperations.EnqueueBoxSort(pos, _playerId);
				}
			}
			catch (Exception ex)
			{
				Log.Error("UnlockRequestServer", ex);
			}
		}

		private static void CaptureSortingBoxes(LockManager manager, int playerId, List<Vector3i> result)
		{
			if (manager == null)
			{
				return;
			}

			AddEntries(AccessTools.Field(typeof(LockManager), "singleLocks")?.GetValue(manager), playerId, result);
			AddEntries(AccessTools.Field(typeof(LockManager), "sharedLocks")?.GetValue(manager), playerId, result);
		}

		private static readonly Dictionary<Type, MethodInfo> TryGetByKey = new Dictionary<Type, MethodInfo>();
		private static Vector3i lastSortPos;
		private static float lastSortAt;

		private static void AddEntries(object dict, int playerId, List<Vector3i> result)
		{
			foreach (object entry in GetLockEntries(dict, playerId))
			{
				AddIfSortingBox(entry, result);
			}
		}

		private static IEnumerable<object> GetLockEntries(object dict, int playerId)
		{
			if (dict == null)
			{
				yield break;
			}

			Type dictType = dict.GetType();
			if (!TryGetByKey.TryGetValue(dictType, out MethodInfo cached) || cached == null)
			{
				cached = FindTryGetByKey(dictType);
				TryGetByKey[dictType] = cached;
			}

			if (cached == null)
			{
				yield break;
			}

			foreach (object entry in InvokeTryGetByKey(cached, dict, playerId))
			{
				yield return entry;
			}
		}

		private static MethodInfo FindTryGetByKey(Type dictType)
		{
			foreach (MethodInfo method in dictType.GetMethods(BindingFlags.Public | BindingFlags.Instance))
			{
				if (method.Name != "TryGetByKey")
				{
					continue;
				}

				ParameterInfo[] args = method.GetParameters();
				if (args.Length != 2 || args[0].ParameterType != typeof(int))
				{
					continue;
				}

				Type second = args[1].ParameterType;
				Type listType = second.IsByRef ? second.GetElementType() : second;
				if (listType == null || listType.Name.IndexOf("Span", StringComparison.Ordinal) >= 0)
				{
					continue;
				}

				if (!typeof(IEnumerable).IsAssignableFrom(listType))
				{
					continue;
				}

				return method;
			}

			return null;
		}

		private static IEnumerable<object> InvokeTryGetByKey(MethodInfo method, object dict, int playerId)
		{
			ParameterInfo[] args = method.GetParameters();
			Type second = args[1].ParameterType;
			Type listType = second.IsByRef ? second.GetElementType() : second;
			if (args[1].IsOut)
			{
				object[] invokeArgs = { playerId, null };
				method.Invoke(dict, invokeArgs);
				if (invokeArgs[1] is IEnumerable values)
				{
					foreach (object entry in values)
					{
						yield return entry;
					}
				}

				yield break;
			}

			object list;
			try
			{
				list = Activator.CreateInstance(listType);
			}
			catch (Exception)
			{
				yield break;
			}

			method.Invoke(dict, new object[] { playerId, list });
			foreach (object entry in (IEnumerable)list)
			{
				yield return entry;
			}
		}

		private static void AddIfSortingBox(object entry, List<Vector3i> result)
		{
			object target = LockTarget(entry);
			if (target == null)
			{
				return;
			}

			TileEntity te = target as TileEntity;
			if (te == null && target is TEFeatureAbs feature)
			{
				te = feature.Parent;
			}

			if (te != null && StorageUtil.IsSortingCart(te.blockValue.Block))
			{
				Vector3i pos = te.ToWorldPos();
				if (!result.Contains(pos))
				{
					result.Add(pos);
				}
			}
		}

		private static readonly Dictionary<Type, FieldInfo> TargetFields = new Dictionary<Type, FieldInfo>();
		private static readonly Dictionary<Type, PropertyInfo> TargetProperties = new Dictionary<Type, PropertyInfo>();

		private static object LockTarget(object entry)
		{
			if (entry == null)
			{
				return null;
			}

			Type type = entry.GetType();
			if (!TargetFields.TryGetValue(type, out FieldInfo field))
			{
				const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
				field = type.GetField("Target", flags);
				TargetFields[type] = field;
				if (field == null)
				{
					TargetProperties[type] = type.GetProperty("Target", flags);
				}
			}

			if (field != null)
			{
				return field.GetValue(entry);
			}

			return TargetProperties.TryGetValue(type, out PropertyInfo property) ? property?.GetValue(entry) : null;
		}
	}
}
