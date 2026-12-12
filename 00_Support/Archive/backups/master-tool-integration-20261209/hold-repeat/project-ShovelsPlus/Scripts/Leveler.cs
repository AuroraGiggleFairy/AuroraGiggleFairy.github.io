using System;
using System.Collections.Generic;
using Audio;
using UnityEngine;
using GUI_2;

// Shovels Plus leveler: flattens or sculpts terrain with the shovel's chosen mode.
namespace ShovelsPlus
{
    public enum LevelerMode
    {
        Digging = 0,
        FlattenSmooth = 1,
        Flushing = 2,
        Clearing = 3
    }

    public class AGFLevelerAction : ItemActionDynamicMelee
    {
        private const float MaxCenterReach = 6f;
        private const float AimSearchDistance = 8f;
        private const float SculptStaminaScale = 0.75f;

        private static float lastExecuteTime = 0f;
        private static float lastPaidTime = 0f;
        private static float augerGasRemainder = 0f;
        private static float lastResourceWarnTime = 0f;

        // Density for flushing building blocks to terrain:
        // -102 vs +127 air creates a zero-crossing at ~0.445m height,
        // leaving the block's top face and edge ~5.5 cm exposed for clean targeting while completely eliminating the side gap/divet.
        private const sbyte DensityFlushBlock = -102;
        // Ground farm plots are a low tray. -40 vs +127 air sits near 0.24, under the painted top.
        private const sbyte DensityFlushFarmPlot = -40;
        public const string MetaMode = "LevelerMode";

        public const string MasterToolItemName = "meleeMasterTool";
        private const string MasterToolModName = "AGF-MasterTool";
        // -1 not checked yet, 0 not loaded, 1 loaded.
        private static int masterToolModState = -1;

        // The AGF Master Tool mod loads after Shovels Plus, so its tool is matched here instead of by an XML tag.
        public static bool IsMasterTool(ItemClass item)
        {
            if (item == null || item.GetItemName() != MasterToolItemName) return false;
            if (masterToolModState < 0)
            {
                masterToolModState = ModManager.GetMod(MasterToolModName) != null ? 1 : 0;
            }
            return masterToolModState == 1;
        }

        public static bool IsLevelerTool(ItemClass item)
        {
            if (item == null) return false;
            if (item.HasAnyTags(FastTags<TagGroup.Global>.Parse("terrainLeveler"))) return true;
            if (IsMasterTool(item)) return true;
            string n = item.GetItemName();
            return n == "meleeToolShovelT0StoneShovel"
                || n == "meleeToolShovelT1IronShovel"
                || n == "meleeToolShovelT2SteelShovel"
                || n == "meleeToolPickT3Auger";
        }

        public static bool IsSculpting(ItemValue itemValue)
        {
            return GetMode(itemValue) != LevelerMode.Digging;
        }

        public static int GetFlushRadius(ItemClass item)
        {
            return 1;
        }

        public static int GetToolBrushRadius(ItemClass item)
        {
            if (item == null) return 1;
            switch (item.GetItemName())
            {
                case "meleeToolShovelT1IronShovel": return 2;
                case "meleeToolShovelT2SteelShovel": return 3;
                case "meleeToolPickT3Auger": return 3;
                case MasterToolItemName: return 3;
                default: return 1;
            }
        }

        public static LevelerMode GetMode(ItemValue itemValue)
        {
            if (itemValue != null && itemValue.TryGetMetadata(MetaMode, out int mode) && mode >= 0 && mode <= (int)LevelerMode.Clearing)
            {
                return (LevelerMode)mode;
            }
            return LevelerMode.Digging;
        }

        public static void SetMode(ItemValue itemValue, LevelerMode mode)
        {
            if (itemValue == null) return;
            itemValue.SetMetadata(MetaMode, (int)mode);
        }

        public static string GetModeLabel(LevelerMode mode)
        {
            string key;
            string fallback;
            switch (mode)
            {
                case LevelerMode.Flushing:
                    key = "xuiLevelerModeFlush";
                    fallback = "Fill Gap / Unfill";
                    break;
                case LevelerMode.FlattenSmooth:
                    key = "xuiLevelerModeFlattenSmooth";
                    fallback = "Flatten / Smooth";
                    break;
                case LevelerMode.Clearing:
                    key = "xuiLevelerModeClear";
                    fallback = "Clean / Litter";
                    break;
                default:
                    key = "xuiLevelerModeDig";
                    fallback = "Digging";
                    break;
            }
            string label = Localization.Get(key);
            if (string.IsNullOrEmpty(label) || label == key) return fallback;
            return label;
        }

        public static void SetupModeRadial(XUiC_Radial radial, EntityPlayerLocal player)
        {
            radial.ResetRadialEntries();
            LevelerMode current = GetMode(player.inventory.holdingItemItemValue);

            string sDig = GetModeLabel(LevelerMode.Digging);
            string sFlat = GetModeLabel(LevelerMode.FlattenSmooth);
            string sFlush = GetModeLabel(LevelerMode.Flushing);
            string sClear = GetModeLabel(LevelerMode.Clearing);

            ItemValue held = player.inventory.holdingItemItemValue;
            ItemClass heldClass = held?.ItemClass;
            string digIcon = (heldClass != null) ? heldClass.GetIconName() : "meleeToolShovelT1IronShovel";
            Color digTint = (heldClass != null) ? heldClass.GetIconTint(held) : Color.white;

            radial.CreateRadialEntry(0, digIcon, digTint, "ItemIconAtlas", "", sDig, current == LevelerMode.Digging);
            radial.CreateRadialEntry(1, "ui_game_symbol_shape_round", "UIAtlas", "", sFlat, current == LevelerMode.FlattenSmooth);
            radial.CreateRadialEntry(2, "ui_game_symbol_paint_copy_block", "UIAtlas", "", sFlush, current == LevelerMode.Flushing);
            radial.CreateRadialEntry(3, "ui_game_symbol_trash", "UIAtlas", "", sClear, current == LevelerMode.Clearing);
            if (IsAuger(heldClass))
            {
                AddAugerAmmoRadialEntries(radial, player);
            }
            // A leveler that is also a repair tool (Master Tool) gets the Repair Tools Plus options on this same wheel.
            if (RepairToolsBridge.ShouldMerge(heldClass))
            {
                RepairToolsBridge.AddEntries(radial);
            }

            radial.SetCommonData(
                UIUtils.GetButtonIconForAction(player.playerInput.Reload),
                HandleModeRadial,
                new XUiC_Radial.RadialContextHoldingSlotIndex(player.inventory.holdingItemIdx),
                (int)current,
                false,
                XUiC_Radial.RadialValidSameHoldingSlotIndex
            );
        }

        private static void HandleModeRadial(XUiC_Radial sender, int commandIndex, XUiC_Radial.RadialContextAbs context)
        {
            EntityPlayerLocal player = sender.xui.playerUI.entityPlayer;
            if (player == null) return;

            if (RepairToolsBridge.TryHandle(player, commandIndex))
            {
                // Repair Tools Plus applied the pick and showed its tooltip.
            }
            else if (commandIndex >= AugerAmmoRadialBase)
            {
                ItemActionRanged gun = player.inventory.holdingItem?.Actions?[0] as ItemActionRanged;
                string[] ammoNames = gun?.MagazineItemNames;
                int ammoIndex = commandIndex - AugerAmmoRadialBase;
                if (gun != null && ammoNames != null && ammoIndex >= 0 && ammoIndex < ammoNames.Length)
                {
                    gun.SwapSelectedAmmo(player, ammoIndex);
                }
            }
            else if (commandIndex >= 0 && commandIndex <= (int)LevelerMode.Clearing)
            {
                LevelerMode mode = (LevelerMode)commandIndex;
                SetMode(player.inventory.holdingItemItemValue, mode);
                GameManager.ShowTooltip(player, GetModeLabel(mode));
            }

            player.PlayOneShot("ui_tab");
        }

        public override ItemClass.EnumCrosshairType GetCrosshairType(ItemActionData _actionData)
        {
            return ItemClass.EnumCrosshairType.Plus;
        }

        public override bool IsActionRunning(ItemActionData _actionData)
        {
            return false;
        }

        public override bool Raycast(ItemActionDynamicData _actionData)
        {
            return false;
        }

        public override bool GrazeCast(ItemActionDynamicData _actionData, float normalizedClipTime = -1f)
        {
            return false;
        }

        public override void ExecuteAction(ItemActionData _actionData, bool _bReleased)
        {
            TryExecuteLeveler(_actionData, _bReleased);
        }

        public static bool IsAuger(ItemClass item)
        {
            return item != null && item.GetItemName() == "meleeToolPickT3Auger";
        }

        public static void StopAugerFire(EntityAlive player)
        {
            if (player == null) return;
            if (Manager.IsASequence(player, "Auger_Fire_Start"))
            {
                Manager.StopSequence(player, "Auger_Fire_Start");
            }
            if (Manager.IsASequence(player, "Weapons/Motorized/Auger/auger_fire_lp"))
            {
                Manager.StopSequence(player, "Weapons/Motorized/Auger/auger_fire_lp");
            }
        }

