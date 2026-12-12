using HarmonyLib;
using InControl;
using Platform;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;

// Toolbelt 12 Slots: adds slots and key bindings to the toolbelt, with paths for each game version.
namespace Toolbelt12Slots
{
	public static class ToolbeltConstants
	{
		public const int PlayerSlots = 12;
		public const int Slot11Index = 10;
		public const int Slot12Index = 11;
		public const string Slot11ActionName = "InventorySlot11";
		public const string Slot12ActionName = "InventorySlot12";
		public const string Slot11ActionFallbackName = "Inventory11";
		public const string Slot12ActionFallbackName = "Inventory12";
	}

	internal static class V3GameVersion
	{
		private static bool initialized;

		internal static int Major { get; private set; }
		internal static int Minor { get; private set; }
		internal static string DisplayString { get; private set; } = "Unknown";
		internal static bool UseV33Toolbelt { get; private set; }

		internal static void Initialize()
		{
			if (initialized)
			{
				return;
			}

			initialized = true;
			Read();
			if (Major > 0)
			{
				UseV33Toolbelt = Major > 3 || (Major == 3 && Minor >= 30);
			}
			else
			{
				bool legacySlots = typeof(Inventory).GetProperty("PUBLIC_SLOTS_PLAYMODE", BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) != null;
				bool toolbeltConfig = Type.GetType("ToolbeltConfig, Assembly-CSharp") != null;
				UseV33Toolbelt = toolbeltConfig && !legacySlots;
			}

			Console.WriteLine(
				"Toolbelt12Slots: game " + DisplayString
				+ "; path=" + (UseV33Toolbelt ? "3.3+" : "3.0-3.2"));
		}

		private static void Read()
		{
			try
			{
				Type constantsType = Type.GetType("Constants, Assembly-CSharp") ?? typeof(Constants);
				object versionInfo = GetStatic(constantsType, "cVersionInformation");
				if (versionInfo != null)
				{
					Major = AsInt(GetInstance(versionInfo, "Major"));
					Minor = AsInt(GetInstance(versionInfo, "Minor"));
					string text = GetInstance(versionInfo, "LongString") as string;
					if (!string.IsNullOrEmpty(text))
					{
						DisplayString = text;
						return;
					}
				}

				Major = AsInt(GetStatic(constantsType, "cVersionMajor"));
				Minor = AsInt(GetStatic(constantsType, "cVersionMinor"));
				int build = AsInt(GetStatic(constantsType, "cVersionBuild"));
				if (Major > 0)
				{
					DisplayString = "V " + Major + "." + Minor + " (b" + build + ")";
				}
			}
			catch (Exception ex)
			{
				DisplayString = "Unknown (" + ex.GetType().Name + ")";
			}
		}

		private static int AsInt(object value)
		{
			return value is int number ? number : 0;
		}

		private static object GetStatic(Type type, string memberName)
		{
			if (type == null)
			{
				return null;
			}

			const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
			FieldInfo field = type.GetField(memberName, flags);
			if (field != null)
			{
				return field.GetValue(null);
			}

			PropertyInfo prop = type.GetProperty(memberName, flags);
			if (prop != null && prop.GetIndexParameters().Length == 0)
			{
				return prop.GetValue(null, null);
			}

			return null;
		}

		private static object GetInstance(object instance, string memberName)
		{
			if (instance == null)
			{
				return null;
			}

			const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
			Type type = instance.GetType();
			FieldInfo field = type.GetField(memberName, flags);
			if (field != null)
			{
				return field.GetValue(instance);
			}

			PropertyInfo prop = type.GetProperty(memberName, flags);
			if (prop != null && prop.GetIndexParameters().Length == 0)
			{
				return prop.GetValue(instance, null);
			}

			return null;
		}
	}

