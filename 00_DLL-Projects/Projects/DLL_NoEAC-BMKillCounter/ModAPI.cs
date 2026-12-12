using HarmonyLib;

// BM Kill Counter entry point: hooks game events when the mod loads.
namespace BMKillCounter
{
    public class ModAPI : IModApi
    {
        public void InitMod(Mod modInstance)
        {
            new Harmony("com.agfprojects.bmkillcounter").PatchAll();
            ModEvents.GameUpdate.RegisterHandler(KillCounter.OnUpdate);
            ModEvents.EntityKilled.RegisterHandler(KillCounter.OnKilled);
            ModEvents.PlayerSpawnedInWorld.RegisterHandler(KillCounter.OnSpawn);
            ModEvents.WorldShuttingDown.RegisterHandler(KillCounter.OnWorldDown);
            ModEvents.ChatMessage.RegisterHandler((ref ModEvents.SChatMessageData data) =>
            {
                return ChatCmdBmRecord.OnChatMessage(ref data);
            });
            Log.Out("[BMKillCounter] loaded.");
        }
    }
}