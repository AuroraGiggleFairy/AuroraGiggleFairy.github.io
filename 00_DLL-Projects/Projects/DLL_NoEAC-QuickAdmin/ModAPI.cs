using System.Collections.Generic;
using Audio;
using HarmonyLib;
using UnityEngine;

// Quick Admin: hotkeys that let an admin toggle god mode and other admin helpers, and hold entities still.
public class QuickAdminInit : IModApi
{
	public void InitMod(Mod _modInstance)
	{
		new Harmony("agf.quickadmin").PatchAll();
		ModEvents.PlayerSpawnedInWorld.RegisterHandler(OnPlayerSpawned);
		Log.Out("[QuickAdmin] Loaded. Left Alt + Numpad * switches between all on and all off. Admin only.");
	}

	private static void OnPlayerSpawned(ref ModEvents.SPlayerSpawnedInWorldData data)
	{
		if (data.ClientInfo != null)
		{
			return;
		}

		RespawnType respawnType = data.RespawnType;
		if (respawnType != RespawnType.NewGame && respawnType != RespawnType.LoadedGame && respawnType != RespawnType.EnterMultiplayer && respawnType != RespawnType.JoinMultiplayer)
		{
			return;
		}

		Patch_QuickAdminHotkey.ResetForNextLoad();
	}
}

// Checks the Quick Admin hotkeys each frame, since key presses can only be read in an update loop.
[HarmonyPatch(typeof(PlayerMoveController), "Update")]
public static class Patch_QuickAdminHotkey
{
	private static bool _allOn;

	public static void Postfix(PlayerMoveController __instance)
	{
		if (__instance == null)
		{
			return;
		}

		EntityPlayerLocal player = __instance.entityPlayerLocal;
		bool hotkey = Input.GetKey(KeyCode.LeftAlt) && Input.GetKeyDown(KeyCode.KeypadMultiply);
		if (hotkey && CanUseAdminKeys(player, __instance.windowManager))
		{
			if (!player.IsAdmin)
			{
				GameManager.ShowTooltip(player, Localization.Get("agfQuickAdminDenied"));
			}
			else
			{
				_allOn = !_allOn;
				ApplyPreset(player, _allOn);
				GameManager.ShowTooltip(player, Localization.Get(_allOn ? "agfQuickAdminOn" : "agfQuickAdminOff"));
				Log.Out("[QuickAdmin] " + (_allOn ? "All on" : "All off") + " for entity " + player.entityId);
			}
		}

		if (CanUseAdminKeys(player, __instance.windowManager) && player.IsAdmin)
		{
			ApplyAdminKeysVanillaSkipped(player, __instance);
		}

		SyncAiHoldToStopPref(player);
	}

	private static bool CanUseAdminKeys(EntityPlayerLocal player, GUIWindowManager windows)
	{
		GameManager gameManager = GameManager.Instance;
		if (player == null || gameManager == null || gameManager.gameStateManager == null || !gameManager.gameStateManager.IsGameStarted())
		{
			return false;
		}

		if (GameStats.GetInt(EnumGameStats.GameState) != 1)
		{
			return false;
		}

		return windows == null || !windows.IsInputActive();
	}

