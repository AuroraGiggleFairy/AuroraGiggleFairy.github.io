using System;
using System.Collections.Generic;
using System.IO;

// BM Kill Counter: counts blood moon kills per player and posts the results.
namespace BMKillCounter
{
    public static class KillCounter
    {
        private const string BeatKey = "agfBmKillsBeat";
        private const string OverKey = "agfBmKillsOver";
        private const string TieKey = "agfBmKillsTie";
        private const string ShortKey = "agfBmKillsShort";
        private const string FirstKey = "agfBmKillsFirst";
        private const string AskKey = "agfBmKillsAsk";
        private const string AskNoneKey = "agfBmKillsAskNone";
        private const string StartKey = "agfBmKillsStart";
        private const string BeatFallback = "[00DE50][{0} broke their blood moon record of {1}!][-]";
        private const string OverFallback = "[FFA94D][{0} blood moon kills. {1} more than record of {2}.][-]";
        private const string TieFallback = "[FFA94D][{0} blood moon kills. Tied your record of {1}.][-]";
        private const string ShortFallback = "[FFA94D][{0} blood moon kills. {1} more to beat record of {2}.][-]";
        private const string FirstFallback = "[FFA94D][{0} blood moon kills. New record.][-]";
        private const string AskFallback = "[FF5555][Your blood moon record is {0}.][-]";
        private const string AskNoneFallback = "[FF5555][No blood moon record yet.][-]";
        private const string StartFallback = "[FF5555][Your Blood Moon kill record is {0}.][-]";
        private const string CvarOn = ".agfBmOn";
        private const string CvarKills = ".agfBmKills";
        private const string CvarRecord = ".agfBmRecord";

        private static readonly Dictionary<string, int> Records = new Dictionary<string, int>(StringComparer.Ordinal);
        private static readonly Dictionary<string, Row> Night = new Dictionary<string, Row>(StringComparer.Ordinal);
        private static bool loaded;
        private static bool running;
        private static bool checkedSavedDay;
        private static int savedDay;
        private static bool nightDirty;
        private static int nightSavedAt;

        public static void OnUpdate(ref ModEvents.SGameUpdateData data)
        {
            try
            {
                if (!IsServer() || GameManager.Instance?.World == null)
                {
                    return;
                }

                if (!loaded)
                {
                    Load();
                    loaded = true;
                    checkedSavedDay = false;
                }

                bool active;
                if (!MoonKnown(out active))
                {
                    FlushNightIfDue();
                    return;
                }

                if (active)
                {
                    if (!checkedSavedDay)
                    {
                        checkedSavedDay = true;
                        int today = GameStats.GetInt(EnumGameStats.BloodMoonDay);
                        if (savedDay > 0 && today > 0 && savedDay != today && Night.Count > 0)
                        {
                            EndNight();
                        }
                    }

                    // Clock-jump guard: if an admin jumps the clock straight from one
                    // blood moon into another, close the old night before counting
                    // the new one so the two nights never merge.
                    int moonDay = GameStats.GetInt(EnumGameStats.BloodMoonDay);
                    if (running && savedDay > 0 && moonDay > 0 && moonDay != savedDay)
                    {
                        EndNight();
                    }

                    if (!running)
                    {
                        bool resume = savedDay > 0 && savedDay == moonDay && Night.Count > 0;
                        savedDay = moonDay;
                        running = true;
                        Log.Out("[BMKillCounter] blood moon count is on.");
                        TrackMissing();
                        PublishOnline();
                        if (!resume)
                        {
                            WhisperStartRecords();
                        }
                    }
                    else
                    {
                        TrackMissing();
                    }

                    FlushNightIfDue();
                    return;
                }

                if (running || Night.Count > 0)
                {
                    EndNight();
                }
            }
            catch (Exception ex)
            {
                Log.Error("[BMKillCounter] update: " + ex.Message);
            }
        }

        // Counts any entity the game can spawn in a blood moon horde: every
        // entity in the entity groups used by the "BloodMoonHorde" spawner in
        // gamestages.xml (read live, so XML mods that change the horde are
        // matched too). Players are never counted.
        private static bool IsBloodMoonTarget(EntityAlive killed)
        {
            if (killed is EntityPlayer)
            {
                return false;
            }

            return BloodMoonTargets.Contains(killed);
        }

