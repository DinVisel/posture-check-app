using UnityEngine;
using UnityEngine.UI;

namespace PostureCheck
{
    /// <summary>
    /// Debug overlay: draws all 33 landmarks and shows camera FPS, pose FPS, latency and shoulder tilt.
    /// Green = visible (above the visibility threshold), red = low visibility.
    /// Hidden by default; tap the top-right corner of the screen three times quickly to show or hide it.
    /// </summary>
    public class PoseDebugView : MonoBehaviour
    {
        /// <summary>True while the overlay is on screen; other scripts build their debug text only then.</summary>
        public static bool Shown { get; private set; }

        const int TapsToToggle = 3;
        const float TapWindowSeconds = 1.2f;
        /// <summary>The hidden tap area: this fraction of the screen's width and height at the top-right corner.</summary>
        static readonly Vector2 CornerSize = new(0.2f, 0.12f);

        [SerializeField] FrontCamera frontCamera;
        [SerializeField] PoseTracker poseTracker;
        [SerializeField] Measure measure;
        [SerializeField] PoseGuide poseGuide;
        [SerializeField] WalkCheck walkCheck;
        [Range(0, 1)] [SerializeField] float visibilityThreshold = 0.6f;
        [SerializeField] float dotSize = 16f;

        static readonly Color Visible = new(0.2f, 1f, 0.3f);
        static readonly Color Hidden = new(1f, 0.3f, 0.3f, 0.6f);

        RectTransform[] m_Dots;
        Image[] m_DotImages;
        Text m_Stats;

        int m_LastCamFrames, m_LastPoseVersion;
        float m_StatsTimer;
        float m_CamFps, m_PoseFps, m_RenderFps;
        int m_LastRenderFrame;

        GameObject m_CanvasGo;
        int m_Taps;
        float m_FirstTapTime;

        void Start()
        {
            var canvasGo = new GameObject("DebugCanvas", typeof(Canvas));
            m_CanvasGo = canvasGo;
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            m_Dots = new RectTransform[PoseTracker.LandmarkCount];
            m_DotImages = new Image[PoseTracker.LandmarkCount];
            for (int i = 0; i < m_Dots.Length; i++)
            {
                var go = new GameObject($"Landmark{i}", typeof(Image));
                go.transform.SetParent(canvasGo.transform, false);
                m_DotImages[i] = go.GetComponent<Image>();
                m_DotImages[i].raycastTarget = false;
                m_Dots[i] = m_DotImages[i].rectTransform;
                m_Dots[i].anchorMin = m_Dots[i].anchorMax = Vector2.zero; // position = screen pixels
                m_Dots[i].sizeDelta = Vector2.one * dotSize;
            }

            var textGo = new GameObject("Stats", typeof(Text));
            textGo.transform.SetParent(canvasGo.transform, false);
            m_Stats = textGo.GetComponent<Text>();
            m_Stats.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            m_Stats.fontSize = Mathf.RoundToInt(Screen.height / 45f);
            m_Stats.color = Color.yellow;
            m_Stats.raycastTarget = false;
            var rt = m_Stats.rectTransform;
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = new Vector2(1, 1);
            rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(24, -Screen.height * 0.22f); // below the mascot at the top
            rt.sizeDelta = new Vector2(-48, Screen.height * 0.45f);

            canvasGo.SetActive(false); // hidden for demos; see CheckHiddenTap
            Shown = false;
        }

        /// <summary>Three quick taps in the top-right corner show or hide the overlay.</summary>
        void CheckHiddenTap()
        {
            Vector2 pos;
            var touch = UnityEngine.InputSystem.Touchscreen.current;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (touch != null && touch.primaryTouch.press.wasPressedThisFrame) pos = touch.primaryTouch.position.ReadValue();
            else if (mouse != null && mouse.leftButton.wasPressedThisFrame) pos = mouse.position.ReadValue();
            else return;

            bool inCorner = pos.x > Screen.width * (1f - CornerSize.x) && pos.y > Screen.height * (1f - CornerSize.y);
            if (!inCorner) { m_Taps = 0; return; }

            if (m_Taps == 0 || Time.unscaledTime - m_FirstTapTime > TapWindowSeconds)
            {
                m_Taps = 0;
                m_FirstTapTime = Time.unscaledTime;
            }
            if (++m_Taps < TapsToToggle) return;
            m_Taps = 0;
            m_CanvasGo.SetActive(!m_CanvasGo.activeSelf);
            Shown = m_CanvasGo.activeSelf;
        }

