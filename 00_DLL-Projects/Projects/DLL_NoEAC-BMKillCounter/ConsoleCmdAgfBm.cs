using System;
using System.Collections.Generic;

// BM Kill Counter console command for admins to list or wipe records.
namespace BMKillCounter
{
    public class ConsoleCmdAgfBm : ConsoleCmdAbstract
    {
        private const string Prefix = "[BMKillCounter] ";

        private const string UsageFallback =
            "[86A67F][Usage:\n  agf-bm\n  agf-bm list\n  agf-bm wipe <all|player>][-]";

        public override string[] getCommands()
        {
            return new[] { "agf-bm" };
        }

        public override int DefaultPermissionLevel
        {
            get { return 0; }
        }

        public override string getDescription()
        {
            return KillCounter.Localize("agfBmDescription", "Admin controls for Blood Moon kill records.");
        }

        public override string getHelp()
        {
            return KillCounter.Localize("agfBmUsage", UsageFallback);
        }

        public override void Execute(List<string> _params, CommandSenderInfo _senderInfo)
        {
            if (_params == null || _params.Count == 0 || string.Equals(_params[0], "help", StringComparison.OrdinalIgnoreCase))
            {
                OutputUsage();
                return;
            }

            string sub = _params[0].Trim().ToLowerInvariant();
            switch (sub)
            {
                case "list":
                    HandleList();
                    return;
                case "wipe":
                    HandleWipe(_params);
                    return;
                default:
                    OutputUsage();
                    return;
            }
        }

        private static void OutputUsage()
        {
            string text = KillCounter.Localize("agfBmUsage", UsageFallback);
            string[] lines = text.Split(new[] { '\n' }, StringSplitOptions.None);
            for (int i = 0; i < lines.Length; i++)
            {
                SdtdConsole.Instance.Output(lines[i]);
            }
        }

        private static void HandleList()
        {
            KillCounter.EnsureLoaded();
            List<EntityPlayer> players = GameManager.Instance?.World?.Players?.list;
            int total = 0;
            int index = 0;
            if (players != null)
            {
                for (int i = 0; i < players.Count; i++)
                {
                    EntityPlayer player = players[i];
                    if (player == null)
                    {
                        continue;
                    }

                    int record = KillCounter.GetRecord(player);
                    SdtdConsole.Instance.Output(Prefix + KillCounter.Localize("agfBmListLine", "[B8A3D8][{0}. id={1}, {2}, record={3}][-]", index, player.entityId, SafePlayerName(player), record));
                    index++;
                    total++;
                }
            }

            SdtdConsole.Instance.Output(Prefix + KillCounter.Localize("agfBmListTotal", "[B8A3D8][total online={0}][-]", total));
        }

        private static void HandleWipe(List<string> args)
        {
            if (args.Count < 2 || string.IsNullOrWhiteSpace(args[1]))
            {
                OutputUsage();
                return;
            }

            KillCounter.EnsureLoaded();
            if (KillCounter.IsBloodMoonActive())
            {
                Line("agfBmWipeBlocked", "[C38FAE][Blood moon in progress, wipe refused.][-]");
                return;
            }

            string target = args[1].Trim();
            if (string.Equals(target, "all", StringComparison.OrdinalIgnoreCase))
            {
                KillCounter.WipeAll();
                Line("agfBmWipeAllDone", "[B8A3D8][Cleared all blood moon records.][-]");
                return;
            }

            int entityId;
            if (int.TryParse(target, out entityId))
            {
                EntityPlayer byId = GameManager.Instance?.World?.GetEntity(entityId) as EntityPlayer;
                if (byId == null)
                {
                    Line("agfBmWipeNoMatch", "[C38FAE][No match.][-]");
                    return;
                }

                ReportOnlineWipe(byId);
                return;
            }

            List<EntityPlayer> onlineMatches = FindOnlineByName(target);
            if (onlineMatches.Count > 1)
            {
                Line("agfBmWipeMultiMatch", "[C38FAE][More than one match.][-]");
                return;
            }

            if (onlineMatches.Count == 1)
            {
                ReportOnlineWipe(onlineMatches[0]);
                return;
            }

            string displayName;
            switch (KillCounter.TryWipeBySavedName(target, out displayName))
            {
                case KillCounter.NameWipeResult.Wiped:
                    Line("agfBmWipePlayerDoneOffline", "[B8A3D8][Cleared record for {0}.][-]", SafeName(displayName));
                    return;
                case KillCounter.NameWipeResult.NoRecord:
                    Line("agfBmWipeNoRecordOffline", "[C38FAE][No record for {0}.][-]", SafeName(displayName));
                    return;
                case KillCounter.NameWipeResult.Multiple:
                    Line("agfBmWipeMultiMatch", "[C38FAE][More than one match.][-]");
                    return;
                case KillCounter.NameWipeResult.Unavailable:
                    Line("agfBmWipeNotFoundOnline", "[C38FAE][Not found online.][-]");
                    return;
                default:
                    Line("agfBmWipeNoMatch", "[C38FAE][No match.][-]");
                    return;
            }
        }

        private static void ReportOnlineWipe(EntityPlayer player)
        {
            bool hadRecord;
            if (!KillCounter.TryWipePlayer(player, out hadRecord))
            {
                Line("agfBmWipeNoMatch", "[C38FAE][No match.][-]");
                return;
            }

            string name = SafePlayerName(player);
            if (hadRecord)
            {
                Line("agfBmWipePlayerDone", "[B8A3D8][Cleared record for id={0}, {1}.][-]", player.entityId, name);
            }
            else
            {
                Line("agfBmWipeNoRecord", "[C38FAE][No record for id={0}, {1}.][-]", player.entityId, name);
            }
        }

        private static List<EntityPlayer> FindOnlineByName(string name)
        {
            List<EntityPlayer> matches = new List<EntityPlayer>();
            List<EntityPlayer> players = GameManager.Instance?.World?.Players?.list;
            if (players == null)
            {
                return matches;
            }

            for (int i = 0; i < players.Count; i++)
            {
                EntityPlayer player = players[i];
                if (player == null)
                {
                    continue;
                }

                if (string.Equals(player.EntityName, name, StringComparison.OrdinalIgnoreCase)
                    && !matches.Contains(player))
                {
                    matches.Add(player);
                }
            }

            return matches;
        }

        private static void Line(string key, string fallback, params object[] args)
        {
            SdtdConsole.Instance.Output(Prefix + KillCounter.Localize(key, fallback, args));
        }

        private static string SafePlayerName(EntityPlayer player)
        {
            if (player == null)
            {
                return "Unknown";
            }

            return SafeName(player.EntityName);
        }

        private static string SafeName(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return "Unknown";
            }

            return name.Replace(",", " ");
        }
    }
}