using System;
using System.Collections.Generic;
using UnityEngine;

// Draws the outline boxes that show which blocks need repair.
namespace RepairToolsPlus
{
    public struct GridEdge : IEquatable<GridEdge>
    {
        public Vector3i A;
        public Vector3i B;

        public GridEdge(Vector3i p1, Vector3i p2)
        {
            if (p1.x < p2.x || (p1.x == p2.x && (p1.y < p2.y || (p1.y == p2.y && p1.z < p2.z))))
            {
                A = p1;
                B = p2;
            }
            else
            {
                A = p2;
                B = p1;
            }
        }

        public bool Equals(GridEdge other) => A == other.A && B == other.B;
        public override bool Equals(object obj) => obj is GridEdge other && Equals(other);
        public override int GetHashCode()
        {
            unchecked
            {
                return (A.GetHashCode() * 397) ^ B.GetHashCode();
            }
        }
    }

    public class TierWireframeRenderer
    {
        public GameObject GameObject;
        public MeshFilter Filter;
        public MeshRenderer Renderer;
        public Material Material;
        public Mesh Mesh;

        public readonly List<Vector3> Vertices = new List<Vector3>(512);
        public readonly List<int> Triangles = new List<int>(1024);
        public readonly List<Color> Colors = new List<Color>(512);
        readonly List<Vector3> _farVertices = new List<Vector3>(256);
        readonly List<int> _farTriangles = new List<int>(512);
        readonly List<Color> _farColors = new List<Color>(256);

        public bool WriteVertexColors;
        public Color Tint = Color.white;
        Mesh _farMesh;
        MeshRenderer _farRenderer;
        Color _farTint = Color.white;
        bool _farPass;
        List<Vector3> _verts;
        List<int> _tris;
        List<Color> _cols;

        public void Init(Transform parent, string name, Color color, bool drawThroughWalls = true, bool transparentFill = false, bool dimHidden = false)
        {
            GameObject = new GameObject(name);
            GameObject.layer = 2;
            GameObject.transform.SetParent(parent, false);
            GameObject.transform.localPosition = Vector3.zero;

            Filter = GameObject.AddComponent<MeshFilter>();
            Renderer = GameObject.AddComponent<MeshRenderer>();
            Renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Renderer.receiveShadows = false;

            Mesh = new Mesh { name = name + "_Mesh" };
            Mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            Filter.sharedMesh = Mesh;

            if (transparentFill)
            {
                Material = CreateTransparentFillMaterial(color);
                WriteVertexColors = true;
                Tint = color;
                AddGhostPass(name, color);
                AddModelPass(name, color);
            }
            else
            {
                Material masterMat = Resources.Load<Material>("Materials/SleeperVolumeFrame");
                if (masterMat != null)
                {
                    Material = UnityEngine.Object.Instantiate(masterMat);
                }
                else
                {
                    Shader shader = Resources.Load<Shader>("Shaders/SelectionBox")
                                 ?? Shader.Find("Game/UI/Sleeper")
                                 ?? Shader.Find("Unlit/Color");
                    if (shader != null)
                    {
                        Material = new Material(shader);
                    }
                }
            }

            if (Material != null)
            {
                if (!transparentFill)
                {
                    int zTest = dimHidden ? 4 : (drawThroughWalls ? 8 : 4);
                    Material.SetInt(Shader.PropertyToID("_ZTest"), zTest);
                    Material.SetInt(Shader.PropertyToID("_Cull"), 0);
                    Material.renderQueue = dimHidden ? 3100 : (drawThroughWalls ? 4001 : 3000);

                    if (Material.HasProperty("_Color"))
                    {
                        Material.SetColor(Shader.PropertyToID("_Color"), color);
                    }
                    Material.color = color;
                }

                Renderer.material = Material;
                if (dimHidden)
                {
                    AddHiddenPass(name, color);
                }

                Log.Out($"[RepairToolsPlus] Created wireframe renderer '{name}' with shader '{Material.shader?.name}'.");
            }
            else
            {
                Log.Warning($"[RepairToolsPlus] Failed to create wireframe material for '{name}'!");
            }

            GameObject.SetActive(false);
        }

