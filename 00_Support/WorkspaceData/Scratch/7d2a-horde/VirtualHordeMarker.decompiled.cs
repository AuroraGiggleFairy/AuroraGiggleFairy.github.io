using System;
using System.Collections.Generic;
using Platform;
using UnityEngine;

public static class VirtualHordeMarker
{
	private sealed class Pin
	{
		public int groupId;

		public int count;

		public Vector3i pos;

		public string theme = "";

		public string state = "";

		public string sentLabel = "";

		public string task = "";

		public bool labelTasks;

		public bool labelDetailed;

		public byte colorTask = byte.MaxValue;
	}

	private sealed class PlayerMarks
	{
		public bool manual;

		public bool dirty;

		public float nextSnapshot;

		public readonly Dictionary<int, Pin> pins = new Dictionary<int, Pin>();

		public readonly List<int> changed = new List<int>();

		public readonly List<int> removed = new List<int>();

		public float nextPush;
	}

	public sealed class HordeMarkWaypoint : Waypoint
	{
		public int groupId;

		public byte colorTask = 254;

		public HordeMarkWaypoint()
		{
			base.IsSaved = false;
		}
	}

	public const string Icon = "ui_game_symbol_zombie";

	public const string NavClass = "waypoint";

	private static readonly Color DefaultColor = new Color(0.92f, 0.28f, 0.12f);

	private static readonly Dictionary<int, PlayerMarks> byPlayer = new Dictionary<int, PlayerMarks>();

	private static readonly List<VirtualHordeManager.Group> groupScratch = new List<VirtualHordeManager.Group>(128);

	private static readonly List<Pin> sendScratch = new List<Pin>(64);

	private static readonly List<int> removeScratch = new List<int>(32);

	private static readonly HashSet<int> keepScratch = new HashSet<int>();

	private static float nextRefresh;

	private const int HeldNone = 0;

	private const int HeldClear = 1;

	private const int HeldReplace = 2;

	private const int HeldPatch = 3;

	private static int heldMode;

	private static List<VirtualHordeMarkerPin> heldPins = new List<VirtualHordeMarkerPin>(32);

	private static List<int> heldRemoved = new List<int>(16);

	public static bool DetailedLabels { get; private set; }

	public static Color TaskColor(byte task)
	{
		//IL_0034: Unknown result type (might be due to invalid IL or missing references)
		//IL_0039: Unknown result type (might be due to invalid IL or missing references)
		//IL_0068: Unknown result type (might be due to invalid IL or missing references)
		//IL_006d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0082: Unknown result type (might be due to invalid IL or missing references)
		//IL_0087: Unknown result type (might be due to invalid IL or missing references)
		//IL_0099: Unknown result type (might be due to invalid IL or missing references)
		//IL_009e: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b0: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b5: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c7: Unknown result type (might be due to invalid IL or missing references)
		//IL_00cc: Unknown result type (might be due to invalid IL or missing references)
		//IL_004e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0053: Unknown result type (might be due to invalid IL or missing references)
		//IL_00de: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e3: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e6: Unknown result type (might be due to invalid IL or missing references)
		//IL_00eb: Unknown result type (might be due to invalid IL or missing references)
		//IL_00f6: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ee: Unknown result type (might be due to invalid IL or missing references)
		//IL_00f3: Unknown result type (might be due to invalid IL or missing references)
		return (Color)(task switch
		{
			0 => DefaultColor, 
			6 => new Color(1f, 0.65f, 0.1f), 
			1 => new Color(0.7f, 0.8f, 0.2f), 
			2 => new Color(1f, 0.1f, 0.1f), 
			3 => new Color(0.2f, 0.75f, 0.75f), 
			4 => new Color(0.6f, 0.4f, 0.2f), 
			5 => new Color(0.85f, 0.2f, 0.6f), 
			7 => new Color(0.5f, 0.7f, 1f), 
			8 => Color.white, 
			_ => DefaultColor, 
		});
	}

	private static void ApplyColor(HordeMarkWaypoint mark, byte task)
	{
		//IL_0017: Unknown result type (might be due to invalid IL or missing references)
		//IL_001c: Unknown result type (might be due to invalid IL or missing references)
		//IL_003b: Unknown result type (might be due to invalid IL or missing references)
		//IL_003c: Unknown result type (might be due to invalid IL or missing references)
		if (mark != null && ((Waypoint)mark).navObject != null)
		{
			Color overrideColor = TaskColor(task);
			((Waypoint)mark).navObject.UseOverrideColor = true;
			((Waypoint)mark).navObject.UseOverrideFontColor = true;
			((Waypoint)mark).navObject.OverrideColor = overrideColor;
			mark.colorTask = task;
		}
	}