	internal static class ToolbeltV33
	{
		internal static void ApplyPlayModeSlots()
		{
			Type configType = AccessTools.TypeByName("ToolbeltConfig");
			if (configType == null)
			{
				Console.WriteLine("Toolbelt12Slots: ToolbeltConfig was not found. 12-slot play belt was not applied.");
				return;
			}

			PropertyInfo gameConfigProp = configType.GetProperty("GameConfig", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
			object gameConfig = gameConfigProp?.GetValue(null, null);
			PropertyInfo slotsProp = configType.GetProperty("SlotsPerBar", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (gameConfig == null || slotsProp == null)
			{
				Console.WriteLine("Toolbelt12Slots: GameConfig.SlotsPerBar was not found. 12-slot play belt was not applied.");
				return;
			}

			slotsProp.SetValue(gameConfig, ToolbeltConstants.PlayerSlots, null);
		}
	}

	internal static class ToolbeltExtendedActions
	{
		private static readonly PlayerActionData.ActionGroup ToolbeltCycleGroup = new PlayerActionData.ActionGroup("inpGrpToolbeltName", null, 11, PlayerActionData.TabToolbelt);

		internal sealed class InstalledActions
		{
			public PlayerAction Slot11;
			public PlayerAction Slot12;
		}

		private static readonly ConditionalWeakTable<PlayerActionsLocal, InstalledActions> InstalledBySet = new ConditionalWeakTable<PlayerActionsLocal, InstalledActions>();
		private static MethodInfo _createPlayerActionMethod;
		private static bool _triedResolveCreatePlayerAction;
		private static readonly string SlotBindingStorePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "7DaysToDie", "toolbelt12slots.bindingstore.txt");
		private static readonly FieldInfo KeyComboIncludeSizeField = AccessTools.Field(typeof(KeyCombo), "includeSize");
		private static readonly FieldInfo KeyComboIncludeDataField = AccessTools.Field(typeof(KeyCombo), "includeData");
		private static readonly FieldInfo KeyComboExcludeSizeField = AccessTools.Field(typeof(KeyCombo), "excludeSize");
		private static readonly FieldInfo KeyComboExcludeDataField = AccessTools.Field(typeof(KeyCombo), "excludeData");

		public static void EnsureInstalled(PlayerActionsLocal actions)
		{
			if (actions == null)
			{
				return;
			}

			if (actions.InventorySlot1 == null)
			{
				return;
			}

			InstalledActions installed = InstalledBySet.GetOrCreateValue(actions);
			if (!Patch_GameOptionsControls_Load.IsRunningLoadControls
				&& ActionHasBindings(installed.Slot11)
				&& ActionHasBindings(installed.Slot12))
			{
				return;
			}

			EnsureCycleActionsSortAfterSlots(actions);

			PlayerActionData.ActionUserData slot1UserData = actions.InventorySlot1.UserData as PlayerActionData.ActionUserData;
			if (slot1UserData == null)
			{
				return;
			}

			// Detect stale orphaned actions: after GameOptionsControls.Load() runs, InControl's
			// Reset() wipes all bindings from dynamically-added actions. Our cached ref still
			// points to a non-null object, but it has zero bindings and is disconnected from
			// InControl's input processing. Recreate it by nulling the ref first.
			if (installed.Slot11 != null)
			{
				bool hasBindings = false;
				foreach (BindingSource b in installed.Slot11.Bindings)
				{
					if (b is KeyBindingSource)
					{
						hasBindings = true;
						break;
					}
				}
				if (!hasBindings)
				{
					actions.InventoryActions.Remove(installed.Slot11);
					RemoveFromRebindableList(actions, installed.Slot11);
					installed.Slot11 = null;
				}
			}
			if (installed.Slot12 != null)
			{
				bool hasBindings = false;
				foreach (BindingSource b in installed.Slot12.Bindings)
				{
					if (b is KeyBindingSource)
					{
						hasBindings = true;
						break;
					}
				}
				if (!hasBindings)
				{
					actions.InventoryActions.Remove(installed.Slot12);
					RemoveFromRebindableList(actions, installed.Slot12);
					installed.Slot12 = null;
				}
			}

			bool createdSlot11 = false;
			if (installed.Slot11 == null)
			{
				installed.Slot11 = CreateToolbeltSlotAction(actions, ToolbeltConstants.Slot11ActionName, ToolbeltConstants.Slot11ActionFallbackName);
				createdSlot11 = installed.Slot11 != null;
			}

			if (installed.Slot11 != null)
			{
				PlayerActionData.ActionUserData slot11UserData = CreateToolbeltUserData(slot1UserData, "inpActInventorySlot11Name", "inpActInventorySlot11Desc");
				if (slot11UserData != null)
				{
					installed.Slot11.UserData = slot11UserData;
				}
				if (createdSlot11)
				{
					installed.Slot11.AddDefaultBinding(Key.Minus);
				}
				AddInventoryActionIfMissing(actions.InventoryActions, installed.Slot11, actions.InventorySlot10);
				AddRebindableActionIfMissing(actions, installed.Slot11, actions.InventorySlot10);
				if (createdSlot11 || Patch_GameOptionsControls_Load.IsRunningLoadControls)
				{
					TryRestoreStoredSlotBinding(installed.Slot11, slot11: true);
				}
				if (createdSlot11)
				{
					LogInstalledAction("Slot11", installed.Slot11);
				}
			}

			bool createdSlot12 = false;
			if (installed.Slot12 == null)
			{
				installed.Slot12 = CreateToolbeltSlotAction(actions, ToolbeltConstants.Slot12ActionName, ToolbeltConstants.Slot12ActionFallbackName);
				createdSlot12 = installed.Slot12 != null;
			}

			if (installed.Slot12 != null)
			{
				PlayerActionData.ActionUserData slot12UserData = CreateToolbeltUserData(slot1UserData, "inpActInventorySlot12Name", "inpActInventorySlot12Desc");
				if (slot12UserData != null)
				{
					installed.Slot12.UserData = slot12UserData;
				}
				if (createdSlot12)
				{
					installed.Slot12.AddDefaultBinding(Key.Equals);
				}
				AddInventoryActionIfMissing(actions.InventoryActions, installed.Slot12, installed.Slot11 ?? actions.InventorySlot10);
				AddRebindableActionIfMissing(actions, installed.Slot12, installed.Slot11 ?? actions.InventorySlot10);
				if (createdSlot12 || Patch_GameOptionsControls_Load.IsRunningLoadControls)
				{
					TryRestoreStoredSlotBinding(installed.Slot12, slot11: false);
				}
				if (createdSlot12)
				{
					LogInstalledAction("Slot12", installed.Slot12);
				}
			}

			EnforceInventorySlotOrder(actions, installed);
		}

		private static PlayerActionData.ActionUserData CreateToolbeltUserData(PlayerActionData.ActionUserData template, string nameKey, string descKey)
		{
			if (template == null)
			{
				return null;
			}

			try
			{
				return new PlayerActionData.ActionUserData(
					nameKey,
					descKey,
					PlayerActionData.GroupToolbelt,
					template.appliesToInputType,
					template.allowRebind,
					template.allowMultipleBindings,
					template.doNotDisplay,
					template.defaultOnStartup);
			}
			catch (Exception ex)
			{
				Console.WriteLine($"Toolbelt12Slots: CreateToolbeltUserData failed: {ex}");
				return null;
			}
		}

		private static void EnsureCycleActionsSortAfterSlots(PlayerActionsLocal actions)
		{
			if (actions == null)
			{
				return;
			}

			MoveActionToCycleGroup(actions.InventorySlotLeft);
			MoveActionToCycleGroup(actions.InventorySlotRight);
			// 3.3+ added InventoryPagePrev/InventoryPageNext; looked up by name so older game versions still load.
			MoveActionToCycleGroup(GetOptionalAction(actions, "InventoryPagePrev"));
			MoveActionToCycleGroup(GetOptionalAction(actions, "InventoryPageNext"));
		}

		private static PlayerAction GetOptionalAction(PlayerActionsLocal actions, string fieldName)
		{
			if (actions == null)
			{
				return null;
			}

			FieldInfo field = AccessTools.Field(typeof(PlayerActionsLocal), fieldName);
			return field?.GetValue(actions) as PlayerAction;
		}

		private static void MoveActionToCycleGroup(PlayerAction action)
		{
			PlayerActionData.ActionUserData data = action?.UserData as PlayerActionData.ActionUserData;
			if (data == null)
			{
				return;
			}

			if (data.actionGroup == ToolbeltCycleGroup)
			{
				return;
			}

			action.UserData = new PlayerActionData.ActionUserData(
				data.actionNameKey,
				data.actionDescKey,
				ToolbeltCycleGroup,
				data.appliesToInputType,
				data.allowRebind,
				data.allowMultipleBindings,
				data.doNotDisplay,
				data.defaultOnStartup);
		}

		private static PlayerAction CreatePlayerAction(PlayerActionsLocal actions, string name)
		{
			MethodInfo createPlayerActionMethod = ResolveCreatePlayerActionMethod();
			if (createPlayerActionMethod == null)
			{
				return null;
			}

			try
			{
				return createPlayerActionMethod.Invoke(actions, new object[] { name }) as PlayerAction;
			}
			catch (Exception ex)
			{
				UnityEngine.Debug.Log($"Toolbelt12Slots: CreatePlayerAction invoke failed for {name}: {ex}");
				return null;
			}
		}

		private static PlayerAction CreateToolbeltSlotAction(PlayerActionsLocal actions, string primaryName, string fallbackName)
		{
			PlayerAction action = CreatePlayerAction(actions, primaryName);
			if (action != null)
			{
				return action;
			}

			if (!string.IsNullOrEmpty(fallbackName))
			{
				action = CreatePlayerAction(actions, fallbackName);
				if (action != null)
				{
					return action;
				}
			}

			UnityEngine.Debug.Log($"Toolbelt12Slots: Failed to create action names '{primaryName}' and '{fallbackName}'.");

			return action;
		}

		private static MethodInfo ResolveCreatePlayerActionMethod()
		{
			if (_triedResolveCreatePlayerAction)
			{
				return _createPlayerActionMethod;
			}

			_triedResolveCreatePlayerAction = true;
			try
			{
				_createPlayerActionMethod = AccessTools.Method(typeof(PlayerActionSet), "CreatePlayerAction", new[] { typeof(string) });
			}
			catch (Exception ex)
			{
				UnityEngine.Debug.Log($"Toolbelt12Slots: Resolve CreatePlayerAction failed: {ex}");
				_createPlayerActionMethod = null;
			}

			if (_createPlayerActionMethod == null)
			{
				UnityEngine.Debug.Log("Toolbelt12Slots: CreatePlayerAction method not found.");
			}

			return _createPlayerActionMethod;
		}

		private static void LogInstalledAction(string tag, PlayerAction action)
		{
			PlayerActionData.ActionUserData userData = action?.UserData as PlayerActionData.ActionUserData;
			if (userData == null)
			{
				Console.WriteLine($"Toolbelt12Slots: {tag} installed with null userData.");
				return;
			}

			string actionNameKey = userData.actionNameKey ?? "<null>";
			string actionDescKey = userData.actionDescKey ?? "<null>";
			Console.WriteLine($"Toolbelt12Slots: {tag} installed nameKey={actionNameKey} descKey={actionDescKey}.");
		}

		private static void AddInventoryActionIfMissing(List<PlayerAction> inventoryActions, PlayerAction action, PlayerAction insertAfter)
		{
			if (inventoryActions == null || action == null)
			{
				return;
			}

			if (inventoryActions.Contains(action))
			{
				return;
			}

			int insertIndex = -1;
			if (insertAfter != null)
			{
				insertIndex = inventoryActions.IndexOf(insertAfter);
			}

			if (insertIndex >= 0 && insertIndex < inventoryActions.Count)
			{
				inventoryActions.Insert(insertIndex + 1, action);
				return;
			}

			inventoryActions.Add(action);
		}

		private static void AddRebindableActionIfMissing(PlayerActionsLocal actions, PlayerAction action, PlayerAction insertAfter = null)
		{
			if (actions == null || action == null)
			{
				return;
			}

			FieldInfo rebindableField = AccessTools.Field(typeof(PlayerActionsLocal), "ControllerRebindableActions");
			if (rebindableField == null)
			{
				return;
			}

			List<PlayerAction> rebindableActions = rebindableField.GetValue(actions) as List<PlayerAction>;
			if (rebindableActions == null)
			{
				return;
			}

			if (!rebindableActions.Contains(action))
			{
				rebindableActions.Add(action);
			}

			// Slot 11 goes right after Slot 10, and Slot 12 right after Slot 11, ahead of the page actions.
			// Move it only when it is not already directly after its anchor.
			if (insertAfter == null)
			{
				return;
			}

			int currentIndex = rebindableActions.IndexOf(action);
			int anchorIndex = rebindableActions.IndexOf(insertAfter);
			if (anchorIndex < 0 || currentIndex == anchorIndex + 1)
			{
				return;
			}

			rebindableActions.RemoveAt(currentIndex);
			rebindableActions.Insert(rebindableActions.IndexOf(insertAfter) + 1, action);
		}

		internal static void RemoveFromRebindableList(PlayerActionsLocal actions, PlayerAction action)
		{
			if (actions == null || action == null)
			{
				return;
			}

			FieldInfo rebindableField = AccessTools.Field(typeof(PlayerActionsLocal), "ControllerRebindableActions");
			if (rebindableField == null)
			{
				return;
			}

			List<PlayerAction> rebindableActions = rebindableField.GetValue(actions) as List<PlayerAction>;
			if (rebindableActions == null)
			{
				return;
			}

			rebindableActions.Remove(action);
		}

		private static void EnforceInventorySlotOrder(PlayerActionsLocal actions, InstalledActions installed)
		{
			if (actions?.InventoryActions == null || installed == null)
			{
				return;
			}

			if (installed.Slot11 == null || installed.Slot12 == null)
			{
				return;
			}

			List<PlayerAction> inventoryActions = actions.InventoryActions;
			inventoryActions.Remove(installed.Slot11);
			inventoryActions.Remove(installed.Slot12);

			int slot10Index = inventoryActions.IndexOf(actions.InventorySlot10);
			if (slot10Index < 0)
			{
				inventoryActions.Add(installed.Slot11);
				inventoryActions.Add(installed.Slot12);
				return;
			}

			inventoryActions.Insert(slot10Index + 1, installed.Slot11);
			inventoryActions.Insert(slot10Index + 2, installed.Slot12);
		}

		public static PlayerActionsLocal TryGetLocalActionsFromPlatformInput()
		{
			try
			{
				IList<PlayerActionsBase> actionSets = PlatformManager.NativePlatform?.Input?.ActionSets;
				if (actionSets == null)
				{
					return null;
				}

				for (int i = 0; i < actionSets.Count; i++)
				{
					if (actionSets[i] is PlayerActionsLocal local)
					{
						return local;
					}
				}
			}
			catch (Exception ex)
			{
				UnityEngine.Debug.Log($"Toolbelt12Slots: TryGetLocalActionsFromPlatformInput failed: {ex}");
			}

			return null;
		}

		private static PlayerAction ResolveRuntimeSlotAction(PlayerActionsLocal runtimeActions, bool slot11)
		{
			string primaryName = slot11 ? ToolbeltConstants.Slot11ActionName : ToolbeltConstants.Slot12ActionName;
			string fallbackName = slot11 ? ToolbeltConstants.Slot11ActionFallbackName : ToolbeltConstants.Slot12ActionFallbackName;

			PlayerAction action = runtimeActions[primaryName];
			if (action != null)
			{
				return action;
			}

			return runtimeActions[fallbackName];
		}

		private static string GetActionNameKey(PlayerAction action)
		{
			if (!(action?.UserData is PlayerActionData.ActionUserData userData))
			{
				return string.Empty;
			}

			return userData.actionNameKey ?? string.Empty;
		}

		public static string GetActionNameKeyForDebug(PlayerAction action)
		{
			return GetActionNameKey(action);
		}

		internal static InstalledActions GetInstalledActions(PlayerActionsLocal actions)
		{
			if (actions == null)
			{
				return null;
			}
			if (InstalledBySet.TryGetValue(actions, out InstalledActions installed))
			{
				return installed;
			}
			return null;
		}

		public static void PersistSlotBindingFromReceived(string actionNameKey, BindingSource binding)
		{
			if (binding == null)
			{
				return;
			}

			bool isSlot11 = string.Equals(actionNameKey, "inpActInventorySlot11Name", StringComparison.Ordinal);
			bool isSlot12 = string.Equals(actionNameKey, "inpActInventorySlot12Name", StringComparison.Ordinal);
			if (!isSlot11 && !isSlot12)
			{
				return;
			}

			if (!(binding is KeyBindingSource keyBinding))
			{
				return;
			}

			try
			{
				KeyCombo combo = keyBinding.Control;
				if (!TryExtractComboState(combo, out int includeSize, out ulong includeData, out int excludeSize, out ulong excludeData))
				{
					return;
				}

				Dictionary<string, string> map = LoadSlotBindingMap();
				string slotKey = isSlot11 ? "slot11" : "slot12";
				map[slotKey] = $"{includeSize}:{includeData}:{excludeSize}:{excludeData}";
				SaveSlotBindingMap(map);
				Console.WriteLine($"Toolbelt12Slots: Stored fallback binding for {slotKey}.");
			}
			catch (Exception ex)
			{
				Console.WriteLine($"Toolbelt12Slots: PersistSlotBindingFromReceived failed key={actionNameKey}: {ex}");
			}
		}

		public static void PersistCurrentSlotFallbacks(PlayerActionsLocal actions)
		{
			if (actions == null)
			{
				return;
			}

			PlayerAction slot11 = ResolveRuntimeSlotAction(actions, slot11: true);
			PlayerAction slot12 = ResolveRuntimeSlotAction(actions, slot11: false);
			PersistSlotBindingFromAction(slot11, slot11: true);
			PersistSlotBindingFromAction(slot12, slot11: false);
		}

		private static void PersistSlotBindingFromAction(PlayerAction action, bool slot11)
		{
			if (action == null)
			{
				return;
			}

			KeyBindingSource keyBinding = null;
			foreach (BindingSource binding in action.Bindings)
			{
				if (binding is KeyBindingSource key)
				{
					keyBinding = key;
					break;
				}
			}

			if (keyBinding == null)
			{
				return;
			}

			KeyCombo combo = keyBinding.Control;
			if (!TryExtractComboState(combo, out int includeSize, out ulong includeData, out int excludeSize, out ulong excludeData))
			{
				return;
			}

			Dictionary<string, string> map = LoadSlotBindingMap();
			string slotKey = slot11 ? "slot11" : "slot12";
			map[slotKey] = $"{includeSize}:{includeData}:{excludeSize}:{excludeData}";
			SaveSlotBindingMap(map);
		}

		private static void TryRestoreStoredSlotBinding(PlayerAction targetAction, bool slot11)
		{
			if (targetAction == null)
			{
				return;
			}

			try
			{
				// Check if bindings are still intact. After GameOptionsControls.Load(), InControl's
				// Reset() clears all bindings from dynamically-added actions, leaving them with zero
				// bindings. In that case TryExtractActionKeyCombo returns false.
				bool hasExistingBindings = TryExtractActionKeyCombo(targetAction, out KeyCombo currentCombo, out _, out _);

				Dictionary<string, string> map = LoadSlotBindingMap();
				if (map.TryGetValue(slot11 ? "slot11" : "slot12", out string storedValue) && !string.IsNullOrWhiteSpace(storedValue))
				{
					string[] parts = storedValue.Split(':');
					if (parts.Length == 4
						&& int.TryParse(parts[0], out int includeSize)
						&& ulong.TryParse(parts[1], out ulong includeData)
						&& int.TryParse(parts[2], out int excludeSize)
						&& ulong.TryParse(parts[3], out ulong excludeData))
					{
						// If we have existing bindings, check if they already match the stored combo.
						if (hasExistingBindings)
						{
							KeyCombo combo = new KeyCombo(new Key[0]);
							object boxed = combo;
							KeyComboIncludeSizeField?.SetValue(boxed, includeSize);
							KeyComboIncludeDataField?.SetValue(boxed, includeData);
							KeyComboExcludeSizeField?.SetValue(boxed, excludeSize);
							KeyComboExcludeDataField?.SetValue(boxed, excludeData);
							combo = (KeyCombo)boxed;

							if (AreCombosEqual(currentCombo, combo))
							{
								return;
							}
						}

						// Build the stored combo and apply it.
						KeyCombo restoreCombo = new KeyCombo(new Key[0]);
						object restoreBoxed = restoreCombo;
						KeyComboIncludeSizeField?.SetValue(restoreBoxed, includeSize);
						KeyComboIncludeDataField?.SetValue(restoreBoxed, includeData);
						KeyComboExcludeSizeField?.SetValue(restoreBoxed, excludeSize);
						KeyComboExcludeDataField?.SetValue(restoreBoxed, excludeData);
						restoreCombo = (KeyCombo)restoreBoxed;

						List<BindingSource> remove = new List<BindingSource>();
						foreach (BindingSource b in targetAction.Bindings)
						{
							if (b is KeyBindingSource)
							{
								remove.Add(b);
							}
						}
						for (int i = 0; i < remove.Count; i++)
						{
							targetAction.RemoveBinding(remove[i]);
						}

						targetAction.AddBinding(new KeyBindingSource(restoreCombo));
						Console.WriteLine($"Toolbelt12Slots: Restored fallback binding for {(slot11 ? "slot11" : "slot12")}.");
						return;
					}
				}

				// No stored fallback binding. If Load() cleared the action's bindings, re-apply
				// the default so the key still works on first startup.
				if (!hasExistingBindings)
				{
					if (slot11)
					{
						targetAction.AddDefaultBinding(Key.Minus);
					}
					else
					{
						targetAction.AddDefaultBinding(Key.Equals);
					}
					Console.WriteLine($"Toolbelt12Slots: Re-applied default binding for {(slot11 ? "slot11" : "slot12")} after load reset.");
				}
			}
			catch (Exception ex)
			{
				Console.WriteLine($"Toolbelt12Slots: TryRestoreStoredSlotBinding failed slot11={slot11}: {ex}");
			}
		}

		private static bool TryExtractComboState(KeyCombo combo, out int includeSize, out ulong includeData, out int excludeSize, out ulong excludeData)
		{
			includeSize = 0;
			includeData = 0;
			excludeSize = 0;
			excludeData = 0;

			try
			{
				object boxed = combo;
				includeSize = (int)(KeyComboIncludeSizeField?.GetValue(boxed) ?? 0);
				includeData = (ulong)(KeyComboIncludeDataField?.GetValue(boxed) ?? 0UL);
				excludeSize = (int)(KeyComboExcludeSizeField?.GetValue(boxed) ?? 0);
				excludeData = (ulong)(KeyComboExcludeDataField?.GetValue(boxed) ?? 0UL);
				return includeSize > 0;
			}
			catch
			{
				return false;
			}
		}

		private static bool TryExtractActionKeyCombo(PlayerAction action, out KeyCombo combo, out int includeSize, out ulong includeData)
		{
			combo = default(KeyCombo);
			includeSize = 0;
			includeData = 0;

			if (action == null)
			{
				return false;
			}

			foreach (BindingSource binding in action.Bindings)
			{
				if (binding is KeyBindingSource keyBinding)
				{
					combo = keyBinding.Control;
					if (TryExtractComboState(combo, out includeSize, out includeData, out _, out _))
					{
						return true;
					}
				}
			}

			return false;
		}

		private static bool AreCombosEqual(KeyCombo a, KeyCombo b)
		{
			if (!TryExtractComboState(a, out int aIncludeSize, out ulong aIncludeData, out int aExcludeSize, out ulong aExcludeData))
			{
				return false;
			}

			if (!TryExtractComboState(b, out int bIncludeSize, out ulong bIncludeData, out int bExcludeSize, out ulong bExcludeData))
			{
				return false;
			}

			return aIncludeSize == bIncludeSize
				&& aIncludeData == bIncludeData
				&& aExcludeSize == bExcludeSize
				&& aExcludeData == bExcludeData;
		}

		private static Dictionary<string, string> LoadSlotBindingMap()
		{
			Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
			if (!File.Exists(SlotBindingStorePath))
			{
				return map;
			}

			foreach (string line in File.ReadAllLines(SlotBindingStorePath))
			{
				if (string.IsNullOrWhiteSpace(line))
				{
					continue;
				}
				int idx = line.IndexOf('=');
				if (idx <= 0)
				{
					continue;
				}
				map[line.Substring(0, idx).Trim()] = line.Substring(idx + 1).Trim();
			}

			return map;
		}

		private static void SaveSlotBindingMap(Dictionary<string, string> map)
		{
			string dir = Path.GetDirectoryName(SlotBindingStorePath);
			if (!string.IsNullOrEmpty(dir))
			{
				Directory.CreateDirectory(dir);
			}

			File.WriteAllLines(SlotBindingStorePath, map.Select(kvp => kvp.Key + "=" + kvp.Value).ToArray());
		}

		private static bool ActionHasBindings(PlayerAction action)
		{
			if (action == null)
			{
				return false;
			}

			foreach (BindingSource binding in action.Bindings)
			{
				if (binding != null)
				{
					return true;
				}
			}

			return false;
		}

	}