        public static bool TryExecuteLeveler(ItemActionData _actionData, bool _bReleased)
        {
            if (_actionData?.invData?.item == null) return false;
            if (!IsLevelerTool(_actionData.invData.item)) return false;

            EntityAlive holder = _actionData.invData.holdingEntity;
            if (IsAuger(_actionData.invData.item) && _bReleased)
            {
                ItemActionRanged.ItemActionDataRanged rangedRelease = _actionData as ItemActionRanged.ItemActionDataRanged ?? GetAugerRangedData(_actionData);
                if (rangedRelease != null)
                {
                    rangedRelease.bPressed = false;
                    rangedRelease.bReleased = true;
                    rangedRelease.state = ItemActionFiringState.Off;
                }
                StopAugerFire(holder);
            }

            LevelerMode mode = GetMode(_actionData.invData.itemValue);
            if (mode == LevelerMode.Digging) return false;
            if (_bReleased) return true;

            if (IsAuger(_actionData.invData.item) && TryHandleAugerReload(_actionData))
            {
                StopAugerFire(holder);
                return true;
            }

            if (IsAuger(_actionData.invData.item) && IsAugerRunMode(mode))
            {
                KeepAugerRunning(holder, _actionData);
            }

            if (Time.time - lastExecuteTime < 0.25f) return true;
            lastExecuteTime = Time.time;

            EntityAlive player = holder;
            if (player == null) return true;

            World world = GameManager.Instance.World;
            if (world == null) return true;

            bool isSecondary = (_actionData.indexInEntityOfAction == 1);
            bool aimed = TryResolveAim(player, mode, out Vector3i hitBlock, out int approxY);
            if (!aimed) return true;
            if (!TryPayForSculpt(player, _actionData)) return true;

            if (mode == LevelerMode.Flushing)
            {
                ApplyPlayerFlush(world, hitBlock, GetFlushRadius(_actionData.invData.item), isSecondary);
                PlayToolFeedback(player, _actionData);
                return true;
            }

            int brushRadius = GetToolBrushRadius(_actionData.invData.item);
            if (mode == LevelerMode.Clearing)
            {
                if (isSecondary)
                {
                    ApplyScatterDecals(world, hitBlock, brushRadius);
                }
                else
                {
                    ApplyClearDecals(world, hitBlock, brushRadius);
                }
                PlayDecalFeedback(player, _actionData, isSecondary);
                return true;
            }
            if (isSecondary)
            {
                ApplySmooth(world, hitBlock.x, hitBlock.z, approxY, brushRadius);
            }
            else
            {
                ApplyFlatten(world, hitBlock.x, hitBlock.z, approxY, brushRadius);
            }

            PlayToolFeedback(player, _actionData);
            return true;
        }

        public static bool TryResolveAim(EntityAlive player, LevelerMode mode, out Vector3i hitBlock, out int approxY)
        {
            hitBlock = Vector3i.zero;
            approxY = -1;
            if (player == null) return false;

            World world = GameManager.Instance?.World;
            if (world == null) return false;

            Ray lookRay = player.GetLookRay();
            Vector3 origin = lookRay.origin - Origin.position;
            bool hitVoxel = Voxel.Raycast(world, lookRay, AimSearchDistance, false, false);
            if (hitVoxel && !GameUtils.IsBlockOrTerrain(Voxel.voxelRayHitInfo.tag))
            {
                hitVoxel = false;
            }
            Vector3i voxelPos = hitVoxel ? Voxel.voxelRayHitInfo.hit.blockPos : Vector3i.zero;

            if (mode == LevelerMode.Flushing)
            {
                if (hitVoxel)
                {
                    hitBlock = voxelPos;
                    approxY = voxelPos.y;
                    return FinishAim(player, lookRay, ref hitBlock, ref approxY);
                }

                RaycastHit flushTerrainHit;
                if (Physics.Raycast(new Ray(origin, lookRay.direction), out flushTerrainHit, AimSearchDistance, 65536))
                {
                    Vector3 hitWorldPos = flushTerrainHit.point + Origin.position;
                    hitBlock = World.worldToBlockPos(hitWorldPos - flushTerrainHit.normal * 0.05f);
                    approxY = hitBlock.y;
                    return FinishAim(player, lookRay, ref hitBlock, ref approxY);
                }
                return false;
            }

            RaycastHit terrainHit;
            bool hitTerrain = Physics.Raycast(new Ray(origin, lookRay.direction), out terrainHit, AimSearchDistance, 65536);

            if (hitVoxel)
            {
                BlockValue bv = world.GetBlock(voxelPos);
                float vDist = Vector3.Distance(lookRay.origin, Voxel.voxelRayHitInfo.hit.pos);
                bool building = IsBuildingShapeBlock(world, voxelPos, bv);
                bool terrainCloser = hitTerrain && terrainHit.distance < vDist - 0.1f;
                bool terrainFar = !hitTerrain || terrainHit.distance > vDist + 1.25f;
                if ((building && !terrainCloser) || (!building && terrainFar))
                {
                    hitBlock = voxelPos;
                    approxY = voxelPos.y;
                    return FinishAim(player, lookRay, ref hitBlock, ref approxY);
                }
            }

            if (hitTerrain)
            {
                Vector3 hitWorldPos = terrainHit.point + Origin.position;
                hitBlock = World.worldToBlockPos(hitWorldPos - terrainHit.normal * 0.05f);
                approxY = hitBlock.y;
                return FinishAim(player, lookRay, ref hitBlock, ref approxY);
            }
            return false;
        }

        private static bool FinishAim(EntityAlive player, Ray lookRay, ref Vector3i hitBlock, ref int approxY)
        {
            Vector3 center = hitBlock.ToVector3() + new Vector3(0.5f, 0.5f, 0.5f);
            Vector3 feet = player.position;
            float dist = Vector3.Distance(center, feet);
            if (dist <= MaxCenterReach || dist < 0.001f) return true;

            Vector3 dir = lookRay.direction;
            float dirLen = dir.magnitude;
            if (dirLen < 0.001f) return true;
            dir /= dirLen;

            Vector3 origin = lookRay.origin;
            float hitDist = Vector3.Dot(center - origin, dir);
            if (hitDist <= 0.25f) return true;

            // Past reach, stay on the look ray. A straight-down search lands off the crosshair.
            Vector3 oc = origin - feet;
            float b = 2f * Vector3.Dot(oc, dir);
            float c = Vector3.Dot(oc, oc) - MaxCenterReach * MaxCenterReach;
            float disc = b * b - 4f * c;
            float t = -1f;
            if (disc >= 0f)
            {
                t = (-b + Mathf.Sqrt(disc)) * 0.5f;
                if (t > hitDist) t = hitDist;
            }
            if (t < 0.25f)
            {
                for (float step = hitDist; step >= 0.25f; step -= 0.5f)
                {
                    if (Vector3.Distance(origin + dir * step, feet) <= MaxCenterReach)
                    {
                        t = step;
                        break;
                    }
                }
            }
            if (t < 0.25f) return true;

            Vector3 point = origin + dir * t;
            hitBlock = World.worldToBlockPos(point);
            approxY = hitBlock.y;
            return true;
        }

        private static bool TryPayForSculpt(EntityAlive player, ItemActionData actionData)
        {
            if (!(player is EntityPlayerLocal)) return true;

            ItemValue itemValue = actionData.invData.itemValue;
            ItemClass item = actionData.invData.item;
            if (IsAuger(item))
            {
                return TryPayAugerGas(player, actionData, itemValue);
            }
            // The Master Tool uses no fuel and no stamina for its normal work, so leveling is free too.
            if (IsMasterTool(item))
            {
                return true;
            }

            float cost = EffectManager.GetValue(PassiveEffects.StaminaLoss, itemValue, 2f, player, null, FastTags<TagGroup.Global>.Parse("primary"))
                * ItemActionAttack.StaminaUsageMultiplier
                * SculptStaminaScale;
            if (player.Stats == null || player.Stats.Stamina == null) return true;
            if (player.Stats.Stamina.Value < cost)
            {
                WarnResource(player, player.IsMale ? "player1stamina" : "player2stamina", "ttOutOfStamina");
                return false;
            }

            player.Stats.Stamina.Value -= cost;
            return true;
        }

        private const int AugerAmmoRadialBase = 4;