	public static bool ShouldAutoMark(EntityPlayer player)
	{
		if ((Object)(object)player == (Object)null || ((Entity)player).IsDead() || !VirtualHordeSettings.Enabled)
		{
			return false;
		}
		return VirtualHordeSettings.AutoMarkHordes;
	}

	public static void SetDetailedLabels(bool on)
	{
		if (DetailedLabels != on)
		{
			DetailedLabels = on;
			InvalidateLabels();
		}
	}

	public static bool ShowTasks()
	{
		return DetailedLabels || VirtualHordeSettings.HordeShowTaskOnMap;
	}

	public static string Label(int groupId, int count, string theme, string state, string task)
	{
		if (string.IsNullOrEmpty(task) || !ShowTasks())
		{
			return Label(groupId, count, theme, state);
		}
		if (DetailedLabels)
		{
			return Label(groupId, count, theme, state) + " task=" + task.ToLowerInvariant();
		}
		return DisplayName(theme) + " (" + count + ") - " + task;
	}

	public static string Label(int groupId, int count, string theme, string state)
	{
		if (DetailedLabels)
		{
			string text = (string.IsNullOrEmpty(theme) ? "regular" : theme);
			string text2 = (string.IsNullOrEmpty(state) ? "virtual" : state);
			return text2 + " #" + groupId + " " + text + " n=" + count;
		}
		string text3 = DisplayName(theme) + " (" + count + ")";
		return state switch
		{
			"defend" => text3 + " defending", 
			"hive" => text3 + " hive", 
			"build" => text3 + " building", 
			_ => text3, 
		};
	}

	private static string DisplayName(string theme)
	{
		if (string.IsNullOrEmpty(theme) || string.Equals(theme, "regular", StringComparison.OrdinalIgnoreCase))
		{
			return "Horde";
		}
		switch (theme.ToLowerInvariant())
		{
		case "dogs":
			return "Dog Pack";
		case "predators":
			return "Predator Pack";
		case "vultures":
			return "Vulture Pack";
		case "ferals":
			return "Feral Horde";
		case "radiated":
			return "Radiated Horde";
		case "cops":
			return "Cop Horde";
		case "workers":
			return "Worker Horde";
		case "hospital":
			return "Hospital Horde";
		case "soldiers":
			return "Soldier Horde";
		default:
			if (theme.Length == 1)
			{
				return theme.ToUpperInvariant() + " Horde";
			}
			return char.ToUpperInvariant(theme[0]) + theme.Substring(1) + " Horde";
		}
	}

	public static void Mark(EntityPlayer player, VirtualHordeManager.Group group)
	{
		if (!((Object)(object)player == (Object)null) && group != null)
		{
			World world = (((Object)(object)GameManager.Instance != (Object)null) ? GameManager.Instance.World : null);
			PlayerMarks playerMarks = MarksFor(((Entity)player).entityId);
			playerMarks.manual = true;
			playerMarks.pins.Clear();
			playerMarks.pins[group.id] = MakePin(world, group);
			Push(player, playerMarks, force: true);
		}
	}

	public static int MarkAll(EntityPlayer player, World world)
	{
		if ((Object)(object)player == (Object)null || world == null)
		{
			return 0;
		}
		PlayerMarks playerMarks = MarksFor(((Entity)player).entityId);
		playerMarks.manual = true;
		playerMarks.pins.Clear();
		VirtualHordeManager.CopyGroups(groupScratch);
		for (int i = 0; i < groupScratch.Count; i++)
		{
			VirtualHordeManager.Group obj = groupScratch[i];
			if (obj != null && !obj.garrison && VirtualHordeMarkerPace.KeepPin(obj.count))
			{
				playerMarks.pins[obj.id] = MakePin(world, obj);
			}
		}
		Push(player, playerMarks, force: true);
		return playerMarks.pins.Count;
	}

	public static void Clear(EntityPlayer player)
	{
		if (!((Object)(object)player == (Object)null))
		{
			byPlayer.Remove(((Entity)player).entityId);
			DeliverClear(player);
		}
	}

	public static void Forget()
	{
		byPlayer.Clear();
	}