        void AddHiddenPass(string name, Color color)
        {
            GameObject hidden = new GameObject(name + "_Hidden");
            hidden.layer = 2;
            hidden.transform.SetParent(GameObject.transform, false);
            hidden.transform.localPosition = Vector3.zero;

            MeshFilter hiddenFilter = hidden.AddComponent<MeshFilter>();
            hiddenFilter.sharedMesh = Mesh;

            MeshRenderer hiddenRenderer = hidden.AddComponent<MeshRenderer>();
            hiddenRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            hiddenRenderer.receiveShadows = false;

            Material hiddenMaterial = UnityEngine.Object.Instantiate(Material);
            Color dim = new Color(color.r * 0.22f, color.g * 0.22f, color.b * 0.22f, 1f);
            hiddenMaterial.SetInt(Shader.PropertyToID("_ZTest"), 5);
            hiddenMaterial.SetInt(Shader.PropertyToID("_ZWrite"), 0);
            hiddenMaterial.SetInt(Shader.PropertyToID("_Cull"), 0);
            hiddenMaterial.renderQueue = 3000;
            if (hiddenMaterial.HasProperty("_Color"))
            {
                hiddenMaterial.SetColor(Shader.PropertyToID("_Color"), dim);
            }
            hiddenMaterial.color = dim;
            hiddenRenderer.material = hiddenMaterial;
        }