        // One magazine item is just gas. Keep it off the mode wheel.
        // A mod that adds ammo types makes MagazineItemNames longer, and those show here.
        private static void AddAugerAmmoRadialEntries(XUiC_Radial radial, EntityPlayerLocal player)
        {
            ItemActionRanged gun = player.inventory.holdingItem?.Actions?[0] as ItemActionRanged;
            string[] names = gun?.MagazineItemNames;
            if (names == null || names.Length <= 1) return;

            ItemValue held = player.inventory.holdingItemItemValue;
            for (int i = 0; i < names.Length; i++)
            {
                ItemClass ammo = ItemClass.GetItemClass(names[i]);
                if (ammo == null) continue;
                if (player.isHeadUnderwater && !ammo.UsableUnderwater) continue;
                int count = radial.xui.PlayerInventory.GetItemCount(ammo.Id);
                bool selected = held != null && held.SelectedAmmoTypeIndex == i;
                string atlas = count > 0 ? "ItemIconAtlas" : "ItemIconAtlasGreyscale";
                radial.CreateRadialEntry(AugerAmmoRadialBase + i, ammo.GetIconName(), atlas, count.ToString(), ammo.GetLocalizedItemName(), selected);
            }
        }

        private static ItemActionRanged.ItemActionDataRanged GetAugerRangedData(ItemActionData actionData)
        {
            var all = actionData?.invData?.actionData;
            if (all == null || all.Count == 0) return null;
            return all[0] as ItemActionRanged.ItemActionDataRanged;
        }

        private static ItemActionRanged GetAugerGun(ItemActionData actionData)
        {
            ItemAction[] actions = actionData?.invData?.item?.Actions;
            if (actions == null || actions.Length == 0) return null;
            return actions[0] as ItemActionRanged;
        }

        // Sculpt modes swallow the auger click, so an empty tank never reaches the vanilla reload.
        // Digging still reloads because that click is left on ItemActionRanged.
        private static bool TryHandleAugerReload(ItemActionData actionData)
        {
            ItemActionRanged gun = GetAugerGun(actionData);
            ItemActionRanged.ItemActionDataRanged rangedData = GetAugerRangedData(actionData);
            if (gun == null || rangedData == null) return false;
            if (gun.HasInfiniteAmmo(rangedData)) return false;
            if (ItemActionRanged.Reloading(rangedData)) return true;
            if (rangedData.invData.itemValue.Meta > 0) return false;
            TryRequestAugerReload(actionData.invData.holdingEntity, actionData, true);
            return true;
        }

        private static bool TryRequestAugerReload(EntityAlive player, ItemActionData actionData, bool warnIfNoGas)
        {
            ItemActionRanged gun = GetAugerGun(actionData);
            ItemActionRanged.ItemActionDataRanged rangedData = GetAugerRangedData(actionData);
            if (gun == null || rangedData == null || player == null) return false;
            if (gun.HasInfiniteAmmo(rangedData)) return false;
            if (ItemActionRanged.Reloading(rangedData)) return true;
            if (gun.CanReload(rangedData))
            {
                rangedData.isReloadRequested = true;
                GameManager.Instance.ItemReloadServer(player.entityId);
                return true;
            }
            if (!warnIfNoGas) return false;

            ItemClass gas = ItemClass.GetItemClass("ammoGasCan");
            int count = 0;
            if (gas != null)
            {
                ItemValue gasValue = new ItemValue(gas.Id);
                if (player.bag != null) count += player.bag.GetItemCount(gasValue);
                if (player.inventory != null) count += player.inventory.GetItemCount(gasValue);
            }
            if (count <= 0)
            {
                string empty = gun.soundEmpty;
                if (string.IsNullOrEmpty(empty)) empty = "auger_empty";
                WarnResource(player, empty, null);
            }
            return false;
        }

        private static bool TryPayAugerGas(EntityAlive player, ItemActionData actionData, ItemValue itemValue)
        {
            ItemActionRanged ranged = GetAugerGun(actionData);
            ItemActionRanged.ItemActionDataRanged rangedData = GetAugerRangedData(actionData);
            if (ranged != null && rangedData != null && ranged.HasInfiniteAmmo(rangedData)) return true;
            if (itemValue.Meta <= 0)
            {
                TryRequestAugerReload(player, actionData, true);
                return false;
            }

            float since = Time.time - lastPaidTime;
            lastPaidTime = Time.time;
            if (since > 0.5f) since = 0.25f;

            float rpm = EffectManager.GetValue(PassiveEffects.RoundsPerMinute, itemValue, 300f, player);
            float shots = (rpm / 60f) * since + augerGasRemainder;
            int use = Mathf.FloorToInt(shots);
            if (use < 1) use = 1;
            augerGasRemainder = shots - use;
            if (augerGasRemainder < 0f) augerGasRemainder = 0f;
            if (use > itemValue.Meta) use = itemValue.Meta;
            itemValue.Meta -= use;
            return true;
        }

        private static void WarnResource(EntityAlive player, string sound, string tooltip)
        {
            if (Time.time - lastResourceWarnTime < 1.2f) return;
            lastResourceWarnTime = Time.time;
            if (!string.IsNullOrEmpty(sound)) player.PlayOneShot(sound);
            if (!string.IsNullOrEmpty(tooltip) && player is EntityPlayerLocal local)
            {
                GameManager.ShowTooltip(local, tooltip, true);
            }
        }

        private static void PlayDecalFeedback(EntityAlive player, ItemActionData actionData, bool placing)
        {
            if (IsAuger(actionData?.invData?.item))
            {
                StopAugerFire(player);
            }
            player.PlayOneShot(placing ? "item_place" : "plantdestroy");
            player.RightArmAnimationAttack = true;
        }

        private static bool IsAugerRunMode(LevelerMode mode)
        {
            return mode == LevelerMode.FlattenSmooth || mode == LevelerMode.Flushing;
        }

        // Sculpt clicks never reach ItemActionRanged, so the auger stays still and quiet.
        // Flatten / Smooth and Flush keep the same start, loop, and fire pose digging uses.
        private static void KeepAugerRunning(EntityAlive player, ItemActionData actionData)
        {
            if (player == null || GameManager.Instance == null) return;

            ItemActionRanged gun = GetAugerGun(actionData);
            ItemActionRanged.ItemActionDataRanged ranged = GetAugerRangedData(actionData);
            if (gun == null || ranged == null)
            {
                if (!Manager.IsASequence(player, "Auger_Fire_Start"))
                {
                    Manager.Play(player, "Auger_Fire_Start");
                }
                player.OnFired();
                return;
            }

            if (string.IsNullOrEmpty(ranged.SoundStart))
            {
                ranged.SoundStart = string.IsNullOrEmpty(gun.soundStart) ? "Auger_Fire_Start" : gun.soundStart;
            }

            float delay = ranged.Delay;
            if (delay < 0.05f || delay > 2f) delay = 0.2f;

            bool starting = ranged.state == ItemActionFiringState.Off
                || !Manager.IsASequence(player, ranged.SoundStart);
            if (!starting && Time.time - ranged.m_LastShotTime < delay) return;

            ranged.bPressed = true;
            ranged.bReleased = false;
            ranged.m_LastShotTime = Time.time;
            ranged.state = starting ? ItemActionFiringState.Start : ItemActionFiringState.Loop;
            GameManager.Instance.ItemActionEffectsServer(
                player.entityId,
                ranged.invData.slotIdx,
                ranged.indexInEntityOfAction,
                starting ? (int)ItemActionFiringState.Start : (int)ItemActionFiringState.Loop,
                Vector3.zero,
                Vector3.forward);
            ranged.state = ItemActionFiringState.Loop;
        }

        private static void PlayToolFeedback(EntityAlive player, ItemActionData actionData)
        {
            ItemClass item = actionData?.invData?.item;
            if (IsAuger(item))
            {
                return;
            }

            string sound = null;
            ItemAction action = item?.Actions?[actionData.indexInEntityOfAction];
            if (action != null)
            {
                sound = action.GetSoundStart();
            }
            if (string.IsNullOrEmpty(sound) && IsMasterTool(item))
            {
                sound = "nailgun_fire";
            }
            if (string.IsNullOrEmpty(sound))
            {
                sound = (item != null && item.GetItemName() == "meleeToolShovelT0StoneShovel")
                    ? "shovel_stone_swinglight"
                    : "shovel_metal_swinglight";
            }
            player.PlayOneShot(sound);
            player.RightArmAnimationAttack = true;
        }

        private static void ApplyFlatten(World world, int centerX, int centerZ, int approxY, int radius)
        {
            List<BlockChangeInfo> changes = new List<BlockChangeInfo>();
            HashSet<Vector3i> processed = new HashSet<Vector3i>();
            List<Vector3i> leveledColumns = new List<Vector3i>();

            // Process all columns inside the brush
            for (int dx = -radius; dx <= radius; dx++)
            {
                for (int dz = -radius; dz <= radius; dz++)
                {
                    int curX = centerX + dx;
                    int curZ = centerZ + dz;

                    int colTerrainY = FindColumnTerrainY(world, curX, curZ, approxY);
                    if (colTerrainY >= 0)
                    {
                        FlattenColumnTerrain(world, curX, curZ, colTerrainY, changes, processed);
                        leveledColumns.Add(new Vector3i(curX, colTerrainY, curZ));
                    }
                }
            }

            if (changes.Count > 0)
            {
                world.SetBlocksRPC(changes);

                // Update visual fit of model decorations (like pickup rocks) to the new terrain surface
                for (int i = 0; i < leveledColumns.Count; i++)
                {
                    UpdateDecorationVisualFit(world, leveledColumns[i].x, leveledColumns[i].z, leveledColumns[i].y);
                }
            }
        }