	public static void OnGroupRemoved(int groupId)
	{
		if (byPlayer.Count == 0)
		{
			return;
		}
		World val = (((Object)(object)GameManager.Instance != (Object)null) ? GameManager.Instance.World : null);
		List<int> list = null;
		int[] array = new int[byPlayer.Count];
		byPlayer.Keys.CopyTo(array, 0);
		foreach (int num in array)
		{
			if (!byPlayer.TryGetValue(num, out var value) || !value.pins.Remove(groupId) || val == null)
			{
				continue;
			}
			Entity entity = ((WorldBase)val).GetEntity(num);
			EntityPlayer val2 = (EntityPlayer)(object)((entity is EntityPlayer) ? entity : null);
			if ((Object)(object)val2 == (Object)null)
			{
				if (list == null)
				{
					list = new List<int>();
				}
				list.Add(num);
				continue;
			}
			List<int> list2 = new List<int>(1);
			list2.Add(groupId);
			if (!DeliverPatch(val2, null, list2))
			{
				VirtualHordeMarkerPace.NoteOnce(value.removed, groupId);
				value.dirty = true;
				value.nextPush = 0f;
			}
		}
		if (list != null)
		{
			for (int j = 0; j < list.Count; j++)
			{
				byPlayer.Remove(list[j]);
			}
		}
	}

	public static void Follow(World world)
	{
		if (world == null)
		{
			return;
		}
		float time = Time.time;
		if (time < nextRefresh)
		{
			return;
		}
		nextRefresh = VirtualHordeMarkerPace.NextPush(time);
		List<EntityPlayer> players = ((WorldBase)world).GetPlayers();
		for (int i = 0; i < players.Count; i++)
		{
			EntityPlayer val = players[i];
			if ((Object)(object)val == (Object)null)
			{
				continue;
			}
			byPlayer.TryGetValue(((Entity)val).entityId, out var value);
			bool flag = ShouldAutoMark(val);
			if (!flag && (value == null || !value.manual))
			{
				if (value != null)
				{
					Clear(val);
				}
				continue;
			}
			if (value == null)
			{
				value = MarksFor(((Entity)val).entityId);
			}
			if (flag)
			{
				RefreshAuto(world, val, value);
			}
			else
			{
				RefreshManual(world, value);
			}
			bool flag2 = VirtualHordeMarkerPace.SnapshotDue(time, value.nextSnapshot);
			if ((value.dirty || flag2) && (flag2 || VirtualHordeMarkerPace.Due(time, value.nextPush)))
			{
				Push(val, value, flag2);
			}
		}
	}

	public static void Resync(int playerId)
	{
		if (playerId > 0)
		{
			PlayerMarks playerMarks = MarksFor(playerId);
			playerMarks.dirty = true;
			playerMarks.nextPush = 0f;
			playerMarks.nextSnapshot = 0f;
			nextRefresh = 0f;
		}
	}

	private static void RefreshAuto(World world, EntityPlayer player, PlayerMarks marks)
	{
		float autoMarkRadius = VirtualHordeSettings.AutoMarkRadius;
		float num = ((autoMarkRadius > 0f) ? (autoMarkRadius * autoMarkRadius) : 0f);
		VirtualHordeManager.CopyGroups(groupScratch);
		HashSet<int> hashSet = keepScratch;
		hashSet.Clear();
		for (int i = 0; i < groupScratch.Count; i++)
		{
			VirtualHordeManager.Group obj = groupScratch[i];
			if (obj == null || obj.garrison || !VirtualHordeMarkerPace.KeepPin(obj.count))
			{
				continue;
			}
			if (num > 0f)
			{
				float num2 = obj.x - ((Entity)player).position.x;
				float num3 = obj.z - ((Entity)player).position.z;
				if (num2 * num2 + num3 * num3 > num)
				{
					continue;
				}
			}
			hashSet.Add(obj.id);
			if (!marks.pins.TryGetValue(obj.id, out var value))
			{
				value = new Pin();
				marks.pins[obj.id] = value;
			}
			if (UpdatePin(world, obj, value))
			{
				VirtualHordeMarkerPace.NoteOnce(marks.changed, obj.id);
				marks.dirty = true;
			}
		}
		removeScratch.Clear();
		foreach (int key in marks.pins.Keys)
		{
			if (!hashSet.Contains(key))
			{
				removeScratch.Add(key);
			}
		}
		for (int j = 0; j < removeScratch.Count; j++)
		{
			marks.pins.Remove(removeScratch[j]);
			if (VirtualHordeMarkerPace.NoteOnce(marks.removed, removeScratch[j]))
			{
				marks.dirty = true;
			}
		}
		hashSet.Clear();
	}