        public static void OnKilled(ref ModEvents.SEntityKilledData data)
        {
            try
            {
                EntityAlive killed = data.KilledEntitiy as EntityAlive;
                if (!IsServer() || !running || killed == null || !IsBloodMoonTarget(killed))
                {
                    return;
                }

                // Strict cutoff: the moment the game says the blood moon is over,
                // no kill counts or triggers the beat message, even if horde
                // enemies are still alive. The end-of-night results are sent by
                // OnUpdate on its next tick, as before.
                if (!MoonKnown(out bool moonActive) || !moonActive)
                {
                    return;
                }

                if (!TryCredit(data.KillingEntity, out string key, out string name))
                {
                    TryCredit(killed.entityThatKilledMe, out key, out name);
                }

                if (string.IsNullOrEmpty(key))
                {
                    return;
                }

                if (!Night.TryGetValue(key, out Row row))
                {
                    row = new Row { Key = key, Name = name };
                    Night[key] = row;
                }

                row.Count++;
                if (!string.IsNullOrEmpty(name))
                {
                    row.Name = name;
                }

                int previous = Records.TryGetValue(key, out int best) ? best : -1;
                if (!row.BeatSent && previous >= 0 && row.Count > previous)
                {
                    row.BeatSent = true;
                    SendBeat(name, previous);
                }

                nightDirty = true;
                PublishKey(key);
            }
            catch (Exception ex)
            {
                Log.Error("[BMKillCounter] kill: " + ex.Message);
            }
        }

        public static void OnSpawn(ref ModEvents.SPlayerSpawnedInWorldData data)
        {
            try
            {
                if (!IsServer())
                {
                    return;
                }

                EntityPlayer player = GameManager.Instance?.World?.GetEntity(data.EntityId) as EntityPlayer;
                if (!running)
                {
                    Publish(player);
                    return;
                }

                Remember(player);
                Publish(player);
            }
            catch (Exception ex)
            {
                Log.Error("[BMKillCounter] spawn: " + ex.Message);
            }
        }

        public static void OnWorldDown(ref ModEvents.SWorldShuttingDownData data)
        {
            try
            {
                if (IsServer() && nightDirty)
                {
                    SaveNight();
                }
            }
            catch (Exception ex)
            {
                Log.Error("[BMKillCounter] save: " + ex.Message);
            }

            loaded = false;
            running = false;
            checkedSavedDay = false;
            nightDirty = false;
            nightSavedAt = 0;
            Night.Clear();
        }

        private static void TrackMissing()
        {
            List<EntityPlayer> players = GameManager.Instance?.World?.Players?.list;
            if (players == null)
            {
                return;
            }

            bool added = false;
            for (int i = 0; i < players.Count; i++)
            {
                if (Remember(players[i]))
                {
                    added = true;
                }
            }

            if (added)
            {
                nightDirty = true;
                PublishOnline();
            }
        }

        private static bool Remember(EntityPlayer player)
        {
            if (!TryPlayer(player, out string key, out string name))
            {
                return false;
            }

            if (!Night.TryGetValue(key, out Row row))
            {
                Night[key] = new Row { Key = key, Name = name, Count = 0 };
                return true;
            }

            if (!string.IsNullOrEmpty(name))
            {
                row.Name = name;
            }

            return false;
        }

        private static void WhisperStartRecords()
        {
            List<EntityPlayer> players = GameManager.Instance?.World?.Players?.list;
            if (players == null)
            {
                return;
            }

            for (int i = 0; i < players.Count; i++)
            {
                EntityPlayer player = players[i];
                if (player == null)
                {
                    continue;
                }

                string key;
                string name;
                int record = 0;
                if (TryPlayer(player, out key, out name) && Records.TryGetValue(key, out int saved))
                {
                    record = saved;
                }

                string line = Fill(Text(StartKey, StartFallback), record);
                GameManager.Instance?.ChatMessageServer(
                    null,
                    EChatType.Whisper,
                    -1,
                    line,
                    new List<int> { player.entityId },
                    EMessageSender.Server);
            }
        }

        public static void TellRecord(EntityPlayer player)
        {
            if (player == null)
            {
                return;
            }

            if (!loaded)
            {
                Load();
                loaded = true;
            }

            string line;
            string key;
            string name;
            int record;
            if (TryPlayer(player, out key, out name) && Records.TryGetValue(key, out record) && record > 0)
            {
                line = Fill(Text(AskKey, AskFallback), record);
            }
            else
            {
                line = Text(AskNoneKey, AskNoneFallback);
            }

            GameManager.Instance?.ChatMessageServer(
                null,
                EChatType.Whisper,
                -1,
                line,
                new List<int> { player.entityId },
                EMessageSender.Server);
        }


        public static void EnsureLoaded()
        {
            if (!loaded)
            {
                Load();
                loaded = true;
            }
        }