        private static void FlattenColumnTerrain(World world, int x, int z, int terrainY, List<BlockChangeInfo> changes, HashSet<Vector3i> processed)
        {
            // 1. Foundation and ground at terrainY: set solid (-128)
            // NEVER add, remove, or replace blocks (bChangeBlockValue is ALWAYS false)
            AddDensityChange(world, changes, processed, new Vector3i(x, terrainY, z), MarchingCubes.DensityTerrain);
            AddDensityChange(world, changes, processed, new Vector3i(x, terrainY - 1, z), MarchingCubes.DensityTerrain);

            Vector3i posAbove1 = new Vector3i(x, terrainY + 1, z);
            BlockValue bvAbove = world.GetBlock(posAbove1);
            if (!IsBuildingShapeBlock(world, posAbove1, bvAbove))
            {
                // -128 at terrainY and +127 at terrainY+1 → surface at terrainY + 0.500
                AddDensityChange(world, changes, processed, posAbove1, MarchingCubes.DensityAir);
            }

            // Clear residual solid density in air and static 3D model blocks above the contact cell
            for (int y = terrainY + 2; y <= terrainY + 4; y++)
            {
                if (y >= 256) break;
                BlockValue bvUp = world.GetBlock(x, y, z);
                if (bvUp.isair || (bvUp.Block != null && (bvUp.Block.shape.IsTerrain() || bvUp.Block.shape is BlockShapeModelEntity)))
                {
                    sbyte d = world.GetDensity(x, y, z);
                    if (d < 0)
                    {
                        AddDensityChange(world, changes, processed, new Vector3i(x, y, z), MarchingCubes.DensityAir);
                    }
                }
            }
        }

        private static BlockShapeNew.EnumFaceOcclusionInfo GetFaceOcclusion(BlockValue bv, BlockFace face)
        {
            if (bv.isair || bv.Block == null || bv.Block.shape == null) return BlockShapeNew.EnumFaceOcclusionInfo.None;
            if (bv.Block.shape.IsSolidCube) return BlockShapeNew.EnumFaceOcclusionInfo.Full;
            if (bv.Block.shape is BlockShapeNew shapeNew)
            {
                return shapeNew.GetFaceInfo(bv, face);
            }
            return BlockShapeNew.EnumFaceOcclusionInfo.None;
        }

        private static bool HasFullFaceToward(BlockValue bv, int toNeighborDx, int toNeighborDz)
        {
            if (bv.isair || bv.Block == null || bv.Block.shape == null) return false;
            if (bv.Block.shape.IsSolidCube) return true;

            if (toNeighborDx != 0 && toNeighborDz == 0)
            {
                BlockFace face = (toNeighborDx > 0) ? BlockFace.East : BlockFace.West;
                return GetFaceOcclusion(bv, face) == BlockShapeNew.EnumFaceOcclusionInfo.Full;
            }
            if (toNeighborDz != 0 && toNeighborDx == 0)
            {
                BlockFace face = (toNeighborDz > 0) ? BlockFace.North : BlockFace.South;
                return GetFaceOcclusion(bv, face) == BlockShapeNew.EnumFaceOcclusionInfo.Full;
            }
            if (toNeighborDx != 0 && toNeighborDz != 0)
            {
                BlockFace faceX = (toNeighborDx > 0) ? BlockFace.East : BlockFace.West;
                BlockFace faceZ = (toNeighborDz > 0) ? BlockFace.North : BlockFace.South;
                // On diagonal corners, if EITHER bordering face is full, the corner meets a solid wall face!
                return GetFaceOcclusion(bv, faceX) == BlockShapeNew.EnumFaceOcclusionInfo.Full
                    || GetFaceOcclusion(bv, faceZ) == BlockShapeNew.EnumFaceOcclusionInfo.Full;
            }
            return false;
        }

        // Cubes have a Full top and Full sides. Stairs have a Full back/bottom but not a Full top.
        private static bool ShouldFlushBlock(BlockValue bv, int towardTerrainDx, int towardTerrainDz)
        {
            if (bv.isair || bv.Block == null || bv.Block.shape == null) return false;
            if (bv.Block.shape.IsSolidCube) return true;
            if (GetFaceOcclusion(bv, BlockFace.Top) != BlockShapeNew.EnumFaceOcclusionInfo.Full) return false;
            return HasFullFaceToward(bv, towardTerrainDx, towardTerrainDz);
        }

        private static void FlushSolidCubesInColumn(World world, int nx, int nz, int terrainY, int towardTerrainDx, int towardTerrainDz, List<BlockChangeInfo> changes, HashSet<Vector3i> processed)
        {
            // Only same-level (and one below). Never flush a cube sitting ON the dirt — that raises a berm.
            for (int fy = terrainY - 1; fy <= terrainY; fy++)
            {
                if (fy < 0 || fy >= 256) continue;
                Vector3i fPos = new Vector3i(nx, fy, nz);
                BlockValue fBv = world.GetBlock(fPos);
                if (IsBuildingShapeBlock(world, fPos, fBv) && ShouldFlushBlock(fBv, towardTerrainDx, towardTerrainDz))
                {
                    AddDensityChange(world, changes, processed, fPos, FlushDensityFor(fBv));
                }
            }
        }

        private static bool IsStairLikeShape(BlockValue bv)
        {
            if (bv.isair || bv.Block == null || bv.Block.shape == null) return false;
            return GetFaceOcclusion(bv, BlockFace.Top) != BlockShapeNew.EnumFaceOcclusionInfo.Full;
        }

        private static bool IsIsolatedGroundPost(World world, int x, int z, int colY)
        {
            int bY = FindColumnLowestBuildingY(world, x, z, colY);
            if (bY < 0) return false;
            if (bY > colY + 1 || bY < colY - 1) return false;

            for (int ox = -1; ox <= 1; ox++)
            {
                for (int oz = -1; oz <= 1; oz++)
                {
                    if (ox == 0 && oz == 0) continue;
                    for (int y = bY - 1; y <= bY + 1; y++)
                    {
                        if (y < 0 || y >= 256) continue;
                        Vector3i nPos = new Vector3i(x + ox, y, z + oz);
                        if (IsBuildingShapeBlock(world, nPos, world.GetBlock(nPos))) return false;
                    }
                }
            }
            return true;
        }

        private static bool ShouldSeatFromShape(World world, Vector3i pos, BlockValue bv, int colY)
        {
            if (!IsBuildingShapeBlock(world, pos, bv)) return false;
            if (IsStairLikeShape(bv)) return false;
            if (IsIsolatedGroundPost(world, pos.x, pos.z, colY)) return false;
            return true;
        }

        private static bool IsSeatColumn(World world, int x, int z, int colY)
        {
            Vector3i posAbove = new Vector3i(x, colY + 1, z);
            if (ShouldSeatFromShape(world, posAbove, world.GetBlock(posAbove), colY)) return true;

            for (int ox = -1; ox <= 1; ox++)
            {
                for (int oz = -1; oz <= 1; oz++)
                {
                    if (ox == 0 && oz == 0) continue;
                    for (int dy = 0; dy <= 1; dy++)
                    {
                        Vector3i bPos = new Vector3i(x + ox, colY + dy, z + oz);
                        if (ShouldSeatFromShape(world, bPos, world.GetBlock(bPos), colY)) return true;
                    }
                }
            }
            return false;
        }

