using UnityEngine;

// Draws the leveler's radius ring on the ground, so the player sees the area it will change.
namespace ShovelsPlus
{
    public class LevelerRadiusRing : MonoBehaviour
    {
        const int Segments = 64;
        const float Thickness = 0.22f;
        const float WallHeight = 0.3f;
        const float Lift = 0.12f;
        const int TerrainMask = 65536;
        const float FollowSmooth = 0.16f;
        const float SnapDistance = 4f;

        static LevelerRadiusRing instance;

        Mesh mesh;
        MeshRenderer ringRenderer;
        Vector3[] verts;
        float[] shownY;
        float[] yVelocity;
        Vector3 shownCenter;
        Vector3 centerVelocity;
        float shownReach;
        float reachVelocity;
        bool materialReady;
        bool hasPose;

        public static void Ensure()
        {
            if (instance != null) return;
            GameObject go = new GameObject("AGF_LevelerRadiusRing");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<LevelerRadiusRing>();
        }

        void Awake()
        {
            instance = this;
            mesh = new Mesh { name = "LevelerRadiusRing" };
            mesh.MarkDynamic();

            MeshFilter filter = gameObject.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            ringRenderer = gameObject.AddComponent<MeshRenderer>();
            ringRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ringRenderer.receiveShadows = false;
            ringRenderer.enabled = false;

            verts = new Vector3[Segments * 3];
            shownY = new float[Segments];
            yVelocity = new float[Segments];
            int[] tris = new int[Segments * 24];
            int t = 0;
            for (int i = 0; i < Segments; i++)
            {
                int n = (i + 1) % Segments;
                int bottom0 = i * 3;
                int top0 = bottom0 + 1;
                int inner0 = bottom0 + 2;
                int bottom1 = n * 3;
                int top1 = bottom1 + 1;
                int inner1 = bottom1 + 2;
                tris[t++] = bottom0;
                tris[t++] = bottom1;
                tris[t++] = top0;
                tris[t++] = top0;
                tris[t++] = bottom1;
                tris[t++] = top1;
                tris[t++] = top0;
                tris[t++] = top1;
                tris[t++] = inner0;
                tris[t++] = inner0;
                tris[t++] = top1;
                tris[t++] = inner1;
                // Same faces reversed, so the ring shows from both sides (back faces are culled otherwise).
                tris[t++] = top0;
                tris[t++] = bottom1;
                tris[t++] = bottom0;
                tris[t++] = top1;
                tris[t++] = bottom1;
                tris[t++] = top0;
                tris[t++] = inner0;
                tris[t++] = top1;
                tris[t++] = top0;
                tris[t++] = inner1;
                tris[t++] = top1;
                tris[t++] = inner0;
            }
            mesh.vertices = verts;
            mesh.triangles = tris;
        }

        void LateUpdate()
        {
            EntityPlayerLocal player = GameManager.Instance?.World?.GetPrimaryPlayer();
            ItemClass item = player?.inventory?.holdingItem;
            ItemValue held = player?.inventory?.holdingItemItemValue;
            if (player == null || !AGFLevelerAction.IsLevelerTool(item) || !AGFLevelerAction.IsSculpting(held))
            {
                Hide();
                return;
            }

            LevelerMode mode = AGFLevelerAction.GetMode(held);
            if (!AGFLevelerAction.TryResolveAim(player, mode, out Vector3i block, out int approxY))
            {
                Hide();
                return;
            }

            if (!materialReady && !TryCreateMaterial())
            {
                Hide();
                return;
            }

            int ringRadius = mode == LevelerMode.Flushing
                ? AGFLevelerAction.GetFlushRadius(item)
                : AGFLevelerAction.GetToolBrushRadius(item);
            Draw(block, ringRadius, approxY);
        }