        public static bool IsBloodMoonActive()
        {
            return running || (MoonKnown(out bool active) && active);
        }

        public static int GetRecord(EntityPlayer player)
        {
            EnsureLoaded();
            if (player != null && TryPlayer(player, out string key, out _) && Records.TryGetValue(key, out int record) && record > 0)
            {
                return record;
            }

            return 0;
        }

        public static int WipeAll()
        {
            EnsureLoaded();
            int count = Records.Count;
            Records.Clear();
            SaveRecords();
            PublishOnline();
            return count;
        }

        public static bool TryWipePlayer(EntityPlayer player, out bool hadRecord)
        {
            hadRecord = false;
            EnsureLoaded();
            if (player == null || !TryPlayer(player, out string key, out _))
            {
                return false;
            }

            hadRecord = Records.Remove(key);
            SaveRecords();
            Publish(player);
            return true;
        }

        public enum NameWipeResult
        {
            Wiped,
            NoRecord,
            NoMatch,
            Multiple,
            Unavailable
        }

        public static NameWipeResult TryWipeBySavedName(string name, out string displayName)
        {
            displayName = null;
            EnsureLoaded();
            if (string.IsNullOrWhiteSpace(name))
            {
                return NameWipeResult.NoMatch;
            }

            PersistentPlayerList list = GameManager.Instance?.persistentPlayers;
            if (list?.Players == null)
            {
                return NameWipeResult.Unavailable;
            }

            List<PersistentPlayerData> matches = new List<PersistentPlayerData>();
            bool anyNamed = false;
            foreach (KeyValuePair<PlatformUserIdentifierAbs, PersistentPlayerData> pair in list.Players)
            {
                PersistentPlayerData data = pair.Value;
                if (data == null)
                {
                    continue;
                }

                string savedName = SavedPlayerName(data);
                if (string.IsNullOrEmpty(savedName))
                {
                    continue;
                }

                anyNamed = true;
                if (string.Equals(savedName, name, StringComparison.OrdinalIgnoreCase))
                {
                    matches.Add(data);
                }
            }

            if (!anyNamed)
            {
                return NameWipeResult.Unavailable;
            }

            if (matches.Count == 0)
            {
                return NameWipeResult.NoMatch;
            }

            if (matches.Count > 1)
            {
                displayName = SavedPlayerName(matches[0]);
                return NameWipeResult.Multiple;
            }

            PersistentPlayerData found = matches[0];
            displayName = SavedPlayerName(found);
            if (found.PrimaryId == null)
            {
                return NameWipeResult.NoMatch;
            }

            string key = found.PrimaryId.CombinedString;
            bool had = Records.Remove(key);
            SaveRecords();
            PublishKey(key);
            return had ? NameWipeResult.Wiped : NameWipeResult.NoRecord;
        }

        private static string SavedPlayerName(PersistentPlayerData data)
        {
            if (data?.PlayerName == null)
            {
                return null;
            }

            if (!string.IsNullOrEmpty(data.PlayerName.DisplayName))
            {
                return data.PlayerName.DisplayName;
            }

            return data.PlayerName.AuthoredName?.Text;
        }

        public static string Localize(string key, string fallback, params object[] args)
        {
            string text = Text(key, fallback);
            if (args == null || args.Length == 0)
            {
                return text;
            }

            return Fill(text, args);
        }
        private static void SendBeat(string name, int previous)
        {
            string line = Fill(Text(BeatKey, BeatFallback), Clean(name), previous);
            GameManager.Instance?.ChatMessageServer(null, EChatType.Global, -1, line, null, EMessageSender.Server);
        }

        private static void EndNight()
        {
            running = false;
            List<Row> rows = new List<Row>(Night.Values);
            Night.Clear();
            DeleteNight();
            for (int i = 0; i < rows.Count; i++)
            {
                Row row = rows[i];
                int previous = Records.TryGetValue(row.Key, out int best) ? best : -1;
                string line = ResultLine(row.Count, previous);
                if (previous < 0 || row.Count > previous)
                {
                    Records[row.Key] = row.Count;
                }

                Whisper(row.Key, line);
            }

            SaveRecords();
            PublishOnline();
            Log.Out("[BMKillCounter] posted " + rows.Count + " blood moon lines.");
        }

        private static string ResultLine(int count, int previous)
        {
            if (previous < 0)
            {
                return Fill(Text(FirstKey, FirstFallback), count);
            }

            if (count > previous)
            {
                return Fill(Text(OverKey, OverFallback), count, count - previous, previous);
            }

            if (count == previous)
            {
                return Fill(Text(TieKey, TieFallback), count, previous);
            }

            return Fill(Text(ShortKey, ShortFallback), count, previous - count + 1, previous);
        }