	// 3.0-3.2 only. 3.3 removed these getters and sizes the belt from ToolbeltConfig.
	[HarmonyPatch]
	public class Patch_Inventory_PUBLIC_SLOTS_PLAYMODE
	{
		public static bool Prepare()
		{
			return !V3GameVersion.UseV33Toolbelt
				&& AccessTools.PropertyGetter(typeof(Inventory), "PUBLIC_SLOTS_PLAYMODE") != null;
		}

		public static MethodBase TargetMethod()
		{
			return AccessTools.PropertyGetter(typeof(Inventory), "PUBLIC_SLOTS_PLAYMODE");
		}

		public static bool Prefix(ref int __result)
		{
			__result = ToolbeltConstants.PlayerSlots;
			return false;
		}
	}

	// Changes the toolbelt slot offset on older game versions, so 12 slots fit.
	[HarmonyPatch]
	public class Patch_Inventory_SHIFT_KEY_SLOT_OFFSET
	{
		public static bool Prepare()
		{
			return !V3GameVersion.UseV33Toolbelt
				&& AccessTools.PropertyGetter(typeof(Inventory), "SHIFT_KEY_SLOT_OFFSET") != null;
		}

		public static MethodBase TargetMethod()
		{
			return AccessTools.PropertyGetter(typeof(Inventory), "SHIFT_KEY_SLOT_OFFSET");
		}