	private static void RefreshManual(World world, PlayerMarks marks)
	{
		removeScratch.Clear();
		int[] array = new int[marks.pins.Count];
		marks.pins.Keys.CopyTo(array, 0);
		foreach (int num in array)
		{
			if (marks.pins.TryGetValue(num, out var value))
			{
				if (!VirtualHordeManager.TryGetGroup(num, out var group) || !VirtualHordeMarkerPace.KeepPin(group.count))
				{
					removeScratch.Add(num);
				}
				else if (UpdatePin(world, group, value))
				{
					VirtualHordeMarkerPace.NoteOnce(marks.changed, num);
					marks.dirty = true;
				}
			}
		}
		for (int j = 0; j < removeScratch.Count; j++)
		{
			marks.pins.Remove(removeScratch[j]);
			if (VirtualHordeMarkerPace.NoteOnce(marks.removed, removeScratch[j]))
			{
				marks.dirty = true;
			}
		}
	}

	private static PlayerMarks MarksFor(int playerId)
	{
		if (!byPlayer.TryGetValue(playerId, out var value))
		{
			value = new PlayerMarks();
			byPlayer[playerId] = value;
		}
		return value;
	}

	private static Pin MakePin(World world, VirtualHordeManager.Group group)
	{
		Pin pin = new Pin();
		UpdatePin(world, group, pin);
		return pin;
	}

	private static bool UpdatePin(World world, VirtualHordeManager.Group group, Pin pin)
	{
		//IL_0063: Unknown result type (might be due to invalid IL or missing references)
		//IL_0068: Unknown result type (might be due to invalid IL or missing references)
		//IL_006d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0090: Unknown result type (might be due to invalid IL or missing references)
		//IL_0097: Unknown result type (might be due to invalid IL or missing references)
		//IL_009e: Unknown result type (might be due to invalid IL or missing references)
		//IL_01a3: Unknown result type (might be due to invalid IL or missing references)
		//IL_01a5: Unknown result type (might be due to invalid IL or missing references)
		int count = group.count;
		string text = group.theme ?? "";
		string text2 = Phase(world, group);
		string text3 = VirtualHordeManager.TaskTitle(group) ?? "";
		bool flag = ShowTasks();
		byte b = (flag ? group.task : byte.MaxValue);
		bool detailedLabels = DetailedLabels;
		Vector3i val = World.worldToBlockPos(new Vector3(group.x, group.y, group.z));
		bool blockMoved = VirtualHordeMarkerPace.BlockMoved(pin.pos.x, pin.pos.y, pin.pos.z, val.x, val.y, val.z);
		string text4 = ((string.IsNullOrEmpty(pin.sentLabel) || pin.count != count || pin.theme != text || pin.state != text2 || pin.task != text3 || pin.labelTasks != flag || pin.labelDetailed != detailedLabels || pin.groupId != group.id) ? Label(group.id, count, text, text2, text3) : pin.sentLabel);
		bool result = VirtualHordeMarkerPace.PinDiffers(blockMoved, pin.count, count, pin.sentLabel, text4, pin.theme, text, pin.state, text2) || pin.groupId != group.id || pin.colorTask != b;
		pin.colorTask = b;
		pin.groupId = group.id;
		pin.count = count;
		pin.theme = text;
		pin.state = text2;
		pin.pos = val;
		pin.task = text3;
		pin.labelTasks = flag;
		pin.labelDetailed = detailedLabels;
		pin.sentLabel = text4;
		return result;
	}

	private static string Phase(World world, VirtualHordeManager.Group group)
	{
		if (group.buildActive)
		{
			return "build";
		}
		if (group.homeHiveId != 0)
		{
			if (group.state == 3)
			{
				return "defend";
			}
			if (!group.hiveReleased)
			{
				return "hive";
			}
		}
		int alive = VirtualHordeManager.CountAlive(world, group);
		return VirtualHordeMaterialize.PhaseName(group.count, alive, group.wantsLive, group.promoted.Count);
	}

	private static bool Same(Pin a, Pin b)
	{
		if (a == null || b == null)
		{
			return false;
		}
		bool blockMoved = VirtualHordeMarkerPace.BlockMoved(a.pos.x, a.pos.y, a.pos.z, b.pos.x, b.pos.y, b.pos.z);
		return !VirtualHordeMarkerPace.PinDiffers(blockMoved, a.count, b.count, a.sentLabel, b.sentLabel, a.theme, b.theme, a.state, b.state);
	}

