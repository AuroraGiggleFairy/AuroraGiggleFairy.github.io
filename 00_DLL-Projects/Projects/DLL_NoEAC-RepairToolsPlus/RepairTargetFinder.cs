using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

// Finds the best damaged block to repair or upgrade near the player.
namespace RepairToolsPlus
{
    public static class RepairTargetFinder
    {
        public static Vector3i CurrentTarget { get; private set; } = Vector3i.zero;

        public static void ClearCurrentTarget()
        {
            CurrentTarget = Vector3i.zero;
        }

        public static bool HasDamagedCurrentTarget(World world)
        {
            if (CurrentTarget == Vector3i.zero || world == null) return false;

            BlockValue bv = world.GetBlock(CurrentTarget);
            if (bv.ischild && bv.Block?.multiBlockPos != null)
            {
                bv = world.GetBlock(bv.Block.multiBlockPos.GetParentPos(CurrentTarget, bv));
            }

            return !bv.isair && bv.damage > 0;
        }

        public const int AreaSearchRadius = 1;
        public const float MaxPlayerDistanceSq = 64f;

        private static readonly List<Entity> _nearbyEnemies = new List<Entity>(32);
        private static float _lastPressureCheckTime = -1f;
        private static bool _cachedUnderPressure = false;

        public static bool IsUnderPressure(EntityPlayerLocal player)
        {
            if (player == null || player.world == null) return false;

            float now = Time.time;
            if (now - _lastPressureCheckTime < 0.4f)
            {
                return _cachedUnderPressure;
            }
            _lastPressureCheckTime = now;

            World world = player.world;

            // 1. Blood Moon active check
            if (SkyManager.IsBloodMoonVisible())
            {
                _cachedUnderPressure = true;
                return true;
            }
            if (world.aiDirector?.BloodMoonComponent != null && world.aiDirector.BloodMoonComponent.BloodMoonActive)
            {
                _cachedUnderPressure = true;
                return true;
            }

            // 2. Nearby hostile combatants check (within 20m)
            Vector3 pos = player.position;
            float combatRadius = 20f;
            Bounds bounds = new Bounds(pos, new Vector3(combatRadius * 2f, combatRadius * 2f, combatRadius * 2f));

            _nearbyEnemies.Clear();
            world.GetEntitiesInBounds(typeof(EntityAlive), bounds, _nearbyEnemies);

            float combatRadiusSq = combatRadius * combatRadius;
            for (int i = 0; i < _nearbyEnemies.Count; i++)
            {
                if (_nearbyEnemies[i] is EntityAlive alive && alive != player && alive.IsAlive() && !alive.IsDead())
                {
                    if (alive.EntityClass != null && alive.EntityClass.bIsEnemyEntity)
                    {
                        if (alive.IsSleeping) continue;

                        float distSq = (alive.position - pos).sqrMagnitude;
                        if (distSq > combatRadiusSq) continue;

                        Entity attackTarget = alive.GetAttackTarget();
                        bool targetingPlayer = attackTarget == player
                            || (attackTarget != null && attackTarget.entityId == player.entityId)
                            || alive.GetAttackTargetLocal() == player;
                        if (targetingPlayer)
                        {
                            _cachedUnderPressure = true;
                            return true;
                        }
                    }
                }
            }

            _cachedUnderPressure = false;
            return false;
        }

        public static int GetToolMaxDeepBlocks(EntityPlayerLocal player, ItemActionRepair action = null)
        {
            if (action == null && player?.inventory?.holdingItem != null)
            {
                ItemClass item = player.inventory.holdingItem;
                if (item.Actions != null)
                {
                    for (int i = 0; i < item.Actions.Length; i++)
                    {
                        if (item.Actions[i] is ItemActionRepair ar)
                        {
                            action = ar;
                            break;
                        }
                    }
                }
            }

            if (action == null) return 0;

            float repairAmount = action.GetRepairAmount();

            // Sole standard: Repair amount defines depth progression
            // 1 - 100:   Depth 0 (Surface only - e.g. Stone Axe = 100)
            // 101 - 400: Depth 1 (1 block behind - e.g. Claw Hammer = 400 in vanilla items.xml)
            // 401+:      Depth 2 (2 blocks behind - e.g. Nailgun = 1000, Impact Driver = 750, Master Tool = 1000)
            if (repairAmount <= 100f) return 0;
            if (repairAmount <= 400f) return 1;
            return 2;
        }