		public static bool Prefix(ref int __result)
		{
			__result = ToolbeltConstants.PlayerSlots;
			return false;
		}
	}

	// 3.3 creates the player inventory from ToolbeltConfig. Set the play-mode bar to 12 first.
	[HarmonyPatch]
	public class Patch_EntityPlayer_InitInventory
	{
		public static bool Prepare()
		{
			return V3GameVersion.UseV33Toolbelt
				&& AccessTools.Method(typeof(EntityPlayer), "InitInventory") != null;
		}

		public static MethodBase TargetMethod()
		{
			return AccessTools.Method(typeof(EntityPlayer), "InitInventory");
		}

		public static void Prefix()
		{
			ToolbeltV33.ApplyPlayModeSlots();
		}
	}

	// Makes sure the extra slot actions exist before the game checks slot key presses.
	[HarmonyPatch(typeof(PlayerActionsLocal), "get_InventorySlotWasPressed")]
	public class Patch_PlayerActionsLocal_get_InventorySlotWasPressed
	{
		public static void Prefix(PlayerActionsLocal __instance)
		{
			if (__instance == null)
			{
				return;
			}

			ToolbeltExtendedActions.EnsureInstalled(__instance);
		}
	}

	// Adds the extra slot key actions after vanilla creates its actions.
	[HarmonyPatch(typeof(PlayerActionsLocal), "CreateActions")]
	public class Patch_PlayerActionsLocal_CreateActions
	{
		[HarmonyPriority(Priority.Last)]
		public static void Postfix(PlayerActionsLocal __instance)
		{
			ToolbeltExtendedActions.EnsureInstalled(__instance);
		}
	}