	private static void InvalidateLabels()
	{
		int[] array = new int[byPlayer.Count];
		byPlayer.Keys.CopyTo(array, 0);
		for (int i = 0; i < array.Length; i++)
		{
			if (!byPlayer.TryGetValue(array[i], out var value))
			{
				continue;
			}
			int[] array2 = new int[value.pins.Count];
			value.pins.Keys.CopyTo(array2, 0);
			for (int j = 0; j < array2.Length; j++)
			{
				if (value.pins.TryGetValue(array2[j], out var value2))
				{
					value2.sentLabel = "";
				}
			}
			value.dirty = true;
			value.nextPush = 0f;
		}
	}

	private static void Push(EntityPlayer player, PlayerMarks marks, bool force)
	{
		marks.nextPush = VirtualHordeMarkerPace.NextPush(Time.time);
		bool flag = VirtualHordeMarkerPace.SendFullSet(force, marks.changed.Count, marks.removed.Count);
		bool flag2;
		if (flag)
		{
			sendScratch.Clear();
			int[] array = new int[marks.pins.Count];
			marks.pins.Keys.CopyTo(array, 0);
			for (int i = 0; i < array.Length; i++)
			{
				if (marks.pins.TryGetValue(array[i], out var value))
				{
					sendScratch.Add(value);
				}
			}
			flag2 = ((sendScratch.Count != 0) ? DeliverReplace(player, sendScratch) : DeliverClear(player));
		}
		else
		{
			sendScratch.Clear();
			for (int j = 0; j < marks.changed.Count; j++)
			{
				if (marks.pins.TryGetValue(marks.changed[j], out var value2))
				{
					sendScratch.Add(value2);
				}
			}
			flag2 = DeliverPatch(player, sendScratch, marks.removed);
		}
		if (!flag2)
		{
			marks.dirty = true;
			return;
		}
		marks.dirty = false;
		marks.changed.Clear();
		marks.removed.Clear();
		if (flag)
		{
			marks.nextSnapshot = VirtualHordeMarkerPace.NextSnapshot(Time.time);
		}
	}

	private static bool DeliverClear(EntityPlayer player)
	{
		if ((Object)(object)player == (Object)null)
		{
			return false;
		}
		if (!((Entity)player).isEntityRemote)
		{
			EntityPlayerLocal val = LocalOf(player);
			if ((Object)(object)val == (Object)null)
			{
				return false;
			}
			ClearLocal(val);
			return true;
		}
		ClientInfo val2 = ClientOf(player);
		if (val2 == null)
		{
			return false;
		}
		val2.SendPackage((NetPackage)(object)NetPackageManager.GetPackage<NetPackageVirtualHordeMark>().SetupClear());
		return true;
	}

	private static bool DeliverReplace(EntityPlayer player, List<Pin> pins)
	{
		if ((Object)(object)player == (Object)null)
		{
			return false;
		}
		List<VirtualHordeMarkerPin> pins2 = ToWire(pins);
		if (!((Entity)player).isEntityRemote)
		{
			EntityPlayerLocal val = LocalOf(player);
			if ((Object)(object)val == (Object)null)
			{
				return false;
			}
			ApplyReplace(val, pins2);
			return true;
		}
		ClientInfo val2 = ClientOf(player);
		if (val2 == null)
		{
			return false;
		}
		val2.SendPackage((NetPackage)(object)NetPackageManager.GetPackage<NetPackageVirtualHordeMark>().SetupReplace(pins2));
		return true;
	}

	private static bool DeliverPatch(EntityPlayer player, List<Pin> changed, List<int> removed)
	{
		if ((Object)(object)player == (Object)null)
		{
			return false;
		}
		List<VirtualHordeMarkerPin> changed2 = ToWire(changed);
		if (!((Entity)player).isEntityRemote)
		{
			EntityPlayerLocal val = LocalOf(player);
			if ((Object)(object)val == (Object)null)
			{
				return false;
			}
			ApplyPatch(val, changed2, removed);
			return true;
		}
		ClientInfo val2 = ClientOf(player);
		if (val2 == null)
		{
			return false;
		}
		val2.SendPackage((NetPackage)(object)NetPackageManager.GetPackage<NetPackageVirtualHordeMark>().SetupPatch(changed2, removed));
		return true;
	}