        private static void ConnectAdjacentBuildingBlocksToTerrain(World world, int x, int z, int terrainY, List<BlockChangeInfo> changes, HashSet<Vector3i> processed)
        {
            // Check all 8 surrounding neighbors (cardinal and diagonal corners)
            for (int ox = -1; ox <= 1; ox++)
            {
                for (int oz = -1; oz <= 1; oz++)
                {
                    if (ox == 0 && oz == 0) continue;
                    int nx = x + ox;
                    int nz = z + oz;

                    // Case A: Building shape block is directly beside this terrain block at terrainY
                    Vector3i bPos = new Vector3i(nx, terrainY, nz);
                    BlockValue bv = world.GetBlock(bPos);
                    if (IsBuildingShapeBlock(world, bPos, bv))
                    {
                        // Flush cubes in this stack, including a cube under stairs. Leave stairs density alone.
                        FlushSolidCubesInColumn(world, nx, nz, terrainY, -ox, -oz, changes, processed);

                        Vector3i underPos = new Vector3i(nx, terrainY - 1, nz);
                        BlockValue underBv = world.GetBlock(underPos);
                        if (!underBv.isair && underBv.Block != null && underBv.Block.shape.IsTerrain())
                        {
                            AddDensityChange(world, changes, processed, underPos, MarchingCubes.DensityTerrain);
                        }

                        Vector3i abovePos = new Vector3i(nx, terrainY + 1, nz);
                        BlockValue bvA = world.GetBlock(abovePos);
                        if (bvA.isair || (bvA.Block != null && bvA.Block.shape.IsTerrain()))
                        {
                            AddDensityChange(world, changes, processed, abovePos, MarchingCubes.DensityAir);
                        }
                        continue;
                    }

                    // Case B: Building shape block sits on top of ground (at terrainY + 1)
                    Vector3i bPosAbove = new Vector3i(nx, terrainY + 1, nz);
                    BlockValue bvAbove = world.GetBlock(bPosAbove);
                    if (IsBuildingShapeBlock(world, bPosAbove, bvAbove))
                    {
                        // Block sits on the dirt: keep terrain flat. Do not flush upward into the block.
                        // A cube under stairs at the same Y as the dirt is handled in Case A.
                        bool fullBottom = (GetFaceOcclusion(bvAbove, BlockFace.Bottom) == BlockShapeNew.EnumFaceOcclusionInfo.Full)
                                       || bvAbove.Block.shape.IsSolidCube;
                        if (fullBottom)
                        {
                            BlockValue groundBv = world.GetBlock(bPos);
                            if (!groundBv.isair && groundBv.Block != null && groundBv.Block.shape.IsTerrain())
                            {
                                AddDensityChange(world, changes, processed, bPos, MarchingCubes.DensityTerrain);
                            }
                            Vector3i underPos = new Vector3i(nx, terrainY - 1, nz);
                            BlockValue underBv = world.GetBlock(underPos);
                            if (!underBv.isair && underBv.Block != null && underBv.Block.shape.IsTerrain())
                            {
                                AddDensityChange(world, changes, processed, underPos, MarchingCubes.DensityTerrain);
                            }
                        }
                        continue;
                    }

                    // Case C: Sunken building shape block at terrainY - 1 with air at terrainY
                    Vector3i bPosBelow = new Vector3i(nx, terrainY - 1, nz);
                    BlockValue bvBelow = world.GetBlock(bPosBelow);
                    if (IsBuildingShapeBlock(world, bPosBelow, bvBelow) && bv.isair)
                    {
                        FlushSolidCubesInColumn(world, nx, nz, terrainY - 1, -ox, -oz, changes, processed);
                        AddDensityChange(world, changes, processed, bPos, MarchingCubes.DensityAir);
                    }
                }
            }
        }

        private static void ConnectBuildingBlockToNeighborTerrain(World world, int bx, int bz, int buildingY, List<BlockChangeInfo> changes, HashSet<Vector3i> processed)
        {
            Vector3i bPos = new Vector3i(bx, buildingY, bz);
            BlockValue bv = world.GetBlock(bPos);
            if (!IsBuildingShapeBlock(world, bPos, bv)) return;

            // Check if any lateral neighbor has terrain that needs this block flushed
            bool hasFullFaceAdjacentToTerrain = false;
            for (int ox = -1; ox <= 1; ox++)
            {
                for (int oz = -1; oz <= 1; oz++)
                {
                    if (ox == 0 && oz == 0) continue;
                    int nTerrainY = FindColumnTerrainY(world, bx + ox, bz + oz, buildingY);
                    if (nTerrainY == buildingY && ShouldFlushBlock(bv, ox, oz))
                    {
                        hasFullFaceAdjacentToTerrain = true;
                        break;
                    }
                }
                if (hasFullFaceAdjacentToTerrain) break;
            }

            if (hasFullFaceAdjacentToTerrain)
            {
                AddDensityChange(world, changes, processed, bPos, FlushDensityFor(bv));
            }

            // If existing terrain is directly underneath, ensure it is solid
            Vector3i underPos = new Vector3i(bx, buildingY - 1, bz);
            BlockValue underBv = world.GetBlock(underPos);
            if (!underBv.isair && underBv.Block != null && underBv.Block.shape.IsTerrain())
            {
                AddDensityChange(world, changes, processed, underPos, MarchingCubes.DensityTerrain);
            }

            Vector3i abovePos = new Vector3i(bx, buildingY + 1, bz);
            BlockValue bvA = world.GetBlock(abovePos);
            if (bvA.isair || (bvA.Block != null && bvA.Block.shape.IsTerrain()))
            {
                AddDensityChange(world, changes, processed, abovePos, MarchingCubes.DensityAir);
            }
        }

        private static bool InSmoothBrush(int ix, int iz, int sampleRadius, int radius)
        {
            int dx = ix - sampleRadius;
            int dz = iz - sampleRadius;
            return Math.Max(Math.Abs(dx), Math.Abs(dz)) <= radius;
        }

        private static bool IsDiagonalLip(float a, float b, float c, float d)
        {
            float min = Mathf.Min(Mathf.Min(a, b), Mathf.Min(c, d));
            float max = Mathf.Max(Mathf.Max(a, b), Mathf.Max(c, d));
            if (max - min < 0.28f) return false;

            float diagLong = Mathf.Max(Mathf.Abs(a - d), Mathf.Abs(b - c));
            float diagShort = Mathf.Min(Mathf.Abs(a - d), Mathf.Abs(b - c));
            if (diagLong >= 0.28f && diagShort <= 0.14f) return true;

            float[] h = { a, b, c, d };
            Array.Sort(h);
            bool lowCluster = (h[2] - h[0]) <= 0.16f && (h[3] - h[2]) >= 0.28f;
            bool highCluster = (h[3] - h[1]) <= 0.16f && (h[1] - h[0]) >= 0.28f;
            return lowCluster || highCluster;
        }

        private static void EaseYStepShelves(float[,] pass2, bool[,] valid, bool[,] isShoulder, int[,] terrainYs, int sampleRadius, int radius, int dim)
        {
            float[,] acc = new float[dim, dim];
            int[,] hits = new int[dim, dim];
            int[] odx = { 1, 0 };
            int[] odz = { 0, 1 };

            for (int ix = 0; ix < dim; ix++)
            {
                for (int iz = 0; iz < dim; iz++)
                {
                    if (!valid[ix, iz] || !InSmoothBrush(ix, iz, sampleRadius, radius)) continue;

                    for (int d = 0; d < 2; d++)
                    {
                        int nix = ix + odx[d];
                        int niz = iz + odz[d];
                        if (nix < 0 || nix >= dim || niz < 0 || niz >= dim) continue;
                        if (!valid[nix, niz] || !InSmoothBrush(nix, niz, sampleRadius, radius)) continue;
                        if (Math.Abs(terrainYs[ix, iz] - terrainYs[nix, niz]) != 1) continue;
                        if (Mathf.Abs(pass2[ix, iz] - pass2[nix, niz]) < 0.35f) continue;

                        bool firstHigh = terrainYs[ix, iz] > terrainYs[nix, niz];
                        int hix = firstHigh ? ix : nix;
                        int hiz = firstHigh ? iz : niz;
                        int lix = firstHigh ? nix : ix;
                        int liz = firstHigh ? niz : iz;
                        float highT = (float)terrainYs[hix, hiz] + 0.12f;
                        float lowT = (float)terrainYs[lix, liz] + 0.88f;

                        if (!isShoulder[hix, hiz])
                        {
                            acc[hix, hiz] += highT;
                            hits[hix, hiz]++;
                        }
                        if (!isShoulder[lix, liz])
                        {
                            acc[lix, liz] += lowT;
                            hits[lix, liz]++;
                        }
                    }
                }
            }

            for (int ix = 0; ix < dim; ix++)
            {
                for (int iz = 0; iz < dim; iz++)
                {
                    if (hits[ix, iz] <= 0) continue;
                    pass2[ix, iz] = Mathf.Lerp(pass2[ix, iz], acc[ix, iz] / hits[ix, iz], 0.85f);
                }
            }
        }

        private static void EaseDiagonalLips(float[,] pass2, bool[,] valid, bool[,] isShoulder, int[,] terrainYs, int sampleRadius, int radius, int dim)
        {
            bool[,] eased = new bool[dim, dim];
            for (int ix = 0; ix < dim - 1; ix++)
            {
                for (int iz = 0; iz < dim - 1; iz++)
                {
                    int ix1 = ix + 1;
                    int iz1 = iz + 1;
                    if (!valid[ix, iz] || !valid[ix1, iz] || !valid[ix, iz1] || !valid[ix1, iz1]) continue;
                    if (isShoulder[ix, iz] || isShoulder[ix1, iz] || isShoulder[ix, iz1] || isShoulder[ix1, iz1]) continue;
                    if (eased[ix, iz] || eased[ix1, iz] || eased[ix, iz1] || eased[ix1, iz1]) continue;
                    if (!InSmoothBrush(ix, iz, sampleRadius, radius)) continue;
                    if (!InSmoothBrush(ix1, iz, sampleRadius, radius)) continue;
                    if (!InSmoothBrush(ix, iz1, sampleRadius, radius)) continue;
                    if (!InSmoothBrush(ix1, iz1, sampleRadius, radius)) continue;
                    if (terrainYs[ix, iz] != terrainYs[ix1, iz] || terrainYs[ix, iz] != terrainYs[ix, iz1] || terrainYs[ix, iz] != terrainYs[ix1, iz1]) continue;

                    float a = pass2[ix, iz];
                    float b = pass2[ix1, iz];
                    float c = pass2[ix, iz1];
                    float d = pass2[ix1, iz1];
                    if (!IsDiagonalLip(a, b, c, d)) continue;

                    float avg = (a + b + c + d) * 0.25f;
                    pass2[ix, iz] = Mathf.Lerp(a, avg, 0.32f);
                    pass2[ix1, iz] = Mathf.Lerp(b, avg, 0.32f);
                    pass2[ix, iz1] = Mathf.Lerp(c, avg, 0.32f);
                    pass2[ix1, iz1] = Mathf.Lerp(d, avg, 0.32f);
                    eased[ix, iz] = true;
                    eased[ix1, iz] = true;
                    eased[ix, iz1] = true;
                    eased[ix1, iz1] = true;
                }
            }
        }