	private static void ApplyAdminKeysVanillaSkipped(EntityPlayerLocal player, PlayerMoveController move)
	{
		PlayerActionsLocal input = move.playerInput;
		if (input == null)
		{
			return;
		}

		bool debugMenu = GamePrefs.GetBool(EnumGamePrefs.DebugMenuEnabled);
		bool godKeyWorks = debugMenu || !GameStats.GetBool(EnumGameStats.IsPlayerDamageEnabled);
		bool flyKeyWorks = debugMenu || GamePrefs.GetBool(EnumGamePrefs.CreativeMenuEnabled) || GameStats.GetBool(EnumGameStats.IsFlyingEnabled);
		bool creativeKeyWorks = GameStats.GetBool(EnumGameStats.IsCreativeMenuEnabled) || GamePrefs.GetBool(EnumGamePrefs.CreativeMenuEnabled);
		if (!debugMenu && !Input.GetKey(KeyCode.LeftAlt) && input.AiFreeze.WasPressed && !GameManager.Instance.IsEditMode())
		{
			Manager.PlayButtonClick();
			if (InputUtils.ControlKeyPressed)
			{
				EAIManager.ToggleAnimFreeze();
				SetBuff(player, "buffShowAnimationDisabled", EAIManager.isAnimFreeze);
			}
			else if (InputUtils.ShiftKeyPressed)
			{
				player.SetIgnoredByAI(!player.IsIgnoredByAI());
			}
			else
			{
				ApplyEnemyAi(player, !GamePrefs.GetBool(EnumGamePrefs.DebugStopEnemiesMoving));
			}
		}

		if (!godKeyWorks && input.God.WasPressed)
		{
			Manager.PlayButtonClick();
			if (InputUtils.ShiftKeyPressed)
			{
				if (move.teleportPlayer != null)
				{
					move.teleportPlayer();
				}
			}
			else if (move.toggleGodMode != null)
			{
				move.toggleGodMode();
			}
		}

		if (!flyKeyWorks && input.Fly.WasPressed)
		{
			Manager.PlayButtonClick();
			player.IsFlyMode.Value = !player.IsFlyMode.Value;
		}

		if (!godKeyWorks && input.Invisible.WasPressed)
		{
			Manager.PlayButtonClick();
			player.IsSpectator = !player.IsSpectator;
		}

		if (!creativeKeyWorks && input.PermanentActions != null && input.PermanentActions.Creative.WasPressed)
		{
			player.AimingGun = false;
			GamePrefs.Set(EnumGamePrefs.CreativeMenuEnabled, true);
			XUiC_WindowSelector.OpenSelectorAndWindow(player, "creative");
		}

		World world = GameManager.Instance.World;
		if (!debugMenu && !InputUtils.ShiftKeyPressed && world != null && !world.IsRemote())
		{
			float timeScale = Time.timeScale;
			if (Input.GetKeyDown(KeyCode.KeypadEnter))
			{
				timeScale = (!(timeScale > 0f)) ? 1f : 0f;
			}

			if (Input.GetKeyDown(KeyCode.KeypadMinus))
			{
				timeScale = Mathf.Max(timeScale - 0.05f, 0f);
			}

			if (Input.GetKeyDown(KeyCode.KeypadPlus))
			{
				timeScale = Mathf.Min(timeScale + 0.05f, 2f);
			}

			if (timeScale != Time.timeScale)
			{
				Time.timeScale = timeScale;
				Log.Out("Time scale {0}", timeScale.ToCultureInvariantString());
				Manager.PlayButtonClick();
			}
		}
	}

	private static void SyncAiHoldToStopPref(EntityPlayerLocal player)
	{
		bool stopped = GamePrefs.GetBool(EnumGamePrefs.DebugStopEnemiesMoving);
		if (stopped == QuickAdminFreeze.Held)
		{
			return;
		}

		ApplyEnemyAi(player, stopped);
	}

	public static void ResetForNextLoad()
	{
		if (!_allOn)
		{
			return;
		}

		GameManager gameManager = GameManager.Instance;
		EntityPlayerLocal player = null;
		if (gameManager != null)
		{
			player = gameManager.myEntityPlayerLocal;
			if (player == null && gameManager.World != null)
			{
				player = gameManager.World.GetPrimaryPlayer();
			}
		}
		if (player != null)
		{
			ApplyPreset(player, false);
		}
		else
		{
			GamePrefs.Set(EnumGamePrefs.DebugMenuEnabled, false);
			GamePrefs.Set(EnumGamePrefs.CreativeMenuEnabled, false);
			ApplyEnemyAi(null, false);
			SetClockPaused(false);
		}

		_allOn = false;
		Log.Out("[QuickAdmin] Reset to off for the next game load.");
	}

	private static void ApplyPreset(EntityPlayerLocal player, bool allOn)
	{
		GamePrefs.Set(EnumGamePrefs.DebugMenuEnabled, allOn);
		GamePrefs.Set(EnumGamePrefs.CreativeMenuEnabled, allOn);
		SetGod(player, allOn);
		ApplyEnemyAi(player, allOn);
		SetClockPaused(allOn);
		if (allOn)
		{
			SetClearDay();
		}
	}

	private static void ApplyEnemyAi(EntityPlayerLocal player, bool stopped)
	{
		SetEnemyAiStopped(stopped);
		QuickAdminFreeze.Held = stopped;
		SetBuff(player, "buffShowAIDisabled", stopped);
	}

	private static void SetBuff(EntityPlayerLocal player, string buff, bool on)
	{
		if (player == null || player.Buffs == null)
		{
			return;
		}

		if (on)
		{
			if (!player.Buffs.HasBuff(buff))
			{
				player.Buffs.AddBuff(buff);
			}
		}
		else if (player.Buffs.HasBuff(buff))
		{
			player.Buffs.RemoveBuff(buff);
		}
	}

