using System;
using UnityEngine;
using UnityEngine.UI;

namespace PostureCheck
{
    /// <summary>
    /// Guided poses: draws a ghost outline of the target pose on the child's own body, checks whether
    /// each limb matches it and runs a hold timer shown as a ring above the head.
    /// Angles are measured against the child's own body, not the screen: 0° = the limb hangs along the
    /// torso, 90° = straight out to the side, 180° = straight up. So a tilted phone or a child standing
    /// a little crooked does not change the result, and the mirrored image needs no special case.
    /// The ghost starts at the child's real shoulders and hips and uses limb lengths from torso length.
    /// </summary>
    public class PoseGuide : MonoBehaviour
    {
        [SerializeField] FrontCamera frontCamera;
        [SerializeField] PoseSmoother pose;
        [Tooltip("Ghost line thickness as a fraction of the screen's short side.")]
        [SerializeField] float thickness = 0.018f;
        [Tooltip("Seconds the pose may be lost before the hold timer starts again.")]
        [SerializeField] float graceSeconds = 0.8f;
        [Tooltip("Hold ring diameter as a fraction of the screen's short side.")]
        [SerializeField] float ringSize = 0.16f;

        public enum Segment { LeftUpperArm, LeftForearm, RightUpperArm, RightForearm, LeftThigh, LeftShin, RightThigh, RightShin }
        const int SegmentCount = 8;

        static readonly BodyPoint[] From =
        {
            BodyPoint.LeftShoulder, BodyPoint.LeftElbow, BodyPoint.RightShoulder, BodyPoint.RightElbow,
            BodyPoint.LeftHip, BodyPoint.LeftKnee, BodyPoint.RightHip, BodyPoint.RightKnee,
        };
        static readonly BodyPoint[] To =
        {
            BodyPoint.LeftElbow, BodyPoint.LeftWrist, BodyPoint.RightElbow, BodyPoint.RightWrist,
            BodyPoint.LeftKnee, BodyPoint.LeftAnkle, BodyPoint.RightKnee, BodyPoint.RightAnkle,
        };
        /// <summary>Ghost limb lengths as a fraction of torso length (shoulders to hips); rough body proportions.</summary>
        static readonly float[] Lengths = { 0.6f, 0.55f, 0.6f, 0.55f, 0.9f, 0.85f, 0.9f, 0.85f };

        /// <summary>The pose being shown, or null.</summary>
        public AppConfig.PoseSettings Current { get; private set; }
        /// <summary>Set by the flow: while true (child out of view or sideways) the ghost hides and the timer resets.</summary>
        public bool Paused { get; set; }
        /// <summary>Every target limb is within tolerance this frame.</summary>
        public bool Matched { get; private set; }
        /// <summary>Hold timer, 0..1.</summary>
        public float HoldProgress => Current == null ? 0f : Mathf.Clamp01(m_Hold / Mathf.Max(0.1f, Current.holdSeconds));
        /// <summary>True once the pose has been held for its hold time.</summary>
        public bool Held { get; private set; }
        /// <summary>
        /// A limb the pose needs reaches outside the camera picture (hands above or beside the frame). The pose is
        /// still judged from the rest of the limb, but the child may be asked to step back.
        /// </summary>
        public bool LimbsOutOfView { get; private set; }
        public string DebugText { get; private set; } = "";

        readonly float[] m_Target = new float[SegmentCount];
        readonly bool[] m_Checked = new bool[SegmentCount];
        readonly bool[] m_SegmentOk = new bool[SegmentCount];
        readonly float[] m_Angle = new float[SegmentCount];
        float m_Hold, m_Lost, m_Torso;
        int m_LastVersion = -1;

        Transform m_Root;
        Image[] m_Lines;
        Image m_Torso2, m_ShoulderLine, m_HipLine, m_RingBack, m_Ring;
        Sprite m_RingSprite;
        Color m_Ghost, m_GhostMatched;

