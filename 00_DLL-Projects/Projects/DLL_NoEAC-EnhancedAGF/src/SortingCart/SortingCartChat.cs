using System;
using System.IO;
using HarmonyLib;

namespace EnhancedAGF.SortingCart
{
    public static class SortingCartChat
    {
        private const string ProtocolCVar = ".agfSortingCartProtocol";
        private const string SlotsPrefix = "/agf-sc slots ";
        private const int ChunkChars = 160;
        private const int MaxChunks = 80;

        private static bool s_helloSent;
        private static int s_token;
        private static int s_expect;
        private static string[] s_chunks;
        private static int s_got;

        public static void Reset()
        {
            s_helloSent = false;
        }

        public static void TryHello()
        {
            if (s_helloSent)
                return;

            EntityPlayerLocal player = GameManager.Instance?.World?.GetPrimaryPlayer();
            ConnectionManager manager = SingletonMonoBehaviour<ConnectionManager>.Instance;
            if (player?.Buffs == null || manager == null || manager.IsServer)
                return;

            if (!player.Buffs.HasCustomVar(ProtocolCVar))
                return;

            s_helloSent = true;
            Send("/agf-sc proto hello");
        }

        public static void Request(EntityPlayer player, Bag bag, int entityId)
        {
            if (player?.Buffs == null || !player.Buffs.HasCustomVar(ProtocolCVar) || bag?.ItemGrid?.items == null)
                return;

            TryHello();
            ItemStack[] source = bag.ItemGrid.items;
            ItemStack[] copy = new ItemStack[source.Length];
            for (int i = 0; i < source.Length; i++)
                copy[i] = (source[i] ?? ItemStack.Empty).Clone();

            string payload = Encode(copy);
            if (payload == null)
                return;

            int count = Math.Max(1, (payload.Length + ChunkChars - 1) / ChunkChars);
            if (count > MaxChunks)
                return;

            s_expect = ++s_token;
            s_chunks = null;
            s_got = 0;
            byte mode = entityId == 0 ? (byte)0 : (byte)1;
            for (int i = 0; i < count; i++)
            {
                int start = i * ChunkChars;
                int len = Math.Min(ChunkChars, payload.Length - start);
                Send("/agf-sc snap " + s_expect + " " + i + " " + count + " " + mode + " " + entityId + " " + payload.Substring(start, len));
            }
        }

        public static bool TryAccept(string message)
        {
            if (string.IsNullOrEmpty(message) || !message.StartsWith(SlotsPrefix, StringComparison.Ordinal))
                return false;

            string[] parts = message.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 7
                || !int.TryParse(parts[2], out int token)
                || !int.TryParse(parts[3], out int index)
                || !int.TryParse(parts[4], out int count)
                || !int.TryParse(parts[5], out int entityId)
                || token != s_expect
                || count < 1
                || count > MaxChunks
                || index < 0
                || index >= count)
            {
                return true;
            }

            if (s_chunks == null || s_chunks.Length != count)
            {
                s_chunks = new string[count];
                s_got = 0;
            }

            if (s_chunks[index] == null)
                s_got++;

            s_chunks[index] = parts.Length > 7 ? parts[7] : string.Empty;
            if (s_got < count)
                return true;

            ItemStack[] slots = Decode(string.Concat(s_chunks));
            s_chunks = null;
            s_got = 0;
            if (slots != null)
                Apply(entityId, slots);

            return true;
        }

        private static void Apply(int entityId, ItemStack[] slots)
        {
            EntityPlayerLocal player = GameManager.Instance?.World?.GetPrimaryPlayer();
            if (player == null)
                return;

            if (entityId == 0)
            {
                if (player.bag == null)
                    return;

                player.bag.SetSlots(slots);
                player.bPlayerStatsChanged = true;
                player.bag.onBackpackChanged();
                return;
            }

            Entity entity = GameManager.Instance.World.GetEntity(entityId);
            Bag bag = entity is EntityVehicle vehicle ? vehicle.bag : entity is EntityDrone drone ? drone.bag : null;
            bag?.SetSlots(slots);
        }

        private static void Send(string message)
        {
            EntityPlayerLocal player = GameManager.Instance?.World?.GetPrimaryPlayer();
            ConnectionManager manager = SingletonMonoBehaviour<ConnectionManager>.Instance;
            if (player == null || manager == null || manager.IsServer)
                return;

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

        private static string Encode(ItemStack[] slots)
        {
            using (MemoryStream stream = new MemoryStream())
            using (PooledBinaryWriter writer = new PooledBinaryWriter())
            {
                writer.SetBaseStream(stream);
                GameUtils.WriteItemStack(writer, slots);
                writer.Flush();
                return Convert.ToBase64String(stream.ToArray());
            }
        }

        private static ItemStack[] Decode(string payload)
        {
            try
            {
                byte[] bytes = Convert.FromBase64String(payload);
                using (MemoryStream stream = new MemoryStream(bytes))
                using (PooledBinaryReader reader = new PooledBinaryReader())
                {
                    reader.SetBaseStream(stream);
                    return GameUtils.ReadItemStack(reader) ?? new ItemStack[0];
                }
            }
            catch (Exception)
            {
                return null;
            }
        }
    }

    [HarmonyPatch(typeof(NetPackageChat), nameof(NetPackageChat.ProcessPackage))]
    public static class Patch_SortingCartChat
    {
        public static bool Prefix(NetPackageChat __instance)
        {
            string message = AccessTools.Field(typeof(NetPackageChat), "msg")?.GetValue(__instance) as string;
            return !SortingCartChat.TryAccept(message);
        }
    }
}