	// Adds the extra slot key actions when the player actions object is built.
	[HarmonyPatch(typeof(PlayerActionsLocal), MethodType.Constructor)]
	public class Patch_PlayerActionsLocal_Ctor
	{
		[HarmonyPriority(Priority.Last)]
		public static void Postfix(PlayerActionsLocal __instance)
		{
			ToolbeltExtendedActions.EnsureInstalled(__instance);
		}
	}

	// Adds the extra slot keys to the controls options screen.
	[HarmonyPatch(typeof(XUiC_OptionsControls), "createControlsEntries")]
	public class Patch_XUiC_OptionsControls_createControlsEntries
	{
		[HarmonyPriority(Priority.First)]
		public static void Prefix(XUiC_OptionsControls __instance)
		{
			PlayerActionsLocal actions = __instance?.xui?.playerUI?.playerInput;
			ToolbeltExtendedActions.EnsureInstalled(actions);
		}
	}

	// Adds the extra slot keys to the controller options screen.
	[HarmonyPatch(typeof(XUiC_OptionsController), "createControlsEntries")]
	public class Patch_XUiC_OptionsController_createControlsEntries
	{
		[HarmonyPriority(Priority.First)]
		public static void Prefix(PlayerActionsBase ___actionSetInGame)
		{
			ToolbeltExtendedActions.EnsureInstalled(___actionSetInGame as PlayerActionsLocal);
		}
	}