	private static List<VirtualHordeMarkerPin> ToWire(List<Pin> pins)
	{
		//IL_003e: Unknown result type (might be due to invalid IL or missing references)
		List<VirtualHordeMarkerPin> list = new List<VirtualHordeMarkerPin>(pins?.Count ?? 0);
		if (pins == null)
		{
			return list;
		}
		for (int i = 0; i < pins.Count; i++)
		{
			Pin pin = pins[i];
			list.Add(new VirtualHordeMarkerPin(pin.groupId, pin.count, pin.pos, pin.theme, pin.state, pin.sentLabel, pin.colorTask));
		}
		return list;
	}

	private static EntityPlayerLocal LocalOf(EntityPlayer player)
	{
		EntityPlayerLocal val = (EntityPlayerLocal)(object)((player is EntityPlayerLocal) ? player : null);
		if ((Object)(object)val == (Object)null && (Object)(object)GameManager.Instance != (Object)null && GameManager.Instance.World != null)
		{
			val = ((WorldBase)GameManager.Instance.World).GetPrimaryPlayer();
		}
		return val;
	}

	private static ClientInfo ClientOf(EntityPlayer player)
	{
		if ((Object)(object)SingletonMonoBehaviour<ConnectionManager>.Instance == (Object)null)
		{
			return null;
		}
		return SingletonMonoBehaviour<ConnectionManager>.Instance.Clients.ForEntityId(((Entity)player).entityId);
	}

	public static void HoldLocal(int mode, List<VirtualHordeMarkerPin> pins, List<int> removed)
	{
		heldMode = mode;
		heldPins.Clear();
		heldRemoved.Clear();
		if (pins != null)
		{
			for (int i = 0; i < pins.Count; i++)
			{
				heldPins.Add(pins[i]);
			}
		}
		if (removed != null)
		{
			for (int j = 0; j < removed.Count; j++)
			{
				heldRemoved.Add(removed[j]);
			}
		}
	}

	public static void DropHeld()
	{
		heldMode = 0;
		heldPins.Clear();
		heldRemoved.Clear();
	}

	public static void FlushLocal()
	{
		if (heldMode == 0)
		{
			return;
		}
		EntityPlayerLocal val = ReadyLocal();
		if (!((Object)(object)val == (Object)null))
		{
			int num = heldMode;
			List<VirtualHordeMarkerPin> list = heldPins;
			List<int> removed = heldRemoved;
			heldMode = 0;
			switch (num)
			{
			case 1:
				ClearLocal(val);
				break;
			case 2:
				ApplyReplace(val, list);
				break;
			case 3:
				ApplyPatch(val, list, removed);
				break;
			}
			heldPins.Clear();
			heldRemoved.Clear();
		}
	}

	public static bool ClientReady(EntityPlayerLocal player)
	{
		return (Object)(object)player != (Object)null && ((EntityPlayer)player).Waypoints != null && NavObjectManager.Instance != null;
	}

	private static EntityPlayerLocal ReadyLocal()
	{
		World val = (((Object)(object)GameManager.Instance != (Object)null) ? GameManager.Instance.World : null);
		if (val == null)
		{
			return null;
		}
		EntityPlayerLocal primaryPlayer = ((WorldBase)val).GetPrimaryPlayer();
		return ClientReady(primaryPlayer) ? primaryPlayer : null;
	}

	public static void ClearLocal(EntityPlayerLocal player)
	{
		if ((Object)(object)player == (Object)null || ((EntityPlayer)player).Waypoints == null || NavObjectManager.Instance == null)
		{
			return;
		}
		List<Waypoint> list = ((EntityPlayer)player).Waypoints.Collection.list;
		for (int num = list.Count - 1; num >= 0; num--)
		{
			if (list[num] is HordeMarkWaypoint hordeMarkWaypoint)
			{
				VirtualHordeHiveMarker.ForgetTracked(player, (Waypoint)(object)hordeMarkWaypoint);
				if (((Waypoint)hordeMarkWaypoint).navObject != null)
				{
					NavObjectManager.Instance.UnRegisterNavObject(((Waypoint)hordeMarkWaypoint).navObject);
				}
				((EntityPlayer)player).Waypoints.Collection.Remove((Waypoint)(object)hordeMarkWaypoint);
			}
		}
	}

