using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace ExpandedInteractionPrompts
{
    // Runs after the other activation postfixes so the watt pill is added onto the finished prompt.
    [HarmonyPatch]
    public static class Patch_PowerDrawPrompt
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            var args = new[]
            {
                typeof(WorldBase),
                typeof(BlockValue),
                typeof(Vector3i),
                typeof(EntityAlive)
            };
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly;
            var methods = new List<MethodBase>();
            Assembly[] assemblies;
            try
            {
                assemblies = AppDomain.CurrentDomain.GetAssemblies();
            }
            catch
            {
                assemblies = new[] { typeof(BlockPowered).Assembly };
            }

            for (int a = 0; a < assemblies.Length; a++)
            {
                Type[] types;
                try
                {
                    types = assemblies[a].GetTypes();
                }
                catch (ReflectionTypeLoadException ex)
                {
                    types = ex.Types;
                }
                catch
                {
                    continue;
                }

                if (types == null)
                    continue;

                for (int i = 0; i < types.Length; i++)
                {
                    Type type = types[i];
                    if (type == null || !typeof(BlockPowered).IsAssignableFrom(type))
                        continue;

                    MethodInfo method = type.GetMethod("GetActivationText", flags, null, args, null);
                    if (method != null)
                        methods.Add(method);
                }
            }

            return methods;
        }

        [HarmonyPostfix]
        [HarmonyPriority(Priority.Last)]
        public static void Postfix(WorldBase __0, Vector3i __2, ref string __result)
        {
            if (string.IsNullOrEmpty(__result))
                return;
            if (PromptStateHelpers.IsJammedPrompt(__result) || PromptStateHelpers.IsDeniedStoragePrompt(__result))
                return;

            string row = PromptStateHelpers.TryFormatPowerDraw(__0, __2);
            if (string.IsNullOrEmpty(row))
                return;

            __result = PromptStateHelpers.AppendDetailRow(__result, row);
        }
    }
}