        private static void ApplySmooth(World world, int centerX, int centerZ, int approxY, int radius)
        {
            List<BlockChangeInfo> changes = new List<BlockChangeInfo>();
            HashSet<Vector3i> processed = new HashSet<Vector3i>();
            List<Vector3i> smoothedColumns = new List<Vector3i>();

            // Smoothing sample area: includes surrounding neighborhood to calculate slopes accurately
            int sampleMargin = 2;
            int sampleRadius = radius + sampleMargin;
            int dim = sampleRadius * 2 + 1;

            float[,] heights = new float[dim, dim];
            float[,] origH = new float[dim, dim];
            int[,] terrainYs = new int[dim, dim];
            bool[,] valid = new bool[dim, dim];
            bool[,] hasSample = new bool[dim, dim];
            bool[,] isShoulder = new bool[dim, dim];
            bool[,] isBuildingCol = new bool[dim, dim];

            for (int dx = -sampleRadius; dx <= sampleRadius; dx++)
            {
                for (int dz = -sampleRadius; dz <= sampleRadius; dz++)
                {
                    int x = centerX + dx;
                    int z = centerZ + dz;
                    int ix = dx + sampleRadius;
                    int iz = dz + sampleRadius;

                    if (FindColumnLowestBuildingY(world, x, z, approxY) >= 0)
                    {
                        isBuildingCol[ix, iz] = true;
                        valid[ix, iz] = false;
                        continue;
                    }

                    int colY = FindColumnTerrainY(world, x, z, approxY);
                    if (colY < 0)
                    {
                        valid[ix, iz] = false;
                        continue;
                    }

                    terrainYs[ix, iz] = colY;
                    float h = GetContinuousSurfaceHeight(world, x, z, colY);
                    heights[ix, iz] = h;
                    origH[ix, iz] = h;
                    valid[ix, iz] = true;
                    hasSample[ix, iz] = true;
                }
            }

            for (int ix = 0; ix < dim; ix++)
            {
                for (int iz = 0; iz < dim; iz++)
                {
                    if (!isBuildingCol[ix, iz]) continue;
                    float sum = 0f;
                    int n = 0;
                    for (int ox = -1; ox <= 1; ox++)
                    {
                        for (int oz = -1; oz <= 1; oz++)
                        {
                            if (ox == 0 && oz == 0) continue;
                            int nx = ix + ox;
                            int nz = iz + oz;
                            if (nx < 0 || nx >= dim || nz < 0 || nz >= dim) continue;
                            if (!valid[nx, nz]) continue;
                            sum += origH[nx, nz];
                            n++;
                        }
                    }
                    if (n == 0) continue;
                    heights[ix, iz] = sum / n;
                    origH[ix, iz] = heights[ix, iz];
                    hasSample[ix, iz] = true;
                }
            }

            for (int dx = -sampleRadius; dx <= sampleRadius; dx++)
            {
                for (int dz = -sampleRadius; dz <= sampleRadius; dz++)
                {
                    int ix = dx + sampleRadius;
                    int iz = dz + sampleRadius;
                    if (!valid[ix, iz]) continue;

                    int x = centerX + dx;
                    int z = centerZ + dz;
                    int colY = terrainYs[ix, iz];
                    if (IsSeatColumn(world, x, z, colY))
                    {
                        isShoulder[ix, iz] = true;
                        heights[ix, iz] = (float)colY + 0.500f;
                    }
                }
            }

            float[,] pass1 = new float[dim, dim];
            for (int ix = 0; ix < dim; ix++)
            {
                for (int iz = 0; iz < dim; iz++)
                {
                    if (!valid[ix, iz] || isShoulder[ix, iz])
                    {
                        pass1[ix, iz] = heights[ix, iz];
                        continue;
                    }

                    float sumW = 0f;
                    float sumH = 0f;
                    for (int ox = -1; ox <= 1; ox++)
                    {
                        for (int oz = -1; oz <= 1; oz++)
                        {
                            int nx = ix + ox;
                            int nz = iz + oz;
                            if (nx < 0 || nx >= dim || nz < 0 || nz >= dim) continue;
                            if (!hasSample[nx, nz]) continue;
                            float w = (ox == 0 && oz == 0) ? 4f : 2f;
                            sumW += w;
                            sumH += w * heights[nx, nz];
                        }
                    }
                    pass1[ix, iz] = (sumW > 0f) ? (sumH / sumW) : heights[ix, iz];
                }
            }

            float[,] pass2 = new float[dim, dim];
            for (int ix = 0; ix < dim; ix++)
            {
                for (int iz = 0; iz < dim; iz++)
                {
                    if (!valid[ix, iz] || isShoulder[ix, iz])
                    {
                        pass2[ix, iz] = pass1[ix, iz];
                        continue;
                    }

                    float sumW = 0f;
                    float sumH = 0f;
                    for (int ox = -1; ox <= 1; ox++)
                    {
                        for (int oz = -1; oz <= 1; oz++)
                        {
                            int nx = ix + ox;
                            int nz = iz + oz;
                            if (nx < 0 || nx >= dim || nz < 0 || nz >= dim) continue;
                            if (!hasSample[nx, nz]) continue;
                            float w = (ox == 0 && oz == 0) ? 4f : 2f;
                            sumW += w;
                            sumH += w * pass1[nx, nz];
                        }
                    }
                    pass2[ix, iz] = (sumW > 0f) ? (sumH / sumW) : pass1[ix, iz];
                }
            }

            EaseDiagonalLips(pass2, valid, isShoulder, terrainYs, sampleRadius, radius, dim);
            EaseYStepShelves(pass2, valid, isShoulder, terrainYs, sampleRadius, radius, dim);

            // 3. Reconstruct voxel densities: MUST STAY STRICTLY INSIDE EACH COLUMN'S "BOX"
            // Never raise or lower several blocks outside the column's own block elevation!
            for (int dx = -radius; dx <= radius; dx++)
            {
                for (int dz = -radius; dz <= radius; dz++)
                {
                    int ix = dx + sampleRadius;
                    int iz = dz + sampleRadius;

                    // Smoothing ONLY modifies terrain columns. Never touch building blocks or invalid columns!
                    if (!valid[ix, iz]) continue;

                    int x = centerX + dx;
                    int z = centerZ + dz;
                    int colY = terrainYs[ix, iz];

                    // Blend factor: interior columns smooth fully (1.0), perimeter tapers smoothly to edge
                    int dist = Math.Max(Math.Abs(dx), Math.Abs(dz));
                    float blend = 1.0f;
                    if (radius > 0)
                    {
                        float normDist = (float)dist / (float)radius;
                        blend = Mathf.Lerp(1.0f, 0.55f, normDist);
                    }

                    float finalH = isShoulder[ix, iz]
                        ? ((float)colY + 0.500f)
                        : Mathf.Lerp(origH[ix, iz], pass2[ix, iz], blend);

                    float maxH = (HasSurfaceObject(world, x, z, colY) || isShoulder[ix, iz])
                        ? ((float)colY + 0.500f)
                        : ((float)colY + 0.88f);
                    float clampedH = Mathf.Clamp(finalH, (float)colY + 0.12f, maxH);

                    ApplySmoothedColumnDensities(world, x, z, colY, clampedH, changes, processed);
                    smoothedColumns.Add(new Vector3i(x, colY, z));
                }
            }

            if (changes.Count > 0)
            {
                world.SetBlocksRPC(changes);

                // Update visual fit of model decorations (like pickup rocks) to the smoothed terrain surface
                for (int i = 0; i < smoothedColumns.Count; i++)
                {
                    UpdateDecorationVisualFit(world, smoothedColumns[i].x, smoothedColumns[i].z, smoothedColumns[i].y);
                }
            }
        }