        void Update()
        {
            CheckHiddenTap();
            if (!m_CanvasGo.activeSelf) return;
            UpdateStats();

            bool show = poseTracker.HasPose && frontCamera.Frame != null;
            float scale = canvasScale;
            for (int i = 0; i < m_Dots.Length; i++)
            {
                m_DotImages[i].enabled = show;
                if (!show) continue;
                var lm = poseTracker.Landmarks[i];
                m_Dots[i].anchoredPosition = frontCamera.FrameToScreen(lm.position) / scale;
                m_DotImages[i].color = lm.visibility >= visibilityThreshold ? Visible : Hidden;
            }
        }

        float canvasScale => m_Stats != null && m_Stats.canvas != null ? m_Stats.canvas.scaleFactor : 1f;

        void UpdateStats()
        {
            m_StatsTimer += Time.unscaledDeltaTime;
            if (m_StatsTimer < 0.5f) return;
            m_CamFps = (frontCamera.FrameCount - m_LastCamFrames) / m_StatsTimer;
            m_PoseFps = (poseTracker.Version - m_LastPoseVersion) / m_StatsTimer;
            m_RenderFps = (Time.frameCount - m_LastRenderFrame) / m_StatsTimer;
            m_LastRenderFrame = Time.frameCount;
            m_LastCamFrames = frontCamera.FrameCount;
            m_LastPoseVersion = poseTracker.Version;
            m_StatsTimer = 0;

            var frame = frontCamera.Frame;
            m_Stats.text =
                $"Camera: {frontCamera.State}" + (frame != null ? $" {frame.width}x{frame.height}" : "") + $"  {m_CamFps:0} fps  screen {m_RenderFps:0} fps\n" +
                $"Pose: {m_PoseFps:0} fps  latency {poseTracker.LatencyMs:0} ms  {(poseTracker.Tracking ? "tracking" : "detecting")}\n" +
                $"Detection score: {poseTracker.DetectionScore:0.00}  {(poseTracker.HasPose ? "tracking" : "no person")}\n" +
                $"GPU: {SystemInfo.graphicsDeviceType}" +
                (measure == null ? "" :
                    "\nShoulder tilt: " +(measure.Valid ? $"{measure.TiltDeg:+0.0;-0.0}°" + (measure.OutOfRange ? " OUT OF RANGE" : "") : "shoulders not visible") +
                    $"  (down from {measure.DownSource})" +
                    $"  hip: " + (measure.Hips.Valid ? $"{measure.Hips.Deg:+0.0;-0.0}°" + (measure.Hips.OutOfRange ? " OUT" : "") : "-") +
                    $"\nKnee bend L {Raw(MeasureKind.KneeLeft)}  R {Raw(MeasureKind.KneeRight)}" +
                    $"\nSide: {(measure.SideView ? "on" : "off")}, shoulder ratio {measure.ShoulderRatio:0.00}" +
                    $"{(measure.IsSideways ? " SIDEWAYS" : "")}, near {measure.NearEar}, head fwd {Raw(MeasureKind.HeadForward)}" +
                    (measure.Head.OutOfRange ? " OUT" : "") +
                    $"\nBody: {(measure.BodyInView ? "in view" : "not in view")}, hint {measure.Hint}\n{measure.BodyDebug}" +
                    SessionText()) +
                (poseGuide != null && poseGuide.Current != null
                    ? $"\n{poseGuide.DebugText}\n  matched {poseGuide.Matched}, hold {poseGuide.HoldProgress:P0}"
                    : "") +
                (walkCheck != null && walkCheck.Current != WalkCheck.Phase.Off ? $"\n{walkCheck.DebugText}" : "");
        }

        string Raw(MeasureKind kind)
        {
            return MeasureValue.Format(kind, measure.Raw[(int)kind]);
        }

        string SessionText()
        {
            var s = measure != null ? measure.Session : null;
            if (s == null) return "";
            var sb = new System.Text.StringBuilder("\nCheck: ");
            sb.Append(s.Done ? "done" : measure.SessionPaused ? "paused" :
                $"try {s.FailedTries + 1} {s.TryTime:0}s, still {s.WindowProgress:P0}");
            foreach (var kind in s.Kinds)
                sb.Append($"\n  {kind}: " + (s.Results.TryGetValue(kind, out var v) ? v.Format(kind) : "..."));
            return sb.ToString();
        }
    }
}