        private static void Whisper(string key, string line)
        {
            if (string.IsNullOrEmpty(line))
            {
                return;
            }

            List<EntityPlayer> players = GameManager.Instance?.World?.Players?.list;
            if (players == null)
            {
                return;
            }

            for (int i = 0; i < players.Count; i++)
            {
                EntityPlayer player = players[i];
                string id;
                string name;
                if (!TryPlayer(player, out id, out name) || id != key)
                {
                    continue;
                }

                GameManager.Instance?.ChatMessageServer(
                    null,
                    EChatType.Whisper,
                    -1,
                    line,
                    new List<int> { player.entityId },
                    EMessageSender.Server);
                return;
            }
        }

        private static bool TryCredit(Entity source, out string key, out string name)
        {
            key = null;
            name = null;
            if (source is EntityPlayer player)
            {
                return TryPlayer(player, out key, out name);
            }

            EntityTurret turret = source as EntityTurret;
            if (turret == null)
            {
                return false;
            }

            if (turret.Owner is EntityPlayer owner && TryPlayer(owner, out key, out name))
            {
                return true;
            }

            if (turret.OwnerID == null)
            {
                return false;
            }

            PersistentPlayerData data = GameManager.Instance?.persistentPlayers?.GetPlayerData(turret.OwnerID);
            if (data?.PrimaryId == null)
            {
                return false;
            }

            key = data.PrimaryId.CombinedString;
            name = data.PlayerName != null ? data.PlayerName.DisplayName : null;
            return !string.IsNullOrEmpty(key);
        }

        private static bool TryPlayer(EntityPlayer player, out string key, out string name)
        {
            key = null;
            name = null;
            if (player == null)
            {
                return false;
            }

            name = player.EntityName;
            PersistentPlayerData data = GameManager.Instance?.persistentPlayers?.GetPlayerDataFromEntityID(player.entityId);
            key = data?.PrimaryId != null ? data.PrimaryId.CombinedString : "entity:" + player.entityId;
            if (string.IsNullOrEmpty(name) && data?.PlayerName != null)
            {
                name = data.PlayerName.DisplayName;
            }

            if (string.IsNullOrEmpty(name))
            {
                name = "Player";
            }

            return !string.IsNullOrEmpty(key);
        }

        private static void PublishOnline()
        {
            List<EntityPlayer> players = GameManager.Instance?.World?.Players?.list;
            if (players == null)
            {
                return;
            }

            for (int i = 0; i < players.Count; i++)
            {
                Publish(players[i]);
            }
        }

        private static void PublishKey(string key)
        {
            List<EntityPlayer> players = GameManager.Instance?.World?.Players?.list;
            if (players == null || string.IsNullOrEmpty(key))
            {
                return;
            }

            for (int i = 0; i < players.Count; i++)
            {
                string id;
                string name;
                if (TryPlayer(players[i], out id, out name) && id == key)
                {
                    Publish(players[i]);
                    return;
                }
            }
        }

        private static void Publish(EntityPlayer player)
        {
            if (player?.Buffs == null)
            {
                return;
            }

            string key;
            string name;
            int count = 0;
            int record = 0;
            if (TryPlayer(player, out key, out name))
            {
                Row row;
                if (Night.TryGetValue(key, out row))
                {
                    count = row.Count;
                }

                int saved;
                if (Records.TryGetValue(key, out saved) && saved > 0)
                {
                    record = saved;
                }
            }

            SetCvar(player, CvarOn, running ? 1f : 0f);
            SetCvar(player, CvarKills, count);
            SetCvar(player, CvarRecord, record);
        }

        private static void SetCvar(EntityPlayer player, string name, float value)
        {
            if (player.Buffs.GetCustomVar(name) == value)
            {
                return;
            }

            player.Buffs.SetCustomVar(name, value, true, CVarOperation.set, true);
        }

        private static bool MoonKnown(out bool active)
        {
            active = false;
            World world = GameManager.Instance?.World;
            AIDirectorBloodMoonComponent moon = world?.aiDirector?.BloodMoonComponent;
            if (moon == null)
            {
                return false;
            }

            active = moon.BloodMoonActive;
            return true;
        }

        private static bool IsServer()
        {
            ConnectionManager net = SingletonMonoBehaviour<ConnectionManager>.Instance;
            return net != null && net.IsServer;
        }