        public static bool CanRepairBlock(World world, Vector3i pos, BlockValue bv)
        {
            if (bv.isair || bv.damage <= 0) return false;
            Block block = bv.Block;
            if (block == null || !block.CanRepair(bv)) return false;

            return true;
        }

        public static bool CanUpgradeBlock(World world, Vector3i pos, BlockValue bv)
        {
            if (bv.isair || bv.damage > 0) return false;
            Block block = bv.Block;
            if (block == null) return false;

            if (block.shape.IsTerrain()) return false;

            string toBlock = block.Properties.GetString(Block.PropUpgradeBlockClass, Block.PropUpgradeBlockToBlock);
            if (string.IsNullOrEmpty(toBlock)) return false;

            return RepairToolsSettings.GetUpgradeTargetTier(block) <= RepairToolsSettings.CurrentCap;
        }

        public static Vector3i GetBestTarget(EntityPlayerLocal player, ItemActionRepair action = null, ItemActionData actionData = null)
        {
            CurrentTarget = Vector3i.zero;

            if (player == null || !player.IsAlive() || player.world == null)
            {
                return Vector3i.zero;
            }

            WorldRayHitInfo hitInfo = player.HitInfo;
            if (hitInfo == null || !hitInfo.bHitValid || !GameUtils.IsBlockOrTerrain(hitInfo.tag))
            {
                return Vector3i.zero;
            }

            World world = player.world;
            Vector3 playerPos = player.position;

            Vector3i surfacePos = hitInfo.hit.blockPos;
            BlockValue surfaceBv = world.GetBlock(surfacePos);

            if (surfaceBv.ischild && surfaceBv.Block?.multiBlockPos != null)
            {
                surfacePos = surfaceBv.Block.multiBlockPos.GetParentPos(surfacePos, surfaceBv);
                surfaceBv = world.GetBlock(surfacePos);
            }

            if (World.SandboxUseTraderArea == TraderAreaStates.Default && world.IsWithinTraderArea(surfacePos))
            {
                CurrentTarget = surfacePos;
                return surfacePos;
            }

            // If Damage Vision is toggled OFF (via F key):
            // Only target the single surface block you are aiming at
            if (!RepairToolsSettings.IsDamageVisionActive)
            {
                CurrentTarget = surfacePos;
                return surfacePos;
            }

            if (action == null) action = FindHeldRepairAction(player);
            bool underPressure = IsUnderPressure(player);
            int maxDeepBlocks = underPressure ? 0 : GetToolMaxDeepBlocks(player, action);

            Vector3 hitPoint = hitInfo.hit.pos;
            Vector3 rayDir = hitInfo.ray.direction.normalized;

            if (CanPayRepair(player, action, surfaceBv) || CanPayUpgrade(action, player, world, surfacePos, surfaceBv))
            {
                CurrentTarget = surfacePos;
                return surfacePos;
            }

            if (underPressure)
            {
                CurrentTarget = surfacePos;
                return surfacePos;
            }

            if (maxDeepBlocks > 0 && TryDepthTarget(world, player, action, playerPos, surfacePos, rayDir, maxDeepBlocks, out Vector3i deepTarget))
            {
                CurrentTarget = deepTarget;
                return deepTarget;
            }

            Vector3i bestDamagedAreaPos = Vector3i.zero;
            float closestDamagedDistSq = float.MaxValue;

            for (int x = surfacePos.x - AreaSearchRadius; x <= surfacePos.x + AreaSearchRadius; x++)
            {
                for (int y = surfacePos.y - AreaSearchRadius; y <= surfacePos.y + AreaSearchRadius; y++)
                {
                    for (int z = surfacePos.z - AreaSearchRadius; z <= surfacePos.z + AreaSearchRadius; z++)
                    {
                        Vector3i checkPos = new Vector3i(x, y, z);
                        if (checkPos == surfacePos) continue;

                        BlockValue checkBv = world.GetBlock(checkPos);
                        if (checkBv.ischild && checkBv.Block?.multiBlockPos != null)
                        {
                            checkPos = checkBv.Block.multiBlockPos.GetParentPos(checkPos, checkBv);
                            checkBv = world.GetBlock(checkPos);
                        }

                        if (World.SandboxUseTraderArea == TraderAreaStates.Default && world.IsWithinTraderArea(checkPos)) continue;
                        if ((checkPos.ToVector3() - playerPos).sqrMagnitude > MaxPlayerDistanceSq) continue;

                        if (CanPayRepair(player, action, checkBv))
                        {
                            float distSq = (checkPos.ToVector3Center() - hitPoint).sqrMagnitude;
                            if (distSq < closestDamagedDistSq)
                            {
                                closestDamagedDistSq = distSq;
                                bestDamagedAreaPos = checkPos;
                            }
                        }
                    }
                }
            }

            if (bestDamagedAreaPos != Vector3i.zero)
            {
                CurrentTarget = bestDamagedAreaPos;
                return bestDamagedAreaPos;
            }

            CurrentTarget = surfacePos;
            return surfacePos;
        }

