using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

namespace BMKillCounter
{
    // Builds the set of entity classes the game can spawn during a blood moon.
    // The game's blood moon party spawner uses the "BloodMoonHorde" game stage
    // definition (gamestages.xml); each of its stages lists entity groups
    // (entitygroups.xml). Every entity class in any of those groups counts.
    internal static class BloodMoonTargets
    {
        private const string SpawnerName = "BloodMoonHorde";

        private static HashSet<int> classIds;
        private static bool usingFallback;

        public static bool Contains(EntityAlive killed)
        {
            if (classIds == null)
            {
                Build();
            }

            if (usingFallback)
            {
                return killed.entityType == EntityType.Zombie;
            }

            return classIds.Contains(killed.entityClass);
        }

        public static void Reset()
        {
            classIds = null;
            usingFallback = false;
        }

        private static void Build()
        {
            HashSet<int> set = new HashSet<int>();
            try
            {
                if (GameStageDefinition.TryGetGameStage(SpawnerName, out GameStageDefinition def) && def != null)
                {
                    FieldInfo field = typeof(GameStageDefinition).GetField(
                        "stages",
                        BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                    IEnumerable stages = field?.GetValue(def) as IEnumerable;
                    HashSet<string> seenGroups = new HashSet<string>(StringComparer.Ordinal);
                    if (stages != null)
                    {
                        foreach (object o in stages)
                        {
                            GameStageDefinition.Stage stage = o as GameStageDefinition.Stage;
                            if (stage == null)
                            {
                                continue;
                            }

                            for (int i = 0; i < stage.Count; i++)
                            {
                                GameStageDefinition.SpawnGroup group = stage.GetSpawnGroup(i);
                                if (group != null)
                                {
                                    AddGroup(group.groupName, set, seenGroups);
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Warning("[BMKillCounter] blood moon list: " + ex.Message);
            }

            classIds = set;
            usingFallback = set.Count == 0;
            if (usingFallback)
            {
                Log.Warning("[BMKillCounter] blood moon spawn list not found; counting zombie-type kills instead.");
            }
            else
            {
                Log.Out("[BMKillCounter] blood moon spawn list has " + set.Count + " entity types.");
            }
        }

        private static void AddGroup(string name, HashSet<int> set, HashSet<string> seenGroups)
        {
            if (string.IsNullOrEmpty(name) || !seenGroups.Add(name) || !EntityGroups.list.ContainsKey(name))
            {
                return;
            }

            List<SEntityClassAndProb> entries = EntityGroups.list[name];
            if (entries == null)
            {
                return;
            }

            foreach (SEntityClassAndProb entry in entries)
            {
                if (entry.entityClassId != SEntityClassAndProb.cIdNone)
                {
                    set.Add(entry.entityClassId);
                }
            }
        }
    }
}
