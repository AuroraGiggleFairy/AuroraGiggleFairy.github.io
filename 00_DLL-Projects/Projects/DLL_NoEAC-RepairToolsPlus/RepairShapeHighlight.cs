using System;
using System.Collections.Generic;
using System.Reflection;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

// Highlights damaged block shapes and models for repair.
namespace RepairToolsPlus
{
    public struct ShapeMark
    {
        public Vector3i Pos;
        public BlockValue Bv;
        public int Tier;
        public bool Model;
        public MeshFilter[] Filters;
    }

    public static class RepairShapeHighlight
    {
        const float Crease = 0.45f;
        static Material[] _modelTint;
        static Material[] _modelShade;
        static Material[] _modelGhost;
        static bool _loggedTintShader;
        static readonly Vector3 CenterOffset = new Vector3(-0.5f, -0.5f, -0.5f);

        static readonly Dictionary<long, CachedForm> ShapeCache = new Dictionary<long, CachedForm>();
        static readonly Dictionary<int, Vector3[]> ModelEdgeCache = new Dictionary<int, Vector3[]>();
        static readonly Dictionary<int, CachedMesh> ModelFillCache = new Dictionary<int, CachedMesh>();
        static readonly Dictionary<int, CachedMesh> ModelHullCache = new Dictionary<int, CachedMesh>();
        static readonly Dictionary<int, PendingRead> ModelReadQueue = new Dictionary<int, PendingRead>();
        static readonly HashSet<int> ModelReadFailed = new HashSet<int>();
        static readonly List<int> ModelReadDone = new List<int>();
        static bool _loggedReadFailure;

        static FieldInfo _visualMeshes;
        static FieldInfo _vertices;
        static FieldInfo _indices;
        static bool _fieldsReady;
        static bool _loggedReflection;

        class CachedForm
        {
            public Vector3[] Fill;
            public Vector3[] Edges;
        }

        class CachedMesh
        {
            public Vector3[] Verts;
            public int[] Tris;
            public Vector3 Center;
        }

        class PendingRead
        {
            public GraphicsBuffer VertexBuffer;
            public GraphicsBuffer IndexBuffer;
            public AsyncGPUReadbackRequest VertReq;
            public AsyncGPUReadbackRequest IndexReq;
            public int Stride;
            public int PositionOffset;
            public int VertexCount;
            public bool Index32;
            public int[] Ranges;
        }

        struct EdgeAcc
        {
            public int Count;
            public Vector3 First;
            public Vector3 Second;
            public int A;
            public int B;
        }

        public static bool IsModel(Block block)
        {
            return block != null && block.shape is BlockShapeModelEntity;
        }

        public static bool IsCustomShape(Block block)
        {
            return block != null && block.shape is BlockShapeNew && !block.shape.IsSolidCube;
        }

        public static MeshFilter[] FindFilters(World world, Vector3i pos, BlockValue bv)
        {
            Chunk chunk = world?.GetChunkFromWorldPos(pos) as Chunk;
            BlockEntityData entity = chunk?.GetBlockEntity(pos);
            if (entity == null || entity.transform == null) return null;

            string damageFocus = ActiveDamageObject(bv);
            Transform root = entity.transform;
            Transform part = damageFocus != null && damageFocus != "-" ? root.Find(damageFocus) : null;
            MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(false);
            int count = 0;
            for (int i = 0; i < filters.Length; i++)
            {
                MeshFilter filter = filters[i];
                MeshRenderer renderer = filter != null ? filter.GetComponent<MeshRenderer>() : null;
                if (renderer == null || !renderer.enabled || filter.sharedMesh == null || !filter.gameObject.activeInHierarchy) continue;
                if (!KeepDamagePart(filter.transform, root, damageFocus, part)) continue;
                filters[count++] = filter;
            }
            if (count == 0) return null;
            if (count == filters.Length) return filters;
            MeshFilter[] trimmed = new MeshFilter[count];
            Array.Copy(filters, trimmed, count);
            return trimmed;
        }

        static string ActiveDamageObject(BlockValue bv)
        {
            Block block = bv.Block;
            if (block?.Properties?.Values == null) return null;
            if (!block.Properties.Values.TryGetValue("MeshDamage", out string raw) || string.IsNullOrEmpty(raw)) return null;

            string[] parts = raw.Split(',');
            int count = parts.Length / 2;
            if (count < 1) return null;

            float remaining = block.MaxDamage - bv.damage;
            int index = count - 1;
            for (int i = 0; i < count - 1; i++)
            {
                if (!float.TryParse(parts[(i + 1) * 2 + 1], out float nextHealth)) continue;
                if (remaining > nextHealth)
                {
                    index = i;
                    break;
                }
            }

            if (block.Properties.Values.TryGetValue("Stage2Health", out string stageRaw)
                && float.TryParse(stageRaw, out float stage2)
                && remaining <= stage2)
            {
                for (int i = 0; i < count; i++)
                {
                    if (parts[i * 2].Trim() == "-") return "-";
                }
            }

            return parts[index * 2].Trim();
        }

        static bool KeepDamagePart(Transform filter, Transform root, string damageFocus, Transform part)
        {
            if (string.IsNullOrEmpty(damageFocus)) return true;
            if (damageFocus == "-")
            {
                Transform walk = filter;
                while (walk != null && walk != root)
                {
                    if (walk.name == "Door") return false;
                    walk = walk.parent;
                }
                return true;
            }
            if (part == null)
            {
                if (damageFocus.StartsWith("Door"))
                {
                    Transform walk = filter;
                    while (walk != null)
                    {
                        if (walk.name == "Door") return true;
                        walk = walk.parent;
                    }
                    return false;
                }
                return false;
            }
            Transform cursor = filter;
            while (cursor != null)
            {
                if (cursor == part) return true;
                cursor = cursor.parent;
            }
            return false;
        }