	private static void SetGod(EntityPlayerLocal player, bool allOn)
	{
		player.bEntityAliveFlagsChanged = true;
		if (allOn)
		{
			if (!player.IsGodMode.Value)
			{
				player.IsGodMode.Value = true;
				player.IsNoCollisionMode.Value = true;
				if (player.Buffs != null)
				{
					player.Buffs.AddBuff("god");
				}
			}

			player.IsFlyMode.Value = false;
			return;
		}

		if (!player.IsGodMode.Value)
		{
			return;
		}

		player.IsGodMode.Value = false;
		player.IsNoCollisionMode.Value = false;
		player.IsFlyMode.Value = false;
		World world = GameManager.Instance != null ? GameManager.Instance.World : null;
		bool keepGodBuff = world != null && world.IsEditor();
		if (!keepGodBuff && GameModeCreative.TypeName.Equals(GamePrefs.GetString(EnumGamePrefs.GameMode)))
		{
			keepGodBuff = true;
		}

		if (!keepGodBuff && player.Buffs != null)
		{
			player.Buffs.RemoveBuff("god");
		}
	}

	private static int _savedTimeRate;
	private static bool _haveSavedTimeRate;

	private static void SetClockPaused(bool paused)
	{
		if (paused)
		{
			if (!_haveSavedTimeRate)
			{
				_savedTimeRate = GameStats.GetInt(EnumGameStats.TimeOfDayIncPerSec);
				_haveSavedTimeRate = true;
			}

			if (GameStats.GetInt(EnumGameStats.TimeOfDayIncPerSec) != 0)
			{
				GameStats.Set(EnumGameStats.TimeOfDayIncPerSec, 0);
			}

			return;
		}

		if (!_haveSavedTimeRate)
		{
			return;
		}

		if (GameStats.GetInt(EnumGameStats.TimeOfDayIncPerSec) == 0)
		{
			GameStats.Set(EnumGameStats.TimeOfDayIncPerSec, _savedTimeRate);
		}

		_haveSavedTimeRate = false;
	}

	private static void SetClearDay()
	{
		WeatherManager weather = WeatherManager.Instance;
		if (weather == null || weather.biomeWeather == null)
		{
			return;
		}

		WeatherManager.needToReUpdateWeatherSpectrums = true;
		for (int i = 0; i < weather.biomeWeather.Count; i++)
		{
			SetBiomeClearDay(weather.biomeWeather[i]);
		}

		weather.SendPackages();
	}

	private static void SetBiomeClearDay(WeatherManager.BiomeWeather biome)
	{
		if (biome == null || biome.biomeDefinition == null)
		{
			return;
		}

		if (!biome.biomeDefinition.WeatherRandomize("default"))
		{
			List<BiomeDefinition.WeatherGroup> groups = biome.biomeDefinition.weatherGroups;
			for (int i = 0; groups != null && i < groups.Count; i++)
			{
				if (groups[i].stormLevel == 0)
				{
					biome.biomeDefinition.SelectWeatherGroup(i);
					break;
				}
			}
		}

		biome.SetWeather("default");
		if (biome.parameters != null)
		{
			for (int i = 0; i < biome.parameters.Length; i++)
			{
				biome.parameters[i].value = biome.parameters[i].target;
				if (biome.parameterFinals != null && i < biome.parameterFinals.Length)
				{
					biome.parameterFinals[i] = biome.parameters[i].target;
				}
			}
		}

		ApplyClearDayRain(biome);
		if (biome.biomeDefinition.currentWeatherGroup != null)
		{
			biome.nextRandWorldTime = WeatherManager.worldTime + biome.biomeDefinition.currentWeatherGroup.duration;
		}

		biome.stormState = 0;
		biome.remainingSeconds = 0;
		if (biome.stormWorldTime > WeatherManager.worldTime)
		{
			return;
		}

		float frequency = World.StormFrequency;
		if (frequency <= 0f)
		{
			return;
		}

		biome.biomeDefinition.WeatherGetDuration("storm", out Vector2i delay);
		int wait = delay.x;
		if (delay.y > delay.x)
		{
			wait = UnityEngine.Random.Range(delay.x, delay.y + 1);
		}

		biome.stormWorldTime = WeatherManager.worldTime + (int)(wait / frequency);
	}

	private static void ApplyClearDayRain(WeatherManager.BiomeWeather biome)
	{
		if (biome.parameters == null || biome.parameters.Length < 2)
		{
			return;
		}

		float precipitation = biome.parameters[1].value;
		float temperature = biome.parameters[0].value;
		float amount = (precipitation * 0.01f - 0.3f) / 0.7f;
		if (amount < 0f)
		{
			amount = 0f;
		}

		if (temperature > 32f)
		{
			biome.rainParam.Set(amount);
			biome.snowFallParam.Set(0f);
			return;
		}

		biome.rainParam.Set(0f);
		biome.snowFallParam.Set(amount);
	}