        private static string Text(string key, string fallback)
        {
            string value = Localization.Get(key);
            if (string.IsNullOrEmpty(value) || value == key)
            {
                return fallback;
            }

            return value;
        }

        private static string Fill(string pattern, params object[] args)
        {
            try
            {
                return string.Format(pattern, args);
            }
            catch (FormatException)
            {
                return pattern;
            }
        }

        private static string Clean(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return "Player";
            }

            return value.Replace("{", "{{").Replace("}", "}}").Replace("\t", " ").Replace("\r", " ").Replace("\n", " ");
        }

        private static void Load()
        {
            Records.Clear();
            Night.Clear();
            savedDay = 0;
            nightDirty = false;
            nightSavedAt = 0;
            LoadRecords();
            LoadNight();
        }

        private static void LoadRecords()
        {
            string path = RecordPath();
            if (path == null || !File.Exists(path))
            {
                return;
            }

            string[] lines = File.ReadAllLines(path);
            for (int i = 0; i < lines.Length; i++)
            {
                if (i == 0 && lines[i] == "v1")
                {
                    continue;
                }

                string[] parts = lines[i].Split('\t');
                if (parts.Length >= 2 && int.TryParse(parts[1], out int best) && !string.IsNullOrEmpty(parts[0]))
                {
                    Records[parts[0]] = best;
                }
            }
        }

        private static void LoadNight()
        {
            string path = NightPath();
            if (path == null || !File.Exists(path))
            {
                return;
            }

            string[] lines = File.ReadAllLines(path);
            for (int i = 0; i < lines.Length; i++)
            {
                if (i == 0 && lines[i] == "v1")
                {
                    continue;
                }

                if (lines[i].StartsWith("day\t", StringComparison.Ordinal))
                {
                    int day;
                    if (int.TryParse(lines[i].Substring(4), out day))
                    {
                        savedDay = day;
                    }

                    continue;
                }

                string[] parts = lines[i].Split('\t');
                if (parts.Length < 3 || !int.TryParse(parts[1], out int count) || string.IsNullOrEmpty(parts[0]))
                {
                    continue;
                }

                string name = parts.Length > 2 ? parts[2] : "Player";
                int saved = Records.TryGetValue(parts[0], out int best) ? best : -1;
                Night[parts[0]] = new Row
                {
                    Key = parts[0],
                    Name = name,
                    Count = count,
                    BeatSent = saved >= 0 && count > saved
                };
            }
        }

        private static void SaveRecords()
        {
            string path = RecordPath();
            if (path == null)
            {
                return;
            }

            List<string> lines = new List<string> { "v1" };
            foreach (KeyValuePair<string, int> pair in Records)
            {
                lines.Add(pair.Key.Replace("\t", " ") + "\t" + pair.Value);
            }

            File.WriteAllLines(path, lines);
        }

        private static void FlushNightIfDue()
        {
            if (!nightDirty)
            {
                return;
            }

            if (nightSavedAt != 0 && Environment.TickCount - nightSavedAt < 10000)
            {
                return;
            }

            SaveNight();
        }

        private static void SaveNight()
        {
            string path = NightPath();
            if (path == null)
            {
                return;
            }

            List<string> lines = new List<string>
            {
                "v1",
                "day\t" + GameStats.GetInt(EnumGameStats.BloodMoonDay)
            };
            foreach (KeyValuePair<string, Row> pair in Night)
            {
                Row row = pair.Value;
                row.Key = pair.Key;
                lines.Add(pair.Key.Replace("\t", " ") + "\t" + row.Count + "\t" + Clean(row.Name).Replace("{{", "{").Replace("}}", "}"));
            }

            File.WriteAllLines(path, lines);
            nightDirty = false;
            nightSavedAt = Environment.TickCount;
        }

        private static void DeleteNight()
        {
            string path = NightPath();
            if (path != null && File.Exists(path))
            {
                File.Delete(path);
            }

            nightDirty = false;
        }

        private static string RecordPath()
        {
            return SavePath("BMKillCounter.records.tsv");
        }

        private static string NightPath()
        {
            return SavePath("BMKillCounter.night.tsv");
        }

        private static string SavePath(string fileName)
        {
            try
            {
                string dir = GameIO.GetSaveGameDir();
                if (string.IsNullOrEmpty(dir))
                {
                    return null;
                }

                return Path.Combine(dir, fileName);
            }
            catch (Exception)
            {
                return null;
            }
        }

        private sealed class Row
        {
            public string Key;
            public string Name;
            public int Count;
            public bool BeatSent;
        }
    }
}
