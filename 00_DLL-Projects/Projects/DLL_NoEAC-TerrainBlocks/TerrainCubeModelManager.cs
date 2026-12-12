using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TerrainBlocks
{
    public static class TerrainCubeModelManager
    {
        private static readonly Dictionary<string, Transform> s_Prefabs = new Dictionary<string, Transform>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Material> s_Materials = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Texture2D> s_Diffuse = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        private struct ModelConfig
        {
            public string BundleName;
            public string DiffuseTex;
            public string NormalTex;
            public string SpecularTex;
            public int VanillaTexId;

            public ModelConfig(string bundle, string diff, string norm, string spec, int vanillaId)
            {
                BundleName = bundle;
                DiffuseTex = diff;
                NormalTex = norm;
                SpecularTex = spec;
                VanillaTexId = vanillaId;
            }
        }

        private static readonly Dictionary<string, ModelConfig> s_Configs = new Dictionary<string, ModelConfig>(StringComparer.OrdinalIgnoreCase)
        {
            { "CubePineForest", new ModelConfig("Atlas_001.unity3d", "agf_forest_ground_diffuse", "agf_forest_ground_normal", "agf_forest_ground_specular", 195) },
            { "CubeBurntForest", new ModelConfig("Atlas_002.unity3d", "agf_burnt_forest_ground_diffuse", "agf_burnt_forest_ground_normal", "agf_burnt_forest_ground_specular", 288) },
            { "CubeDesertSand", new ModelConfig("Atlas_003.unity3d", "agf_desert_ground_diffuse", "agf_desert_ground_normal", "agf_desert_ground_specular", 185) },
            { "CubeSnow", new ModelConfig("Atlas_004.unity3d", "agf_snow_ground_diffuse", "agf_snow_ground_normal", "agf_snow_ground_specular", 6) }
        };

        public static bool IsTerrainCubeModel(string modelPath, out string modelName)
        {
            modelName = null;
            if (string.IsNullOrEmpty(modelPath))
            {
                return false;
            }

            modelName = GameIO.GetFilenameFromPathWithoutExtension(modelPath);
            return !string.IsNullOrEmpty(modelName) && s_Configs.ContainsKey(modelName);
        }

        public static bool TryGetMaterial(string modelName, out Material mat)
        {
            mat = GetOrCreateMaterial(modelName);
            return mat != null;
        }

        public static Material GetOrCreateMaterial(string modelName)
        {
            if (s_Materials.TryGetValue(modelName, out Material existing) && existing != null && existing.shader != null
                && existing.shader.name.IndexOf("Error", StringComparison.OrdinalIgnoreCase) < 0)
            {
                return existing;
            }

            if (!s_Configs.TryGetValue(modelName, out ModelConfig cfg))
            {
                return null;
            }

            Material mat = BuildMaterial(modelName, cfg);
            if (mat != null)
            {
                s_Materials[modelName] = mat;
            }
            return mat;
        }

        public static void PreparePlacedInstance(Transform t, string modelName, Vector3i blockPos, BlockValue blockValue, Quaternion rot)
        {
            if (t == null)
            {
                return;
            }

            t.gameObject.layer = 16;
            try { t.gameObject.tag = "B_Mesh"; } catch { }

            RootTransformRefParent refParent = t.GetComponent<RootTransformRefParent>();
            if (refParent == null)
            {
                refParent = t.gameObject.AddComponent<RootTransformRefParent>();
            }
            refParent.RootTransform = t;

            Collider[] cols = t.GetComponentsInChildren<Collider>(true);
            foreach (Collider c in cols)
            {
                if (c == null)
                {
                    continue;
                }
                try { c.gameObject.tag = "B_Mesh"; } catch { }
                c.gameObject.layer = 16;
                c.isTrigger = false;
                c.enabled = true;
            }

            Material mat = GetOrCreateMaterial(modelName);
            if (mat != null)
            {
                Renderer[] renderers = t.GetComponentsInChildren<Renderer>(true);
                foreach (Renderer r in renderers)
                {
                    if (r != null)
                    {
                        r.sharedMaterial = mat;
                        r.SetPropertyBlock(null);
                    }
                }
            }

            ApplyWorldUvs(t, blockPos, blockValue, rot);
        }

        public static Transform GetOrCreatePrefab(string modelName)
        {
            if (s_Prefabs.TryGetValue(modelName, out Transform existing) && existing != null)
            {
                return existing;
            }

            if (!s_Configs.TryGetValue(modelName, out ModelConfig cfg))
            {
                return null;
            }

            Transform created = CreateCubePrefab(modelName, cfg);
            if (created != null)
            {
                s_Prefabs[modelName] = created;
            }
            return created;
        }

        private static Material BuildMaterial(string name, ModelConfig cfg)
        {
            Shader shader = Shader.Find("Standard") ??
                            Shader.Find("Diffuse") ??
                            Shader.Find("Unlit/Texture") ??
                            Shader.Find("Sprites/Default");
            if (shader == null)
            {
                Log.Error($"[TerrainBlocks] No built-in shader found for {name}");
                return null;
            }

            Material mat = new Material(shader);
            mat.name = name + "_Mat";
            mat.hideFlags = HideFlags.DontUnloadUnusedAsset;
            Log.Out($"[TerrainBlocks] Prefab {name} using shader: {shader.name}");

            if (mat.HasProperty("_Color"))
            {
                mat.SetColor("_Color", Color.white);
            }
            if (mat.HasProperty("TintColor"))
            {
                mat.SetColor("TintColor", Color.white);
            }
            if (mat.HasProperty("_Metallic"))
            {
                mat.SetFloat("_Metallic", 0f);
            }
            if (mat.HasProperty("_Glossiness"))
            {
                mat.SetFloat("_Glossiness", 0f);
            }
            if (mat.HasProperty("_Smoothness"))
            {
                mat.SetFloat("_Smoothness", 0f);
            }

            Texture2D diff = LoadPersistentDiffuse(name, cfg);
            if (diff != null)
            {
                mat.mainTexture = diff;
                if (mat.HasProperty("_MainTex"))
                {
                    mat.SetTexture("_MainTex", diff);
                }
            }

            return mat;
        }

        private static Texture2D LoadPersistentDiffuse(string name, ModelConfig cfg)
        {
            if (s_Diffuse.TryGetValue(name, out Texture2D cached) && cached != null)
            {
                return cached;
            }

            Texture2D source = null;
            string modPath = ModAPI.ModInstance?.Path;
            if (!string.IsNullOrEmpty(modPath))
            {
                string diffUri = "#" + modPath + "/Resources/" + cfg.BundleName + "?" + cfg.DiffuseTex;
                source = DataLoader.LoadAsset<Texture2D>(diffUri);
                if (source != null)
                {
                    Log.Out($"[TerrainBlocks] Loaded diffuse texture for {name} from {cfg.BundleName}");
                }
                else
                {
                    Log.Warning($"[TerrainBlocks] Failed to load diffuse texture from {diffUri}");
                }
            }

            if (source == null && MeshDescription.meshes != null && MeshDescription.meshes.Length > 5)
            {
                TextureAtlasTerrain ta = MeshDescription.meshes[5]?.textureAtlas as TextureAtlasTerrain;
                if (ta != null && ta.diffuse != null && cfg.VanillaTexId < ta.diffuse.Length)
                {
                    source = ta.diffuse[cfg.VanillaTexId];
                    if (source != null)
                    {
                        Log.Out($"[TerrainBlocks] Loaded fallback diffuse texture from TextureAtlasTerrain (ID {cfg.VanillaTexId}) for {name}");
                    }
                }
            }

            if (source == null)
            {
                return null;
            }

            Texture2D persistent = UnityEngine.Object.Instantiate(source);
            persistent.name = name + "_Diffuse";
            persistent.wrapMode = TextureWrapMode.Repeat;
            persistent.filterMode = FilterMode.Bilinear;
            persistent.anisoLevel = 4;
            persistent.hideFlags = HideFlags.DontUnloadUnusedAsset;
            s_Diffuse[name] = persistent;
            return persistent;
        }

        private static Transform CreateCubePrefab(string name, ModelConfig cfg)
        {
            try
            {
                GameObject go = new GameObject(name);
                UnityEngine.Object.DontDestroyOnLoad(go);
                go.SetActive(false);
                go.layer = 16; // terraincollision — same layer vanilla model-entity blocks use after spawn

                // B_Mesh lets Voxel.terrainMeshHit resolve the block from the hit point (no FindMaster lookup)
                try { go.tag = "B_Mesh"; } catch { }

                BoxCollider col = go.AddComponent<BoxCollider>();
                try { col.gameObject.tag = "B_Mesh"; } catch { }
                col.center = Vector3.zero;
                col.size = Vector3.one;
                col.isTrigger = false;
                col.enabled = true;

                // Add MeshFilter with a 24-vertex unit cube centered at (0, 0, 0)
                MeshFilter mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = CreateCubeMesh();

                // Add MeshRenderer
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = ShadowCastingMode.On;
                mr.receiveShadows = true;

                go.AddComponent<UpdateLightOnAllMaterials>();

                Material mat = GetOrCreateMaterial(name);
                mr.sharedMaterial = mat;
                Log.Out($"[TerrainBlocks] Created custom terrain cube prefab: {name}");
                return go.transform;
            }
            catch (Exception ex)
            {
                Log.Error($"[TerrainBlocks] Error creating prefab {name}: {ex}");
                return null;
            }
        }

        private static readonly Vector3[] s_CubeVertices = new Vector3[24]
        {
            // Top (+Y)
            new Vector3(-0.5f,  0.5f, -0.5f),
            new Vector3( 0.5f,  0.5f, -0.5f),
            new Vector3( 0.5f,  0.5f,  0.5f),
            new Vector3(-0.5f,  0.5f,  0.5f),

            // Bottom (-Y)
            new Vector3(-0.5f, -0.5f,  0.5f),
            new Vector3( 0.5f, -0.5f,  0.5f),
            new Vector3( 0.5f, -0.5f, -0.5f),
            new Vector3(-0.5f, -0.5f, -0.5f),

            // North (+Z)
            new Vector3( 0.5f, -0.5f,  0.5f),
            new Vector3(-0.5f, -0.5f,  0.5f),
            new Vector3(-0.5f,  0.5f,  0.5f),
            new Vector3( 0.5f,  0.5f,  0.5f),

            // South (-Z)
            new Vector3(-0.5f, -0.5f, -0.5f),
            new Vector3( 0.5f, -0.5f, -0.5f),
            new Vector3( 0.5f,  0.5f, -0.5f),
            new Vector3(-0.5f,  0.5f, -0.5f),

            // East (+X)
            new Vector3( 0.5f, -0.5f, -0.5f),
            new Vector3( 0.5f, -0.5f,  0.5f),
            new Vector3( 0.5f,  0.5f,  0.5f),
            new Vector3( 0.5f,  0.5f, -0.5f),

            // West (-X)
            new Vector3(-0.5f, -0.5f,  0.5f),
            new Vector3(-0.5f, -0.5f, -0.5f),
            new Vector3(-0.5f,  0.5f, -0.5f),
            new Vector3(-0.5f,  0.5f,  0.5f)
        };

        private static readonly Vector3[] s_CubeNormals = new Vector3[24]
        {
            // Top
            Vector3.up, Vector3.up, Vector3.up, Vector3.up,
            // Bottom
            Vector3.down, Vector3.down, Vector3.down, Vector3.down,
            // North
            Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward,
            // South
            Vector3.back, Vector3.back, Vector3.back, Vector3.back,
            // East
            Vector3.right, Vector3.right, Vector3.right, Vector3.right,
            // West
            Vector3.left, Vector3.left, Vector3.left, Vector3.left
        };

        private static readonly int[] s_CubeTriangles = new int[36]
        {
            // Top
            0, 2, 1, 0, 3, 2,
            // Bottom
            4, 6, 5, 4, 7, 6,
            // North
            8, 10, 9, 8, 11, 10,
            // South
            12, 14, 13, 12, 15, 14,
            // East
            16, 18, 17, 16, 19, 18,
            // West
            20, 22, 21, 20, 23, 22
        };

        public const float TilingDivisor = 8f;

        private static readonly Dictionary<int, Mesh> s_MeshCache = new Dictionary<int, Mesh>();
        private static Mesh s_CubeMesh;

        public static void ApplyWorldUvs(Transform t, Vector3i blockPos, BlockValue blockValue, Quaternion rot)
        {
            if (t == null)
            {
                return;
            }

            MeshFilter mf = t.GetComponent<MeshFilter>();
            if (mf == null)
            {
                mf = t.GetComponentInChildren<MeshFilter>();
            }

            if (mf != null)
            {
                mf.sharedMesh = GetOrCreateWorldMesh(blockPos, blockValue, rot);
            }
        }

        public static Mesh GetOrCreateWorldMesh(Vector3i blockPos, BlockValue blockValue, Quaternion rot)
        {
            int xMod = ((blockPos.x % 8) + 8) % 8;
            int yMod = ((blockPos.y % 8) + 8) % 8;
            int zMod = ((blockPos.z % 8) + 8) % 8;
            int rotVal = blockValue.rotation;
            int key = (rotVal << 9) | (xMod << 6) | (yMod << 3) | zMod;

            if (s_MeshCache.TryGetValue(key, out Mesh mesh) && mesh != null)
            {
                return mesh;
            }

            mesh = CreateWorldAlignedMesh(xMod, yMod, zMod, rot);
            s_MeshCache[key] = mesh;
            return mesh;
        }

        private static Mesh CreateWorldAlignedMesh(int xMod, int yMod, int zMod, Quaternion rot)
        {
            Mesh mesh = new Mesh();
            mesh.name = $"TerrainCubeMesh_{xMod}_{yMod}_{zMod}";

            Vector3[] vertices = s_CubeVertices;
            Vector3[] normals = s_CubeNormals;
            Vector2[] uvs = new Vector2[24];
            Vector3 center = new Vector3(xMod + 0.5f, yMod + 0.5f, zMod + 0.5f);

            for (int i = 0; i < 24; i++)
            {
                Vector3 worldVert = center + (rot * vertices[i]);
                Vector3 worldNorm = rot * normals[i];
                Vector2 uv;
                if (Mathf.Abs(worldNorm.y) > 0.5f)
                {
                    uv = new Vector2(worldVert.x / TilingDivisor, worldVert.z / TilingDivisor);
                }
                else if (Mathf.Abs(worldNorm.z) > 0.5f)
                {
                    float u = worldNorm.z > 0f ? (worldVert.x / TilingDivisor) : (-worldVert.x / TilingDivisor);
                    uv = new Vector2(u, worldVert.y / TilingDivisor);
                }
                else
                {
                    float u = worldNorm.x > 0f ? (worldVert.z / TilingDivisor) : (-worldVert.z / TilingDivisor);
                    uv = new Vector2(u, worldVert.y / TilingDivisor);
                }
                uvs[i] = uv;
            }

            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = s_CubeTriangles;
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh CreateCubeMesh()
        {
            if (s_CubeMesh == null)
            {
                s_CubeMesh = GetOrCreateWorldMesh(Vector3i.zero, BlockValue.Air, Quaternion.identity);
            }
            return s_CubeMesh;
        }
    }
}