	private static bool _savedSpawnEnemies;
	private static bool _savedEnemySpawnMode;
	private static bool _savedFactorySpawn;
	private static bool _haveSavedSpawn;

	private static void SetEnemyAiStopped(bool stopped)
	{
		ConnectionManager manager = SingletonMonoBehaviour<ConnectionManager>.Instance;
		if (manager != null && manager.IsClient)
		{
			string command = stopped ? "sg DebugStopEnemiesMoving true" : "sg DebugStopEnemiesMoving false";
			manager.SendToServer(NetPackageManager.GetPackage<NetPackageConsoleCmdServer>().Setup(command));
		}

		GamePrefs.Set(EnumGamePrefs.DebugStopEnemiesMoving, stopped);
		if (stopped)
		{
			if (!_haveSavedSpawn)
			{
				_savedSpawnEnemies = GameStats.GetBool(EnumGameStats.IsSpawnEnemies);
				_savedEnemySpawnMode = GameStats.GetBool(EnumGameStats.EnemySpawnMode);
				_savedFactorySpawn = EntityFactory.EnemySpawnMode;
				_haveSavedSpawn = true;
			}

			GameStats.Set(EnumGameStats.IsSpawnEnemies, false);
			GameStats.Set(EnumGameStats.EnemySpawnMode, false);
			EntityFactory.EnemySpawnMode = false;
			return;
		}

		if (!_haveSavedSpawn)
		{
			return;
		}

		GameStats.Set(EnumGameStats.IsSpawnEnemies, _savedSpawnEnemies);
		GameStats.Set(EnumGameStats.EnemySpawnMode, _savedEnemySpawnMode);
		EntityFactory.EnemySpawnMode = _savedFactorySpawn;
		_haveSavedSpawn = false;
	}
}

public static class QuickAdminFreeze
{
	public static bool Held;

	public static bool ShouldHold(EntityAlive entity)
	{
		if (!Held || entity == null || entity.IsDead())
		{
			return false;
		}

		return !(entity is EntityPlayer) && !(entity is EntityDrone) && !(entity is EntityTrader);
	}

	public static void Hold(EntityAlive entity)
	{
		entity.moveDirection = Vector3.zero;
		entity.motion = Vector3.zero;
		entity.accumulatedRootMotion = Vector3.zero;
		entity.speedModifier = 0f;
		entity.SetAttackTarget(null, 0);
		if (entity.navigator != null)
		{
			entity.navigator.SetPath(null, 0f);
		}
	}
}

// Resets Quick Admin toggles when leaving a world, so they don't carry into the next game.
[HarmonyPatch(typeof(GameManager), nameof(GameManager.SaveAndCleanupWorld))]
public static class Patch_QuickAdminResetOnLeave
{
	public static void Prefix()
	{
		Patch_QuickAdminHotkey.ResetForNextLoad();
	}
}

// Holds a frozen entity still during its live update, so Quick Admin freeze works.
[HarmonyPatch(typeof(EntityAlive), nameof(EntityAlive.OnUpdateLive))]
public static class Patch_QuickAdminHoldLive
{
	public static void Prefix(EntityAlive __instance)
	{
		if (QuickAdminFreeze.ShouldHold(__instance))
		{
			QuickAdminFreeze.Hold(__instance);
		}
	}

	public static void Postfix(EntityAlive __instance)
	{
		if (QuickAdminFreeze.ShouldHold(__instance))
		{
			QuickAdminFreeze.Hold(__instance);
		}
	}
}

// Stops root motion on frozen entities, so their animations can't move them.
[HarmonyPatch(typeof(EntityAlive), nameof(EntityAlive.NotifyRootMotion))]
public static class Patch_QuickAdminHoldRootMotion
{
	public static bool Prefix(EntityAlive __instance)
	{
		return !QuickAdminFreeze.ShouldHold(__instance);
	}
}

// Skips AI tasks on frozen entities, so they don't act while held.
[HarmonyPatch(typeof(EntityAlive), "updateTasks")]
public static class Patch_QuickAdminHoldTasks
{
	public static bool Prefix(EntityAlive __instance)
	{
		if (!QuickAdminFreeze.ShouldHold(__instance))
		{
			return true;
		}

		QuickAdminFreeze.Hold(__instance);
		return false;
	}
}