        public static void Draw(List<ShapeMark> marks, Vector3 origin, TierWireframeRenderer[] edges, TierWireframeRenderer[] fills, TierWireframeRenderer focus, Vector3i focusPos, Camera camera)
        {
            if (marks == null) return;
            for (int i = 0; i < marks.Count; i++)
            {
                ShapeMark mark = marks[i];
                if (mark.Tier < 0 || mark.Tier >= edges.Length) continue;
                if (mark.Model) continue;
                DrawShape(mark, origin, edges[mark.Tier], fills[mark.Tier], focus, focusPos);
            }
        }

        public static void DrawModels(List<ShapeMark> marks, TierWireframeRenderer[] fills, Camera camera)
        {
            if (marks == null || fills == null || camera == null) return;
            if (_frustumPlanes == null) _frustumPlanes = new Plane[6];
            GeometryUtility.CalculateFrustumPlanes(camera, _frustumPlanes);
            for (int i = 0; i < marks.Count; i++)
            {
                ShapeMark mark = marks[i];
                if (!mark.Model || mark.Tier < 0 || mark.Tier >= fills.Length) continue;
                DrawModel(mark, fills[mark.Tier].Tint, camera, _frustumPlanes);
            }
        }

        static Plane[] _frustumPlanes;

        static bool InView(Mesh mesh, Matrix4x4 matrix, Plane[] planes)
        {
            Bounds local = mesh.bounds;
            if (local.size.sqrMagnitude < 0.0001f) return true;
            Vector3 ext = local.extents + new Vector3(0.75f, 0.75f, 0.75f);
            Vector3 center = matrix.MultiplyPoint3x4(local.center);
            Vector3 axisX = matrix.MultiplyVector(new Vector3(ext.x, 0f, 0f));
            Vector3 axisY = matrix.MultiplyVector(new Vector3(0f, ext.y, 0f));
            Vector3 axisZ = matrix.MultiplyVector(new Vector3(0f, 0f, ext.z));
            Vector3 worldExt = new Vector3(
                Mathf.Abs(axisX.x) + Mathf.Abs(axisY.x) + Mathf.Abs(axisZ.x),
                Mathf.Abs(axisX.y) + Mathf.Abs(axisY.y) + Mathf.Abs(axisZ.y),
                Mathf.Abs(axisX.z) + Mathf.Abs(axisY.z) + Mathf.Abs(axisZ.z));
            return GeometryUtility.TestPlanesAABB(planes, new Bounds(center, worldExt * 2f));
        }

        static void DrawModel(ShapeMark mark, Color tint, Camera camera, Plane[] planes)
        {
            MeshFilter[] filters = mark.Filters;
            if (filters == null || filters.Length == 0 || camera == null) return;

            Material shade = null;
            Material ghost = null;

            for (int i = 0; i < filters.Length; i++)
            {
                MeshFilter filter = filters[i];
                if (filter == null || filter.sharedMesh == null) continue;
                Mesh mesh = filter.sharedMesh;
                Matrix4x4 matrix = filter.transform.localToWorldMatrix;
                if (!InView(mesh, matrix, planes)) continue;
                if (shade == null)
                {
                    shade = ModelShade(mark.Tier, tint);
                    ghost = ModelGhost(mark.Tier, tint);
                    if (shade == null) return;
                }
                int subs = mesh.subMeshCount;
                for (int sub = 0; sub < subs; sub++)
                {
                    if (ghost != null)
                    {
                        Graphics.DrawMesh(mesh, matrix, ghost, 2, camera, sub, null, false, false, false);
                    }
                    Graphics.DrawMesh(mesh, matrix, shade, 2, camera, sub, null, false, false, false);
                }
            }
        }

        static Material ModelShade(int tier, Color tint)
        {
            if (_modelShade == null) _modelShade = new Material[8];
            if (tier < 0 || tier >= _modelShade.Length) return null;
            if (_modelShade[tier] != null) return _modelShade[tier];

            Shader shader = Shader.Find("Unlit/Color") ?? Shader.Find("Hidden/Internal-Colored");
            if (shader == null) return null;
            Material material = new Material(shader);
            Color solid = new Color(tint.r * 0.75f, tint.g * 0.75f, tint.b * 0.75f, 1f);
            material.SetColor("_Color", solid);
            material.color = solid;
            material.SetInt("_ZWrite", 1);
            material.SetInt("_ZTest", 4);
            material.SetInt("_Cull", 2);
            material.renderQueue = 3100;
            _modelShade[tier] = material;
            return material;
        }