        static Material CreateTransparentFillMaterial(Color color)
        {
            Shader shader = Shader.Find("Unlit/Transparent Colored")
                         ?? Shader.Find("Sprites/Default")
                         ?? Shader.Find("Hidden/Internal-Colored")
                         ?? Shader.Find("Unlit/Color");
            if (shader == null) return null;

            Material material = new Material(shader);
            material.mainTexture = Texture2D.whiteTexture;
            bool ignoresVertexColor = shader.name == "Unlit/Color";
            if (material.HasProperty("_Color"))
            {
                material.SetColor("_Color", ignoresVertexColor ? color : Color.white);
            }
            material.color = color;
            material.SetInt(Shader.PropertyToID("_Cull"), 0);
            material.SetInt(Shader.PropertyToID("_ZWrite"), 0);
            material.SetInt(Shader.PropertyToID("_ZTest"), 4);
            material.SetInt(Shader.PropertyToID("_SrcBlend"), (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetInt(Shader.PropertyToID("_DstBlend"), (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = 3100;
            return material;
        }

        void AddGhostPass(string name, Color color)
        {
            Shader shader = Shader.Find("Hidden/Internal-Colored");
            Material sleeper = shader == null ? Resources.Load<Material>("Materials/SleeperVolumeFrame") : null;
            if (shader == null && sleeper == null) return;

            GameObject hidden = new GameObject(name + "_Ghost");
            hidden.layer = 2;
            hidden.transform.SetParent(GameObject.transform, false);
            hidden.transform.localPosition = Vector3.zero;

            MeshFilter hiddenFilter = hidden.AddComponent<MeshFilter>();
            hiddenFilter.sharedMesh = Mesh;

            MeshRenderer hiddenRenderer = hidden.AddComponent<MeshRenderer>();
            hiddenRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            hiddenRenderer.receiveShadows = false;

            Material ghost;
            if (shader != null)
            {
                ghost = ModelViewMaterial(shader, null, new Color(0.55f, 0.55f, 0.55f, 0.84f), 0, 5, 0, 2200);
            }
            else
            {
                ghost = UnityEngine.Object.Instantiate(sleeper);
                Color dim = new Color(color.r * 0.55f, color.g * 0.55f, color.b * 0.55f, 0.32f);
                ghost.SetInt(Shader.PropertyToID("_ZTest"), 5);
                ghost.SetInt(Shader.PropertyToID("_ZWrite"), 0);
                ghost.SetInt(Shader.PropertyToID("_Cull"), 0);
                ghost.renderQueue = 2200;
                if (ghost.HasProperty("_Color")) ghost.SetColor(Shader.PropertyToID("_Color"), dim);
                ghost.color = dim;
            }
            hiddenRenderer.material = ghost;
            GhostMaterial = ghost;
        }

        public Material GhostMaterial { get; private set; }

        Mesh _modelMesh;
        MeshRenderer _modelVisible;
        MeshRenderer _modelHidden;
        readonly List<Vector3> _modelVerts = new List<Vector3>(1024);
        readonly List<int> _modelTris = new List<int>(2048);
        readonly List<Color> _modelColors = new List<Color>(1024);
        static bool _loggedModelView;

        void AddModelPass(string name, Color color)
        {
            Shader shader = Shader.Find("Hidden/Internal-Colored");
            Material sleeper = shader == null ? Resources.Load<Material>("Materials/SleeperVolumeFrame") : null;
            if (shader == null && sleeper == null)
            {
                Log.Warning("[RepairToolsPlus] Model view shader missing.");
                return;
            }

            _modelMesh = new Mesh { name = name + "_ModelMesh" };
            _modelMesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            Color solid = new Color(color.r, color.g, color.b, 1f);
            Color dim = new Color(color.r * 0.35f, color.g * 0.35f, color.b * 0.35f, 0.55f);
            _modelVisible = MakeModelChild(name + "_View", ModelViewMaterial(shader, sleeper, solid, 1, 4, 2, 3100));
            _modelHidden = MakeModelChild(name + "_Hidden", ModelViewMaterial(shader, sleeper, dim, 0, 5, 2, 2200));

            if (_loggedModelView) return;
            _loggedModelView = true;
            Log.Out("[RepairToolsPlus] Model view shader: " + (shader != null ? shader.name : sleeper.shader.name));
        }

        MeshRenderer MakeModelChild(string name, Material material)
        {
            GameObject child = new GameObject(name);
            child.layer = 2;
            child.transform.SetParent(GameObject.transform, false);
            child.transform.localPosition = Vector3.zero;

            MeshFilter filter = child.AddComponent<MeshFilter>();
            filter.sharedMesh = _modelMesh;

            MeshRenderer renderer = child.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.material = material;
            renderer.enabled = false;
            return renderer;
        }

        static Material ModelViewMaterial(Shader shader, Material sleeper, Color color, int zWrite, int zTest, int cull, int queue)
        {
            Material material = shader != null ? new Material(shader) : UnityEngine.Object.Instantiate(sleeper);
            material.SetColor("_Color", color);
            material.color = color;
            material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetInt("_ZWrite", zWrite);
            material.SetInt("_ZTest", zTest);
            material.SetInt("_Cull", cull);
            material.SetFloat("_ZBias", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = queue;
            return material;
        }

        public void AddModelTriangle(Vector3 a, Vector3 b, Vector3 c)
        {
            int v = _modelVerts.Count;
            _modelVerts.Add(a);
            _modelVerts.Add(b);
            _modelVerts.Add(c);
            _modelColors.Add(Color.white);
            _modelColors.Add(Color.white);
            _modelColors.Add(Color.white);
            _modelTris.Add(v);
            _modelTris.Add(v + 1);
            _modelTris.Add(v + 2);
        }

        public static Material CreateModelTint(Color color)
        {
            Shader shader = Shader.Find("Legacy Shaders/Particles/Alpha Blended")
                         ?? Shader.Find("Legacy Shaders/Transparent/Diffuse")
                         ?? Shader.Find("Unlit/Color");
            if (shader == null) return null;

            Material material = new Material(shader);
            material.mainTexture = Texture2D.whiteTexture;
            if (material.HasProperty("_Color"))
            {
                material.SetColor("_Color", color);
            }
            if (material.HasProperty("_TintColor"))
            {
                material.SetColor("_TintColor", color);
            }
            if (material.HasProperty("_RendererColor"))
            {
                material.SetColor("_RendererColor", Color.white);
            }
            material.color = color;
            material.SetInt(Shader.PropertyToID("_Cull"), 2);
            material.SetInt(Shader.PropertyToID("_ZWrite"), 0);
            material.SetInt(Shader.PropertyToID("_ZTest"), 4);
            material.SetInt(Shader.PropertyToID("_SrcBlend"), (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetInt(Shader.PropertyToID("_DstBlend"), (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = 3100;
            return material;
        }

        public void BeginFrame()
        {
            Vertices.Clear();
            Triangles.Clear();
            Colors.Clear();
            _farVertices.Clear();
            _farTriangles.Clear();
            _farColors.Clear();
            _modelVerts.Clear();
            _modelTris.Clear();
            _modelColors.Clear();
        }

        void UseLists(bool far)
        {
            if (far && _farPass)
            {
                _verts = _farVertices;
                _tris = _farTriangles;
                _cols = _farColors;
                return;
            }

            _verts = Vertices;
            _tris = Triangles;
            _cols = Colors;
        }

        public void AddBeam(GridEdge edge, float thickness, Vector3 originPos, bool far = false)
        {
            UseLists(far);
            Vector3 vA = edge.A.ToVector3() - originPos;
            Vector3 vB = edge.B.ToVector3() - originPos;
            float h = thickness * 0.5f;

            Vector3 bMin;
            Vector3 bMax;

            if (edge.A.x != edge.B.x)
            {
                bMin = new Vector3(Mathf.Min(vA.x, vB.x) - h, vA.y - h, vA.z - h);
                bMax = new Vector3(Mathf.Max(vA.x, vB.x) + h, vA.y + h, vA.z + h);
            }
            else if (edge.A.y != edge.B.y)
            {
                bMin = new Vector3(vA.x - h, Mathf.Min(vA.y, vB.y) - h, vA.z - h);
                bMax = new Vector3(vA.x + h, Mathf.Max(vA.y, vB.y) + h, vA.z + h);
            }
            else
            {
                bMin = new Vector3(vA.x - h, vA.y - h, Mathf.Min(vA.z, vB.z) - h);
                bMax = new Vector3(vA.x + h, vA.y + h, Mathf.Max(vA.z, vB.z) + h);
            }

            int v = _verts.Count;
            _verts.Add(new Vector3(bMin.x, bMin.y, bMin.z));
            _verts.Add(new Vector3(bMax.x, bMin.y, bMin.z));
            _verts.Add(new Vector3(bMax.x, bMin.y, bMax.z));
            _verts.Add(new Vector3(bMin.x, bMin.y, bMax.z));
            _verts.Add(new Vector3(bMin.x, bMax.y, bMin.z));
            _verts.Add(new Vector3(bMax.x, bMax.y, bMin.z));
            _verts.Add(new Vector3(bMax.x, bMax.y, bMax.z));
            _verts.Add(new Vector3(bMin.x, bMax.y, bMax.z));
            TintEight(far);

            // Bottom
            AddQuad(v, 0, 3, 2, 1);
            // Top
            AddQuad(v, 4, 5, 6, 7);
            // Front
            AddQuad(v, 0, 1, 5, 4);
            // Back
            AddQuad(v, 2, 3, 7, 6);
            // Left
            AddQuad(v, 3, 0, 4, 7);
            // Right
            AddQuad(v, 1, 2, 6, 5);
        }

        public void AddSegment(Vector3 a, Vector3 b, float thickness, bool far = false)
        {
            UseLists(far);
            Vector3 dir = b - a;
            float length = dir.magnitude;
            if (length < 0.0001f) return;
            dir /= length;

            Vector3 side = Vector3.Cross(dir, Mathf.Abs(dir.y) > 0.9f ? Vector3.right : Vector3.up);
            if (side.sqrMagnitude < 0.0001f) side = Vector3.Cross(dir, Vector3.forward);
            side.Normalize();
            Vector3 up = Vector3.Cross(dir, side);
            float h = thickness * 0.5f;
            Vector3 p0 = a - dir * h;
            Vector3 p1 = b + dir * h;

            int v = _verts.Count;
            _verts.Add(p0 - side * h - up * h);
            _verts.Add(p0 + side * h - up * h);
            _verts.Add(p0 + side * h + up * h);
            _verts.Add(p0 - side * h + up * h);
            _verts.Add(p1 - side * h - up * h);
            _verts.Add(p1 + side * h - up * h);
            _verts.Add(p1 + side * h + up * h);
            _verts.Add(p1 - side * h + up * h);
            TintEight(far);
            AddQuad(v, 0, 1, 2, 3);
            AddQuad(v, 4, 7, 6, 5);
            AddQuad(v, 0, 4, 5, 1);
            AddQuad(v, 2, 6, 7, 3);
            AddQuad(v, 0, 3, 7, 4);
            AddQuad(v, 1, 5, 6, 2);
        }

        public void AddOrientedBoxEdges(Vector3 center, Vector3 size, Quaternion rotation, Vector3 originPos, float thickness)
        {
            Vector3[] corners = OrientedCorners(center, size, rotation, originPos);
            AddSegment(corners[0], corners[1], thickness);
            AddSegment(corners[1], corners[2], thickness);
            AddSegment(corners[2], corners[3], thickness);
            AddSegment(corners[3], corners[0], thickness);
            AddSegment(corners[4], corners[5], thickness);
            AddSegment(corners[5], corners[6], thickness);
            AddSegment(corners[6], corners[7], thickness);
            AddSegment(corners[7], corners[4], thickness);
            AddSegment(corners[0], corners[4], thickness);
            AddSegment(corners[1], corners[5], thickness);
            AddSegment(corners[2], corners[6], thickness);
            AddSegment(corners[3], corners[7], thickness);
        }

        void TintEight(bool far)
        {
            if (!far || !_farPass) return;
            for (int i = 0; i < 8; i++)
            {
                _farColors.Add(_farTint);
            }
        }

        public void AddOrientedBoxFaces(Vector3 center, Vector3 size, Quaternion rotation, Vector3 originPos)
        {
            const float inset = 0.012f;
            Vector3 half = size * 0.5f;
            Vector3 right = rotation * new Vector3(half.x + inset, 0f, 0f);
            Vector3 up = rotation * new Vector3(0f, half.y + inset, 0f);
            Vector3 fwd = rotation * new Vector3(0f, 0f, half.z + inset);
            Vector3 mid = center - originPos;
            AddOrientedFace(mid + rotation * new Vector3(half.x + inset, 0f, 0f), up, fwd);
            AddOrientedFace(mid - rotation * new Vector3(half.x + inset, 0f, 0f), fwd, up);
            AddOrientedFace(mid + rotation * new Vector3(0f, half.y + inset, 0f), fwd, right);
            AddOrientedFace(mid - rotation * new Vector3(0f, half.y + inset, 0f), right, fwd);
            AddOrientedFace(mid + rotation * new Vector3(0f, 0f, half.z + inset), right, up);
            AddOrientedFace(mid - rotation * new Vector3(0f, 0f, half.z + inset), up, right);
        }

        static Vector3[] OrientedCorners(Vector3 center, Vector3 size, Quaternion rotation, Vector3 originPos)
        {
            Vector3 half = size * 0.5f;
            Vector3 local = center - originPos;
            Vector3 Corner(float x, float y, float z)
            {
                return local + rotation * new Vector3(x * half.x, y * half.y, z * half.z);
            }

            return new[]
            {
                Corner(-1f, -1f, -1f),
                Corner(1f, -1f, -1f),
                Corner(1f, -1f, 1f),
                Corner(-1f, -1f, 1f),
                Corner(-1f, 1f, -1f),
                Corner(1f, 1f, -1f),
                Corner(1f, 1f, 1f),
                Corner(-1f, 1f, 1f)
            };
        }

        void AddOrientedFace(Vector3 mid, Vector3 u, Vector3 v)
        {
            int i = Vertices.Count;
            Vertices.Add(mid - u - v);
            Vertices.Add(mid + u - v);
            Vertices.Add(mid + u + v);
            Vertices.Add(mid - u + v);
            if (WriteVertexColors)
            {
                Colors.Add(Tint);
                Colors.Add(Tint);
                Colors.Add(Tint);
                Colors.Add(Tint);
            }
            AddQuad(i, 0, 1, 2, 3);
        }

        public void AddTriangleUnity(Vector3 a, Vector3 b, Vector3 c, Color color)
        {
            int v = Vertices.Count;
            Vertices.Add(a);
            Vertices.Add(b);
            Vertices.Add(c);
            if (WriteVertexColors)
            {
                Colors.Add(color);
                Colors.Add(color);
                Colors.Add(color);
            }
            Triangles.Add(v);
            Triangles.Add(v + 1);
            Triangles.Add(v + 2);
        }

        public void AddFace(Vector3i cell, Vector3i normal, Vector3 originPos)
        {
            const float inset = 0.012f;
            float span = 0.5f + inset;
            Vector3 origin = cell.ToVector3() - originPos;
            Vector3 n = new Vector3(normal.x, normal.y, normal.z);
            Vector3 mid = origin + new Vector3(0.5f, 0.5f, 0.5f) + n * (0.5f + inset);

            Vector3 u;
            Vector3 v;
            if (normal.x != 0)
            {
                u = new Vector3(0f, span, 0f);
                v = new Vector3(0f, 0f, span);
            }
            else if (normal.y != 0)
            {
                u = new Vector3(span, 0f, 0f);
                v = new Vector3(0f, 0f, span);
            }
            else
            {
                u = new Vector3(span, 0f, 0f);
                v = new Vector3(0f, span, 0f);
            }

            if (Vector3.Dot(Vector3.Cross(u, v), n) < 0f)
            {
                Vector3 swap = u;
                u = v;
                v = swap;
            }

            int i = Vertices.Count;
            Vertices.Add(mid - u - v);
            Vertices.Add(mid + u - v);
            Vertices.Add(mid + u + v);
            Vertices.Add(mid - u + v);
            if (WriteVertexColors)
            {
                Colors.Add(Tint);
                Colors.Add(Tint);
                Colors.Add(Tint);
                Colors.Add(Tint);
            }
            AddQuad(i, 0, 1, 2, 3);
        }

        private void AddQuad(int v, int a, int b, int c, int d)
        {
            List<int> tris = _tris ?? Triangles;
            tris.Add(v + a);
            tris.Add(v + b);
            tris.Add(v + c);
            tris.Add(v + a);
            tris.Add(v + c);
            tris.Add(v + d);
        }

        public void EndFrame()
        {
            bool any = Vertices.Count > 0 || _farVertices.Count > 0 || _modelVerts.Count > 0;
            if (!any)
            {
                if (GameObject.activeSelf) GameObject.SetActive(false);
                return;
            }

            Upload(Mesh, Vertices, Triangles, Colors);
            if (_farMesh != null)
            {
                Upload(_farMesh, _farVertices, _farTriangles, _farColors);
                if (_farRenderer != null) _farRenderer.enabled = _farVertices.Count > 0;
            }
            if (_modelMesh != null)
            {
                Upload(_modelMesh, _modelVerts, _modelTris, _modelColors);
                bool show = _modelVerts.Count > 0;
                if (_modelVisible != null) _modelVisible.enabled = show;
                if (_modelHidden != null) _modelHidden.enabled = show;
            }

            if (!GameObject.activeSelf) GameObject.SetActive(true);
        }

        static void Upload(Mesh mesh, List<Vector3> vertices, List<int> triangles, List<Color> colors)
        {
            mesh.Clear();
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            if (vertices.Count == 0) return;
            mesh.SetVertices(vertices);
            if (colors.Count == vertices.Count)
            {
                mesh.SetColors(colors);
            }
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(2000f, 2000f, 2000f));
        }

        public void Hide()
        {
            if (GameObject != null && GameObject.activeSelf)
            {
                GameObject.SetActive(false);
            }
        }
    }
}
