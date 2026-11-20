using UnityEngine;

namespace PostureCheck
{
    /// <summary>
    /// Draws the walking check's stepping stones on the floor (step 2.6): squares on the floor plane
    /// projected like the star, so they shrink with distance. A stone turns the "ghostMatched" colour
    /// once the child has reached it. Image from config "assets.steppingStone"; a plain round stone without one.
    /// </summary>
    public class SteppingStones : MonoBehaviour
    {
        [SerializeField] FrontCamera frontCamera;
        [SerializeField] WalkCheck walk;

        Transform m_Root;
        StarGraphic[] m_Stones = System.Array.Empty<StarGraphic>();
        Texture2D m_Texture;

        void Start()
        {
            var canvasGo = new GameObject("StonesCanvas", typeof(Canvas));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 0; // with the star: above the camera image, below the posture line
            m_Root = canvasGo.transform;
            m_Texture = AppConfig.LoadContentImage(AppConfig.Current.assets.steppingStone) ?? RoundStone(128);
        }

        void LateUpdate()
        {
            var frame = frontCamera.Frame;
            bool show = walk.HasPath && walk.Current != WalkCheck.Phase.Off && frame != null &&
                        frontCamera.State == FrontCamera.CameraState.Running;
            if (!show) { SetCount(0); return; }

            var stones = walk.Stones;
            SetCount(stones.Length);
            float f = FloorMath.FocalPx(frame);
            var up = walk.Up;
            var away = -walk.PathDir; // a stone's top edge points away from the phone, like the star
            var side = Vector3.Cross(up, away);
            float half = walk.StoneSize * 0.5f;
            var cfg = AppConfig.Current;
            var idle = new Color(1f, 1f, 1f, 0.85f);

            for (int i = 0; i < stones.Length; i++)
            {
                var g = m_Stones[i];
                var c = stones[i];
                if (c.z <= 0.1f) { g.enabled = false; continue; }
                g.enabled = true;
                g.color = i < walk.StoneReached.Length && walk.StoneReached[i] ? cfg.GhostMatchedColor : idle;
                g.SetProjected((u, v) =>
                {
                    var p = c + side * ((u - 0.5f) * 2f * half) + away * ((v - 0.5f) * 2f * half);
                    if (p.z <= 0.05f) p.z = 0.05f;
                    return frontCamera.FrameToScreen(FloorMath.Project(p, frame, f));
                });
            }
        }

        void SetCount(int n)
        {
            if (m_Root == null) return;
            if (m_Stones.Length != n)
            {
                foreach (var s in m_Stones) if (s != null) Destroy(s.gameObject);
                m_Stones = new StarGraphic[n];
                for (int i = 0; i < n; i++)
                {
                    var go = new GameObject($"Stone{i}", typeof(RectTransform));
                    go.transform.SetParent(m_Root, false);
                    var g = go.AddComponent<StarGraphic>();
                    g.raycastTarget = false;
                    g.texture = m_Texture;
                    var rt = g.rectTransform;
                    rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.zero; // local coordinates = screen pixels
                    m_Stones[i] = g;
                }
            }
        }

        /// <summary>Placeholder stone: a white disc with a soft edge and a slightly darker rim.</summary>
        static Texture2D RoundStone(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "RoundStone", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r)) / r;
                float a = Mathf.Clamp01((1f - d) * 12f);
                float shade = d > 0.82f ? 0.75f : 1f;
                px[y * size + x] = new Color(shade, shade, shade, a);
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }
    }
}