        static Material ModelGhost(int tier, Color tint)
        {
            if (_modelGhost == null) _modelGhost = new Material[8];
            if (tier < 0 || tier >= _modelGhost.Length) return null;
            if (_modelGhost[tier] != null) return _modelGhost[tier];

            Shader shader = Shader.Find("Hidden/Internal-Colored");
            if (shader == null) return null;
            Material material = new Material(shader);
            Color dim = new Color(tint.r * 0.55f, tint.g * 0.55f, tint.b * 0.55f, 0.28f);
            material.SetColor("_Color", dim);
            material.color = dim;
            material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetInt("_ZWrite", 0);
            material.SetInt("_ZTest", 5);
            material.SetInt("_Cull", 2);
            material.SetFloat("_ZBias", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = 2200;
            _modelGhost[tier] = material;
            return material;
        }

        static CachedMesh MakeSilhouette(CachedMesh source)
        {
            Vector3[] verts = source.Verts;
            int[] tris = source.Tris;
            if (verts == null || tris == null || verts.Length == 0 || tris.Length < 3) return null;

            Vector3 min = verts[0];
            Vector3 max = verts[0];
            for (int i = 1; i < verts.Length; i++)
            {
                min = Vector3.Min(min, verts[i]);
                max = Vector3.Max(max, verts[i]);
            }
            Vector3 size = max - min;
            float span = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
            if (span < 0.04f) return null;

            float cell = Mathf.Max(span / 11f, size.x / 16f, size.y / 16f, size.z / 16f);
            cell = Mathf.Clamp(cell, 0.1f, 0.24f);
            int nx = Mathf.Clamp(Mathf.CeilToInt(size.x / cell) + 1, 1, 16);
            int ny = Mathf.Clamp(Mathf.CeilToInt(size.y / cell) + 1, 1, 16);
            int nz = Mathf.Clamp(Mathf.CeilToInt(size.z / cell) + 1, 1, 16);
            var occ = new bool[nx * ny * nz];
            int limit = tris.Length - (tris.Length % 3);
            int stride = limit > 9000 ? limit / 9000 : 3;
            if (stride % 3 != 0) stride += 3 - (stride % 3);
            for (int t = 0; t + 2 < limit; t += stride)
            {
                int i0 = tris[t];
                int i1 = tris[t + 1];
                int i2 = tris[t + 2];
                if (i0 < 0 || i1 < 0 || i2 < 0 || i0 >= verts.Length || i1 >= verts.Length || i2 >= verts.Length) continue;
                MarkTriangle(occ, nx, ny, nz, min, cell, verts[i0], verts[i1], verts[i2]);
            }

            var solid = (bool[])occ.Clone();
            for (int z = 0; z < nz; z++)
            {
                for (int y = 0; y < ny; y++)
                {
                    for (int x = 0; x < nx; x++)
                    {
                        if (!occ[ShellIndex(x, y, z, nx, ny)]) continue;
                        Mark(solid, nx, ny, nz, x - 1, y, z);
                        Mark(solid, nx, ny, nz, x + 1, y, z);
                        Mark(solid, nx, ny, nz, x, y - 1, z);
                        Mark(solid, nx, ny, nz, x, y + 1, z);
                        Mark(solid, nx, ny, nz, x, y, z - 1);
                        Mark(solid, nx, ny, nz, x, y, z + 1);
                    }
                }
            }

            var faceVerts = new List<Vector3>(256);
            var faceTris = new List<int>(384);
            for (int z = 0; z < nz; z++)
            {
                for (int y = 0; y < ny; y++)
                {
                    for (int x = 0; x < nx; x++)
                    {
                        if (!solid[ShellIndex(x, y, z, nx, ny)]) continue;
                        Vector3 p = min + new Vector3(x * cell, y * cell, z * cell);
                        if (!Filled(solid, nx, ny, nz, x, y, z + 1)) AddCellFace(faceVerts, faceTris, p, cell, 2);
                        if (!Filled(solid, nx, ny, nz, x, y, z - 1)) AddCellFace(faceVerts, faceTris, p, cell, 3);
                        if (!Filled(solid, nx, ny, nz, x, y + 1, z)) AddCellFace(faceVerts, faceTris, p, cell, 4);
                        if (!Filled(solid, nx, ny, nz, x, y - 1, z)) AddCellFace(faceVerts, faceTris, p, cell, 5);
                        if (!Filled(solid, nx, ny, nz, x + 1, y, z)) AddCellFace(faceVerts, faceTris, p, cell, 0);
                        if (!Filled(solid, nx, ny, nz, x - 1, y, z)) AddCellFace(faceVerts, faceTris, p, cell, 1);
                    }
                }
            }
            if (faceTris.Count < 3) return null;
            return new CachedMesh { Verts = faceVerts.ToArray(), Tris = faceTris.ToArray(), Center = (min + max) * 0.5f };
        }

        static int ShellIndex(int x, int y, int z, int nx, int ny)
        {
            return (z * ny + y) * nx + x;
        }

        static void Mark(bool[] occ, int nx, int ny, int nz, int x, int y, int z)
        {
            if (x < 0 || y < 0 || z < 0 || x >= nx || y >= ny || z >= nz) return;
            occ[ShellIndex(x, y, z, nx, ny)] = true;
        }

        static bool Filled(bool[] occ, int nx, int ny, int nz, int x, int y, int z)
        {
            if (x < 0 || y < 0 || z < 0 || x >= nx || y >= ny || z >= nz) return false;
            return occ[ShellIndex(x, y, z, nx, ny)];
        }

        static void MarkTriangle(bool[] occ, int nx, int ny, int nz, Vector3 origin, float cell, Vector3 a, Vector3 b, Vector3 c)
        {
            float longest = Mathf.Max((b - a).magnitude, Mathf.Max((c - b).magnitude, (a - c).magnitude));
            int steps = Mathf.Clamp(Mathf.CeilToInt(longest / (cell * 0.45f)), 1, 20);
            for (int i = 0; i <= steps; i++)
            {
                float u = i / (float)steps;
                int row = steps - i;
                for (int j = 0; j <= row; j++)
                {
                    float v = j / (float)steps;
                    Vector3 p = a + (b - a) * u + (c - a) * v;
                    int x = Mathf.Clamp(Mathf.FloorToInt((p.x - origin.x) / cell), 0, nx - 1);
                    int y = Mathf.Clamp(Mathf.FloorToInt((p.y - origin.y) / cell), 0, ny - 1);
                    int z = Mathf.Clamp(Mathf.FloorToInt((p.z - origin.z) / cell), 0, nz - 1);
                    occ[ShellIndex(x, y, z, nx, ny)] = true;
                }
            }
        }

        static void AddCellFace(List<Vector3> verts, List<int> tris, Vector3 p, float cell, int face)
        {
            Vector3 a, b, c, d;
            switch (face)
            {
                case 0:
                    a = p + new Vector3(cell, 0f, 0f);
                    b = p + new Vector3(cell, cell, 0f);
                    c = p + new Vector3(cell, cell, cell);
                    d = p + new Vector3(cell, 0f, cell);
                    break;
                case 1:
                    a = p;
                    b = p + new Vector3(0f, 0f, cell);
                    c = p + new Vector3(0f, cell, cell);
                    d = p + new Vector3(0f, cell, 0f);
                    break;
                case 4:
                    a = p + new Vector3(0f, cell, 0f);
                    b = p + new Vector3(0f, cell, cell);
                    c = p + new Vector3(cell, cell, cell);
                    d = p + new Vector3(cell, cell, 0f);
                    break;
                case 5:
                    a = p;
                    b = p + new Vector3(cell, 0f, 0f);
                    c = p + new Vector3(cell, 0f, cell);
                    d = p + new Vector3(0f, 0f, cell);
                    break;
                case 2:
                    a = p + new Vector3(0f, 0f, cell);
                    b = p + new Vector3(cell, 0f, cell);
                    c = p + new Vector3(cell, cell, cell);
                    d = p + new Vector3(0f, cell, cell);
                    break;
                default:
                    a = p + new Vector3(cell, 0f, 0f);
                    b = p;
                    c = p + new Vector3(0f, cell, 0f);
                    d = p + new Vector3(cell, cell, 0f);
                    break;
            }
            int v = verts.Count;
            verts.Add(a);
            verts.Add(b);
            verts.Add(c);
            verts.Add(d);
            tris.Add(v);
            tris.Add(v + 1);
            tris.Add(v + 2);
            tris.Add(v);
            tris.Add(v + 2);
            tris.Add(v + 3);
        }

        static void PaintShell(CachedMesh shell, Matrix4x4 matrix, TierWireframeRenderer fill)
        {
            Vector3[] verts = shell.Verts;
            int[] tris = shell.Tris;
            const float shellPush = 0.02f;
            for (int i = 0; i + 2 < tris.Length; i += 3)
            {
                int i0 = tris[i];
                int i1 = tris[i + 1];
                int i2 = tris[i + 2];
                if (i0 < 0 || i1 < 0 || i2 < 0 || i0 >= verts.Length || i1 >= verts.Length || i2 >= verts.Length) continue;
                Vector3 a = matrix.MultiplyPoint3x4(verts[i0]);
                Vector3 b = matrix.MultiplyPoint3x4(verts[i1]);
                Vector3 c = matrix.MultiplyPoint3x4(verts[i2]);
                Vector3 n = Vector3.Cross(b - a, c - a);
                float mag = n.magnitude;
                if (mag < 0.000001f) continue;
                Vector3 push = n / mag * shellPush;
                fill.AddModelTriangle(a + push, b + push, c + push);
            }
        }

        static bool HasMeshPoints(Mesh mesh)
        {
            int id = mesh.GetInstanceID();
            if (ModelFillCache.ContainsKey(id) || ModelReadFailed.Contains(id)) return true;
            if (ModelReadQueue.ContainsKey(id)) return false;
            if (mesh.isReadable)
            {
                Vector3[] verts = mesh.vertices;
                int[] tris = mesh.triangles;
                if (verts == null || verts.Length == 0 || tris == null || tris.Length < 3)
                {
                    ModelReadFailed.Add(id);
                    return true;
                }
                ModelFillCache[id] = new CachedMesh { Verts = verts, Tris = tris, Center = mesh.bounds.center };
                return true;
            }
            BeginModelRead(mesh, id);
            return false;
        }

        static void AddSample(Vector3[] verts, Matrix4x4 matrix, List<Vector3> points)
        {
            if (verts == null || verts.Length == 0) return;
            int step = Mathf.Max(1, verts.Length / 180);
            for (int i = 0; i < verts.Length; i += step)
            {
                points.Add(matrix.MultiplyPoint3x4(verts[i]));
            }
        }

        static void AddBoundsCorners(Bounds bounds, List<Vector3> points)
        {
            Vector3 c = bounds.center;
            Vector3 e = bounds.extents;
            for (int x = -1; x <= 1; x += 2)
            {
                for (int y = -1; y <= 1; y += 2)
                {
                    for (int z = -1; z <= 1; z += 2)
                    {
                        points.Add(c + new Vector3(x * e.x, y * e.y, z * e.z));
                    }
                }
            }
        }

        static void PaintHull(CachedMesh hull, TierWireframeRenderer fill)
        {
            Vector3[] verts = hull.Verts;
            int[] tris = hull.Tris;
            const float shell = 0.03f;
            for (int i = 0; i + 2 < tris.Length; i += 3)
            {
                Vector3 a = verts[tris[i]];
                Vector3 b = verts[tris[i + 1]];
                Vector3 c = verts[tris[i + 2]];
                Vector3 n = Vector3.Cross(b - a, c - a);
                float mag = n.magnitude;
                if (mag < 0.000001f) continue;
                Vector3 push = n / mag * shell;
                fill.AddModelTriangle(a + push, b + push, c + push);
            }
        }

        class HullFace
        {
            public int A;
            public int B;
            public int C;
            public Vector3 N;
            public float O;
            public bool Gone;
            public bool Sees(Vector3 p) => Vector3.Dot(N, p) - O > 0.0008f;
        }

        static bool MakeHull(List<Vector3> points, out CachedMesh hull)
        {
            hull = null;
            if (points == null || points.Count < 4) return false;
            var welded = new List<Vector3>(points.Count);
            var map = new Dictionary<GridKey, int>(points.Count);
            for (int i = 0; i < points.Count; i++)
            {
                Weld(map, welded, points[i], 0.08f);
            }
            if (welded.Count < 4) return false;
            if (welded.Count > 500)
            {
                int step = welded.Count / 500;
                var slim = new List<Vector3>(500);
                for (int i = 0; i < welded.Count; i += step) slim.Add(welded[i]);
                welded = slim;
            }

            int i0 = 0;
            int i1 = Farthest(welded, i0);
            int i2 = FarthestLine(welded, i0, i1);
            if (!FarthestPlane(welded, i0, i1, i2, out int i3, out Vector3 inside)) return BoxHull(welded, out hull);

            var faces = new List<HullFace>(64);
            AddHullFace(faces, welded, i0, i1, i2, inside);
            AddHullFace(faces, welded, i0, i2, i3, inside);
            AddHullFace(faces, welded, i0, i3, i1, inside);
            AddHullFace(faces, welded, i1, i3, i2, inside);

            var edges = new HashSet<long>();
            for (int p = 0; p < welded.Count; p++)
            {
                if (p == i0 || p == i1 || p == i2 || p == i3) continue;
                Vector3 point = welded[p];
                bool outside = false;
                for (int f = 0; f < faces.Count; f++)
                {
                    HullFace face = faces[f];
                    if (face.Gone) continue;
                    if (!face.Sees(point)) continue;
                    face.Gone = true;
                    outside = true;
                }
                if (!outside) continue;

                edges.Clear();
                for (int f = 0; f < faces.Count; f++)
                {
                    HullFace face = faces[f];
                    if (!face.Gone) continue;
                    NoteEdge(edges, face.A, face.B);
                    NoteEdge(edges, face.B, face.C);
                    NoteEdge(edges, face.C, face.A);
                }
                for (int f = faces.Count - 1; f >= 0; f--)
                {
                    if (faces[f].Gone) faces.RemoveAt(f);
                }
                foreach (long edge in edges)
                {
                    int a = (int)(edge >> 32);
                    int b = (int)(edge & 0xffffffff);
                    long back = ((long)b << 32) | (uint)a;
                    if (edges.Contains(back)) continue;
                    AddHullFace(faces, welded, a, b, p, inside);
                }
            }

            var tris = new List<int>(faces.Count * 3);
            for (int f = 0; f < faces.Count; f++)
            {
                if (faces[f].Gone) continue;
                tris.Add(faces[f].A);
                tris.Add(faces[f].B);
                tris.Add(faces[f].C);
            }
            if (tris.Count < 3) return BoxHull(welded, out hull);
            hull = new CachedMesh { Verts = welded.ToArray(), Tris = tris.ToArray() };
            return true;
        }

        static bool BoxHull(List<Vector3> pts, out CachedMesh hull)
        {
            hull = null;
            if (pts == null || pts.Count == 0) return false;
            Vector3 min = pts[0];
            Vector3 max = pts[0];
            for (int i = 1; i < pts.Count; i++)
            {
                min = Vector3.Min(min, pts[i]);
                max = Vector3.Max(max, pts[i]);
            }
            Vector3 size = max - min;
            if (size.x < 0.05f) { min.x -= 0.05f; max.x += 0.05f; }
            if (size.y < 0.05f) { min.y -= 0.05f; max.y += 0.05f; }
            if (size.z < 0.05f) { min.z -= 0.05f; max.z += 0.05f; }
            Vector3[] v =
            {
                new Vector3(min.x, min.y, min.z),
                new Vector3(max.x, min.y, min.z),
                new Vector3(max.x, min.y, max.z),
                new Vector3(min.x, min.y, max.z),
                new Vector3(min.x, max.y, min.z),
                new Vector3(max.x, max.y, min.z),
                new Vector3(max.x, max.y, max.z),
                new Vector3(min.x, max.y, max.z)
            };
            int[] t =
            {
                0, 2, 1, 0, 3, 2,
                4, 5, 6, 4, 6, 7,
                0, 1, 5, 0, 5, 4,
                3, 7, 6, 3, 6, 2,
                0, 4, 7, 0, 7, 3,
                1, 2, 6, 1, 6, 5
            };
            hull = new CachedMesh { Verts = v, Tris = t };
            return true;
        }

        static void AddHullFace(List<HullFace> faces, List<Vector3> pts, int a, int b, int c, Vector3 inside)
        {
            Vector3 n = Vector3.Cross(pts[b] - pts[a], pts[c] - pts[a]);
            if (n.sqrMagnitude < 0.0000001f) return;
            n.Normalize();
            if (Vector3.Dot(n, inside - pts[a]) > 0f)
            {
                int swap = b;
                b = c;
                c = swap;
                n = -n;
            }
            faces.Add(new HullFace { A = a, B = b, C = c, N = n, O = Vector3.Dot(n, pts[a]) });
        }

        static void NoteEdge(HashSet<long> edges, int a, int b)
        {
            edges.Add(((long)a << 32) | (uint)b);
        }

        static int Farthest(List<Vector3> pts, int from)
        {
            int best = from;
            float bestSq = 0f;
            Vector3 origin = pts[from];
            for (int i = 0; i < pts.Count; i++)
            {
                float sq = (pts[i] - origin).sqrMagnitude;
                if (sq > bestSq)
                {
                    bestSq = sq;
                    best = i;
                }
            }
            return best;
        }

        static int FarthestLine(List<Vector3> pts, int a, int b)
        {
            Vector3 ab = pts[b] - pts[a];
            float abSq = ab.sqrMagnitude;
            int best = a;
            float bestSq = 0f;
            for (int i = 0; i < pts.Count; i++)
            {
                Vector3 ap = pts[i] - pts[a];
                float t = abSq > 0.000001f ? Vector3.Dot(ap, ab) / abSq : 0f;
                float sq = (ap - ab * t).sqrMagnitude;
                if (sq > bestSq)
                {
                    bestSq = sq;
                    best = i;
                }
            }
            return best;
        }

        static bool FarthestPlane(List<Vector3> pts, int a, int b, int c, out int far, out Vector3 inside)
        {
            far = a;
            Vector3 n = Vector3.Cross(pts[b] - pts[a], pts[c] - pts[a]);
            inside = (pts[a] + pts[b] + pts[c]) / 3f;
            if (n.sqrMagnitude < 0.0000001f) return false;
            n.Normalize();
            float o = Vector3.Dot(n, pts[a]);
            float best = 0f;
            for (int i = 0; i < pts.Count; i++)
            {
                float dist = Mathf.Abs(Vector3.Dot(n, pts[i]) - o);
                if (dist > best)
                {
                    best = dist;
                    far = i;
                }
            }
            if (best < 0.02f) return false;
            inside = (pts[a] + pts[b] + pts[c] + pts[far]) * 0.25f;
            return far != a && far != b && far != c;
        }

        static void DrawMeshDepth(Mesh mesh, Matrix4x4 matrix, int tier, Color tint, Material ghost, Camera camera)
        {
            Material shade = ModelTint(tier, tint);
            if (shade == null || camera == null) return;
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                Graphics.DrawMesh(mesh, matrix, shade, 2, camera, sub, null, false, false, false);
                if (ghost != null)
                {
                    Graphics.DrawMesh(mesh, matrix, ghost, 2, camera, sub, null, false, false, false);
                }
            }
        }