	public static void ApplyReplace(EntityPlayerLocal player, List<VirtualHordeMarkerPin> pins)
	{
		if ((Object)(object)player == (Object)null || ((EntityPlayer)player).Waypoints == null)
		{
			return;
		}
		if (pins != null)
		{
			for (int i = 0; i < pins.Count; i++)
			{
				VirtualHordeMarkerPin pin = pins[i];
				HordeMarkWaypoint hordeMarkWaypoint = Find(player, pin.GroupId);
				if (hordeMarkWaypoint == null)
				{
					PlaceLocal(player, pin);
				}
				else
				{
					MoveLocal(player, hordeMarkWaypoint, pin);
				}
			}
		}
		List<Waypoint> list = ((EntityPlayer)player).Waypoints.Collection.list;
		for (int num = list.Count - 1; num >= 0; num--)
		{
			if (list[num] is HordeMarkWaypoint hordeMarkWaypoint2 && (pins == null || !Listed(pins, hordeMarkWaypoint2.groupId)))
			{
				RemoveLocal(player, hordeMarkWaypoint2.groupId);
			}
		}
	}

	private static bool Listed(List<VirtualHordeMarkerPin> pins, int groupId)
	{
		for (int i = 0; i < pins.Count; i++)
		{
			if (pins[i].GroupId == groupId)
			{
				return true;
			}
		}
		return false;
	}

	public static void ApplyPatch(EntityPlayerLocal player, List<VirtualHordeMarkerPin> changed, List<int> removed)
	{
		if ((Object)(object)player == (Object)null || ((EntityPlayer)player).Waypoints == null)
		{
			return;
		}
		if (removed != null)
		{
			for (int i = 0; i < removed.Count; i++)
			{
				RemoveLocal(player, removed[i]);
			}
		}
		if (changed == null)
		{
			return;
		}
		for (int j = 0; j < changed.Count; j++)
		{
			VirtualHordeMarkerPin pin = changed[j];
			HordeMarkWaypoint hordeMarkWaypoint = Find(player, pin.GroupId);
			if (hordeMarkWaypoint == null)
			{
				PlaceLocal(player, pin);
			}
			else
			{
				MoveLocal(player, hordeMarkWaypoint, pin);
			}
		}
	}

	private static void PlaceLocal(EntityPlayerLocal player, VirtualHordeMarkerPin pin)
	{
		//IL_0038: Unknown result type (might be due to invalid IL or missing references)
		//IL_003d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0086: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a7: Unknown result type (might be due to invalid IL or missing references)
		if (((EntityPlayer)player).Waypoints != null && NavObjectManager.Instance != null)
		{
			string text = ShownLabel(pin);
			HordeMarkWaypoint hordeMarkWaypoint = new HordeMarkWaypoint();
			hordeMarkWaypoint.groupId = pin.GroupId;
			((Waypoint)hordeMarkWaypoint).pos = pin.Pos;
			((Waypoint)hordeMarkWaypoint).icon = "ui_game_symbol_zombie";
			((Waypoint)hordeMarkWaypoint).name.Update(text, LocalUserId());
			((Waypoint)hordeMarkWaypoint).ownerId = null;
			((Waypoint)hordeMarkWaypoint).lastKnownPositionEntityId = -1;
			((Waypoint)hordeMarkWaypoint).bTracked = true;
			((Waypoint)hordeMarkWaypoint).hiddenOnCompass = false;
			NavObject val = NavObjectManager.Instance.RegisterNavObject("waypoint", RegisterPos(pin), ((Waypoint)hordeMarkWaypoint).icon, false, pin.GroupId, (Entity)null);
			val.TrackedPosition = ((Vector3i)(ref pin.Pos)).ToVector3();
			val.IsActive = true;
			val.usingLocalizationId = false;
			val.localizedName = null;
			val.name = text;
			((Waypoint)hordeMarkWaypoint).navObject = val;
			ApplyColor(hordeMarkWaypoint, pin.Task);
			((EntityPlayer)player).Waypoints.Collection.Add((Waypoint)(object)hordeMarkWaypoint);
		}
	}