        private static bool HasSurfaceObject(World world, int x, int z, int terrainY)
        {
            for (int dy = 1; dy <= 2; dy++)
            {
                int cy = terrainY + dy;
                if (cy < 1 || cy >= 255) continue;
                Vector3i pos = new Vector3i(x, cy, z);
                BlockValue bv = world.GetBlock(pos);
                if (bv.isair) continue;
                Block block = bv.Block;
                if (block == null || block.shape.IsTerrain()) continue;

                // Grass, crops, and terrain decorations follow the slope. Do not pin height under them.
                if (block.shape is BlockShapeGrass || block.shape is BlockShapeGrassShort) continue;
                if (block.shape is BlockShapeBillboardPlant || block.shape is BlockShapeBillboardAbstract) continue;
                if (block is BlockDeadgrass || block is BlockTallgrass) continue;
                if (block.bIsPlant || block is BlockPlant || block is BlockPlantGrowing) continue;
                if (block.IsTerrainDecoration || block.IsDecoration) continue;

                // Any model entity (bird nest, rock, trash pile, loot container, decor),
                // tile entity (container, chest, workbench), building shape block, or physical block:
                return true;
            }
            return false;
        }

        private static float GetContinuousSurfaceHeight(World world, int x, int z, int terrainY)
        {
            int checkY = terrainY;
            sbyte d0 = world.GetDensity(x, checkY, z);
            sbyte d1 = world.GetDensity(x, checkY + 1, z);

            while (d1 < 0 && checkY < 254)
            {
                checkY++;
                d0 = d1;
                d1 = world.GetDensity(x, checkY + 1, z);
            }

            while (d0 >= 0 && checkY > 1)
            {
                checkY--;
                d1 = d0;
                d0 = world.GetDensity(x, checkY, z);
            }

            int absD0 = -((int)d0);
            int intD1 = (int)d1;
            int denom = absD0 + Math.Max(1, intD1);
            float fraction = Mathf.Clamp01((float)absD0 / denom);

            return (float)checkY + fraction;
        }

        private static void ApplySmoothedColumnDensities(World world, int x, int z, int colY, float targetH, List<BlockChangeInfo> changes, HashSet<Vector3i> processed)
        {
            // Guaranteed to stay strictly inside the column's block box [colY + 0.05, colY + 0.95]
            float t = Mathf.Clamp(targetH - (float)colY, 0.05f, 0.95f);

            sbyte outD0, outD1;
            if (t <= 0.50f)
            {
                outD1 = 127;
                int d0Mag = Mathf.Clamp(Mathf.RoundToInt(127f * t / (1f - t)), 4, 127);
                outD0 = (sbyte)(-d0Mag);
            }
            else
            {
                outD0 = -128;
                int d1Val = Mathf.Clamp(Mathf.RoundToInt(128f * (1f - t) / t), 4, 127);
                outD1 = (sbyte)d1Val;
            }

            // Set boundary densities at colY (terrain) and colY + 1 (air / surface space)
            AddDensityChange(world, changes, processed, new Vector3i(x, colY, z), outD0);
            AddDensityChange(world, changes, processed, new Vector3i(x, colY + 1, z), outD1);

            // Solid ground below
            AddDensityChange(world, changes, processed, new Vector3i(x, colY - 1, z), MarchingCubes.DensityTerrain);

            // Clear residual density above in air and static 3D model blocks
            for (int y = colY + 2; y <= colY + 4; y++)
            {
                if (y >= 256) break;
                BlockValue bvUp = world.GetBlock(x, y, z);
                if (bvUp.isair || (bvUp.Block != null && (bvUp.Block.shape.IsTerrain() || bvUp.Block.shape is BlockShapeModelEntity)))
                {
                    sbyte d = world.GetDensity(x, y, z);
                    if (d < 0)
                    {
                        AddDensityChange(world, changes, processed, new Vector3i(x, y, z), MarchingCubes.DensityAir);
                    }
                }
            }
        }

        private static void UpdateDecorationVisualFit(World world, int x, int z, int terrainY)
        {
            // Check pos at terrainY + 1 (and adjacent vertical offsets) for model entity terrain decorations (pickup rocks, bird nests, etc.)
            for (int dy = -1; dy <= 1; dy++)
            {
                int checkY = terrainY + 1 + dy;
                if (checkY < 1 || checkY >= 255) continue;
                Vector3i decoPos = new Vector3i(x, checkY, z);
                BlockValue bv = world.GetBlock(decoPos);
                if (bv.isair) continue;
                Block block = bv.Block;
                if (block == null) continue;

                // Only terrain decorations with model entity shapes (e.g. pickup rocks, bird nests)
                if (block.IsTerrainDecoration && block.shape is BlockShapeModelEntity modelShape)
                {
                    // Exclude player building shapes or multiblocks
                    if (block.isMultiBlock || IsBuildingShapeBlock(world, decoPos, bv)) continue;

                    Chunk chunk = world.GetChunkFromWorldPos(decoPos) as Chunk;
                    if (chunk == null) continue;

                    BlockEntityData bed = chunk.GetBlockEntity(decoPos);
                    if (bed == null || !bed.bHasTransform || bed.transform == null) continue;

                    sbyte dAbove = world.GetDensity(decoPos);
                    sbyte dTerrain = world.GetDensity(decoPos.x, decoPos.y - 1, decoPos.z);
                    float decoOffset = MarchingCubes.GetDecorationOffsetY(dAbove, dTerrain);

                    Quaternion rotation = modelShape.GetRotation(bv);
                    Vector3 rotatedOffset = modelShape.GetRotatedOffset(block, rotation);
                    rotatedOffset.x += 0.5f;
                    rotatedOffset.z += 0.5f;
                    rotatedOffset.y += decoOffset;

                    Vector3 vector2 = decoPos.ToVector3() + rotatedOffset;
                    Vector3 chunkOrigin = new Vector3(chunk.X * 16, 0f, chunk.Z * 16);
                    bed.transform.SetLocalPositionAndRotation(vector2 - chunkOrigin, rotation);

                    // If the block uses GroundAlign (like cntBirdnest with GndAlign=1), queue it with ChunkManager
                    if (block.GroundAlignDistance != 0f)
                    {
                        world.m_ChunkManager?.AddGroundAlignBlock(bed);
                    }
                }
            }
        }

        private static int FindColumnTerrainY(World world, int x, int z, int approxY)
        {
            for (int y = approxY + 8; y >= approxY - 12; y--)
            {
                if (y < 0 || y >= 256) continue;
                BlockValue bv = world.GetBlock(x, y, z);
                if (bv.isair) continue;

                Block block = bv.Block;
                if (block == null) continue;
                if (block.IsTerrainDecoration || block.IsDecoration || block.bIsPlant) continue;
                if (block is BlockPlant || block is BlockPlantGrowing) continue;

                if (IsBuildingShapeBlock(world, new Vector3i(x, y, z), bv))
                {
                    return -1;
                }

                if (block.shape.IsTerrain())
                {
                    return y;
                }
            }
            return -1;
        }

        private static int FindColumnLowestBuildingY(World world, int x, int z, int approxY)
        {
            int lowest = -1;
            for (int y = approxY + 6; y >= approxY - 8; y--)
            {
                if (y < 0 || y >= 256) continue;
                BlockValue bv = world.GetBlock(x, y, z);
                if (IsBuildingShapeBlock(world, new Vector3i(x, y, z), bv))
                {
                    lowest = y;
                }
            }
            return lowest;
        }

        private static bool IsBuildingShapeBlock(World world, Vector3i pos, BlockValue bv)
        {
            if (bv.isair) return false;
            Block block = bv.Block;
            if (block == null) return false;
            if (block.shape == null) return false;
            if (block.shape.IsTerrain()) return false;
            if (block.bIsPlant || block is BlockPlant || block is BlockPlantGrowing) return false;
            if (!block.IsCollideMovement) return false;

            // Never touch blocks with TileEntities (loot containers, workstations, chests, campfires, bedrolls, dew collectors, etc.)
            if (block.HasTileEntity || block is BlockCompositeTileEntity || block.IsTileEntitySavedInPrefab()) return false;
            if (world != null && world.GetTileEntity(pos) != null) return false;

            // Exclude models, entities, billboards, and doors
            if (block.shape is BlockShapeModelEntity || block.shape is BlockShapeInvisible) return false;
            if (block.shape is BlockShapeBillboardAbstract) return false;
            if (block is BlockPoweredDoor || block is BlockTrapDoor) return false;

            // Only allow true player building shapes (BlockShapeNew or BlockShapeCube)
            if (!(block.shape is BlockShapeNew || block.shape is BlockShapeCube)) return false;

            return true;
        }

        private static bool IsGroundFarmPlot(BlockValue bv)
        {
            if (bv.isair || bv.Block == null) return false;
            string name = bv.Block.GetBlockName();
            if (string.IsNullOrEmpty(name) || !name.StartsWith("farmPlotBlock")) return false;
            return name.IndexOf("Raised", StringComparison.Ordinal) < 0;
        }

        private static sbyte FlushDensityFor(BlockValue bv)
        {
            return IsGroundFarmPlot(bv) ? DensityFlushFarmPlot : DensityFlushBlock;
        }

