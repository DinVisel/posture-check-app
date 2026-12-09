using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace PostureCheck
{
    /// <summary>
    /// The details under a position picture on the parent screen: for each value measured in that position, the
    /// value, whether it is in the expected range, the range, what it means and where the limit comes from; for a
    /// guided pose, whether it was held and how each arm and leg compared with the target.
    /// </summary>
    public static class MeasureDetails
    {
        static string L(string key) => AppConfig.Current.Line(key);

        /// <summary>The values measured in a position.</summary>
        public static MeasureKind[] KindsFor(PositionSnapshot.Kind kind) => kind switch
        {
            PositionSnapshot.Kind.Front => new[] { MeasureKind.ShoulderTilt, MeasureKind.HipTilt, MeasureKind.KneeLeft, MeasureKind.KneeRight },
            PositionSnapshot.Kind.Side => new[] { MeasureKind.HeadForward },
            PositionSnapshot.Kind.Walk => new[] { MeasureKind.FootLeft, MeasureKind.FootRight },
            _ => System.Array.Empty<MeasureKind>(),
        };

        /// <summary>Adds the rows for <paramref name="snap"/> to a <see cref="Ui.VerticalList"/>.</summary>
        public static void Build(RectTransform list, PositionSnapshot snap, IReadOnlyDictionary<MeasureKind, MeasureValue> values)
        {
            Ui.ListText(list, L("detail.title"), 44, Ui.Theme.Navy900, heavy: true);
            if (snap.kind == PositionSnapshot.Kind.Pose)
            {
                AddPose(list, snap);
                return;
            }
            foreach (var kind in KindsFor(snap.kind))
                AddValue(list, kind, values != null && values.TryGetValue(kind, out var v) ? v : MeasureValue.CouldNotMeasure);
        }

        static string Hex(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);
        static string Deg(float v) => v.ToString("+0;-0;0", CultureInfo.InvariantCulture) + "°";

        static void AddValue(RectTransform list, MeasureKind kind, MeasureValue v)
        {
            var t = AppConfig.Current.thresholds;
            bool flagged = v.IsFlagged(kind, t);
            Color statusColor = !v.measured ? Ui.Theme.Slate500 : flagged ? Ui.Theme.Orange600 : Ui.Theme.Green600;
            string status = L(!v.measured ? "detail.notMeasured" : flagged ? "detail.flag" : "detail.ok");

            var box = Ui.ListBox(list, flagged ? Ui.Theme.Orange50 : Ui.Theme.Slate100);
            Ui.ListText(box, $"{L("results." + kind)}:  <color={Hex(statusColor)}>{v.Format(kind)}</color>", 40, Ui.Theme.Navy900, heavy: true);
            Ui.ListText(box, status, 32, statusColor, heavy: true);
            Ui.ListText(box, Range(kind, t), 32, Ui.Theme.Navy800);
            Ui.ListText(box, L("about." + kind), 30, Ui.Theme.Slate500);
            Ui.ListText(box, L("basis." + kind), 26, Ui.Theme.Slate400);
            AddLearnMore(box, SignOf(kind));
        }

        /// <summary>The sign a measurement belongs to (knees and feet: both sides).</summary>
        public static ResultLogic.Sign SignOf(MeasureKind kind)
        {
            foreach (var sign in ResultLogic.Signs)
                if (System.Array.IndexOf(ResultLogic.KindsOf(sign), kind) >= 0) return sign;
            return ResultLogic.Sign.ShoulderTilt;
        }

        /// <summary>A "Learn more ›" link that opens the sign's info sheet (if config.json has one).</summary>
        static void AddLearnMore(RectTransform box, ResultLogic.Sign sign)
        {
            if (InfoSheet.Find(sign) == null) return;
            var link = Ui.ListText(box, L("info.learnMore") + "  ›", 32, Ui.Theme.Teal700, heavy: true);
            link.raycastTarget = true;
            var button = link.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = link;
            button.onClick.AddListener(() => InfoSheet.Open(box, sign));
        }

        /// <summary>The expected range in words, from the limits in config.json.</summary>
        static string Range(MeasureKind kind, AppConfig.ThresholdSettings t) => kind switch
        {
            MeasureKind.ShoulderTilt => L("range.within").Replace("{max}", Deg(t.shoulderTiltDeg).TrimStart('+')),
            MeasureKind.HipTilt => L("range.within").Replace("{max}", Deg(t.hipTiltDeg).TrimStart('+')),
            MeasureKind.KneeLeft or MeasureKind.KneeRight =>
                L("range.between").Replace("{min}", Deg(t.kneeMinDeg)).Replace("{max}", Deg(t.kneeMaxDeg)),
            MeasureKind.HeadForward => L("range.below").Replace("{max}", Deg(t.headForwardMaxDeg).TrimStart('+')),
            _ => L("range.between").Replace("{min}", Deg(t.footAngleMinDeg)).Replace("{max}", Deg(t.footAngleMaxDeg)),
        };

        static void AddPose(RectTransform list, PositionSnapshot snap)
        {
            var p = snap.pose;
            var box = Ui.ListBox(list, snap.held ? Ui.Theme.Green50 : Ui.Theme.Slate100);
            string seconds = snap.poseSeconds.ToString("0.#", CultureInfo.InvariantCulture);
            string summary = snap.held
                ? L("detail.pose.held").Replace("{hold}", (p?.holdSeconds ?? 0f).ToString("0.#", CultureInfo.InvariantCulture)).Replace("{seconds}", seconds)
                : L("detail.pose.notHeld").Replace("{timeout}", (p?.timeoutSeconds ?? 0f).ToString("0", CultureInfo.InvariantCulture));
            Ui.ListText(box, summary, 36, snap.held ? Ui.Theme.Green600 : Ui.Theme.Slate500, heavy: true);
            Ui.ListText(box, L("detail.pose.about"), 30, Ui.Theme.Slate500);

            if (snap.segments == null || snap.segments.Length == 0) return;
            var limbs = Ui.ListBox(list, Ui.Theme.Slate100);
            Ui.ListText(limbs, L("detail.pose.limbs"), 30, Ui.Theme.Slate500);
            string tol = (p?.toleranceDeg ?? 0f).ToString("0", CultureInfo.InvariantCulture) + "°";
            foreach (var s in snap.segments)
            {
                bool seen = !float.IsNaN(s.angle);
                var c = !seen ? Ui.Theme.Slate400 : s.ok ? Ui.Theme.Green600 : Ui.Theme.Orange600;
                string state = L(!seen ? "detail.pose.limbHidden" : s.ok ? "detail.pose.limbOk" : "detail.pose.limbOff");
                string line = L("detail.pose.limb")
                    .Replace("{name}", SegmentName(s.segment))
                    .Replace("{angle}", seen ? Deg(s.angle).TrimStart('+') : "-")
                    .Replace("{target}", Deg(s.target).TrimStart('+'))
                    .Replace("{tol}", tol);
                Ui.ListText(limbs, $"{line}  <color={Hex(c)}>{state}</color>", 32, Ui.Theme.Navy800);
            }
        }

        /// <summary>"segname.{id}" in lines, or the id itself.</summary>
        static string SegmentName(string id)
        {
            string key = "segname." + id;
            string name = L(key);
            return name == key ? id : name;
        }
    }
}
