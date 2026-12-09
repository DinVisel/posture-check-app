using UnityEngine;
using UnityEngine.UI;

namespace PostureCheck
{
    /// <summary>
    /// A small looping stick-figure animation for a sign's learn-more sheet: the body part moves from level / straight
    /// to tilted / bent and back. A faint guide shows level or upright; the moving line turns orange past the app's
    /// limit, so the parent sees what the check looks for.
    /// </summary>
    public class PostureFigure : MonoBehaviour
    {
        const float Period = 3.2f; // seconds for one there-and-back

        ResultLogic.Sign m_Sign;
        RectTransform m_Root;
        Vector2 m_Size;
        float m_Time;
        Color m_Ok, m_Bad, m_Body, m_Guide;
        float m_Thick;
        Image[] m_Lines = new Image[0];
        Image[] m_Dots = new Image[0];
        int m_Line, m_Dot;
        static Sprite s_Disc;

        /// <summary>Adds the animation, filling <paramref name="size"/> inside <paramref name="parent"/>.</summary>
        public static PostureFigure Create(Transform parent, ResultLogic.Sign sign, Vector2 size)
        {
            var go = new GameObject("PostureFigure", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = size;
            var le = go.AddComponent<LayoutElement>(); // keeps its height inside a vertical list
            le.preferredHeight = size.y;
            le.minHeight = size.y;
            var f = go.AddComponent<PostureFigure>();
            f.m_Sign = sign;
            f.m_Root = rt;
            f.m_Size = size;
            var cfg = AppConfig.Current;
            f.m_Ok = Ui.Theme.Teal600;
            f.m_Bad = cfg.PostureLineOutOfRangeColor;
            f.m_Body = Ui.Theme.Navy700;
            f.m_Guide = Ui.Theme.A(Ui.Theme.Slate400, 0.8f);
            f.m_Thick = Mathf.Max(6f, size.y * 0.035f);
            if (s_Disc == null) s_Disc = PoseGuide.CreateRingSprite(128, 1f);
            f.Draw();
            return f;
        }

        void Update()
        {
            m_Time += Time.deltaTime;
            Draw();
        }

        /// <summary>0 → 1 → 0 with gentle stops at both ends.</summary>
        float Wave() => 0.5f - 0.5f * Mathf.Cos(m_Time * 2f * Mathf.PI / Period);

        void Draw()
        {
            m_Line = m_Dot = 0;
            var t = AppConfig.Current.thresholds;
            float w = Wave();
            switch (m_Sign)
            {
                case ResultLogic.Sign.ShoulderTilt: FrontBody(tiltShoulders: w * 12f, tiltHips: 0f, knee: 0f, t.shoulderTiltDeg, 0f); break;
                case ResultLogic.Sign.HipTilt: FrontBody(tiltShoulders: 0f, tiltHips: w * 12f, knee: 0f, 0f, t.hipTiltDeg); break;
                case ResultLogic.Sign.Knees:
                {
                    // Knees swing from bowed out, through straight, to knocked in, and back.
                    float k = Mathf.Sin(m_Time * 2f * Mathf.PI / (Period * 1.5f)) * 16f;
                    FrontBody(0f, 0f, k, 0f, 0f);
                    break;
                }
                case ResultLogic.Sign.HeadForward: SideBody(w * 35f, t.headForwardMaxDeg); break;
                default: Feet(Mathf.Sin(m_Time * 2f * Mathf.PI / (Period * 1.5f)) * 30f, t); break;
            }
            for (int i = m_Line; i < m_Lines.Length; i++) m_Lines[i].enabled = false;
            for (int i = m_Dot; i < m_Dots.Length; i++) m_Dots[i].enabled = false;
        }

        /// <summary>Front view. Tilts in degrees (positive = the figure's left side up); knee: + = knees in.</summary>
        void FrontBody(float tiltShoulders, float tiltHips, float knee, float shoulderLimit, float hipLimit)
        {
            float h = m_Size.y, u = h / 10f; // body units
            var neck = new Vector2(0f, 2.6f * u);
            var pelvis = new Vector2(0f, -0.6f * u);
            var sh = Rot(new Vector2(1.4f * u, 0f), tiltShoulders);
            var hp = Rot(new Vector2(0.8f * u, 0f), tiltHips);
            Vector2 ls = neck + sh, rs = neck - sh, lh = pelvis + hp, rh = pelvis - hp;

            // Level guides behind the shoulder and hip lines.
            Guide(neck - new Vector2(2f * u, 0f), neck + new Vector2(2f * u, 0f));
            Guide(pelvis - new Vector2(1.4f * u, 0f), pelvis + new Vector2(1.4f * u, 0f));

            Dot(neck + new Vector2(0f, 1.1f * u), 1.6f * u, m_Body); // head
            Line(neck + new Vector2(0f, 0.3f * u), neck, m_Body);
            Line(neck, pelvis, m_Body);
            // Arms hang from the shoulders.
            Line(ls, ls + new Vector2(0.25f * u, -3f * u), m_Body);
            Line(rs, rs + new Vector2(-0.25f * u, -3f * u), m_Body);

            bool shoulderBad = shoulderLimit > 0f && Mathf.Abs(tiltShoulders) > shoulderLimit;
            bool hipBad = hipLimit > 0f && Mathf.Abs(tiltHips) > hipLimit;
            Line(ls, rs, m_Sign == ResultLogic.Sign.ShoulderTilt ? (shoulderBad ? m_Bad : m_Ok) : m_Body);
            Line(lh, rh, m_Sign == ResultLogic.Sign.HipTilt ? (hipBad ? m_Bad : m_Ok) : m_Body);

            // Legs: hip → knee → ankle; the knee moves in (+) or out (−).
            float legU = 2.2f * u;
            var t = AppConfig.Current.thresholds;
            bool kneeBad = m_Sign == ResultLogic.Sign.Knees && (knee > t.kneeMaxDeg || knee < t.kneeMinDeg);
            var legColor = m_Sign == ResultLogic.Sign.Knees ? (kneeBad ? m_Bad : m_Ok) : m_Body;
            foreach (int side in new[] { 1, -1 })
            {
                var hip = side > 0 ? lh : rh;
                var ankle = new Vector2(side * 0.8f * u, pelvis.y - 2f * legU);
                var mid = (hip + ankle) * 0.5f;
                var kneeAt = mid - new Vector2(side * Mathf.Tan(knee * Mathf.Deg2Rad) * legU, 0f);
                if (m_Sign == ResultLogic.Sign.Knees) Guide(hip, ankle);
                Line(hip, kneeAt, legColor);
                Line(kneeAt, ankle, legColor);
                Dot(kneeAt, m_Thick * 2f, Color.white);
                Line(ankle, ankle + new Vector2(side * 0.5f * u, 0f), m_Body);
            }
        }

        /// <summary>Side view facing right: the head leans forward from above the shoulder by <paramref name="lean"/> degrees.</summary>
        void SideBody(float lean, float limit)
        {
            float h = m_Size.y, u = h / 10f;
            var shoulder = new Vector2(0f, 2.4f * u);
            var hip = new Vector2(-0.1f * u, -0.8f * u);
            var ear = shoulder + Rot(new Vector2(0f, 1.6f * u), -lean);
            Guide(shoulder + new Vector2(0f, -0.4f * u), shoulder + new Vector2(0f, 2.6f * u)); // upright through the shoulder
            Line(shoulder, hip, m_Body);
            Line(shoulder, shoulder + new Vector2(0.2f * u, -2.8f * u), m_Body); // arm
            Line(hip, hip + new Vector2(0.2f * u, -2.2f * u), m_Body);
            Line(hip + new Vector2(0.2f * u, -2.2f * u), hip + new Vector2(0f, -4.4f * u), m_Body);
            Line(hip + new Vector2(0f, -4.4f * u), hip + new Vector2(0.6f * u, -4.4f * u), m_Body);
            Line(shoulder, ear, lean > limit ? m_Bad : m_Ok);
            Dot(ear + Rot(new Vector2(0.15f * u, 0.3f * u), -lean), 1.6f * u, m_Body); // head
            Dot(ear, m_Thick * 2.2f, Color.white);
            Dot(shoulder, m_Thick * 2.2f, Color.white);
        }

        /// <summary>Seen from above, walking up the screen: both feet turn out (+) or in (−) by <paramref name="angle"/>.</summary>
        void Feet(float angle, AppConfig.ThresholdSettings t)
        {
            float h = m_Size.y, u = h / 10f;
            // Walking direction arrow.
            Guide(new Vector2(0f, -3.8f * u), new Vector2(0f, 3.8f * u));
            Line(new Vector2(0f, 3.8f * u), new Vector2(-0.5f * u, 3.1f * u), m_Guide);
            Line(new Vector2(0f, 3.8f * u), new Vector2(0.5f * u, 3.1f * u), m_Guide);
            bool bad = angle > t.footAngleMaxDeg || angle < t.footAngleMinDeg;
            var c = bad ? m_Bad : m_Ok;
            foreach (int side in new[] { 1, -1 })
            {
                var heel = new Vector2(side * 1.5f * u, -2.2f * u);
                var toe = heel + Rot(new Vector2(0f, 3.4f * u), -side * angle);
                Guide(heel, heel + new Vector2(0f, 3.4f * u));
                Line(heel, toe, c, m_Thick * 2.6f);
                Dot(heel, m_Thick * 2.6f, c);
                Dot(toe, m_Thick * 2.6f, c);
            }
        }

        static Vector2 Rot(Vector2 v, float deg)
        {
            float a = deg * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }

        void Guide(Vector2 a, Vector2 b) => Line(a, b, m_Guide, m_Thick * 0.45f);

        void Line(Vector2 a, Vector2 b, Color color, float width = -1f)
        {
            if (m_Line >= m_Lines.Length) System.Array.Resize(ref m_Lines, m_Line + 8);
            var img = m_Lines[m_Line];
            if (img == null)
            {
                img = m_Lines[m_Line] = Ui.Panel(m_Root, "Line", new Vector2(0.5f, 0.5f), Vector2.zero, color);
            }
            m_Line++;
            img.enabled = true;
            var d = b - a;
            var rt = img.rectTransform;
            rt.anchoredPosition = (a + b) * 0.5f;
            rt.sizeDelta = new Vector2(d.magnitude + (width < 0f ? m_Thick : width) * 0.5f, width < 0f ? m_Thick : width);
            rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            img.color = color;
        }

        void Dot(Vector2 at, float size, Color color)
        {
            if (m_Dot >= m_Dots.Length) System.Array.Resize(ref m_Dots, m_Dot + 8);
            var img = m_Dots[m_Dot];
            if (img == null)
            {
                img = m_Dots[m_Dot] = Ui.Panel(m_Root, "Dot", new Vector2(0.5f, 0.5f), Vector2.zero, color);
                img.sprite = s_Disc;
            }
            m_Dot++;
            img.enabled = true;
            img.rectTransform.anchoredPosition = at;
            img.rectTransform.sizeDelta = Vector2.one * size;
            img.color = color;
            img.transform.SetAsLastSibling(); // dots above the lines
        }
    }
}
