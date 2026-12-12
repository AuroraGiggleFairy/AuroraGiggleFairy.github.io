using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace TerrainBlocks
{
    public class ModAPI : IModApi
    {
        public static Mod ModInstance { get; private set; }

        public void InitMod(Mod _modInstance)
        {
            ModInstance = _modInstance;
            Log.Out("[TerrainBlocks] Initializing Terrain Blocks Mod...");
            Harmony harmony = new Harmony(GetType().ToString());
            harmony.PatchAll(Assembly.GetExecutingAssembly());
            Log.Out("[TerrainBlocks] Initialized successfully.");
        }
    }

    [HarmonyPatch(typeof(ReflectionHelpers), nameof(ReflectionHelpers.GetTypeWithPrefix))]
    public static class ReflectionHelpers_GetTypeWithPrefix_Patch
    {
        public static bool Prefix(string _prefix, string _name, ref Type __result)
        {
            if (_name == "TerrainCube" || _name == "BlockShapeTerrainCube")
            {
                __result = typeof(BlockShapeTerrainCube);
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(Voxel), "terrainMeshHit")]
    public static class Voxel_terrainMeshHit_Patch
    {
        public static bool Prefix(World _world, Vector3 dirNormalized, string phsxTag, Vector3 phsxHitpPoint, HitInfoDetails.VoxelData lastHitData, int _layerMask, int _hitMask)
        {
            ChunkCluster chunkCache = _world.ChunkCache;
            if (chunkCache == null)
            {
                return true;
            }

            Vector3 worldPos = phsxHitpPoint + dirNormalized * 0.01f;
            Vector3 vector = chunkCache.ToLocalPosition(worldPos);
            Vector3i blockPos = World.worldToBlockPos(vector);
            BlockValue blockValue = chunkCache.GetBlock(blockPos);

            if (blockValue.Block != null && blockValue.Block.shape is BlockShapeTerrainCube)
            {
                Voxel.voxelRayHitInfo.hit.blockPos = blockPos;
                Voxel.voxelRayHitInfo.hit.voxelData = HitInfoDetails.VoxelData.GetFrom(chunkCache, blockPos);

                int num2 = Voxel.calcBestNormalToRaycastHit(chunkCache);
                Voxel.voxelRayHitInfo.hit.blockFace = Voxel.normalToFaces[num2];

                Vector3 localDir = chunkCache.ToLocalVector(dirNormalized);
                Ray ray = new Ray(vector, -1f * localDir);
                Voxel.voxelRayHitInfo.lastBlockPos = Voxel.OneVoxelStep(World.worldToBlockPos(ray.origin), ray.origin, ray.direction, out var hitPos, out var _);

                return false;
            }

            return true;
        }
    }
}

