using System;
using System.Reflection;
using Platform;
using UnityEngine;

namespace ExpandedInteractionPrompts
{
    internal static class LockableStationsGate
    {
        public const string ModName = "AGF-LockableStations";

        private static readonly string[] ModNames =
        {
            ModName,
            "AGF-VPS-LockableStations"
        };

        private static bool _resolved;
        private static bool _loaded;

        public static bool IsLoaded
        {
            get
            {
                if (!_resolved)
                    Resolve();
                return _loaded;
            }
        }

        public static void Resolve()
        {
            _loaded = Detect();
            _resolved = true;
        }

        private static bool Detect()
        {
            try
            {
                for (int i = 0; i < ModNames.Length; i++)
                {
                    if (ModManager.GetMod(ModNames[i]) != null)
                        return true;
                }
            }
            catch
            {
            }

            return ScreamerAlertEnhancedGate.FindLoadedType("LockableWorkstations.LockableWorkstationHelpers") != null;
        }
    }

    internal static class LockableStationsClient
    {
        internal const string UiPrefix = "AGF-LS-UI";

        private delegate bool TryGetPromptLockDel(
            WorldBase world,
            Vector3i blockPos,
            out bool isLocked,
            out PlatformUserIdentifierAbs owner,
            out bool accessDenied);

        private static readonly TryGetPromptLockDel Query = BindQuery();
        private static int s_frame = -1;
        private static Vector3i s_pos;
        private static bool s_ok;
        private static bool s_locked;
        private static bool s_denied;
        private static PlatformUserIdentifierAbs s_owner;

        private static Vector3i s_cachePos;
        private static bool s_cacheValid;
        private static bool s_cacheLocked;
        private static bool s_cacheDenied;
        private static bool s_cacheCanLock;
        private static bool s_cacheCanUnlock;
        private static bool s_cacheHasPin;
        private static PlatformUserIdentifierAbs s_cacheOwner;
        private static float s_nextRequestAt;
        private static Vector3i s_pendingPos;

        public static bool IsAvailable => LockableStationsGate.IsLoaded && (Query != null || s_cacheValid);

        public static bool ServerUiLinked { get; private set; }

        private static TryGetPromptLockDel BindQuery()
        {
            Type helpers = ScreamerAlertEnhancedGate.FindLoadedType("LockableWorkstations.LockableWorkstationHelpers");
            var method = helpers == null
                ? null
                : helpers.GetMethod(
                    "TryGetPromptLock",
                    BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic,
                    null,
                    new[]
                    {
                        typeof(WorldBase),
                        typeof(Vector3i),
                        typeof(bool).MakeByRefType(),
                        typeof(PlatformUserIdentifierAbs).MakeByRefType(),
                        typeof(bool).MakeByRefType()
                    },
                    null);
            if (method == null)
                return null;

            if (!string.Equals(method.DeclaringType?.Assembly?.GetName()?.Name, "LockableStations", StringComparison.Ordinal))
                return null;

            return (TryGetPromptLockDel)Delegate.CreateDelegate(typeof(TryGetPromptLockDel), method);
        }

        public static Vector3i ResolveParentIfChild(WorldBase world, Vector3i blockPos)
        {
            if (world == null)
                return blockPos;

            BlockValue block = world.GetBlock(blockPos);
            if (!block.ischild || block.Block?.multiBlockPos == null)
                return blockPos;

            return block.Block.multiBlockPos.GetParentPos(blockPos, block);
        }

        public static bool TryGetLockState(
            WorldBase world,
            Vector3i blockPos,
            out bool isLocked,
            out PlatformUserIdentifierAbs owner,
            out bool accessDenied)
        {
            int frame = Time.frameCount;
            if (frame == s_frame && blockPos.Equals(s_pos))
            {
                isLocked = s_locked;
                owner = s_owner;
                accessDenied = s_denied;
                return s_ok;
            }

            s_frame = frame;
            s_pos = blockPos;
            s_ok = QueryLock(world, blockPos, out s_locked, out s_owner, out s_denied);
            isLocked = s_locked;
            owner = s_owner;
            accessDenied = s_denied;
            return s_ok;
        }

        public static bool CanShowStationLock(
            WorldBase world,
            Vector3i blockPos,
            out bool isLocked,
            out PlatformUserIdentifierAbs owner,
            out bool accessDenied)
        {
            isLocked = false;
            owner = null;
            accessDenied = false;
            return TryGetLockState(world, blockPos, out isLocked, out owner, out accessDenied);
        }

