using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace PostureCheck
{
    /// <summary>
    /// Draws a <see cref="PositionSnapshot"/>: the picture cropped around the body (shown mirrored like the
    /// live view) with the posture lines on top. Lines of flagged signs are drawn in the out-of-range colour;
    /// faint white lines show level and upright for comparison.
    /// </summary>
    public static class SnapshotView
    {
        /// <summary>Builds the view inside <paramref name="parent"/>, filling <paramref name="size"/> (centred).</summary>
        public static RectTransform Build(Transform parent, PositionSnapshot snap, Vector2 size, ICollection<ResultLogic.Sign> flagged)
        {
            var root = new GameObject("Snapshot", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
            root.SetParent(parent, false);
            Ui.Place(root, new Vector2(0.5f, 0.5f), size);

            var img = new GameObject("Picture", typeof(RawImage)).GetComponent<RawImage>();
            img.transform.SetParent(root, false);
            img.raycastTarget = false;
            img.texture = snap.image;
            Ui.Place(img.rectTransform, new Vector2(0.5f, 0.5f), size);

            var crop = Crop(snap, size.x / size.y);
            img.uvRect = snap.mirrored ? new Rect(crop.xMax, crop.y, -crop.width, crop.height) : crop;

            var cfg = AppConfig.Current;
            var ok = cfg.PostureLineColor;
            var bad = cfg.PostureLineOutOfRangeColor;
            var guide = new Color(1f, 1f, 1f, 0.55f);
            float thick = Mathf.Max(4f, size.x * 0.012f);
            bool Flag(ResultLogic.Sign s) => flagged != null && flagged.Contains(s);

            Vector2 P(BodyPoint p)
            {
                var n = snap[p];
                float u = (n.x - crop.x) / crop.width;
                if (snap.mirrored) u = 1f - u;
                float v = (n.y - crop.y) / crop.height;
                return new Vector2((u - 0.5f) * size.x, (v - 0.5f) * size.y);
            }
            void Seg(BodyPoint a, BodyPoint b, Color c)
            {
                if (snap.Visible(a) && snap.Visible(b)) Line(root, P(a), P(b), c, thick);
            }
            void Dot(BodyPoint a, Color c)
            {
                if (snap.Visible(a)) Ui.Panel(root, "Joint", new Vector2(0.5f, 0.5f), Vector2.one * thick * 2.2f, c, rounded: true)
                                        .rectTransform.anchoredPosition = P(a);
            }
            // A faint level line through the middle of a pair, as long as the pair.
            void Level(BodyPoint a, BodyPoint b)
            {
                if (!snap.Visible(a) || !snap.Visible(b)) return;
                var m = (P(a) + P(b)) * 0.5f;
                float half = (P(a) - P(b)).magnitude * 0.6f;
                Line(root, m - new Vector2(half, 0f), m + new Vector2(half, 0f), guide, thick * 0.5f);
            }

            switch (snap.kind)
            {
                case PositionSnapshot.Kind.Front:
                {
                    var knees = Flag(ResultLogic.Sign.Knees) ? bad : ok;
                    Level(BodyPoint.LeftShoulder, BodyPoint.RightShoulder);
                    Level(BodyPoint.LeftHip, BodyPoint.RightHip);
                    Seg(BodyPoint.LeftHip, BodyPoint.LeftKnee, knees);
                    Seg(BodyPoint.LeftKnee, BodyPoint.LeftAnkle, knees);
                    Seg(BodyPoint.RightHip, BodyPoint.RightKnee, knees);
                    Seg(BodyPoint.RightKnee, BodyPoint.RightAnkle, knees);
                    Seg(BodyPoint.LeftShoulder, BodyPoint.RightShoulder, Flag(ResultLogic.Sign.ShoulderTilt) ? bad : ok);
                    Seg(BodyPoint.LeftHip, BodyPoint.RightHip, Flag(ResultLogic.Sign.HipTilt) ? bad : ok);
                    foreach (var j in new[] { BodyPoint.LeftShoulder, BodyPoint.RightShoulder, BodyPoint.LeftHip, BodyPoint.RightHip,
                                              BodyPoint.LeftKnee, BodyPoint.RightKnee, BodyPoint.LeftAnkle, BodyPoint.RightAnkle })
                        Dot(j, Color.white);
                    break;
                }
                case PositionSnapshot.Kind.Side:
                {
                    // Upright line through the shoulder; the ear should sit near it.
                    if (snap.Visible(snap.nearShoulder))
                    {
                        var s = P(snap.nearShoulder);
                        float up = size.y * 0.22f;
                        Line(root, s - new Vector2(0f, up), s + new Vector2(0f, up), guide, thick * 0.5f);
                    }
                    Seg(snap.nearEar, snap.nearShoulder, Flag(ResultLogic.Sign.HeadForward) ? bad : ok);
                    Seg(snap.nearShoulder, snap.nearHip, ok);
                    Dot(snap.nearEar, Color.white);
                    Dot(snap.nearShoulder, Color.white);
                    Dot(snap.nearHip, Color.white);
                    break;
                }
                case PositionSnapshot.Kind.Walk:
                {
                    // Legs, and each foot from heel to toes (the foot angle).
                    var feet = Flag(ResultLogic.Sign.Feet) ? bad : ok;
                    foreach (var side in new[] { 0, 1 })
                    {
                        var hip = side == 0 ? BodyPoint.LeftHip : BodyPoint.RightHip;
                        var kn = side == 0 ? BodyPoint.LeftKnee : BodyPoint.RightKnee;
                        var an = side == 0 ? BodyPoint.LeftAnkle : BodyPoint.RightAnkle;
                        var heel = side == 0 ? BodyPoint.LeftHeel : BodyPoint.RightHeel;
                        var toe = side == 0 ? BodyPoint.LeftFootIndex : BodyPoint.RightFootIndex;
                        Seg(hip, kn, guide); Seg(kn, an, guide);
                        Seg(heel, toe, feet);
                        Dot(heel, Color.white); Dot(toe, Color.white);
                    }
                    break;
                }
                default:
                {
                    var c = snap.held ? ok : new Color(0.75f, 0.78f, 0.84f);
                    Seg(BodyPoint.LeftShoulder, BodyPoint.RightShoulder, c);
                    Seg(BodyPoint.LeftHip, BodyPoint.RightHip, c);
                    foreach (var side in new[] { 0, 1 })
                    {
                        var sh = side == 0 ? BodyPoint.LeftShoulder : BodyPoint.RightShoulder;
                        var el = side == 0 ? BodyPoint.LeftElbow : BodyPoint.RightElbow;
                        var wr = side == 0 ? BodyPoint.LeftWrist : BodyPoint.RightWrist;
                        var hip = side == 0 ? BodyPoint.LeftHip : BodyPoint.RightHip;
                        var kn = side == 0 ? BodyPoint.LeftKnee : BodyPoint.RightKnee;
                        var an = side == 0 ? BodyPoint.LeftAnkle : BodyPoint.RightAnkle;
                        Seg(sh, el, c); Seg(el, wr, c); Seg(sh, hip, c); Seg(hip, kn, c); Seg(kn, an, c);
                        foreach (var j in new[] { sh, el, wr, hip, kn, an }) Dot(j, Color.white);
                    }
                    break;
                }
            }
            return root;
        }

        /// <summary>
        /// The part of the picture to show: the visible body points with some room around them, widened or
        /// heightened to the view's aspect, kept inside the picture.
        /// </summary>
        static Rect Crop(PositionSnapshot snap, float viewAspect)
        {
            float imgAspect = snap.image != null ? snap.image.width / (float)snap.image.height : 9f / 16f;
            Vector2 min = new(float.MaxValue, float.MaxValue), max = new(float.MinValue, float.MinValue);
            for (int i = 0; i < snap.points.Length; i++)
            {
                if (!snap.visible[i]) continue;
                min = Vector2.Min(min, snap.points[i]);
                max = Vector2.Max(max, snap.points[i]);
            }
            if (min.x > max.x) return new Rect(0f, 0f, 1f, 1f); // no points: whole picture

            // Room around the body: more above (the points stop at the eyes and ears).
            float bodyH = Mathf.Max(0.05f, max.y - min.y);
            min.y -= bodyH * 0.06f;
            max.y += bodyH * 0.16f;
            float padX = (max.x - min.x) * 0.15f + 0.03f;
            min.x -= padX;
            max.x += padX;

            // In normalized units, a view aspect a needs width/height = a / imgAspect.
            float want = viewAspect / imgAspect;
            float w = max.x - min.x, h = max.y - min.y;
            if (w / h < want) w = h * want; else h = w / want;
            if (w > 1f) { w = 1f; h = w / want; }
            if (h > 1f) { h = 1f; w = h * want; }
            var c = (min + max) * 0.5f;
            float x = Mathf.Clamp(c.x - w * 0.5f, 0f, 1f - w);
            float y = Mathf.Clamp(c.y - h * 0.5f, 0f, 1f - h);
            return new Rect(x, y, w, h);
        }

        static void Line(Transform parent, Vector2 a, Vector2 b, Color color, float thickness)
        {
            var d = b - a;
            var img = Ui.Panel(parent, "Line", new Vector2(0.5f, 0.5f), new Vector2(d.magnitude, thickness), color);
            var rt = img.rectTransform;
            rt.anchoredPosition = (a + b) * 0.5f;
            rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        }
    }
}