        static void BeginModelRead(Mesh mesh, int id)
        {
            GraphicsBuffer verts = null;
            GraphicsBuffer indices = null;
            try
            {
                if (!TryModelLayout(mesh, out int stream, out int stride, out int offset))
                {
                    ModelReadFailed.Add(id);
                    return;
                }
                verts = mesh.GetVertexBuffer(stream);
                indices = mesh.GetIndexBuffer();
                if (verts == null || indices == null || mesh.vertexCount <= 0)
                {
                    ModelReadFailed.Add(id);
                    return;
                }
                var job = new PendingRead
                {
                    VertexBuffer = verts,
                    IndexBuffer = indices,
                    Stride = stride,
                    PositionOffset = offset,
                    VertexCount = mesh.vertexCount,
                    Index32 = mesh.indexFormat == IndexFormat.UInt32,
                    Ranges = ModelRanges(mesh)
                };
                job.VertReq = AsyncGPUReadback.Request(verts);
                job.IndexReq = AsyncGPUReadback.Request(indices);
                ModelReadQueue[id] = job;
                verts = null;
                indices = null;
            }
            catch (Exception)
            {
                ModelReadFailed.Add(id);
                NoteReadFailure();
            }
            finally
            {
                if (verts != null) verts.Dispose();
                if (indices != null) indices.Dispose();
            }
        }

