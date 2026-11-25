using UnityEngine;
using UnityEngine.XR.ARFoundation;

namespace PostureCheck
{
    /// <summary>
    /// The look of one detected plane during the floor scan: a mesh of the plane's outline with soft,
    /// faded edges, drawn with the ScanSurface shader (animated squares). Added to AR Foundation's plane
    /// prefab by <see cref="FloorScanner"/>, which decides with <see cref="Show"/> which planes count as floor.
    /// </summary>
    [RequireComponent(typeof(ARPlane), typeof(MeshFilter), typeof(MeshRenderer))]
    public class ScanSurface : MonoBehaviour
    {
        /// <summary>Width of the faded edge, metres.</summary>
        const float Feather = 0.12f;
        const float FadeSeconds = 0.35f;

        static readonly int s_Fade = Shader.PropertyToID("_Fade");
        static readonly int s_Born = Shader.PropertyToID("_Born");

        ARPlane m_Plane;
        Mesh m_Mesh;
        MeshRenderer m_Renderer;
        MaterialPropertyBlock m_Block;
        float m_Born = -1f, m_Visible;

        /// <summary>Set each frame by the scanner: true for floor planes, false for tables, sofas and lost planes.</summary>
        public bool Show { get; set; }

        void Awake()
        {
            m_Plane = GetComponent<ARPlane>();
            m_Renderer = GetComponent<MeshRenderer>();
            m_Renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            m_Renderer.receiveShadows = false;
            m_Mesh = new Mesh { name = "ScanSurface" };
            m_Mesh.MarkDynamic();
            GetComponent<MeshFilter>().sharedMesh = m_Mesh;
            m_Block = new MaterialPropertyBlock();
            m_Renderer.enabled = false;
        }

        void OnEnable() => m_Plane.boundaryChanged += OnBoundaryChanged;
        void OnDisable() => m_Plane.boundaryChanged -= OnBoundaryChanged;
        void OnDestroy() => Destroy(m_Mesh);

        void OnBoundaryChanged(ARPlaneBoundaryChangedEventArgs args) => Rebuild();

        /// <summary>
        /// Centre fan (full colour) + inner ring (full colour) + outer ring on the outline (transparent),
        /// so the squares fade out towards the plane's edge instead of ending in a hard line.
        /// </summary>
        void Rebuild()
        {
            var boundary = m_Plane.boundary;
            int n = boundary.Length;
            if (n < 3)
            {
                m_Mesh.Clear();
                return;
            }

            var c = Vector2.zero;
            for (int i = 0; i < n; i++) c += boundary[i];
            c /= n;

            var verts = new Vector3[1 + 2 * n];
            var colors = new Color32[verts.Length];
            var tris = new int[n * 9];
            verts[0] = new Vector3(c.x, 0f, c.y);
            colors[0] = new Color32(255, 255, 255, 255);
            for (int i = 0; i < n; i++)
            {
                var b = boundary[i];
                var d = b - c;
                float len = d.magnitude;
                var inner = len > 1e-4f ? c + d * Mathf.Max(0f, 1f - Feather / len) : c;
                verts[1 + i] = new Vector3(inner.x, 0f, inner.y);
                verts[1 + n + i] = new Vector3(b.x, 0f, b.y);
                colors[1 + i] = new Color32(255, 255, 255, 255);
                colors[1 + n + i] = new Color32(255, 255, 255, 0);
            }
            for (int i = 0, t = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                int ii = 1 + i, ij = 1 + j, oi = 1 + n + i, oj = 1 + n + j;
                tris[t++] = 0; tris[t++] = ii; tris[t++] = ij;
                tris[t++] = ii; tris[t++] = oi; tris[t++] = oj;
                tris[t++] = ii; tris[t++] = oj; tris[t++] = ij;
            }

            m_Mesh.Clear();
            m_Mesh.vertices = verts;
            m_Mesh.colors32 = colors;
            m_Mesh.triangles = tris;
            m_Mesh.RecalculateBounds();
        }

        void Update()
        {
            bool show = Show && m_Mesh.vertexCount > 0;
            if (show && m_Born < 0f) m_Born = Time.timeSinceLevelLoad; // starts the pop-in the first time it is shown
            m_Visible = Mathf.MoveTowards(m_Visible, show ? 1f : 0f, Time.deltaTime / FadeSeconds);
            m_Renderer.enabled = m_Visible > 0.001f;
            if (!m_Renderer.enabled) return;

            m_Renderer.GetPropertyBlock(m_Block);
            m_Block.SetFloat(s_Fade, Mathf.SmoothStep(0f, 1f, m_Visible));
            m_Block.SetFloat(s_Born, m_Born);
            m_Renderer.SetPropertyBlock(m_Block);
        }
    }
}