        static ItemActionRepair FindHeldRepairAction(EntityPlayerLocal player)
        {
            ItemClass item = player?.inventory?.holdingItem;
            if (item?.Actions == null) return null;
            for (int i = 0; i < item.Actions.Length; i++)
            {
                if (item.Actions[i] is ItemActionRepair repair) return repair;
            }
            return null;
        }

        static MethodInfo _canPayUpgrade;

        static bool CanPayRepair(EntityPlayerLocal player, ItemActionRepair action, BlockValue bv)
        {
            if (player == null || action == null || bv.isair || bv.damage <= 0) return false;
            Block block = bv.Block;
            if (block == null || !block.CanRepair(bv)) return false;

            int repairUnits = Utils.FastMin((int)action.GetRepairAmount(), bv.damage);
            float portion = block.MaxDamage > 0 ? (float)repairUnits / block.MaxDamage : 1f;
            List<Block.SItemNameCount> list = block.RepairItems;
            if (block.RepairItemsMeshDamage != null && block.shape != null && block.shape.UseRepairDamageState(bv))
            {
                portion = 1f;
                list = block.RepairItemsMeshDamage;
            }
            if (list == null || list.Count == 0) return false;

            float scale = block.ResourceScale > 0f ? block.ResourceScale : 1f;
            for (int i = 0; i < list.Count; i++)
            {
                int count = Utils.FastMax((int)(list[i].Count * portion * scale), 1);
                if (!HasItems(player, list[i].ItemName, count)) return false;
            }
            return true;
        }

        static bool CanPayUpgrade(ItemActionRepair action, EntityPlayerLocal player, World world, Vector3i pos, BlockValue bv)
        {
            if (action == null || player?.inventory?.holdingItemData == null) return false;
            if (!CanUpgradeBlock(world, pos, bv)) return false;
            try
            {
                if (_canPayUpgrade == null)
                {
                    _canPayUpgrade = AccessTools.Method(typeof(ItemActionRepair), "CanRemoveRequiredResource");
                }
                if (_canPayUpgrade == null) return false;
                object paid = _canPayUpgrade.Invoke(action, new object[] { player.inventory.holdingItemData, bv });
                return paid is bool canPay && canPay;
            }
            catch (Exception)
            {
                return false;
            }
        }