        /// <summary>Starts showing a pose; the hold timer starts from zero.</summary>
        public void Begin(AppConfig.PoseSettings p)
        {
            Current = p;
            Held = false;
            Matched = false;
            m_Hold = m_Lost = 0f;
            LimbsOutOfView = false;
            for (int i = 0; i < SegmentCount; i++) m_Checked[i] = false;
            foreach (var t in p.targets ?? Array.Empty<AppConfig.PoseTarget>())
            {
                if (t == null || !Enum.TryParse(t.segment, true, out Segment s)) { Debug.LogWarning($"Pose {p.id}: unknown segment '{t?.segment}'"); continue; }
                m_Checked[(int)s] = true;
                m_Target[(int)s] = t.angleDeg;
            }
            // Limbs the pose does not name: upper arms and thighs hang down, forearms and shins continue the limb.
            for (int s = 0; s < SegmentCount; s += 2)
            {
                if (!m_Checked[s]) m_Target[s] = s >= (int)Segment.LeftThigh ? 3f : 8f;
                if (!m_Checked[s + 1]) m_Target[s + 1] = m_Target[s];
            }
        }

        /// <summary>The pose's target limbs as last measured (for the parent's picture details).</summary>
        public PositionSnapshot.SegmentCheck[] CheckedSegments()
        {
            var list = new System.Collections.Generic.List<PositionSnapshot.SegmentCheck>();
            for (int i = 0; i < SegmentCount; i++)
            {
                if (!m_Checked[i]) continue;
                var name = ((Segment)i).ToString();
                list.Add(new PositionSnapshot.SegmentCheck
                {
                    segment = char.ToLowerInvariant(name[0]) + name.Substring(1),
                    angle = m_Angle[i],
                    target = m_Target[i],
                    ok = m_SegmentOk[i],
                });
            }
            return list.ToArray();
        }

        /// <summary>Stops showing the pose.</summary>
        public void End()
        {
            Current = null;
            Matched = false;
        }

        void Start()
        {
            m_Ghost = AppConfig.Current.GhostColor;
            m_GhostMatched = AppConfig.Current.GhostMatchedColor;
            var canvasGo = new GameObject("PoseGuideCanvas", typeof(Canvas));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 12; // above the posture line, below the mascot
            m_Root = canvasGo.transform;

            m_Torso2 = NewImage("GhostTorso", null, true);
            m_ShoulderLine = NewImage("GhostShoulders", null, true);
            m_HipLine = NewImage("GhostHips", null, true);
            m_Lines = new Image[SegmentCount];
            for (int i = 0; i < SegmentCount; i++) m_Lines[i] = NewImage($"Ghost{(Segment)i}", null, true);

            m_RingSprite = CreateRingSprite(128, 0.22f);
            m_RingBack = NewImage("HoldRingBack", m_RingSprite, false);
            m_Ring = NewImage("HoldRing", m_RingSprite, false);
            m_Ring.type = Image.Type.Filled;
            m_Ring.fillMethod = Image.FillMethod.Radial360;
            m_Ring.fillOrigin = (int)Image.Origin360.Top;
            m_Ring.fillClockwise = true;
            m_Root.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            bool tracking = pose.HasPose && frontCamera.Frame != null;
            bool show = Current != null && !Paused && tracking && BodyFrame(out _, out _, out _, out _);
            m_Root.gameObject.SetActive(show);
            if (Current == null) { DebugText = ""; return; }

            if (pose.Version != m_LastVersion && tracking)
            {
                m_LastVersion = pose.Version;
                UpdateMatch();
            }
            UpdateHold();
            if (show) Draw();
        }

        /// <summary>
        /// The body's own axes on screen: <paramref name="down"/> runs from mid-shoulders to mid-hips;
        /// <paramref name="leftOut"/> points from the body's middle towards its left side (arms use the
        /// shoulders, legs the hips). False if the torso is not visible.
        /// </summary>
        bool BodyFrame(out Vector2 down, out Vector2 armLeftOut, out Vector2 legLeftOut, out float torso)
        {
            down = armLeftOut = legLeftOut = Vector2.zero;
            torso = 0f;
            float minVis = AppConfig.Current.thresholds.minVisibility;
            if (!Vis(BodyPoint.LeftShoulder, minVis) || !Vis(BodyPoint.RightShoulder, minVis) ||
                !Vis(BodyPoint.LeftHip, minVis) || !Vis(BodyPoint.RightHip, minVis)) return false;
            Vector2 ls = S(BodyPoint.LeftShoulder), rs = S(BodyPoint.RightShoulder), lh = S(BodyPoint.LeftHip), rh = S(BodyPoint.RightHip);
            var axis = (lh + rh) * 0.5f - (ls + rs) * 0.5f;
            torso = axis.magnitude;
            if (torso < 1f) return false;
            down = axis / torso;
            armLeftOut = Across(ls - rs, down);
            legLeftOut = Across(lh - rh, down);
            return armLeftOut != Vector2.zero && legLeftOut != Vector2.zero;
        }