        static void PollMeshReads()
        {
            if (ModelReadQueue.Count == 0) return;
            ModelReadDone.Clear();
            foreach (KeyValuePair<int, PendingRead> pair in ModelReadQueue)
            {
                PendingRead job = pair.Value;
                if (!job.VertReq.done || !job.IndexReq.done) continue;
                ModelReadDone.Add(pair.Key);
            }
            for (int i = 0; i < ModelReadDone.Count; i++)
            {
                int id = ModelReadDone[i];
                PendingRead job = ModelReadQueue[id];
                ModelReadQueue.Remove(id);
                FinishModelRead(id, job);
            }
        }

        static void FinishModelRead(int id, PendingRead job)
        {
            try
            {
                if (job.VertReq.hasError || job.IndexReq.hasError)
                {
                    ModelReadFailed.Add(id);
                    NoteReadFailure();
                    return;
                }
                NativeArray<byte> vdata = job.VertReq.GetData<byte>();
                NativeArray<byte> idata = job.IndexReq.GetData<byte>();
                byte[] rawVerts = new byte[vdata.Length];
                byte[] rawIndex = new byte[idata.Length];
                vdata.CopyTo(rawVerts);
                idata.CopyTo(rawIndex);
                CachedMesh cached = BuildModelMesh(job, rawVerts, rawIndex);
                if (cached == null)
                {
                    ModelReadFailed.Add(id);
                    NoteReadFailure();
                    return;
                }
                ModelFillCache[id] = cached;
            }
            catch (Exception)
            {
                ModelReadFailed.Add(id);
                NoteReadFailure();
            }
            finally
            {
                if (job.VertexBuffer != null) job.VertexBuffer.Dispose();
                if (job.IndexBuffer != null) job.IndexBuffer.Dispose();
            }
        }

