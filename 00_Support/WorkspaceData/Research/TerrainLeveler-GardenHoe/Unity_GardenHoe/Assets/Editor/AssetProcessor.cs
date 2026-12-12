using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class AssetProcessor
{
    const string FbxPath = "Assets/RawAsset/gardenhoe.fbx";
    const string DiffusePath = "Assets/RawAsset/GardenHoe_Diffuse.png";
    const string NormalPath = "Assets/RawAsset/GardenHoe_Normal.png";
    const string HandleMeshPath = "Assets/Meshes/GardenHoe_Handle.asset";
    const string BladeMeshPath = "Assets/Meshes/GardenHoe_Blade.asset";
    const string HandleMatPath = "Assets/Materials/GardenHoe_Handle.mat";
    const string BladeMatPath = "Assets/Materials/GardenHoe_Blade.mat";
    const string PrefabPath = "Assets/Prefabs/GardenHoePrefab.prefab";
    const float SplitX = -0.0088f;
    const float MeshScale = 38f;
    const float GripX = 0.019f;

    public static void BuildHoeBundle()
    {
        PrepareFolders();
        ConfigureTextures();
        SplitMeshes();
        CreateMaterials();
        CreatePrefab();
        BuildAndCopyBundle();
        Debug.Log("[GardenHoe] BuildHoeBundle finished.");
    }

    static void PrepareFolders()
    {
        Directory.CreateDirectory("Assets/Meshes");
        Directory.CreateDirectory("Assets/Materials");
        Directory.CreateDirectory("Assets/Prefabs");
        Directory.CreateDirectory("AssetBundles");
        AssetDatabase.Refresh();
    }

    static void ConfigureTextures()
    {
        var fbx = AssetImporter.GetAtPath(FbxPath) as ModelImporter;
        if (fbx != null)
        {
            fbx.isReadable = true;
            fbx.SaveAndReimport();
        }

        var diffuse = AssetImporter.GetAtPath(DiffusePath) as TextureImporter;
        if (diffuse != null)
        {
            diffuse.textureType = TextureImporterType.Default;
            diffuse.sRGBTexture = true;
            diffuse.isReadable = false;
            diffuse.maxTextureSize = 2048;
            diffuse.textureCompression = TextureImporterCompression.Compressed;
            diffuse.SaveAndReimport();
        }

        var normal = AssetImporter.GetAtPath(NormalPath) as TextureImporter;
        if (normal != null)
        {
            normal.textureType = TextureImporterType.NormalMap;
            normal.convertToNormalmap = false;
            normal.maxTextureSize = 2048;
            normal.textureCompression = TextureImporterCompression.Compressed;
            normal.SaveAndReimport();
        }
    }

    static void SplitMeshes()
    {
        GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
        MeshFilter mf = fbx.GetComponentInChildren<MeshFilter>(true);
        Mesh src = mf.sharedMesh;
        Vector3[] verts = src.vertices;
        Vector2[] uvs = src.uv;
        Vector3[] normals = src.normals;
        int[] tris = src.triangles;

        List<int> handleTris = new List<int>();
        List<int> bladeTris = new List<int>();
        for (int i = 0; i < tris.Length; i += 3)
        {
            float avgX = (verts[tris[i]].x + verts[tris[i + 1]].x + verts[tris[i + 2]].x) / 3f;
            if (avgX > SplitX)
            {
                handleTris.Add(tris[i]);
                handleTris.Add(tris[i + 1]);
                handleTris.Add(tris[i + 2]);
            }
            else
            {
                bladeTris.Add(tris[i]);
                bladeTris.Add(tris[i + 1]);
                bladeTris.Add(tris[i + 2]);
            }
        }

        WriteMesh(HandleMeshPath, verts, uvs, normals, handleTris.ToArray());
        WriteMesh(BladeMeshPath, verts, uvs, normals, bladeTris.ToArray());
        Debug.Log($"[GardenHoe] Split meshes. Handle tris={handleTris.Count / 3}, Blade tris={bladeTris.Count / 3} (each doubled for back faces)");
    }

    static void MakeDoubleSided(Vector3[] verts, Vector2[] uvs, Vector3[] normals, int[] tris,
        out Vector3[] vertsOut, out Vector2[] uvsOut, out Vector3[] normalsOut, out int[] trisOut)
    {
        int vc = verts.Length;
        vertsOut = new Vector3[vc * 2];
        uvsOut = new Vector2[uvs != null && uvs.Length == vc ? vc * 2 : 0];
        normalsOut = new Vector3[vc * 2];
        System.Array.Copy(verts, 0, vertsOut, 0, vc);
        System.Array.Copy(verts, 0, vertsOut, vc, vc);
        if (uvsOut.Length > 0)
        {
            System.Array.Copy(uvs, 0, uvsOut, 0, vc);
            System.Array.Copy(uvs, 0, uvsOut, vc, vc);
        }
        bool hasN = normals != null && normals.Length == vc;
        for (int i = 0; i < vc; i++)
        {
            Vector3 n = hasN ? normals[i] : Vector3.up;
            normalsOut[i] = n;
            normalsOut[i + vc] = -n;
        }
        trisOut = new int[tris.Length * 2];
        System.Array.Copy(tris, 0, trisOut, 0, tris.Length);
        for (int i = 0; i < tris.Length; i += 3)
        {
            trisOut[tris.Length + i] = tris[i] + vc;
            trisOut[tris.Length + i + 1] = tris[i + 2] + vc;
            trisOut[tris.Length + i + 2] = tris[i + 1] + vc;
        }
    }

    static void WriteMesh(string path, Vector3[] verts, Vector2[] uvs, Vector3[] normals, int[] tris)
    {
        MakeDoubleSided(verts, uvs, normals, tris, out verts, out uvs, out normals, out tris);

        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null)
        {
            mesh = new Mesh();
            AssetDatabase.CreateAsset(mesh, path);
            mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        }

        mesh.Clear();
        mesh.vertices = verts;
        if (uvs != null && uvs.Length == verts.Length)
            mesh.uv = uvs;
        mesh.normals = normals;
        mesh.triangles = tris;
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        AssetDatabase.SaveAssets();
    }

    static void CreateMaterials()
    {
        Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(DiffusePath);
        Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>(NormalPath);
        Shader shader = Shader.Find("Standard");

        Material handle = LoadOrCreateMaterial(HandleMatPath, shader);
        handle.SetTexture("_MainTex", albedo);
        handle.SetTexture("_BumpMap", normal);
        handle.EnableKeyword("_NORMALMAP");
        handle.SetColor("_Color", Color.white);
        handle.SetFloat("_Metallic", 0.05f);
        handle.SetFloat("_Glossiness", 0.32f);
        EditorUtility.SetDirty(handle);

        Material blade = LoadOrCreateMaterial(BladeMatPath, shader);
        blade.SetTexture("_MainTex", albedo);
        blade.SetTexture("_BumpMap", normal);
        blade.EnableKeyword("_NORMALMAP");
        blade.SetColor("_Color", Color.white);
        blade.SetFloat("_Metallic", 0.35f);
        blade.SetFloat("_Glossiness", 0.28f);
        EditorUtility.SetDirty(blade);
        AssetDatabase.SaveAssets();
    }

    static Material LoadOrCreateMaterial(string path, Shader shader)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
            mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        }
        else
        {
            mat.shader = shader;
        }
        return mat;
    }

    static void CreatePrefab()
    {
        GameObject root = new GameObject("GardenHoePrefab");
        GameObject pivot = new GameObject("Pivot");
        pivot.transform.SetParent(root.transform, false);
        pivot.transform.localRotation = Quaternion.identity;
        pivot.transform.localPosition = Vector3.zero;
        pivot.transform.localScale = Vector3.one;

        GameObject axis = new GameObject("Axis");
        axis.transform.SetParent(pivot.transform, false);
        axis.transform.localRotation = Quaternion.Euler(0f, 0f, -90f);

        GameObject mesh = new GameObject("MeshOffset");
        mesh.transform.SetParent(axis.transform, false);
        mesh.transform.localPosition = new Vector3(-GripX * MeshScale, 0f, 0f);
        mesh.transform.localRotation = Quaternion.identity;
        mesh.transform.localScale = Vector3.one * MeshScale;

        CreatePart(mesh.transform, "Handle", HandleMeshPath, HandleMatPath);
        CreatePart(mesh.transform, "Blade", BladeMeshPath, BladeMatPath);

        BoxCollider box = root.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0.24f, 0f);
        box.size = new Vector3(0.12f, 1.20f, 0.16f);

        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);

        AssetImporter importer = AssetImporter.GetAtPath(PrefabPath);
        importer.assetBundleName = "gardenhoe";
        importer.SaveAndReimport();
        Debug.Log("[GardenHoe] Prefab created at " + PrefabPath);
    }

    static void CreatePart(Transform parent, string name, string meshPath, string matPath)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        MeshFilter mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(matPath);
    }

    static void BuildAndCopyBundle()
    {
        Directory.CreateDirectory("AssetBundles");
        BuildPipeline.BuildAssetBundles("AssetBundles", BuildAssetBundleOptions.ChunkBasedCompression, BuildTarget.StandaloneWindows64);

        string built = Path.GetFullPath("AssetBundles/gardenhoe");
        if (!File.Exists(built))
        {
            Debug.LogError("[GardenHoe] Built bundle missing: " + built);
            return;
        }

        string[] dests =
        {
            @"C:\GitHub\7D2D-Mods\01_Draft\AGF-NoEAC-TerrainLeveler-v0.0.2\Resources\GardenHoe.unity3d",
            @"C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die\Mods\AGF-NoEAC-TerrainLeveler-v0.0.2\Resources\GardenHoe.unity3d"
        };

        foreach (string dest in dests)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(dest));
            File.Copy(built, dest, true);
            Debug.Log("[GardenHoe] Copied bundle to " + dest + " (" + new FileInfo(dest).Length + " bytes)");
        }
    }
}