        /// <summary>The part of <paramref name="v"/> across the body (at right angles to down), unit length.</summary>
        static Vector2 Across(Vector2 v, Vector2 down)
        {
            var across = v - Vector2.Dot(v, down) * down;
            return across.sqrMagnitude < 1f ? Vector2.zero : across.normalized;
        }

        void UpdateMatch()
        {
            Matched = false;
            if (!BodyFrame(out var down, out var armOut, out var legOut, out float torso))
            {
                DebugText = $"Pose {Current.id}: torso not visible";
                return;
            }
            m_Torso = m_Torso <= 0f ? torso : Mathf.Lerp(m_Torso, torso, 0.3f);

            float minVis = AppConfig.Current.thresholds.minVisibility;
            bool all = true, any = false;
            LimbsOutOfView = false;
            var sb = PoseDebugView.Shown ? new System.Text.StringBuilder($"Pose {Current.id}:") : null; // debug text only while shown
            for (int i = 0; i < SegmentCount; i++)
            {
                m_SegmentOk[i] = false;
                m_Angle[i] = float.NaN;
                // Arms out wide or up reach past the portrait camera picture when the whole body is in view, so the
                // hands (and for "reach up" the elbows) are often not seen. The model still predicts where they are:
                // a hidden limb is judged from that prediction, and a hidden forearm or shin whose upper part is seen
                // is left out rather than failing the pose (it was the reason a pose could never turn green).
                bool seen = Vis(From[i], minVis) && Vis(To[i], minVis);
                bool outer = (i & 1) == 1; // forearm or shin
                if (!seen && m_Checked[i]) LimbsOutOfView = true;
                if (!seen && outer && m_Checked[i] && m_Checked[i - 1] && !float.IsNaN(m_Angle[i - 1]) && SeenSegment(i - 1, minVis))
                {
                    m_SegmentOk[i] = m_SegmentOk[i - 1]; // the limb continues its seen upper part
                    m_Angle[i] = m_Angle[i - 1];
                    sb?.Append($" {(Segment)i} hidden (as upper)");
                    continue;
                }
                var v = S(To[i]) - S(From[i]);
                if (v.sqrMagnitude < 1f)
                {
                    if (m_Checked[i]) all = false;
                    continue;
                }
                var outward = Outward(i, armOut, legOut);
                m_Angle[i] = Mathf.Atan2(Vector2.Dot(v, outward), Vector2.Dot(v, down)) * Mathf.Rad2Deg;
                if (!m_Checked[i]) continue;
                any = true;
                m_SegmentOk[i] = Mathf.Abs(Mathf.DeltaAngle(m_Angle[i], m_Target[i])) <= Current.toleranceDeg;
                all &= m_SegmentOk[i];
                sb?.Append($" {(Segment)i} {m_Angle[i]:0}/{m_Target[i]:0}{(m_SegmentOk[i] ? " ok" : "")}{(seen ? "" : " (predicted)")}");
            }
            Matched = any && all;
            DebugText = sb?.ToString() ?? "";
        }

        bool SeenSegment(int i, float minVis) => Vis(From[i], minVis) && Vis(To[i], minVis);

        /// <summary>Outward direction for a segment: towards the person's left for left limbs, right for right limbs.</summary>
        static Vector2 Outward(int segment, Vector2 armLeftOut, Vector2 legLeftOut)
        {
            var s = (Segment)segment;
            bool leg = s >= Segment.LeftThigh;
            bool left = s == Segment.LeftUpperArm || s == Segment.LeftForearm || s == Segment.LeftThigh || s == Segment.LeftShin;
            var o = leg ? legLeftOut : armLeftOut;
            return left ? o : -o;
        }

        void UpdateHold()
        {
            if (Held) return;
            float dt = Time.deltaTime;
            if (Paused) { m_Hold = 0f; m_Lost = 0f; return; }
            if (Matched)
            {
                m_Hold += dt;
                m_Lost = 0f;
                if (m_Hold >= Current.holdSeconds) Held = true;
            }
            else
            {
                m_Lost += dt;
                if (m_Lost > graceSeconds) m_Hold = 0f;
            }
        }