        static CachedMesh BuildModelMesh(PendingRead job, byte[] rawVerts, byte[] rawIndex)
        {
            if (job.VertexCount <= 0 || job.Stride < 12) return null;
            int needed = (job.VertexCount - 1) * job.Stride + job.PositionOffset + 12;
            if (needed > rawVerts.Length) return null;
            var verts = new Vector3[job.VertexCount];
            for (int i = 0; i < verts.Length; i++)
            {
                int o = i * job.Stride + job.PositionOffset;
                verts[i] = new Vector3(
                    BitConverter.ToSingle(rawVerts, o),
                    BitConverter.ToSingle(rawVerts, o + 4),
                    BitConverter.ToSingle(rawVerts, o + 8));
            }

            int elem = job.Index32 ? 4 : 2;
            var tris = new List<int>(256);
            int[] ranges = job.Ranges;
            for (int r = 0; r + 2 < ranges.Length; r += 3)
            {
                int start = ranges[r];
                int count = ranges[r + 1];
                int baseVertex = ranges[r + 2];
                if ((start + count) * elem > rawIndex.Length) continue;
                int limit = count - (count % 3);
                for (int i = 0; i < limit; i++)
                {
                    tris.Add(ReadIndex(rawIndex, start + i, job.Index32) + baseVertex);
                }
            }
            if (tris.Count < 3) return null;
            Vector3 min = verts[0];
            Vector3 max = verts[0];
            for (int i = 1; i < verts.Length; i++)
            {
                min = Vector3.Min(min, verts[i]);
                max = Vector3.Max(max, verts[i]);
            }
            return new CachedMesh { Verts = verts, Tris = tris.ToArray(), Center = (min + max) * 0.5f };
        }

        struct GridKey : IEquatable<GridKey>
        {
            public int X;
            public int Y;
            public int Z;

            public bool Equals(GridKey other) => X == other.X && Y == other.Y && Z == other.Z;

            public override bool Equals(object obj) => obj is GridKey other && Equals(other);

            public override int GetHashCode()
            {
                unchecked
                {
                    return (X * 73856093) ^ (Y * 19349663) ^ (Z * 83492791);
                }
            }
        }

        static CachedMesh Coarsen(Vector3[] verts, int[] tris)
        {
            Vector3 lo = verts[0];
            Vector3 hi = verts[0];
            for (int i = 1; i < verts.Length; i++)
            {
                lo = Vector3.Min(lo, verts[i]);
                hi = Vector3.Max(hi, verts[i]);
            }
            Vector3 size = hi - lo;
            float span = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
            float cell = Mathf.Max(0.45f, span / 4f);
            var map = new Dictionary<GridKey, int>(64);
            var welded = new List<Vector3>(64);
            var acc = new List<int>(96);
            for (int i = 0; i + 2 < tris.Length; i += 3)
            {
                int i0 = tris[i];
                int i1 = tris[i + 1];
                int i2 = tris[i + 2];
                if (i0 < 0 || i1 < 0 || i2 < 0 || i0 >= verts.Length || i1 >= verts.Length || i2 >= verts.Length) continue;
                int a = Weld(map, welded, verts[i0], cell);
                int b = Weld(map, welded, verts[i1], cell);
                int c = Weld(map, welded, verts[i2], cell);
                if (a == b || b == c || a == c) continue;
                acc.Add(a);
                acc.Add(b);
                acc.Add(c);
            }
            if (acc.Count < 3) return null;
            Vector3 min = welded[0];
            Vector3 max = welded[0];
            for (int i = 1; i < welded.Count; i++)
            {
                min = Vector3.Min(min, welded[i]);
                max = Vector3.Max(max, welded[i]);
            }
            return new CachedMesh { Verts = welded.ToArray(), Tris = acc.ToArray(), Center = (min + max) * 0.5f };
        }

