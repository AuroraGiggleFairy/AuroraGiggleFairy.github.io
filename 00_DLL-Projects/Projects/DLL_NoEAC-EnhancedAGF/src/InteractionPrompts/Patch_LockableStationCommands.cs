using System;
using System.Collections.Generic;
using HarmonyLib;
using Platform;
using UnityEngine;

namespace ExpandedInteractionPrompts
{
    internal sealed class RemoteStationLock : ILockable
    {
        private readonly Vector3i _pos;
        private readonly bool _locked;
        private readonly bool _hasPin;
        private readonly PlatformUserIdentifierAbs _owner;

        public RemoteStationLock(Vector3i pos, bool locked, bool hasPin, PlatformUserIdentifierAbs owner)
        {
            _pos = pos;
            _locked = locked;
            _hasPin = hasPin;
            _owner = owner;
        }

        public bool IsLocked() => _locked;

        public void SetLocked(bool isLocked)
        {
            LockableStationsClient.SendLockChat(isLocked ? "lock" : "unlock");
        }

        public PlatformUserIdentifierAbs GetOwner() => _owner;

        public void SetOwner(PlatformUserIdentifierAbs userIdentifier)
        {
            _ = userIdentifier;
        }

        public bool IsUserAllowed(PlatformUserIdentifierAbs userIdentifier)
        {
            return userIdentifier != null && _owner != null && _owner.Equals(userIdentifier);
        }

        public List<PlatformUserIdentifierAbs> GetUsers()
        {
            return new List<PlatformUserIdentifierAbs>();
        }

        public bool LocalPlayerIsOwner()
        {
            return IsOwner(PlatformManager.InternalLocalUserIdentifier);
        }

        public bool IsOwner(PlatformUserIdentifierAbs userIdentifier)
        {
            return userIdentifier != null && _owner != null && _owner.Equals(userIdentifier);
        }

        public bool HasPassword() => _hasPin;

        public bool CheckPassword(string password, PlatformUserIdentifierAbs userIdentifier, out bool changed)
        {
            changed = false;
            _ = userIdentifier;
            _ = _pos;
            if (string.IsNullOrEmpty(password))
                return false;
            LockableStationsClient.SendLockChat(LocalPlayerIsOwner() ? "pin set " + password : "pin use " + password);
            return true;
        }

        public string GetPassword() => string.Empty;

        public string GetPasswordHash() => string.Empty;

        public string GetHashForPassword(string password) => Utils.HashString(password ?? string.Empty);

        public bool SetPasswordHash(string passwordHash, PlatformUserIdentifierAbs userIdentifier)
        {
            _ = passwordHash;
            _ = userIdentifier;
            return LocalPlayerIsOwner();
        }

        public bool CheckPasswordHash(string password, PlatformUserIdentifierAbs userIdentifier)
        {
            return CheckPassword(password, userIdentifier, out _);
        }
    }

    internal static class LockableStationCommandPatches
    {
        private static bool TryBuild(WorldBase world, Vector3i blockPos, BlockActivationCommand[] existing, out BlockActivationCommand[] result)
        {
            result = existing;
            if (world == null)
                return false;
            if (!LockableStationsClient.TryGetUiFlags(world, blockPos, out bool isLocked, out bool canLock, out bool canUnlock, out _, out _))
                return false;

            BlockActivationCommand extra;
            if (isLocked)
                extra = new BlockActivationCommand("unlock", "unlock", canUnlock);
            else
                extra = new BlockActivationCommand("lock", "lock", canLock);

            BlockActivationCommand keypad = new BlockActivationCommand("keypad", "keypad", _enabled: true);
            int count = existing?.Length ?? 0;
            result = new BlockActivationCommand[count + 2];
            if (count > 0)
                System.Array.Copy(existing, result, count);
            result[count] = extra;
            result[count + 1] = keypad;
            return true;
        }

        private static bool TryHandle(string commandName, WorldBase world, Vector3i blockPos, EntityPlayerLocal player)
        {
            if (!string.Equals(commandName, "lock") && !string.Equals(commandName, "unlock") && !string.Equals(commandName, "keypad"))
                return false;
            if (!LockableStationsClient.CanShowStationLock(world, blockPos, out bool isLocked, out var owner, out _))
                return false;

            if (string.Equals(commandName, "keypad"))
            {
                LockableStationsClient.TryGetUiFlags(world, blockPos, out _, out _, out _, out bool hasPin, out owner);
                LocalPlayerUI ui = LocalPlayerUI.GetUIForPlayer(player);
                if (ui != null)
                    XUiC_KeypadWindow.Open(ui, new RemoteStationLock(blockPos, isLocked, hasPin, owner));
                return true;
            }

            LockableStationsClient.SendLockChat(commandName);
            return true;
        }

        [HarmonyPatch(typeof(BlockWorkstation), nameof(BlockWorkstation.GetBlockActivationCommands))]
        public static class Patch_Workstation_Commands
        {
            public static bool Prepare() => LockableStationsGate.IsLoaded;

            public static void Postfix(ref BlockActivationCommand[] __result, WorldBase _world, Vector3i _blockPos)
            {
                if (TryBuild(_world, _blockPos, __result, out var next))
                    __result = next;
            }
        }

