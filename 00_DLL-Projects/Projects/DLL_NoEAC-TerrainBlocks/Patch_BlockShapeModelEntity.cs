using HarmonyLib;
using UnityEngine;

namespace TerrainBlocks
{
    [HarmonyPatch(typeof(BlockShapeModelEntity), "getPrefab")]
    public static class Patch_BlockShapeModelEntity_getPrefab
    {
        public static bool Prefix(BlockShapeModelEntity __instance, ref Transform __result, string ___modelNameWithPath)
        {
            if (TerrainCubeModelManager.IsTerrainCubeModel(___modelNameWithPath, out string modelName) ||
                TerrainCubeModelManager.IsTerrainCubeModel(__instance.modelName, out modelName))
            {
                Transform prefab = TerrainCubeModelManager.GetOrCreatePrefab(modelName);
                if (prefab != null)
                {
                    __result = prefab;
                    return false;
                }
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(BlockShapeModelEntity), nameof(BlockShapeModelEntity.Init))]
    public static class Patch_BlockShapeModelEntity_Init
    {
        public static void Postfix(BlockShapeModelEntity __instance, string ___modelNameWithPath)
        {
            if (TerrainCubeModelManager.IsTerrainCubeModel(___modelNameWithPath, out _) ||
                TerrainCubeModelManager.IsTerrainCubeModel(__instance.modelName, out _))
            {
                __instance.IsSolidCube = true;
                __instance.IsSolidSpace = true;
            }
        }
    }

    [HarmonyPatch(typeof(BlockShapeModelEntity), nameof(BlockShapeModelEntity.OnBlockEntityTransformBeforeActivated))]
    public static class Patch_BlockShapeModelEntity_OnBlockEntityTransformBeforeActivated
    {
        public static bool Prefix(BlockShapeModelEntity __instance, WorldBase _world, Vector3i _blockPos, BlockValue _blockValue, BlockEntityData _ebcd, string ___modelNameWithPath)
        {
            if (TerrainCubeModelManager.IsTerrainCubeModel(___modelNameWithPath, out string modelName) ||
                TerrainCubeModelManager.IsTerrainCubeModel(__instance.modelName, out modelName))
            {
                if (_ebcd != null)
                {
                    TerrainCubeModelManager.PreparePlacedInstance(
                        _ebcd.transform, modelName, _blockPos, _blockValue, __instance.GetRotation(_blockValue));
                }
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(Block), nameof(Block.OnBlockEntityTransformAfterActivated))]
    public static class Patch_Block_OnBlockEntityTransformAfterActivated
    {
        public static void Postfix(Block __instance, WorldBase _world, Vector3i _blockPos, BlockValue _blockValue, BlockEntityData _ebcd)
        {
            if (__instance.shape is BlockShapeModelEntity shape &&
                TerrainCubeModelManager.IsTerrainCubeModel(shape.modelName, out string modelName))
            {
                if (_ebcd != null)
                {
                    TerrainCubeModelManager.PreparePlacedInstance(
                        _ebcd.transform, modelName, _blockPos, _blockValue, shape.GetRotation(_blockValue));
                }
            }
        }
    }

    [HarmonyPatch(typeof(BlockShapeModelEntity), nameof(BlockShapeModelEntity.OnBlockValueChanged))]
    public static class Patch_BlockShapeModelEntity_OnBlockValueChanged
    {
        public static bool Prefix(BlockShapeModelEntity __instance, WorldBase _world, Vector3i _blockPos, BlockValue _oldBlockValue, BlockValue _newBlockValue, string ___modelNameWithPath)
        {
            if (TerrainCubeModelManager.IsTerrainCubeModel(___modelNameWithPath, out _) ||
                TerrainCubeModelManager.IsTerrainCubeModel(__instance.modelName, out _))
            {
                ChunkCluster chunkCache = _world.ChunkCache;
                if (chunkCache != null)
                {
                    Chunk chunk = (Chunk)chunkCache.GetChunkFromWorldPos(_blockPos.x, _blockPos.y, _blockPos.z);
                    if (chunk != null)
                    {
                        BlockEntityData blockEntity = chunk.GetBlockEntity(_blockPos);
                        if (blockEntity != null && blockEntity.bHasTransform)
                        {
                            Block block = _newBlockValue.Block;
                            if (_newBlockValue.rotation != _oldBlockValue.rotation)
                            {
                                blockEntity.transform.localRotation = block.shape.GetRotation(_newBlockValue);
                            }
                            blockEntity.blockValue = _newBlockValue;
                        }
                    }
                }
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(Chunk), nameof(Chunk.SetBlockEntityRendering))]
    public static class Patch_Chunk_SetBlockEntityRendering
    {
        public static void Postfix(BlockEntityData _bed, bool _bOn)
        {
            if (!_bOn || _bed == null || _bed.transform == null)
            {
                return;
            }

            if (_bed.blockValue.Block?.shape is BlockShapeModelEntity shape &&
                TerrainCubeModelManager.IsTerrainCubeModel(shape.modelName, out string modelName))
            {
                TerrainCubeModelManager.PreparePlacedInstance(
                    _bed.transform, modelName, _bed.pos, _bed.blockValue, shape.GetRotation(_bed.blockValue));
            }
        }
    }

    [HarmonyPatch(typeof(BlockShapeModelEntity), nameof(BlockShapeModelEntity.CloneModel))]
    public static class Patch_BlockShapeModelEntity_CloneModel
    {
        public static void Postfix(BlockShapeModelEntity __instance, BlockValue _blockValue, Transform _parent, Transform __result, string ___modelNameWithPath)
        {
            if (__result != null &&
                (TerrainCubeModelManager.IsTerrainCubeModel(___modelNameWithPath, out string modelName) ||
                 TerrainCubeModelManager.IsTerrainCubeModel(__instance.modelName, out modelName)))
            {
                TerrainCubeModelManager.PreparePlacedInstance(
                    __result, modelName, Vector3i.zero, _blockValue, __instance.GetRotation(_blockValue));
            }
        }
    }
}