	// Saves the extra slot key bindings with the game's controls.
	[HarmonyPatch(typeof(GameOptionsControls), "Save")]
	public class Patch_GameOptionsControls_Save
	{
		[HarmonyPrefix]
		public static void Prefix()
		{
			PlayerActionsLocal local = ToolbeltExtendedActions.TryGetLocalActionsFromPlatformInput();
			ToolbeltExtendedActions.EnsureInstalled(local);
		}

		[HarmonyPostfix]
		public static void Postfix()
		{
			PlayerActionsLocal local = ToolbeltExtendedActions.TryGetLocalActionsFromPlatformInput();
			ToolbeltExtendedActions.EnsureInstalled(local);
			ToolbeltExtendedActions.PersistCurrentSlotFallbacks(local);
		}
	}

	// Marks that controls are loading, so the extra slot bindings load right.
	[HarmonyPatch(typeof(GameOptionsControls), "Load")]
	public class Patch_GameOptionsControls_Load
	{
		internal static bool IsRunningLoadControls;

		[HarmonyPrefix]
		public static void Prefix()
		{
			IsRunningLoadControls = true;
			PlayerActionsLocal local = ToolbeltExtendedActions.TryGetLocalActionsFromPlatformInput();
			ToolbeltExtendedActions.EnsureInstalled(local);
		}