        void Draw()
        {
            BodyFrame(out var down, out var armOut, out var legOut, out _);
            float torso = m_Torso > 0f ? m_Torso : 1f;
            float width = thickness * Mathf.Min(Screen.width, Screen.height);
            Vector2 ls = S(BodyPoint.LeftShoulder), rs = S(BodyPoint.RightShoulder), lh = S(BodyPoint.LeftHip), rh = S(BodyPoint.RightHip);
            var color = Matched ? m_GhostMatched : m_Ghost;

            Line(m_Torso2, (ls + rs) * 0.5f, (lh + rh) * 0.5f, width, color);
            Line(m_ShoulderLine, ls, rs, width, color);
            Line(m_HipLine, lh, rh, width, color);

            // Each limb: upper part from the child's real joint, lower part from the end of the ghost's upper part.
            for (int s = 0; s < SegmentCount; s += 2)
            {
                var start = S(From[s]);
                var mid = start + Direction(m_Target[s], down, Outward(s, armOut, legOut)) * Lengths[s] * torso;
                var end = mid + Direction(m_Target[s + 1], down, Outward(s + 1, armOut, legOut)) * Lengths[s + 1] * torso;
                Line(m_Lines[s], start, mid, width, m_Checked[s] && m_SegmentOk[s] ? m_GhostMatched : m_Ghost);
                Line(m_Lines[s + 1], mid, end, width, m_Checked[s + 1] && m_SegmentOk[s + 1] ? m_GhostMatched : m_Ghost);
            }

            // Hold ring above the head.
            float size = ringSize * Mathf.Min(Screen.width, Screen.height);
            var head = S(BodyPoint.Nose) - down * (0.55f * torso + size * 0.6f);
            head.x = Mathf.Clamp(head.x, size * 0.6f, Screen.width - size * 0.6f);
            head.y = Mathf.Clamp(head.y, size * 0.6f, Screen.height - size * 0.6f);
            Ring(m_RingBack, head, size, new Color(color.r, color.g, color.b, color.a * 0.3f));
            Ring(m_Ring, head, size, m_GhostMatched);
            m_Ring.fillAmount = HoldProgress;
        }

        static Vector2 Direction(float angleDeg, Vector2 down, Vector2 outward)
        {
            float a = angleDeg * Mathf.Deg2Rad;
            return down * Mathf.Cos(a) + outward * Mathf.Sin(a);
        }

        Vector2 S(BodyPoint p) => frontCamera.FrameToScreen(pose[p].position);
        bool Vis(BodyPoint p, float minVis) => pose[p].visibility >= minVis;

        static void Line(Image img, Vector2 a, Vector2 b, float width, Color color)
        {
            var d = b - a;
            var rt = img.rectTransform;
            rt.anchoredPosition = a;
            rt.sizeDelta = new Vector2(d.magnitude, width);
            rt.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            img.color = color;
        }

        static void Ring(Image img, Vector2 centre, float size, Color color)
        {
            img.rectTransform.anchoredPosition = centre;
            img.rectTransform.sizeDelta = new Vector2(size, size);
            img.color = color;
        }

        Image NewImage(string name, Sprite sprite, bool line)
        {
            var go = new GameObject(name, typeof(Image));
            go.transform.SetParent(m_Root, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = Vector2.zero; // anchoredPosition = screen pixels
            rt.pivot = line ? new Vector2(0f, 0.5f) : new Vector2(0.5f, 0.5f);
            return img;
        }

        /// <summary>A white ring; <paramref name="thicknessFraction"/> of the radius.</summary>
        internal static Sprite CreateRingSprite(int size, float thicknessFraction)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "HoldRing" };
            var px = new Color32[size * size];
            float outer = size * 0.5f, inner = outer * (1f - thicknessFraction);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(outer, outer));
                float a = Mathf.Clamp01(outer - d) * Mathf.Clamp01(d - inner); // 1-pixel soft edges
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        void OnDestroy()
        {
            if (m_RingSprite != null)
            {
                Destroy(m_RingSprite.texture);
                Destroy(m_RingSprite);
            }
        }
    }
}