        static bool HasItems(EntityPlayerLocal player, string itemName, int count)
        {
            if (count <= 0) return true;
            if (string.IsNullOrEmpty(itemName) || player?.inventory == null) return false;
            ItemValue item = ItemClass.GetItem(itemName, false);
            if (item == null || item.type == 0) return false;
            if (player.inventory.GetItemCount(item) >= count) return true;
            return player.bag != null && player.bag.GetItemCount(item) >= count;
        }

        static bool TryDepthTarget(World world, EntityPlayerLocal player, ItemActionRepair action, Vector3 playerPos, Vector3i surfacePos, Vector3 rayDir, int maxDeep, out Vector3i found)
        {
            found = Vector3i.zero;
            if (rayDir.sqrMagnitude < 0.0001f) return false;
            rayDir.Normalize();

            int stepX = rayDir.x > 0.001f ? 1 : (rayDir.x < -0.001f ? -1 : 0);
            int stepY = rayDir.y > 0.001f ? 1 : (rayDir.y < -0.001f ? -1 : 0);
            int stepZ = rayDir.z > 0.001f ? 1 : (rayDir.z < -0.001f ? -1 : 0);
            if (stepX == 0 && stepY == 0 && stepZ == 0) return false;

            Vector3 origin = surfacePos.ToVector3Center();
            float tDeltaX = stepX != 0 ? Mathf.Abs(1f / rayDir.x) : float.MaxValue;
            float tDeltaY = stepY != 0 ? Mathf.Abs(1f / rayDir.y) : float.MaxValue;
            float tDeltaZ = stepZ != 0 ? Mathf.Abs(1f / rayDir.z) : float.MaxValue;
            float nextX = stepX > 0 ? surfacePos.x + 1f : surfacePos.x;
            float nextY = stepY > 0 ? surfacePos.y + 1f : surfacePos.y;
            float nextZ = stepZ > 0 ? surfacePos.z + 1f : surfacePos.z;
            float tMaxX = stepX != 0 ? (nextX - origin.x) / rayDir.x : float.MaxValue;
            float tMaxY = stepY != 0 ? (nextY - origin.y) / rayDir.y : float.MaxValue;
            float tMaxZ = stepZ != 0 ? (nextZ - origin.z) / rayDir.z : float.MaxValue;

            int x = surfacePos.x;
            int y = surfacePos.y;
            int z = surfacePos.z;
            int deep = 0;
            int airRun = 0;
            Vector3i seenA = surfacePos;
            Vector3i seenB = surfacePos;

            for (int n = 0; n < 8 && deep < maxDeep; n++)
            {
                if (tMaxX <= tMaxY && tMaxX <= tMaxZ && stepX != 0)
                {
                    x += stepX;
                    tMaxX += tDeltaX;
                }
                else if (tMaxY <= tMaxZ && stepY != 0)
                {
                    y += stepY;
                    tMaxY += tDeltaY;
                }
                else if (stepZ != 0)
                {
                    z += stepZ;
                    tMaxZ += tDeltaZ;
                }
                else
                {
                    break;
                }

                Vector3i pos = new Vector3i(x, y, z);
                BlockValue bv = world.GetBlock(pos);
                if (bv.ischild && bv.Block?.multiBlockPos != null)
                {
                    pos = bv.Block.multiBlockPos.GetParentPos(pos, bv);
                    bv = world.GetBlock(pos);
                }
                if (pos == surfacePos || pos == seenA || pos == seenB) continue;
                seenB = seenA;
                seenA = pos;

                if ((pos.ToVector3() - playerPos).sqrMagnitude > MaxPlayerDistanceSq) break;
                if (World.SandboxUseTraderArea == TraderAreaStates.Default && world.IsWithinTraderArea(pos)) continue;

                if (bv.isair || bv.Block == null)
                {
                    airRun++;
                    deep++;
                    if (airRun >= 2 || deep >= maxDeep) break;
                    continue;
                }

                airRun = 0;
                deep++;
                if (CanPayRepair(player, action, bv) || CanPayUpgrade(action, player, world, pos, bv))
                {
                    found = pos;
                    return true;
                }
            }

            return false;
        }
    }
}