		[HarmonyPostfix]
		public static void Postfix()
		{
			try
			{
				PlayerActionsLocal local = ToolbeltExtendedActions.TryGetLocalActionsFromPlatformInput();
				if (local != null)
				{
					// After GameOptionsControls.Load(), InControl's PlayerActionSet.Load() calls
					// Reset() which destroys all dynamically-added PlayerAction objects and re-creates
					// only those that were in the serialized save data. Our extended slot 11/12
					// were never in that data, so they got removed from the action set's internal
					// tracking. The old PlayerAction references stored in InstalledBySet are now
					// stale (orphaned objects not receiving input).
					//
					// However, the stale objects were NOT removed from local.InventoryActions.
					// If we just null the cached refs and create new actions, the InventoryActions
					// list ends up with stale orphans at indices 10-11 followed by fresh actions
					// at 12-13. InventorySlotWasPressed returns index 10-11, hitting the dead orphans.
					//
					// So we must first purge the stale objects from InventoryActions and
					// ControllerRebindableActions, then null the refs so fresh actions are created.
					var installed = ToolbeltExtendedActions.GetInstalledActions(local);
					if (installed != null)
					{
						if (installed.Slot11 != null)
						{
							local.InventoryActions.Remove(installed.Slot11);
							ToolbeltExtendedActions.RemoveFromRebindableList(local, installed.Slot11);
						}
						if (installed.Slot12 != null)
						{
							local.InventoryActions.Remove(installed.Slot12);
							ToolbeltExtendedActions.RemoveFromRebindableList(local, installed.Slot12);
						}
						installed.Slot11 = null;
						installed.Slot12 = null;
					}
					ToolbeltExtendedActions.EnsureInstalled(local);
				}
			}
			finally
			{
				IsRunningLoadControls = false;
			}
		}
	}