        [HarmonyPatch(typeof(BlockCollector), nameof(BlockCollector.GetBlockActivationCommands))]
        public static class Patch_Collector_Commands
        {
            public static bool Prepare() => LockableStationsGate.IsLoaded;

            public static void Postfix(ref BlockActivationCommand[] __result, WorldBase _world, Vector3i _blockPos)
            {
                if (TryBuild(_world, _blockPos, __result, out var next))
                    __result = next;
            }
        }

        [HarmonyPatch(typeof(BlockPowerSource), nameof(BlockPowerSource.GetBlockActivationCommands))]
        public static class Patch_Power_Commands
        {
            public static bool Prepare() => LockableStationsGate.IsLoaded;

            public static void Postfix(ref BlockActivationCommand[] __result, WorldBase _world, Vector3i _blockPos)
            {
                if (TryBuild(_world, _blockPos, __result, out var next))
                    __result = next;
            }
        }

        [HarmonyPatch(typeof(BlockLauncher), nameof(BlockLauncher.GetBlockActivationCommands))]
        public static class Patch_Launcher_Commands
        {
            public static bool Prepare() => LockableStationsGate.IsLoaded;

            public static void Postfix(ref BlockActivationCommand[] __result, WorldBase _world, Vector3i _blockPos)
            {
                if (TryBuild(_world, _blockPos, __result, out var next))
                    __result = next;
            }
        }

        [HarmonyPatch(typeof(BlockRanged), nameof(BlockRanged.GetBlockActivationCommands))]
        public static class Patch_Ranged_Commands
        {
            public static bool Prepare() => LockableStationsGate.IsLoaded;

            public static void Postfix(ref BlockActivationCommand[] __result, WorldBase _world, Vector3i _blockPos)
            {
                if (TryBuild(_world, _blockPos, __result, out var next))
                    __result = next;
            }
        }

        [HarmonyPatch(typeof(BlockWorkstation), nameof(BlockWorkstation.OnBlockActivated), typeof(string), typeof(WorldBase), typeof(Vector3i), typeof(BlockValue), typeof(EntityPlayerLocal))]
        public static class Patch_Workstation_Activated
        {
            public static bool Prepare() => LockableStationsGate.IsLoaded;

            public static bool Prefix(string _commandName, WorldBase _world, Vector3i _blockPos, EntityPlayerLocal _player, ref bool __result)
            {
                if (!TryHandle(_commandName, _world, _blockPos, _player))
                    return true;
                __result = true;
                return false;
            }
        }

        [HarmonyPatch(typeof(BlockCollector), nameof(BlockCollector.OnBlockActivated), typeof(string), typeof(WorldBase), typeof(Vector3i), typeof(BlockValue), typeof(EntityPlayerLocal))]
        public static class Patch_Collector_Activated
        {
            public static bool Prepare() => LockableStationsGate.IsLoaded;

            public static bool Prefix(string _commandName, WorldBase _world, Vector3i _blockPos, EntityPlayerLocal _player, ref bool __result)
            {
                if (!TryHandle(_commandName, _world, _blockPos, _player))
                    return true;
                __result = true;
                return false;
            }
        }

        [HarmonyPatch(typeof(Block), nameof(Block.OnBlockActivated), typeof(string), typeof(WorldBase), typeof(Vector3i), typeof(BlockValue), typeof(EntityPlayerLocal))]
        public static class Patch_Block_Activated
        {
            public static bool Prepare() => LockableStationsGate.IsLoaded;

            public static bool Prefix(Block __instance, string _commandName, WorldBase _world, Vector3i _blockPos, EntityPlayerLocal _player, ref bool __result)
            {
                if (!(__instance is BlockPowerSource) && !(__instance is BlockLauncher) && !(__instance is BlockRanged))
                    return true;
                Vector3i pos = LockableStationsClient.ResolveParentIfChild(_world, _blockPos);
                if (!TryHandle(_commandName, _world, pos, _player))
                    return true;
                __result = true;
                return false;
            }
        }
    }

    [HarmonyPatch(typeof(XUiC_ChatOutput), "AddMessage")]
    public static class Patch_LockableStationUiChat
    {
        public static bool Prepare() => LockableStationsGate.IsLoaded;

        public static bool Prefix(EnumGameMessages _messageType, EChatType _chatType, ref string _message)
        {
            if (_messageType != EnumGameMessages.Chat || string.IsNullOrEmpty(_message))
                return true;
            if (IsLockStateAlert(_message))
                return false;
            if (_message.IndexOf(LockableStationsClient.UiPrefix, System.StringComparison.Ordinal) < 0)
                return true;
            LockableStationsClient.TryHandleUiReply(_message);
            return false;
        }

        private static bool IsLockStateAlert(string message)
        {
            string lower = message.ToLowerInvariant();
            if (lower.IndexOf("[error]", System.StringComparison.Ordinal) >= 0)
                return false;
            return lower.IndexOf("lockable stations = locked", System.StringComparison.Ordinal) >= 0
                || lower.IndexOf("lockable stations = unlocked", System.StringComparison.Ordinal) >= 0;
        }
    }
}