        void Draw(Vector3i block, int radius, int approxY)
        {
            Vector3 target = new Vector3(block.x + 0.5f, approxY + 0.5f, block.z + 0.5f);
            float targetReach = radius + 0.5f;
            float step = Vector2.Distance(new Vector2(shownCenter.x, shownCenter.z), new Vector2(target.x, target.z));
            bool snap = !hasPose || step > SnapDistance;
            if (snap)
            {
                shownCenter = target;
                shownReach = targetReach;
                centerVelocity = Vector3.zero;
                reachVelocity = 0f;
                hasPose = true;
            }
            else
            {
                shownCenter = Vector3.SmoothDamp(shownCenter, target, ref centerVelocity, FollowSmooth);
                shownReach = Mathf.SmoothDamp(shownReach, targetReach, ref reachVelocity, FollowSmooth);
            }

            float outer = shownReach;
            float inner = Mathf.Max(0.05f, shownReach - Thickness);
            float cx = shownCenter.x;
            float cz = shownCenter.z;
            float hint = shownCenter.y;
            Vector3 origin = Origin.position;

            for (int i = 0; i < Segments; i++)
            {
                float u = (i / (float)Segments) * 4f;
                SquareEdge(outer, u, out float ox, out float oz);
                SquareEdge(inner, u, out float ix, out float iz);
                float yTarget = SampleSurfaceY(cx + ox, cz + oz, hint) + Lift;
                float y = snap ? yTarget : Mathf.SmoothDamp(shownY[i], yTarget, ref yVelocity[i], FollowSmooth);
                shownY[i] = y;
                if (snap) yVelocity[i] = 0f;
                int v = i * 3;
                verts[v] = new Vector3(cx + ox, y, cz + oz) - origin;
                verts[v + 1] = new Vector3(cx + ox, y + WallHeight, cz + oz) - origin;
                verts[v + 2] = new Vector3(cx + ix, y + WallHeight, cz + iz) - origin;
            }

            mesh.vertices = verts;
            mesh.RecalculateBounds();
            ringRenderer.enabled = true;
        }

        static void SquareEdge(float half, float u, out float x, out float z)
        {
            float side = Mathf.Floor(u);
            float f = u - side;
            if (side < 1f)
            {
                x = Mathf.Lerp(-half, half, f);
                z = -half;
                return;
            }
            if (side < 2f)
            {
                x = half;
                z = Mathf.Lerp(-half, half, f);
                return;
            }
            if (side < 3f)
            {
                x = Mathf.Lerp(half, -half, f);
                z = half;
                return;
            }
            x = -half;
            z = Mathf.Lerp(half, -half, f);
        }

        static float SampleSurfaceY(float worldX, float worldZ, float hintY)
        {
            Vector3 start = new Vector3(worldX, hintY + 2.5f, worldZ) - Origin.position;
            RaycastHit hit;
            if (Physics.Raycast(start, Vector3.down, out hit, 16f, TerrainMask))
            {
                return hit.point.y + Origin.position.y;
            }
            return hintY;
        }

        bool TryCreateMaterial()
        {
            Material master = Resources.Load<Material>("Materials/SleeperVolumeFrame");
            Material mat = master != null ? Instantiate(master) : null;
            if (mat == null)
            {
                Shader shader = Resources.Load<Shader>("Shaders/SelectionBox")
                    ?? Shader.Find("Game/UI/Sleeper")
                    ?? Shader.Find("Unlit/Color")
                    ?? Shader.Find("Sprites/Default");
                if (shader != null)
                {
                    mat = new Material(shader);
                }
            }
            if (mat == null) return false;

            Color color = new Color(0.2f, 1f, 0.65f, 1f);
            mat.SetInt("_ZTest", 4);
            mat.SetInt("_ZWrite", 0);
            mat.SetInt("_Cull", 0);
            if (mat.HasProperty("_Color"))
            {
                mat.SetColor("_Color", color);
            }
            mat.color = color;
            mat.renderQueue = 4000;
            ringRenderer.material = mat;
            materialReady = true;
            return true;
        }

        void Hide()
        {
            hasPose = false;
            centerVelocity = Vector3.zero;
            reachVelocity = 0f;
            if (ringRenderer != null)
            {
                ringRenderer.enabled = false;
            }
        }
    }
}