        private static bool CanPlayerFlush(BlockValue bv)
        {
            if (bv.isair || bv.Block == null || bv.Block.shape == null) return false;
            if (bv.Block.shape.IsTerrain()) return false;
            if (bv.Block.bIsPlant || bv.Block is BlockPlant || bv.Block is BlockPlantGrowing) return false;
            if (bv.Block.shape is BlockShapeGrass || bv.Block.shape is BlockShapeGrassShort) return false;
            if (bv.Block.shape is BlockShapeBillboardPlant || bv.Block.shape is BlockShapeBillboardAbstract) return false;
            if (bv.Block is BlockDeadgrass || bv.Block is BlockTallgrass) return false;
            if (bv.Block.IsTerrainDecoration || bv.Block.IsDecoration) return false;
            return true;
        }

        private static int FindTerrainYIgnoringBuildings(World world, int x, int z, int approxY)
        {
            for (int y = approxY + 8; y >= approxY - 12; y--)
            {
                if (y < 0 || y >= 256) continue;
                BlockValue bv = world.GetBlock(x, y, z);
                if (bv.isair || bv.Block == null) continue;
                if (bv.Block.IsTerrainDecoration || bv.Block.IsDecoration || bv.Block.bIsPlant) continue;
                if (bv.Block is BlockPlant || bv.Block is BlockPlantGrowing) continue;
                if (IsBuildingShapeBlock(world, new Vector3i(x, y, z), bv)) continue;
                if (bv.Block.shape != null && bv.Block.shape.IsTerrain()) return y;
            }
            return -1;
        }

        // Same Y as nearby dirt: flush. Sitting on dirt (block Y above that dirt): leave it.
        private static bool HasSameYNeighborTerrain(World world, Vector3i pos)
        {
            for (int ox = -1; ox <= 1; ox++)
            {
                for (int oz = -1; oz <= 1; oz++)
                {
                    if (ox == 0 && oz == 0) continue;
                    if (FindTerrainYIgnoringBuildings(world, pos.x + ox, pos.z + oz, pos.y) == pos.y)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private static void ApplyPlayerFlush(World world, Vector3i center, int radius, bool unflush)
        {
            List<BlockChangeInfo> changes = new List<BlockChangeInfo>();
            HashSet<Vector3i> processed = new HashSet<Vector3i>();
            List<Vector3i> filled = new List<Vector3i>();
            for (int dx = -radius; dx <= radius; dx++)
            {
                for (int dz = -radius; dz <= radius; dz++)
                {
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        Vector3i pos = new Vector3i(center.x + dx, center.y + dy, center.z + dz);
                        if (pos.y < 0 || pos.y >= 256) continue;
                        BlockValue bv = world.GetBlock(pos);
                        if (!CanPlayerFlush(bv)) continue;
                        if (!unflush && !HasSameYNeighborTerrain(world, pos)) continue;
                        sbyte density = unflush ? MarchingCubes.DensityAir : FlushDensityFor(bv);
                        AddDensityChange(world, changes, processed, pos, density);
                        if (!unflush) filled.Add(pos);
                    }
                }
            }

            if (changes.Count > 0)
            {
                world.SetBlocksRPC(changes);
            }

            // A filled block's solid cell makes a bump in the ground around it. Once the fill is in,
            // run the normal flatten on each filled block's own column (not the whole area) to level it.
            // "processed" still holds every filled cell, so flatten skips them and can never undo the fill.
            if (filled.Count > 0)
            {
                List<BlockChangeInfo> flattenChanges = new List<BlockChangeInfo>();
                for (int i = 0; i < filled.Count; i++)
                {
                    FlattenColumnTerrain(world, filled[i].x, filled[i].z, filled[i].y, flattenChanges, processed);
                }
                if (flattenChanges.Count > 0)
                {
                    world.SetBlocksRPC(flattenChanges);
                }
            }
        }

        private static void ApplyScatterDecals(World world, Vector3i center, int radius)
        {
            List<BlockChangeInfo> changes = new List<BlockChangeInfo>();
            for (int dx = -radius; dx <= radius; dx++)
            {
                for (int dz = -radius; dz <= radius; dz++)
                {
                    for (int dy = 2; dy >= -1; dy--)
                    {
                        Vector3i pos = new Vector3i(center.x + dx, center.y + dy, center.z + dz);
                        if (pos.y < 0 || pos.y >= 256) continue;
                        BlockValue bv = world.GetBlock(pos);
                        if (bv.isair || bv.ischild || bv.Block == null || bv.Block.shape == null) continue;
                        if (!bv.Block.shape.IsTerrain()) continue;
                        if (bv.hasdecal) break;
                        if (UnityEngine.Random.value > 0.34f) break;

                        BlockValue painted = bv;
                        painted.hasdecal = true;
                        painted.decalface = BlockFace.Top;
                        painted.decaltex = (byte)UnityEngine.Random.Range(0, 16);
                        changes.Add(new BlockChangeInfo(new BlockValueRef(pos), painted, true));
                        break;
                    }
                }
            }

            if (changes.Count > 0)
            {
                world.SetBlocksRPC(changes);
            }
        }

        private static void ApplyClearDecals(World world, Vector3i center, int radius)
        {
            List<BlockChangeInfo> changes = new List<BlockChangeInfo>();
            for (int dx = -radius; dx <= radius; dx++)
            {
                for (int dz = -radius; dz <= radius; dz++)
                {
                    for (int dy = -1; dy <= 2; dy++)
                    {
                        Vector3i pos = new Vector3i(center.x + dx, center.y + dy, center.z + dz);
                        if (pos.y < 0 || pos.y >= 256) continue;
                        BlockValue bv = world.GetBlock(pos);
                        if (bv.isair || bv.ischild || bv.Block == null) continue;

                        if (bv.hasdecal)
                        {
                            BlockValue cleared = bv;
                            cleared.hasdecal = false;
                            changes.Add(new BlockChangeInfo(new BlockValueRef(pos), cleared, true));
                        }

                        if (!IsGroundClutter(bv.Block)) continue;
                        if (bv.Block.HasTileEntity || world.GetTileEntity(pos) != null) continue;

                        changes.Add(new BlockChangeInfo(new BlockValueRef(pos), BlockValue.Air, true));
                    }
                }
            }

            if (changes.Count > 0)
            {
                world.SetBlocksRPC(changes);
            }

            DecoManager manager = DecoManager.Instance;
            if (manager == null || !manager.IsEnabled) return;
            for (int dx = -radius; dx <= radius; dx++)
            {
                for (int dz = -radius; dz <= radius; dz++)
                {
                    int worldX = center.x + dx;
                    int worldZ = center.z + dz;
                    DecoChunk decoChunk = manager.GetDecoChunkAt(DecoChunk.ToDecoChunkPos(worldX), DecoChunk.ToDecoChunkPos(worldZ));
                    if (decoChunk == null) continue;
                    DecoObject deco = decoChunk.GetDecoObjectAt(new Vector3i(worldX, center.y, worldZ));
                    if (deco == null) continue;
                    BlockValue decoValue = deco.bv;
                    if (decoValue.isair || decoValue.Block == null || !IsGroundClutter(decoValue.Block)) continue;
                    int decoY = deco.pos.y;
                    if (decoY < center.y - 1 || decoY > center.y + 4) continue;
                    manager.RemoveDecorationAt(deco.pos);
                }
            }
        }

        private static bool IsGroundClutter(Block block)
        {
            string name = block.GetBlockName();
            if (string.IsNullOrEmpty(name)) return false;
            return name.StartsWith("newspaperDecor")
                || name.StartsWith("rubbishDecor")
                || name.StartsWith("bloodDecor");
        }

        private static void AddDensityChange(World world, List<BlockChangeInfo> changes, HashSet<Vector3i> processed, Vector3i pos, sbyte density)
        {
            if (processed.Add(pos))
            {
                BlockValue currentBv = world.GetBlock(pos);

                // STRICT SAFETY: Never set negative (solid terrain) density on air blocks!
                // Air must NEVER be turned into terrain.
                if (density < 0)
                {
                    if (currentBv.isair)
                    {
                        return; // REJECT: Air blocks must NEVER receive negative density!
                    }

                    // Non-terrain blocks: player flush, or the older auto-flush path on building shapes
                    if (currentBv.Block != null && !currentBv.Block.shape.IsTerrain())
                    {
                        if (density != DensityFlushBlock && !(density == DensityFlushFarmPlot && IsGroundFarmPlot(currentBv)))
                        {
                            return;
                        }
                    }
                }

                BlockChangeInfo bci = new BlockChangeInfo(new BlockValueRef(pos), density, true);
                bci.bChangeBlockValue = false; // NEVER add, remove, or replace blocks
                bci.blockValue = currentBv;    // Preserve current block value so TileEntities are never stripped
                changes.Add(bci);
            }
        }
    }

    public class ItemActionShovelsPlus : AGFLevelerAction
    {
    }
}
