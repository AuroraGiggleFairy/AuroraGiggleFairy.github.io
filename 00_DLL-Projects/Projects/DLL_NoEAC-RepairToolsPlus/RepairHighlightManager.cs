using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Repair Tools Plus highlight manager: shows damaged blocks around the held tool.
namespace RepairToolsPlus
{
    public class RepairHighlightManager : MonoBehaviour
    {
        private static RepairHighlightManager _instance;
        public static RepairHighlightManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    Init();
                }
                return _instance;
            }
        }

        private const float ScanInterval = 0.2f;
        private const int HorizontalRadius = 10;
        private const int VerticalRadius = 5;
        private const float BeamThickness = 0.02f;
        private const float FocusedBeamThickness = 0.045f;
        private const float FillAlpha = 0.38f;

        private static readonly Color[] TierColors =
        {
            new Color(0.55f, 0.02f, 0.02f),
            new Color(0.70f, 0.08f, 0.05f),
            new Color(0.72f, 0.22f, 0.02f),
            new Color(0.72f, 0.38f, 0.02f),
            new Color(0.68f, 0.52f, 0.05f),
            new Color(0.42f, 0.55f, 0.08f),
            new Color(0.10f, 0.48f, 0.16f)
        };

        private float _timeSinceLastScan;
        private bool _isHoldingRepairTool;
        private bool _isActivelyWorking;
        private Vector3i _activeWorkingBlock = Vector3i.zero;

        private TierWireframeRenderer _rendererFocus;
        private TierWireframeRenderer[] _edgeTiers;
        private TierWireframeRenderer[] _fillTiers;

        private readonly HashSet<Vector3i> _seenParents = new HashSet<Vector3i>();
        private readonly Dictionary<Vector3i, int> _occupiedCells = new Dictionary<Vector3i, int>(256);
        private readonly List<HighlightVolume> _volumes = new List<HighlightVolume>(32);
        private readonly List<ShapeMark> _shapes = new List<ShapeMark>(64);
        CommandBuffer _weaponPass;
        Camera _weaponPassCamera;
        bool _highlightReady;
        int _highlightSum;
        int _highlightMix;

        struct HighlightVolume
        {
            public Vector3 Center;
            public Vector3 Size;
            public Quaternion Rotation;
            public int Tier;
        }

        private static readonly Vector3i[] FaceNormals = new Vector3i[]
        {
            new Vector3i(0, 1, 0),
            new Vector3i(0, -1, 0),
            new Vector3i(0, 0, 1),
            new Vector3i(0, 0, -1),
            new Vector3i(1, 0, 0),
            new Vector3i(-1, 0, 0)
        };

        // Canonical edge map: tracks how many blocks share each edge, and the highest priority tier
        private readonly Dictionary<GridEdge, int> _edgeCount = new Dictionary<GridEdge, int>(512);
        private readonly Dictionary<GridEdge, int> _edgeTier = new Dictionary<GridEdge, int>(512);

        public static void Init()
        {
            if (_instance != null) return;

            GameObject go = new GameObject("RepairHighlightManager");
            go.layer = 2;
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<RepairHighlightManager>();
            Log.Out("[RepairToolsPlus] RepairHighlightManager GameObject instantiated.");
        }

        private void Awake()
        {
            _instance = this;
            InitRenderers();
        }

        private void InitRenderers()
        {
            _rendererFocus = new TierWireframeRenderer();
            _rendererFocus.Init(transform, "Tier_Focus_Green", new Color(0.15f, 1f, 0.35f, 1f), dimHidden: true);

            _edgeTiers = new TierWireframeRenderer[TierColors.Length];
            _fillTiers = new TierWireframeRenderer[TierColors.Length];
            for (int i = 0; i < TierColors.Length; i++)
            {
                Color rgb = TierColors[i];
                _edgeTiers[i] = new TierWireframeRenderer();
                _edgeTiers[i].Init(transform, "Tier_Edge_" + i, new Color(rgb.r, rgb.g, rgb.b, 1f), dimHidden: true);

                _fillTiers[i] = new TierWireframeRenderer();
                _fillTiers[i].Init(transform, "Tier_Fill_" + i, new Color(rgb.r, rgb.g, rgb.b, FillAlpha), drawThroughWalls: false, transparentFill: true);
            }
        }

        static int TierForRemaining(int pct)
        {
            if (pct < 15) return 0;
            if (pct < 30) return 1;
            if (pct < 45) return 2;
            if (pct < 60) return 3;
            if (pct < 75) return 4;
            if (pct < 90) return 5;
            return 6;
        }

        public void OnHoldingUpdate(EntityPlayerLocal player, ItemActionData actionData)
        {
            SetHoldingState(true);

            // Visually select the working block ONLY while holding down the tool action to repair/upgrade
            bool isSecondaryHeld = player.playerInput != null && player.playerInput.Secondary.IsPressed;
            bool isUseStarted = (actionData as ItemActionRepair.InventoryDataRepair)?.bUseStarted == true;

            Vector3i target = RepairTargetFinder.GetBestTarget(player);
            if (isSecondaryHeld || isUseStarted)
            {
                SetActivelyWorking(true, target);
            }
            else
            {
                SetActivelyWorking(false, Vector3i.zero);
            }
        }

        public void SetActivelyWorking(bool working, Vector3i targetBlock)
        {
            _isActivelyWorking = working;
            _activeWorkingBlock = working ? targetBlock : Vector3i.zero;
        }

        public void OnStopHolding(EntityPlayerLocal player)
        {
            RepairTargetFinder.ClearCurrentTarget();
            SetHoldingState(false);
            SetActivelyWorking(false, Vector3i.zero);
        }

        public void CheckPeriodicTimeout()
        {
            EntityPlayerLocal player = GameManager.Instance?.World?.GetPrimaryPlayer();
            if (player == null || !RepairToolsRadialManager.IsHoldingRepairTool(player))
            {
                RepairTargetFinder.ClearCurrentTarget();
                SetHoldingState(false);
                SetActivelyWorking(false, Vector3i.zero);
            }
        }

        public void SetHoldingState(bool holding)
        {
            if (_isHoldingRepairTool == holding) return;
            _isHoldingRepairTool = holding;

            if (!holding)
            {
                ClearVisuals();
            }
            else
            {
                _timeSinceLastScan = ScanInterval;
            }
        }

        private void Update()
        {
            if (!_isHoldingRepairTool) return;

            EntityPlayerLocal player = GameManager.Instance?.World?.GetPrimaryPlayer();
            if (player == null || player.IsDead())
            {
                ClearVisuals();
                return;
            }

            if (!RepairToolsSettings.IsDamageVisionActive)
            {
                ClearVisuals();
                return;
            }

            KeepWeaponInFront(player);

            _timeSinceLastScan += Time.deltaTime;
            if (_timeSinceLastScan >= ScanInterval)
            {
                _timeSinceLastScan = 0f;
                ScanBlocks(player);
            }

            RebuildMergedGrid(player);
        }

        private void ScanBlocks(EntityPlayerLocal player)
        {
            _seenParents.Clear();
            _occupiedCells.Clear();
            _volumes.Clear();
            _shapes.Clear();

            World world = GameManager.Instance.World;
            if (world == null) return;

            Vector3i playerPos = World.worldToBlockPos(player.position);
            int minX = playerPos.x - HorizontalRadius;
            int maxX = playerPos.x + HorizontalRadius;
            int minZ = playerPos.z - HorizontalRadius;
            int maxZ = playerPos.z + HorizontalRadius;
            int minY = playerPos.y - VerticalRadius;
            int maxY = playerPos.y + VerticalRadius;

            for (int x = minX; x <= maxX; x++)
            {
                for (int z = minZ; z <= maxZ; z++)
                {
                    for (int y = minY; y <= maxY; y++)
                    {
                        Vector3i pos = new Vector3i(x, y, z);
                        BlockValue bv = world.GetBlock(pos);
                        if (bv.isair || bv.Block == null) continue;
                        if (!TryGetParentBlock(world, pos, bv, out Vector3i parentPos, out BlockValue parentBv)) continue;
                        if (!_seenParents.Add(parentPos)) continue;

                        Block block = parentBv.Block;
                        if (block == null || parentBv.damage <= 0 || block.MaxDamage <= 0) continue;

                        int pct = Mathf.Clamp(Mathf.RoundToInt((1f - (float)parentBv.damage / block.MaxDamage) * 100f), 0, 99);
                        int tier = TierForRemaining(pct);
                        if (RepairShapeHighlight.IsModel(block))
                        {
                            _shapes.Add(new ShapeMark
                            {
                                Pos = parentPos,
                                Bv = parentBv,
                                Tier = tier,
                                Model = true,
                                Filters = RepairShapeHighlight.FindFilters(world, parentPos, parentBv)
                            });
                        }
                        else if (RepairShapeHighlight.IsCustomShape(block))
                        {
                            _shapes.Add(new ShapeMark
                            {
                                Pos = parentPos,
                                Bv = parentBv,
                                Tier = tier,
                                Model = false
                            });
                        }
                        else if (block.isOversized)
                        {
                            AddOversizedVolume(parentPos, parentBv, tier);
                        }
                        else
                        {
                            AddOccupiedCells(parentPos, parentBv, tier);
                        }
                    }
                }
            }
        }

        private void RebuildMergedGrid(EntityPlayerLocal player)
        {
            Camera camera = player.playerCamera != null ? player.playerCamera : Camera.main;
            Vector3 originPos = Origin.position;
            Vector3i focusPos = FocusBlock(player);
            int sum;
            int mix;
            HighlightSignature(originPos, focusPos, out sum, out mix);
            if (!_highlightReady || sum != _highlightSum || mix != _highlightMix)
            {
                _highlightReady = true;
                _highlightSum = sum;
                _highlightMix = mix;
                BuildHighlightMeshes(originPos, focusPos);
            }

            RepairShapeHighlight.DrawModels(_shapes, _fillTiers, camera);
        }

        void BuildHighlightMeshes(Vector3 originPos, Vector3i focusPos)
        {
            _edgeCount.Clear();
            _edgeTier.Clear();

            foreach (KeyValuePair<Vector3i, int> cell in _occupiedCells)
            {
                AddBlockUnitEdgesToMap(cell.Key, Vector3i.one, cell.Value);
            }

            for (int i = 0; i < _edgeTiers.Length; i++)
            {
                _edgeTiers[i].BeginFrame();
                _fillTiers[i].BeginFrame();
            }
            _rendererFocus.BeginFrame();

            foreach (KeyValuePair<Vector3i, int> cell in _occupiedCells)
            {
                for (int i = 0; i < FaceNormals.Length; i++)
                {
                    Vector3i n = FaceNormals[i];
                    if (_occupiedCells.ContainsKey(cell.Key + n)) continue;

                    int tier = cell.Value;
                    if (tier >= 0 && tier < _fillTiers.Length)
                    {
                        _fillTiers[tier].AddFace(cell.Key, n, originPos);
                    }
                }
            }

            RepairShapeHighlight.Draw(_shapes, originPos, _edgeTiers, _fillTiers, _rendererFocus, focusPos, null);

            for (int i = 0; i < _volumes.Count; i++)
            {
                HighlightVolume volume = _volumes[i];
                if (volume.Tier < 0 || volume.Tier >= _edgeTiers.Length) continue;
                _edgeTiers[volume.Tier].AddOrientedBoxEdges(volume.Center, volume.Size, volume.Rotation, originPos, BeamThickness);
                _fillTiers[volume.Tier].AddOrientedBoxFaces(volume.Center, volume.Size, volume.Rotation, originPos);
            }

            if (focusPos != Vector3i.zero)
            {
                World world = GameManager.Instance?.World;
                if (world != null)
                {
                    BlockValue parentBv = world.GetBlock(focusPos);
                    if (TryGetOversizedVolume(focusPos, parentBv, out Vector3 center, out Vector3 volSize, out Quaternion rotation))
                    {
                        _rendererFocus.AddOrientedBoxEdges(center, volSize, rotation, originPos, FocusedBeamThickness);
                    }
                    else if (TryGetWorldBounds(focusPos, parentBv, out Vector3i min, out Vector3i size))
                    {
                        AddActiveTargetEdges(min, size, originPos);
                    }
                }
            }

            for (int i = 0; i < _edgeTiers.Length; i++)
            {
                _edgeTiers[i].EndFrame();
                _fillTiers[i].EndFrame();
            }
            _rendererFocus.EndFrame();
        }

        Vector3i FocusBlock(EntityPlayerLocal player)
        {
            if (!_isActivelyWorking || _activeWorkingBlock == Vector3i.zero || IsBlockViewable(player, _activeWorkingBlock))
            {
                return Vector3i.zero;
            }

            World world = GameManager.Instance?.World;
            if (world == null) return Vector3i.zero;
            BlockValue focusedBv = world.GetBlock(_activeWorkingBlock);
            if (!TryGetParentBlock(world, _activeWorkingBlock, focusedBv, out Vector3i parentPos, out _))
            {
                return Vector3i.zero;
            }
            return parentPos;
        }

        void HighlightSignature(Vector3 origin, Vector3i focus, out int sum, out int mix)
        {
            unchecked
            {
                int total = _occupiedCells.Count * 17 + _shapes.Count * 31 + _volumes.Count * 13 + focus.GetHashCode();
                int folded = origin.GetHashCode() ^ focus.GetHashCode();
                foreach (KeyValuePair<Vector3i, int> cell in _occupiedCells)
                {
                    int hash = cell.Key.x * 73856093 ^ cell.Key.y * 19349663 ^ cell.Key.z * 83492791 ^ (cell.Value * 97);
                    total += hash;
                    folded ^= hash;
                }
                for (int i = 0; i < _shapes.Count; i++)
                {
                    ShapeMark mark = _shapes[i];
                    int hash = mark.Pos.x * 73856093 ^ mark.Pos.y * 19349663 ^ mark.Pos.z * 83492791 ^ (mark.Tier * 17) ^ mark.Bv.type ^ (mark.Bv.damage * 131);
                    if (mark.Model) hash ^= 0x51ED;
                    total += hash;
                    folded ^= hash;
                }
                for (int i = 0; i < _volumes.Count; i++)
                {
                    HighlightVolume volume = _volumes[i];
                    int hash = volume.Center.GetHashCode() ^ volume.Size.GetHashCode() ^ volume.Rotation.GetHashCode() ^ volume.Tier;
                    total += hash;
                    folded ^= hash;
                }
                sum = total;
                mix = folded;
            }
        }

        public static bool IsBlockViewable(EntityPlayerLocal player, Vector3i targetBlock)
        {
            if (player == null || player.world == null) return false;
            World world = player.world;

            // 1. Surface level check: block directly under the player's crosshair
            if (player.HitInfo != null && player.HitInfo.bHitValid && GameUtils.IsBlockOrTerrain(player.HitInfo.tag))
            {
                Vector3i surfacePos = player.HitInfo.hit.blockPos;
                if (IsSameBlockOrParent(world, surfacePos, targetBlock))
                {
                    return true;
                }
            }

            // 2. Line of sight check from camera to target block
            Transform cam = player.cameraTransform;
            Vector3 camPosUnity = (cam != null) ? cam.position : (player.position + Vector3.up * player.GetEyeHeight() - Origin.position);
            Vector3 camPosWorld = camPosUnity + Origin.position;

            Vector3 blockCenterWorld = targetBlock.ToVector3Center();
            Vector3 toCam = camPosWorld - blockCenterWorld;

            for (int i = 0; i < FaceNormals.Length; i++)
            {
                Vector3i n = FaceNormals[i];

                // Only consider faces directed towards the camera
                float dot = n.x * toCam.x + n.y * toCam.y + n.z * toCam.z;
                if (dot <= 0.05f) continue;

                // Check if the neighbor in this direction is open (air, water, non-solid, transparent)
                Vector3i neighborPos = targetBlock + n;
                BlockValue neighborBv = world.GetBlock(neighborPos);
                if (!neighborBv.isair && neighborBv.Block != null)
                {
                    // If neighbor is an opaque solid cube, this face is completely covered
                    if (neighborBv.Block.shape.IsSolidCube && neighborBv.Block.MeshIndex != 3)
                    {
                        continue;
                    }
                }

                // Sample point slightly in front of the face
                Vector3 faceCenterWorld = blockCenterWorld + new Vector3(n.x, n.y, n.z) * 0.48f;
                Vector3 faceCenterUnity = faceCenterWorld - Origin.position;

                Vector3 dir = faceCenterUnity - camPosUnity;
                float dist = dir.magnitude;
                if (dist <= 0.1f)
                {
                    return true;
                }

                dir /= dist;

                // Raycast from camera towards the face center
                if (Physics.Raycast(new Ray(camPosUnity, dir), out RaycastHit hit, dist + 0.15f, -538488845, QueryTriggerInteraction.Ignore))
                {
                    Vector3 hitWorld = hit.point + Origin.position + dir * 0.02f;
                    Vector3i hitBlock = World.worldToBlockPos(hitWorld);

                    if (IsSameBlockOrParent(world, hitBlock, targetBlock))
                    {
                        return true;
                    }
                }
            }

            // 3. Fallback: check center directly in case shape is non-cube (e.g. plate, pole, frame)
            Vector3 centerDir = (blockCenterWorld - Origin.position) - camPosUnity;
            float centerDist = centerDir.magnitude;
            if (centerDist > 0.1f)
            {
                centerDir /= centerDist;
                if (Physics.Raycast(new Ray(camPosUnity, centerDir), out RaycastHit hit, centerDist + 0.15f, -538488845, QueryTriggerInteraction.Ignore))
                {
                    Vector3 hitWorld = hit.point + Origin.position + centerDir * 0.02f;
                    Vector3i hitBlock = World.worldToBlockPos(hitWorld);

                    if (IsSameBlockOrParent(world, hitBlock, targetBlock))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool IsSameBlockOrParent(World world, Vector3i a, Vector3i b)
        {
            if (a == b) return true;
            if (world == null) return false;

            BlockValue bva = world.GetBlock(a);
            if (bva.ischild && bva.Block?.multiBlockPos != null)
            {
                a = bva.Block.multiBlockPos.GetParentPos(a, bva);
            }

            BlockValue bvb = world.GetBlock(b);
            if (bvb.ischild && bvb.Block?.multiBlockPos != null)
            {
                b = bvb.Block.multiBlockPos.GetParentPos(b, bvb);
            }

            return a == b;
        }

        private void AddBlockUnitEdgesToMap(Vector3i pos, Vector3i size, int tier)
        {
            int minX = pos.x;
            int maxX = pos.x + size.x;
            int minY = pos.y;
            int maxY = pos.y + size.y;
            int minZ = pos.z;
            int maxZ = pos.z + size.z;

            // Subdivide 4 edges along X into 1-unit segments
            for (int x = minX; x < maxX; x++)
            {
                AddUnitEdge(new GridEdge(new Vector3i(x, minY, minZ), new Vector3i(x + 1, minY, minZ)), tier);
                AddUnitEdge(new GridEdge(new Vector3i(x, maxY, minZ), new Vector3i(x + 1, maxY, minZ)), tier);
                AddUnitEdge(new GridEdge(new Vector3i(x, minY, maxZ), new Vector3i(x + 1, minY, maxZ)), tier);
                AddUnitEdge(new GridEdge(new Vector3i(x, maxY, maxZ), new Vector3i(x + 1, maxY, maxZ)), tier);
            }

            // Subdivide 4 edges along Y into 1-unit segments
            for (int y = minY; y < maxY; y++)
            {
                AddUnitEdge(new GridEdge(new Vector3i(minX, y, minZ), new Vector3i(minX, y + 1, minZ)), tier);
                AddUnitEdge(new GridEdge(new Vector3i(maxX, y, minZ), new Vector3i(maxX, y + 1, minZ)), tier);
                AddUnitEdge(new GridEdge(new Vector3i(minX, y, maxZ), new Vector3i(minX, y + 1, maxZ)), tier);
                AddUnitEdge(new GridEdge(new Vector3i(maxX, y, maxZ), new Vector3i(maxX, y + 1, maxZ)), tier);
            }

            // Subdivide 4 edges along Z into 1-unit segments
            for (int z = minZ; z < maxZ; z++)
            {
                AddUnitEdge(new GridEdge(new Vector3i(minX, minY, z), new Vector3i(minX, minY, z + 1)), tier);
                AddUnitEdge(new GridEdge(new Vector3i(maxX, minY, z), new Vector3i(maxX, minY, z + 1)), tier);
                AddUnitEdge(new GridEdge(new Vector3i(minX, maxY, z), new Vector3i(minX, maxY, z + 1)), tier);
                AddUnitEdge(new GridEdge(new Vector3i(maxX, maxY, z), new Vector3i(maxX, maxY, z + 1)), tier);
            }
        }

        private void AddUnitEdge(GridEdge edge, int tier)
        {
            if (_edgeCount.TryGetValue(edge, out int count))
            {
                _edgeCount[edge] = count + 1;
                if (tier < _edgeTier[edge])
                {
                    _edgeTier[edge] = tier;
                }
            }
            else
            {
                _edgeCount[edge] = 1;
                _edgeTier[edge] = tier;
            }
        }

        private void AddActiveTargetEdges(Vector3i pos, Vector3i size, Vector3 originPos)
        {
            Vector3 center = new Vector3(pos.x + size.x * 0.5f, pos.y + size.y * 0.5f, pos.z + size.z * 0.5f);
            Vector3 box = new Vector3(size.x, size.y, size.z);
            _rendererFocus.AddOrientedBoxEdges(center, box, Quaternion.identity, originPos, FocusedBeamThickness);
        }

        void KeepWeaponInFront(EntityPlayerLocal player)
        {
            Camera cam = player.playerCamera != null ? player.playerCamera : Camera.main;
            if (cam == null) return;
            if (_weaponPass == null)
            {
                _weaponPass = new CommandBuffer { name = "RepairToolsPlus.WeaponInFront" };
            }
            if (_weaponPassCamera != cam)
            {
                if (_weaponPassCamera != null)
                {
                    _weaponPassCamera.RemoveCommandBuffer(CameraEvent.AfterForwardAlpha, _weaponPass);
                }
                cam.AddCommandBuffer(CameraEvent.AfterForwardAlpha, _weaponPass);
                _weaponPassCamera = cam;
            }

            _weaponPass.Clear();
            Transform held = player.inventory != null ? player.inventory.GetHoldingItemTransform() : null;
            if (held == null) return;
            Renderer[] renderers = held.GetComponentsInChildren<Renderer>(false);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (!renderer.enabled) continue;
                if (!(renderer is MeshRenderer) && !(renderer is SkinnedMeshRenderer)) continue;
                Material[] mats = renderer.sharedMaterials;
                for (int s = 0; s < mats.Length; s++)
                {
                    if (mats[s] == null) continue;
                    _weaponPass.DrawRenderer(renderer, mats[s], s, -1);
                }
            }
        }

        void ReleaseWeaponPass()
        {
            if (_weaponPass == null) return;
            _weaponPass.Clear();
            if (_weaponPassCamera != null)
            {
                _weaponPassCamera.RemoveCommandBuffer(CameraEvent.AfterForwardAlpha, _weaponPass);
                _weaponPassCamera = null;
            }
        }

        public void ClearVisuals()
        {
            ReleaseWeaponPass();
            _seenParents.Clear();
            _occupiedCells.Clear();
            _volumes.Clear();
            _shapes.Clear();
            _edgeCount.Clear();
            _edgeTier.Clear();
            _activeWorkingBlock = Vector3i.zero;
            _highlightReady = false;

            _rendererFocus?.Hide();
            if (_edgeTiers != null)
            {
                for (int i = 0; i < _edgeTiers.Length; i++)
                {
                    _edgeTiers[i]?.Hide();
                    _fillTiers[i]?.Hide();
                }
            }
        }

        void AddOversizedVolume(Vector3i parentPos, BlockValue parentBv, int tier)
        {
            if (!TryGetOversizedVolume(parentPos, parentBv, out Vector3 center, out Vector3 size, out Quaternion rotation)) return;
            _volumes.Add(new HighlightVolume
            {
                Center = center,
                Size = size,
                Rotation = rotation,
                Tier = tier
            });
        }

        static bool TryGetOversizedVolume(Vector3i parentPos, BlockValue parentBv, out Vector3 center, out Vector3 size, out Quaternion rotation)
        {
            center = Vector3.zero;
            size = Vector3.zero;
            rotation = Quaternion.identity;
            Block block = parentBv.Block;
            if (block == null || !block.isOversized) return false;
            if (block.oversizedBounds.size.sqrMagnitude < 0.01f) return false;

            Bounds bounds = block.oversizedBounds;
            rotation = block.shape != null ? block.shape.GetRotation(parentBv) : Quaternion.identity;
            center = World.blockToTransformPos(parentPos) + new Vector3(0f, 0.5f, 0f);
            if (bounds.center != Vector3.zero)
            {
                center += rotation * bounds.center;
            }
            size = bounds.size;
            return true;
        }

        static bool TryGetParentBlock(World world, Vector3i pos, BlockValue bv, out Vector3i parentPos, out BlockValue parentBv)
        {
            parentPos = pos;
            parentBv = bv;
            if (world == null || bv.isair || bv.Block == null) return false;

            if (bv.ischild && bv.Block.multiBlockPos != null)
            {
                parentPos = bv.Block.multiBlockPos.GetParentPos(pos, bv);
                parentBv = world.GetBlock(parentPos);
                if (parentBv.isair || parentBv.Block == null) return false;
            }

            return true;
        }

        static bool TryGetWorldBounds(Vector3i parentPos, BlockValue parentBv, out Vector3i min, out Vector3i size)
        {
            min = parentPos;
            size = Vector3i.one;
            if (parentBv.isair || parentBv.Block == null) return false;

            Block.MultiBlockArray mb = parentBv.Block.multiBlockPos;
            if (!parentBv.Block.isMultiBlock || mb == null || mb.Length <= 0) return true;

            int minX = 0;
            int minY = 0;
            int minZ = 0;
            int maxX = 0;
            int maxY = 0;
            int maxZ = 0;
            for (int i = 0; i < mb.Length; i++)
            {
                Vector3i off = mb.Get(i, parentBv.type, parentBv.rotation);
                if (off.x < minX) minX = off.x;
                if (off.y < minY) minY = off.y;
                if (off.z < minZ) minZ = off.z;
                if (off.x > maxX) maxX = off.x;
                if (off.y > maxY) maxY = off.y;
                if (off.z > maxZ) maxZ = off.z;
            }

            min = new Vector3i(parentPos.x + minX, parentPos.y + minY, parentPos.z + minZ);
            size = new Vector3i(maxX - minX + 1, maxY - minY + 1, maxZ - minZ + 1);
            return true;
        }

        void AddOccupiedCells(Vector3i parentPos, BlockValue parentBv, int tier)
        {
            AddOccupiedCell(parentPos, tier);
            Block.MultiBlockArray mb = parentBv.Block?.multiBlockPos;
            if (parentBv.Block == null || !parentBv.Block.isMultiBlock || mb == null) return;

            for (int i = 0; i < mb.Length; i++)
            {
                Vector3i off = mb.Get(i, parentBv.type, parentBv.rotation);
                if (off == Vector3i.zero) continue;
                AddOccupiedCell(parentPos + off, tier);
            }
        }

        void AddOccupiedCell(Vector3i pos, int tier)
        {
            if (_occupiedCells.TryGetValue(pos, out int existing))
            {
                if (tier < existing)
                {
                    _occupiedCells[pos] = tier;
                }
            }
            else
            {
                _occupiedCells[pos] = tier;
            }
        }

        private void OnDestroy()
        {
            ClearVisuals();
            if (_weaponPass != null)
            {
                _weaponPass.Release();
                _weaponPass = null;
            }
        }
    }
}