        public static bool TryGetUiFlags(WorldBase world, Vector3i blockPos, out bool isLocked, out bool canLock, out bool canUnlock, out bool hasPin, out PlatformUserIdentifierAbs owner)
        {
            isLocked = false;
            canLock = false;
            canUnlock = false;
            hasPin = false;
            owner = null;
            if (!CanShowStationLock(world, blockPos, out isLocked, out owner, out _))
                return false;

            if (s_cacheValid && s_cachePos.Equals(blockPos))
            {
                canLock = s_cacheCanLock;
                canUnlock = s_cacheCanUnlock;
                hasPin = s_cacheHasPin;
                return true;
            }

            canLock = !isLocked;
            canUnlock = isLocked;
            return true;
        }

        public static bool TryHandleUiReply(string message)
        {
            if (string.IsNullOrEmpty(message) || message.IndexOf(UiPrefix, StringComparison.Ordinal) < 0)
                return false;

            int start = message.IndexOf(UiPrefix, StringComparison.Ordinal);
            string payload = message.Substring(start).Trim();
            string[] parts = payload.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 3)
                return true;

            string[] xyz = parts[1].Split(',');
            if (xyz.Length != 3
                || !int.TryParse(xyz[0], out int x)
                || !int.TryParse(xyz[1], out int y)
                || !int.TryParse(xyz[2], out int z)
                || !int.TryParse(parts[2], out int supported))
            {
                return true;
            }

            ServerUiLinked = true;
            Vector3i pos = new Vector3i(x, y, z);
            if (supported == 0)
            {
                if (s_cachePos.Equals(pos))
                    s_cacheValid = false;
                return true;
            }

            if (parts.Length < 8)
                return true;

            s_cachePos = pos;
            s_cacheValid = true;
            s_cacheLocked = parts[3] == "1";
            s_cacheDenied = parts[4] == "1";
            s_cacheCanLock = parts[5] == "1";
            s_cacheCanUnlock = parts[6] == "1";
            s_cacheHasPin = parts[7] == "1";
            s_cacheOwner = parts.Length > 8 ? ParseUser(parts[8]) : null;
            s_frame = -1;
            return true;
        }

        public static void SendLockChat(string command)
        {
            if (!LockableStationsGate.IsLoaded)
                return;
            SendChat("/agfls " + command);
        }

        private static bool QueryLock(
            WorldBase world,
            Vector3i blockPos,
            out bool isLocked,
            out PlatformUserIdentifierAbs owner,
            out bool accessDenied)
        {
            isLocked = false;
            owner = null;
            accessDenied = false;
            if (!LockableStationsGate.IsLoaded || world == null)
                return false;

            Vector3i pos = ResolveParentIfChild(world, blockPos);
            if (Query != null && Query(world, pos, out isLocked, out owner, out accessDenied))
                return true;

            if (s_cacheValid && s_cachePos.Equals(pos))
            {
                isLocked = s_cacheLocked;
                owner = s_cacheOwner;
                accessDenied = s_cacheDenied;
                return true;
            }

            if (IsSupportedTile(world, pos))
                RequestRemote(pos);

            return false;
        }

        private static bool IsSupportedTile(WorldBase world, Vector3i pos)
        {
            TileEntity te = world?.GetTileEntity(pos);
            return te is TileEntityWorkstation
                || te is TileEntityCollector
                || te is TileEntityPowerSource
                || te is TileEntityPoweredRangedTrap;
        }

        private static void RequestRemote(Vector3i pos)
        {
            if (!LockableStationsGate.IsLoaded || GameManager.IsDedicatedServer)
                return;
            if (s_pendingPos.Equals(pos) && Time.unscaledTime < s_nextRequestAt)
                return;

            s_pendingPos = pos;
            s_nextRequestAt = Time.unscaledTime + 0.35f;
            SendChat("/agfls ui " + pos.x + " " + pos.y + " " + pos.z);
        }

        private static void SendChat(string message)
        {
            EntityPlayerLocal player = GameManager.Instance?.World?.GetPrimaryPlayer();
            ConnectionManager manager = SingletonMonoBehaviour<ConnectionManager>.Instance;
            if (player == null || manager == null)
                return;

            if (manager.IsServer)
            {
                GameManager.Instance.ChatMessageServer(
                    null,
                    EChatType.Global,
                    player.entityId,
                    message,
                    null,
                    EMessageSender.SenderIdAsPlayer);
                return;
            }

            NetPackageChat package = NetPackageManager.GetPackage<NetPackageChat>();
            if (package == null)
                return;

            manager.SendToServer(package.Setup(
                EChatType.Global,
                player.entityId,
                message,
                null,
                EMessageSender.SenderIdAsPlayer,
                GeneratedTextManager.BbCodeSupportMode.Supported));
        }

        private static PlatformUserIdentifierAbs ParseUser(string combined)
        {
            if (string.IsNullOrEmpty(combined) || combined == "0")
                return null;
            return PlatformUserIdentifierAbs.FromCombinedString(combined, _logErrors: false);
        }
    }
}
