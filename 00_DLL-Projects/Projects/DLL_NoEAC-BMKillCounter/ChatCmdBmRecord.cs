using System;

// BM Kill Counter chat command that shows blood moon records.
namespace BMKillCounter
{
    public static class ChatCmdBmRecord
    {
        public static ModEvents.EModEventResult OnChatMessage(ref ModEvents.SChatMessageData data)
        {
            string raw = data.Message;
            if (string.IsNullOrWhiteSpace(raw))
            {
                return ModEvents.EModEventResult.Continue;
            }

            string text = raw.Trim();
            if (!text.StartsWith("/", StringComparison.Ordinal))
            {
                return ModEvents.EModEventResult.Continue;
            }

            string withoutSlash = text.Substring(1).Trim();
            if (string.IsNullOrEmpty(withoutSlash))
            {
                return ModEvents.EModEventResult.Continue;
            }

            string[] parts = withoutSlash.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0)
            {
                return ModEvents.EModEventResult.Continue;
            }

            string cmd = parts[0].ToLowerInvariant();
            if (cmd != "agfbm")
            {
                return ModEvents.EModEventResult.Continue;
            }

            int senderEntityId = data.SenderEntityId;
            if (senderEntityId < 0)
            {
                return ModEvents.EModEventResult.StopHandlersAndVanilla;
            }

            EntityPlayer player = GameManager.Instance?.World?.GetEntity(senderEntityId) as EntityPlayer;
            KillCounter.TellRecord(player);
            return ModEvents.EModEventResult.StopHandlersAndVanilla;
        }
    }
}