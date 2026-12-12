using HarmonyLib;
using UnityEngine;
using System.Collections.Generic;

// Screamer Alert scout patch: tracks scout screamers as the scout spawner updates.
[HarmonyPatch(typeof(AIScoutHordeSpawner), "SpawnUpdate")]
public class AIScoutHordeSpawnerSpawnUpdatePatch
{
    // Looked up once: finding the private hordeList field by name on every scout update was slow.
    private static readonly System.Reflection.FieldInfo HordeListField = typeof(AIScoutHordeSpawner).GetField("hordeList", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

    static void Postfix(AIScoutHordeSpawner __instance)
    {
        if (ScreamerAlertManager.Instance == null)
            return;

        var hordeListField = HordeListField;
        var hordeList = hordeListField?.GetValue(__instance) as IList<AIScoutHordeSpawner.ZombieCommand>;
        if (hordeList == null)
        {
            return;
        }
        int i = 0;
        foreach (var zombieCmd in hordeList)
        {
            if (zombieCmd == null || zombieCmd.Zombie == null || zombieCmd.Zombie.EntityClass == null)
            {
            }
            else
            {
                string className = zombieCmd.Zombie.EntityClass.entityClassName.ToLower();
                if (!className.Contains("screamer"))
                {
                    if (ScreamerAlertManager.Instance.persistentHordeZombieIds.Add(zombieCmd.Zombie.entityId))
                    {
                        ScreamerAlertHybridRouting.NotifyVanillaPlayersOnHordeSpawn(zombieCmd.Zombie as EntityAlive);
                    }
                }
            }
            i++;
        }
    }
}
