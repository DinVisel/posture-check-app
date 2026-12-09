using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace PostureCheck
{
    /// <summary>
    /// A still picture of one position (front stance, side stance, a guided pose) with the body points at
    /// that moment, for the parent result screen. Kept in GPU memory only: never saved or sent, and released
    /// with <see cref="Release"/> when the check ends.
    /// </summary>
    public sealed class PositionSnapshot
    {
        public enum Kind { Front, Side, Pose, Walk }

        /// <summary>How one limb of a guided pose compared with its target when the picture was taken.</summary>
        public struct SegmentCheck
        {
            /// <summary>Segment id as in config.json, e.g. "leftUpperArm".</summary>
            public string segment;
            /// <summary>Degrees from hanging down; NaN when the limb was not visible.</summary>
            public float angle;
            public float target;
            public bool ok;
        }

        /// <summary>Longest side of the stored picture, pixels (enough for full screen, small in memory).</summary>
        const int MaxSize = 960;

        public Kind kind;
        /// <summary>Caption shown under the picture (already resolved text).</summary>
        public string caption;
        /// <summary>For poses: whether it was held.</summary>
        public bool held = true;
        /// <summary>Upright, unmirrored copy of the camera frame.</summary>
        public RenderTexture image;
        /// <summary>Body points, 0..1 of the picture (y up), indexed by <see cref="BodyPoint"/>.</summary>
        public Vector2[] points;
        public bool[] visible;
        /// <summary>True when the live view was mirrored; the picture is shown the same way.</summary>
        public bool mirrored;
        /// <summary>Side view: the points on the side facing the camera.</summary>
        public BodyPoint nearEar, nearShoulder, nearHip;
        /// <summary>Guided poses: which pose, how long it took (active seconds), and each target limb.</summary>
        public AppConfig.PoseSettings pose;
        public float poseSeconds;
        public SegmentCheck[] segments = System.Array.Empty<SegmentCheck>();

        /// <summary>Copies the current frame and pose; null if there is no frame or no pose.</summary>
        public static PositionSnapshot Capture(FrontCamera camera, Measure measure, Kind kind, string caption, bool held = true)
        {
            var frame = camera != null ? camera.Frame : null;
            var pose = measure != null ? measure.Pose : null;
            if (frame == null || pose == null || !pose.HasPose) return null;

            float k = Mathf.Min(1f, MaxSize / (float)Mathf.Max(frame.width, frame.height));
            int w = Mathf.Max(1, Mathf.RoundToInt(frame.width * k));
            int h = Mathf.Max(1, Mathf.RoundToInt(frame.height * k));
            var rt = new RenderTexture(w, h, 0, GraphicsFormat.R8G8B8A8_SRGB) { name = "PositionSnapshot" };
            rt.Create();
            Graphics.Blit(frame, rt);

            float minVis = AppConfig.Current.thresholds.minVisibility;
            var size = new Vector2(frame.width, frame.height);
            int n = pose.Landmarks.Length;
            var snap = new PositionSnapshot
            {
                kind = kind,
                caption = caption,
                held = held,
                image = rt,
                points = new Vector2[n],
                visible = new bool[n],
                mirrored = camera.MirrorDisplay,
                nearEar = measure.NearEar,
                nearShoulder = measure.NearShoulder,
                nearHip = measure.NearHip,
            };
            for (int i = 0; i < n; i++)
            {
                var lm = pose.Landmarks[i];
                snap.points[i] = new Vector2(lm.position.x / size.x, lm.position.y / size.y);
                snap.visible[i] = lm.visibility >= minVis;
            }
            return snap;
        }

        public Vector2 this[BodyPoint p] => points[(int)p];
        public bool Visible(BodyPoint p) => visible[(int)p];

        public void Release()
        {
            if (image == null) return;
            image.Release();
            Object.Destroy(image);
            image = null;
        }
    }
}
