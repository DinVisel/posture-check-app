using UnityEngine;
using UnityEngine.UI;

namespace PostureCheck
{
    /// <summary>
    /// The mascot: an image in the top-left corner with a speech bubble. It has a mood (idle, copying, happy,
    /// waving), each with its own image from config "assets" (falls back to the idle image), and while copying
    /// it mirrors the child's live shoulder and hip tilt.
    /// Placeholder until the design team's rigged mascot arrives: the image is cut at the waist, the top half
    /// tilts with the shoulders and the bottom half with the hips; waving rocks and happy bounces.
    /// </summary>
    public class Mascot : MonoBehaviour
    {
        public enum Mood { Idle, Copying, Happy, Waving }

        const float Size = 260f;
        /// <summary>Gap from the top of the screen (reference pixels), clear of the status bar and notch.</summary>
        const float TopMargin = 90f;

        Canvas m_Canvas;
        RectTransform m_Body;
        RawImage m_Top, m_Bottom;
        Image m_Bubble;
        Text m_Text;
        string m_Line;

        Texture2D m_Idle;
        readonly Texture2D[] m_MoodImages = new Texture2D[4];
        float m_TopDeg, m_BottomDeg, m_MoodTime;

        public Mood Current { get; private set; } = Mood.Idle;

        /// <summary>Set by the flow while the mascot should copy the child; null = stand straight.</summary>
        public Measure CopyFrom { get; set; }
        /// <summary>True when the camera image is shown mirrored, so the mascot copies like a mirror too.</summary>
        public bool CopyMirrored { get; set; } = true;

        void Awake()
        {
            m_Canvas = Ui.Canvas("MascotCanvas", transform, 30);
            var root = m_Canvas.transform;

            var assets = AppConfig.Current.assets;
            m_Idle = AppConfig.LoadContentImage(assets.mascotIdle);
            m_MoodImages[(int)Mood.Idle] = m_Idle;
            m_MoodImages[(int)Mood.Copying] = AppConfig.LoadContentImage(assets.mascotCopying) ?? m_Idle;
            m_MoodImages[(int)Mood.Happy] = AppConfig.LoadContentImage(assets.mascotHappy) ?? m_Idle;
            m_MoodImages[(int)Mood.Waving] = AppConfig.LoadContentImage(assets.mascotWaving) ?? m_Idle;

            var bodyGo = new GameObject("MascotBody", typeof(RectTransform));
            bodyGo.transform.SetParent(root, false);
            m_Body = (RectTransform)bodyGo.transform;
            m_Body.anchorMin = m_Body.anchorMax = new Vector2(0f, 1f); // top-left corner
            m_Body.pivot = new Vector2(0.5f, 0f); // rock and bounce around the feet
            m_Body.anchoredPosition = BodyPosition(0f);
            m_Body.sizeDelta = new Vector2(Size, Size);

            // Both halves hinge at the waist (the middle of the image).
            m_Top = Half("Top", new Rect(0f, 0.5f, 1f, 0.5f), pivotY: 0f);
            m_Bottom = Half("Bottom", new Rect(0f, 0f, 1f, 0.5f), pivotY: 1f);

            m_Bubble = Ui.Panel(root, "Bubble", new Vector2(0f, 1f), new Vector2(700, 200), new Color(1f, 1f, 1f, 0.92f));
            var b = m_Bubble.rectTransform;
            b.pivot = new Vector2(0f, 0.5f);
            b.anchoredPosition = new Vector2(310, -TopMargin - Size / 2); // level with the mascot's middle
            m_Text = Ui.Text(b, "Line", new Vector2(0.5f, 0.5f), new Vector2(660, 180), 50);
            m_Text.color = Color.black;

            SetMood(Mood.Idle);
            Say(null);
        }

        RawImage Half(string name, Rect uv, float pivotY)
        {
            var go = new GameObject(name, typeof(RawImage));
            go.transform.SetParent(m_Body, false);
            var img = go.GetComponent<RawImage>();
            img.uvRect = uv;
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, pivotY);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(Size, Size / 2);
            return img;
        }

        /// <summary>Changes the mascot's image and animation.</summary>
        public void SetMood(Mood mood)
        {
            if (mood != Current) m_MoodTime = 0f;
            Current = mood;
            var tex = m_MoodImages[(int)mood];
            m_Top.texture = m_Bottom.texture = tex;
            m_Top.enabled = m_Bottom.enabled = tex != null;
        }

        void Update()
        {
            m_MoodTime += Time.deltaTime;
            var cfg = AppConfig.Current.mascot;

            // Copy the child's tilt, exaggerated a little so small tilts show; ease back to straight otherwise.
            float topTarget = 0f, bottomTarget = 0f;
            if (Current == Mood.Copying && CopyFrom != null)
            {
                // Tilt is positive when the child's left side is higher. Mirrored, their left is on the
                // screen's left, and raising the left side of a UI element means turning it clockwise (-z).
                float sign = CopyMirrored ? -1f : 1f;
                if (CopyFrom.Shoulders.Valid) topTarget = Copy(CopyFrom.Shoulders.Deg, cfg) * sign;
                if (CopyFrom.Hips.Valid) bottomTarget = Copy(CopyFrom.Hips.Deg, cfg) * sign;
            }
            float k = cfg.copyFollowSeconds <= 0f ? 1f : 1f - Mathf.Exp(-Time.deltaTime / cfg.copyFollowSeconds);
            m_TopDeg = Mathf.Lerp(m_TopDeg, topTarget, k);
            m_BottomDeg = Mathf.Lerp(m_BottomDeg, bottomTarget, k);
            m_Top.rectTransform.localRotation = Quaternion.Euler(0f, 0f, m_TopDeg);
            m_Bottom.rectTransform.localRotation = Quaternion.Euler(0f, 0f, m_BottomDeg);

            // Placeholder mood animations on the whole body.
            float rock = Current == Mood.Waving ? Mathf.Sin(m_MoodTime * 6f) * 6f : 0f;
            float hop = Current == Mood.Happy ? Mathf.Abs(Mathf.Sin(m_MoodTime * 7f)) * 18f : 0f;
            m_Body.localRotation = Quaternion.Euler(0f, 0f, rock);
            m_Body.anchoredPosition = BodyPosition(hop);
        }

        /// <summary>Where the mascot's feet go: under the top margin, lifted by <paramref name="hop"/>.</summary>
        static Vector2 BodyPosition(float hop) => new(30 + Size / 2, -TopMargin - Size + hop);

        static float Copy(float deg, AppConfig.MascotSettings cfg) =>
            Mathf.Clamp(deg * cfg.copyGain, -cfg.copyMaxDeg, cfg.copyMaxDeg);

        /// <summary>Shows a line in the speech bubble; null or empty hides the bubble.</summary>
        public void Say(string line)
        {
            if (line == m_Line) return;
            m_Line = line;
            bool show = !string.IsNullOrEmpty(line);
            m_Bubble.gameObject.SetActive(show);
            if (show) m_Text.text = line;
        }

        /// <summary>Shows or hides the whole mascot (image and bubble).</summary>
        public void SetVisible(bool visible) => m_Canvas.gameObject.SetActive(visible);
    }
}