	// Saves an extra slot key right after the player binds it.
	[HarmonyPatch(typeof(XUiC_OptionsControlsNewBinding), "onBindingReceived")]
	public class Patch_XUiC_OptionsControlsNewBinding_onBindingReceived
	{
		[HarmonyPostfix]
		public static void Postfix(XUiC_OptionsControlsNewBinding __instance, PlayerAction _action, BindingSource _binding, bool ___forController, bool __result)
		{
			string key = ToolbeltExtendedActions.GetActionNameKeyForDebug(_action);

			if (!__result)
			{
				return;
			}

			ToolbeltExtendedActions.PersistSlotBindingFromReceived(key, _binding);
		}
	}

	// Make the creative-mode trash can "Clear Toolbelt" button also clear slots 11 and 12.
	// Vanilla EmptyToolbelt(start, end) uses exclusive end index, and the button originally
	// hardcodes EmptyToolbelt(0, 10) which only covers indices 0..9 (toolbelt slots 1..10).
	// This postfix extends the clear to cover slots 11 (index 10) and 12 (index 11).
	// 3.0-3.2 clear button hardcodes slots 0..9. 3.3 clears one bar using ToolbeltConfig.SlotsPerBar.
	[HarmonyPatch]
	public class Patch_XUiC_ToolbeltWindow_BtnClearInventory1_OnPress
	{
		public static bool Prepare()
		{
			return !V3GameVersion.UseV33Toolbelt
				&& AccessTools.Method(typeof(XUiC_ToolbeltWindow), "BtnClearInventory1_OnPress") != null;
		}

		public static MethodBase TargetMethod()
		{
			return AccessTools.Method(typeof(XUiC_ToolbeltWindow), "BtnClearInventory1_OnPress");
		}

		[HarmonyPostfix]
		public static void Postfix(XUiC_ToolbeltWindow __instance)
		{
			if (__instance?.xui?.playerUI?.entityPlayer != null)
			{
				__instance.xui.playerUI.entityPlayer.EmptyToolbelt(10, 12);
			}
		}
	}

}