        static int Weld(Dictionary<GridKey, int> map, List<Vector3> welded, Vector3 v, float cell)
        {
            var key = new GridKey
            {
                X = Mathf.RoundToInt(v.x / cell),
                Y = Mathf.RoundToInt(v.y / cell),
                Z = Mathf.RoundToInt(v.z / cell)
            };
            if (map.TryGetValue(key, out int id)) return id;
            id = welded.Count;
            welded.Add(new Vector3(key.X * cell, key.Y * cell, key.Z * cell));
            map[key] = id;
            return id;
        }

        static int ReadIndex(byte[] bytes, int index, bool index32)
        {
            if (index32)
            {
                int o = index * 4;
                return bytes[o] | (bytes[o + 1] << 8) | (bytes[o + 2] << 16) | (bytes[o + 3] << 24);
            }
            int o16 = index * 2;
            return bytes[o16] | (bytes[o16 + 1] << 8);
        }

        static int[] ModelRanges(Mesh mesh)
        {
            int subs = mesh.subMeshCount;
            int[] ranges = new int[subs * 3];
            for (int s = 0; s < subs; s++)
            {
                ranges[s * 3] = (int)mesh.GetIndexStart(s);
                ranges[s * 3 + 1] = (int)mesh.GetIndexCount(s);
                ranges[s * 3 + 2] = (int)mesh.GetBaseVertex(s);
            }
            return ranges;
        }

        static bool TryModelLayout(Mesh mesh, out int stream, out int stride, out int offset)
        {
            stream = 0;
            stride = 0;
            offset = 0;
            VertexAttributeDescriptor[] attrs = mesh.GetVertexAttributes();
            if (attrs == null || attrs.Length == 0) return false;
            int pos = -1;
            for (int i = 0; i < attrs.Length; i++)
            {
                if (attrs[i].attribute != VertexAttribute.Position) continue;
                if (attrs[i].format != VertexAttributeFormat.Float32 || attrs[i].dimension < 3) return false;
                stream = attrs[i].stream;
                pos = i;
                break;
            }
            if (pos < 0) return false;
            for (int i = 0; i < pos; i++)
            {
                if (attrs[i].stream != stream) continue;
                offset += AttributeSize(attrs[i].format) * attrs[i].dimension;
            }
            stride = mesh.GetVertexBufferStride(stream);
            return stride >= 12;
        }

        static int AttributeSize(VertexAttributeFormat format)
        {
            switch (format)
            {
                case VertexAttributeFormat.Float32:
                case VertexAttributeFormat.UInt32:
                case VertexAttributeFormat.SInt32:
                    return 4;
                case VertexAttributeFormat.Float16:
                case VertexAttributeFormat.UNorm16:
                case VertexAttributeFormat.SNorm16:
                case VertexAttributeFormat.UInt16:
                case VertexAttributeFormat.SInt16:
                    return 2;
                default:
                    return 1;
            }
        }

        static void NoteReadFailure()
        {
            if (_loggedReadFailure) return;
            _loggedReadFailure = true;
            Log.Warning("[RepairToolsPlus] A model mesh could not be read. That model stays on the depth-tested draw.");
        }

        static Material ModelTint(int tier, Color color)
        {
            if (_modelTint == null) _modelTint = new Material[8];
            if (tier < 0 || tier >= _modelTint.Length) return null;
            if (_modelTint[tier] != null) return _modelTint[tier];
            Material material = TierWireframeRenderer.CreateModelTint(color);
            _modelTint[tier] = material;
            if (!_loggedTintShader)
            {
                _loggedTintShader = true;
                Log.Out("[RepairToolsPlus] Model shade shader: " + (material != null ? material.shader.name : "none"));
            }
            return material;
        }

        static void DrawShape(ShapeMark mark, Vector3 origin, TierWireframeRenderer edge, TierWireframeRenderer fill, TierWireframeRenderer focus, Vector3i focusPos)
        {
            CachedForm form = ShapeForm(mark.Bv);
            if (form == null || form.Fill == null)
            {
                return;
            }

            Vector3 shift = mark.Pos.ToVector3() - origin;
            Color tint = fill.Tint;
            Vector3[] fillVerts = form.Fill;
            for (int i = 0; i + 2 < fillVerts.Length; i += 3)
            {
                fill.AddTriangleUnity(fillVerts[i] + shift, fillVerts[i + 1] + shift, fillVerts[i + 2] + shift, tint);
            }
        }

        static void DrawBoundsFallback(ShapeMark mark, Vector3 origin, TierWireframeRenderer edge, TierWireframeRenderer fill, TierWireframeRenderer focus, Vector3i focusPos)
        {
            Block block = mark.Bv.Block;
            if (block == null) return;
            Quaternion rotation = block.shape != null ? block.shape.GetRotation(mark.Bv) : Quaternion.identity;
            Vector3 center = World.blockToTransformPos(mark.Pos) + new Vector3(0f, 0.5f, 0f);
            Vector3 size = Vector3.one;
            if (block.isOversized && block.oversizedBounds.size.sqrMagnitude >= 0.01f)
            {
                Bounds bounds = block.oversizedBounds;
            if (bounds.center != Vector3.zero) center += rotation * bounds.center;
                size = bounds.size;
            }
            fill.AddOrientedBoxFaces(center, size, rotation, origin);
        }