	private static void MoveLocal(EntityPlayerLocal player, HordeMarkWaypoint mark, VirtualHordeMarkerPin pin)
	{
		//IL_0037: Unknown result type (might be due to invalid IL or missing references)
		//IL_003d: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d1: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d6: Unknown result type (might be due to invalid IL or missing references)
		//IL_0166: Unknown result type (might be due to invalid IL or missing references)
		//IL_01c6: Unknown result type (might be due to invalid IL or missing references)
		string text = ShownLabel(pin);
		string waypointText = ((((Waypoint)mark).name != null) ? ((Waypoint)mark).name.Text : null);
		string navText = ((((Waypoint)mark).navObject != null) ? ((Waypoint)mark).navObject.name : null);
		bool flag = ((Waypoint)mark).pos != pin.Pos;
		bool flag2 = ((Waypoint)mark).navObject == null;
		if (!flag2 && mark.colorTask != pin.Task)
		{
			ApplyColor(mark, pin.Task);
		}
		if (flag || flag2 || VirtualHordeMarkerPace.VisibleLabelStale(waypointText, navText, text))
		{
			if (((EntityPlayer)player).Waypoints != null && ((EntityPlayer)player).Waypoints.Collection != null)
			{
				((EntityPlayer)player).Waypoints.Collection.Remove((Waypoint)(object)mark);
			}
			((Waypoint)mark).pos = pin.Pos;
			if (((Waypoint)mark).name == null || ((Waypoint)mark).name.Text != text)
			{
				((Waypoint)mark).name.Update(text, LocalUserId());
			}
			if (((EntityPlayer)player).Waypoints != null && ((EntityPlayer)player).Waypoints.Collection != null)
			{
				((EntityPlayer)player).Waypoints.Collection.Add((Waypoint)(object)mark);
			}
			if (((Waypoint)mark).navObject == null && NavObjectManager.Instance != null)
			{
				((Waypoint)mark).navObject = NavObjectManager.Instance.RegisterNavObject("waypoint", RegisterPos(pin), ((Waypoint)mark).icon, false, pin.GroupId, (Entity)null);
				ApplyColor(mark, pin.Task);
				((Waypoint)mark).navObject.usingLocalizationId = false;
				((Waypoint)mark).navObject.localizedName = null;
			}
			if (((Waypoint)mark).navObject != null)
			{
				((Waypoint)mark).navObject.TrackedPosition = ((Vector3i)(ref pin.Pos)).ToVector3();
				((Waypoint)mark).navObject.name = text;
				((Waypoint)mark).navObject.usingLocalizationId = false;
				((Waypoint)mark).navObject.localizedName = null;
				((Waypoint)mark).navObject.IsActive = true;
			}
		}
	}

	private static Vector3 RegisterPos(VirtualHordeMarkerPin pin)
	{
		//IL_0008: Unknown result type (might be due to invalid IL or missing references)
		//IL_000d: Unknown result type (might be due to invalid IL or missing references)
		//IL_002e: Unknown result type (might be due to invalid IL or missing references)
		//IL_002f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0032: Unknown result type (might be due to invalid IL or missing references)
		Vector3 result = ((Vector3i)(ref pin.Pos)).ToVector3();
		result.x += (float)((pin.GroupId & 0x3FF) + 1) * 0.001f;
		return result;
	}

	private static void RemoveLocal(EntityPlayerLocal player, int groupId)
	{
		HordeMarkWaypoint hordeMarkWaypoint = Find(player, groupId);
		if (hordeMarkWaypoint != null)
		{
			VirtualHordeHiveMarker.ForgetTracked(player, (Waypoint)(object)hordeMarkWaypoint);
			if (((Waypoint)hordeMarkWaypoint).navObject != null && NavObjectManager.Instance != null)
			{
				NavObjectManager.Instance.UnRegisterNavObject(((Waypoint)hordeMarkWaypoint).navObject);
			}
			((EntityPlayer)player).Waypoints.Collection.Remove((Waypoint)(object)hordeMarkWaypoint);
		}
	}

	private static string ShownLabel(VirtualHordeMarkerPin pin)
	{
		if (!string.IsNullOrEmpty(pin.LabelText))
		{
			return pin.LabelText;
		}
		return Label(pin.GroupId, pin.Count, pin.Theme, pin.State);
	}

	private static HordeMarkWaypoint Find(EntityPlayerLocal player, int groupId)
	{
		if (((EntityPlayer)player).Waypoints == null)
		{
			return null;
		}
		List<Waypoint> list = ((EntityPlayer)player).Waypoints.Collection.list;
		for (int i = 0; i < list.Count; i++)
		{
			if (list[i] is HordeMarkWaypoint hordeMarkWaypoint && hordeMarkWaypoint.groupId == groupId)
			{
				return hordeMarkWaypoint;
			}
		}
		return null;
	}

	private static PlatformUserIdentifierAbs LocalUserId()
	{
		if (PlatformManager.MultiPlatform == null || PlatformManager.MultiPlatform.User == null)
		{
			return null;
		}
		return PlatformManager.MultiPlatform.User.PlatformUserId;
	}
}