        static bool SameTarget(ShapeMark mark, Vector3i focusPos)
        {
            return focusPos != Vector3i.zero && mark.Pos == focusPos;
        }

        static Vector3[] ModelEdges(Mesh mesh)
        {
            int id = mesh.GetInstanceID();
            if (ModelEdgeCache.TryGetValue(id, out Vector3[] cached)) return cached;

            Vector3[] verts = mesh.vertices;
            int[] tris = mesh.triangles;
            cached = BuildEdges(verts, tris);
            ModelEdgeCache[id] = cached;
            return cached;
        }

        static CachedForm ShapeForm(BlockValue bv)
        {
            long key = ((long)bv.type << 8) | (uint)bv.rotation;
            if (ShapeCache.TryGetValue(key, out CachedForm cached)) return cached;

            cached = BuildShape(bv);
            ShapeCache[key] = cached;
            return cached;
        }

        static CachedForm BuildShape(BlockValue bv)
        {
            if (!EnsureFields()) return null;
            BlockShapeNew shape = bv.Block.shape as BlockShapeNew;
            if (shape == null) return null;

            Array meshes;
            try
            {
                meshes = _visualMeshes.GetValue(shape) as Array;
            }
            catch (Exception)
            {
                return null;
            }
            if (meshes == null) return null;

            Quaternion rotation = BlockShapeNew.GetRotationStatic(bv.rotation);
            var fill = new List<Vector3>(256);
            var localVerts = new List<Vector3>(256);
            var tris = new List<int>(384);
            int[,] faceMap = BlockShapeNew.convertRotationCached;
            var used = new bool[meshes.Length];

            for (int face = 0; face < 7; face++)
            {
                int rot = bv.rotation;
                int meshIndex = faceMap != null && rot >= 0 && rot < faceMap.GetLength(0) ? faceMap[rot, face] : face;
                if (meshIndex < 0 || meshIndex >= meshes.Length || used[meshIndex]) continue;
                used[meshIndex] = true;
                object mesh = meshes.GetValue(meshIndex);
                if (mesh == null) continue;
                List<Vector3> srcVerts = _vertices.GetValue(mesh) as List<Vector3>;
                List<ushort> srcIndex = _indices.GetValue(mesh) as List<ushort>;
                if (srcVerts == null || srcIndex == null || srcVerts.Count == 0) continue;

                int baseIndex = localVerts.Count;
                for (int v = 0; v < srcVerts.Count; v++)
                {
                    Vector3 world = rotation * (srcVerts[v] + CenterOffset) + new Vector3(0.5f, 0.5f, 0.5f);
                    localVerts.Add(world);
                }
                int count = srcIndex.Count - (srcIndex.Count % 3);
                for (int t = 0; t < count; t += 3)
                {
                    int i0 = baseIndex + srcIndex[t];
                    int i1 = baseIndex + srcIndex[t + 1];
                    int i2 = baseIndex + srcIndex[t + 2];
                    if (i0 >= localVerts.Count || i1 >= localVerts.Count || i2 >= localVerts.Count) continue;
                    tris.Add(i0);
                    tris.Add(i1);
                    tris.Add(i2);
                    fill.Add(localVerts[i0]);
                    fill.Add(localVerts[i1]);
                    fill.Add(localVerts[i2]);
                }
            }

            if (fill.Count == 0) return null;
            return new CachedForm
            {
                Fill = fill.ToArray(),
                Edges = BuildEdges(localVerts.ToArray(), tris.ToArray())
            };
        }

        static Vector3[] BuildEdges(Vector3[] verts, int[] tris)
        {
            var edges = new Dictionary<long, EdgeAcc>(tris.Length);
            int count = tris.Length - (tris.Length % 3);
            for (int i = 0; i < count; i += 3)
            {
                int a = tris[i];
                int b = tris[i + 1];
                int c = tris[i + 2];
                if (a < 0 || b < 0 || c < 0 || a >= verts.Length || b >= verts.Length || c >= verts.Length) continue;
                Vector3 normal = Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]);
                AddEdge(edges, a, b, normal);
                AddEdge(edges, b, c, normal);
                AddEdge(edges, c, a, normal);
            }

            var output = new List<Vector3>(128);
            foreach (KeyValuePair<long, EdgeAcc> pair in edges)
            {
                EdgeAcc edge = pair.Value;
                bool open = edge.Count == 1;
                bool crease = edge.Count >= 2 && Vector3.Dot(edge.First.normalized, edge.Second.normalized) < Crease;
                if (!open && !crease) continue;
                output.Add(verts[edge.A]);
                output.Add(verts[edge.B]);
            }
            return output.ToArray();
        }

        static void AddEdge(Dictionary<long, EdgeAcc> edges, int a, int b, Vector3 normal)
        {
            int min = a < b ? a : b;
            int max = a < b ? b : a;
            long key = ((long)min << 32) | (uint)max;
            if (edges.TryGetValue(key, out EdgeAcc acc))
            {
                acc.Count++;
                if (acc.Count == 2) acc.Second = normal;
                edges[key] = acc;
            }
            else
            {
                edges[key] = new EdgeAcc { Count = 1, First = normal, A = min, B = max };
            }
        }

        static bool EnsureFields()
        {
            if (_fieldsReady) return _visualMeshes != null;
            _fieldsReady = true;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            _visualMeshes = typeof(BlockShapeNew).GetField("visualMeshes", flags);
            Type meshType = typeof(BlockShapeNew).GetNestedType("MySimpleMesh", BindingFlags.Public | BindingFlags.NonPublic);
            if (meshType != null)
            {
                _vertices = meshType.GetField("Vertices", flags);
                _indices = meshType.GetField("Indices", flags);
            }
            if (_visualMeshes == null || _vertices == null || _indices == null)
            {
                if (!_loggedReflection)
                {
                    _loggedReflection = true;
                    Log.Warning("[RepairToolsPlus] Shape meshes are not available. Custom shapes will stay unmarked.");
                }
                return false;
            }
            return true;
        }
    }
}
