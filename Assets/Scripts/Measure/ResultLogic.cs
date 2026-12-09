using System.Collections.Generic;

namespace PostureCheck
{
    /// <summary>
    /// Turns the check's measurements into the parent's result (step 3.1, plan section 6):
    /// the five signs (knees and feet each count once for both sides), which of them are past their
    /// thresholds in config.json, and which could not be measured.
    /// <list type="bullet">
    /// <item>1+ signs flagged → <see cref="Outcome.SignsFound"/>: suggest a check-up, list the signs in plain words.</item>
    /// <item>0 flagged, everything measured → <see cref="Outcome.LooksGood"/>: next check in 3 months.</item>
    /// <item>0 flagged, something not measured → <see cref="Outcome.Incomplete"/>: never "looks good" for what was not seen.</item>
    /// </list>
    /// Pure logic, no Unity objects, so the rules are covered by Editor tests.
    /// </summary>
    public static class ResultLogic
    {
        /// <summary>The five things the check looks at, in the order the parent sees them.</summary>
        public enum Sign { ShoulderTilt, HipTilt, Knees, HeadForward, Feet }

        public enum Outcome { LooksGood, SignsFound, Incomplete }

        /// <summary>A flagged sign and the line id that describes it in plain words.</summary>
        public readonly struct Finding
        {
            public readonly Sign sign;
            /// <summary>Key in config "lines", e.g. "sign.KneesIn".</summary>
            public readonly string line;

            public Finding(Sign sign, string line)
            {
                this.sign = sign;
                this.line = line;
            }

            public override string ToString() => $"{sign} ({line})";
        }

        public sealed class CheckResult
        {
            public Outcome outcome;
            public readonly List<Finding> findings = new();
            /// <summary>Signs with no value at all (every side "could not measure").</summary>
            public readonly List<Sign> notMeasured = new();
            /// <summary>Signs left out on purpose (the grown-up chose to finish early); they do not make the result incomplete.</summary>
            public readonly List<Sign> notChecked = new();
            /// <summary>Line id saying why a sign in <see cref="notMeasured"/> could not be measured, where it is known.</summary>
            public readonly Dictionary<Sign, string> why = new();

            /// <summary>Line id of the headline: "result.good", "result.signs" or "result.incomplete".</summary>
            public string HeadlineLine => outcome switch
            {
                Outcome.SignsFound => "result.signs",
                Outcome.Incomplete => "result.incomplete",
                _ => notChecked.Count > 0 ? "result.goodPartial" : "result.good",
            };
        }

        public static readonly Sign[] Signs = { Sign.ShoulderTilt, Sign.HipTilt, Sign.Knees, Sign.HeadForward, Sign.Feet };

        /// <summary>The measurements that make up a sign.</summary>
        public static MeasureKind[] KindsOf(Sign sign) => sign switch
        {
            Sign.ShoulderTilt => new[] { MeasureKind.ShoulderTilt },
            Sign.HipTilt => new[] { MeasureKind.HipTilt },
            Sign.Knees => new[] { MeasureKind.KneeLeft, MeasureKind.KneeRight },
            Sign.HeadForward => new[] { MeasureKind.HeadForward },
            _ => new[] { MeasureKind.FootLeft, MeasureKind.FootRight },
        };

        /// <summary>
        /// Missing entries count as "could not measure", except signs in <paramref name="notChecked"/> (left out on
        /// purpose), which are listed apart and do not make the result incomplete.
        /// </summary>
        public static CheckResult Evaluate(IReadOnlyDictionary<MeasureKind, MeasureValue> values, AppConfig.ThresholdSettings t,
                                           ICollection<Sign> notChecked = null)
        {
            var result = new CheckResult();
            foreach (var sign in Signs)
            {
                bool anyMeasured = false;
                MeasureKind? worst = null;
                float worstExcess = 0f;
                foreach (var kind in KindsOf(sign))
                {
                    var v = values != null && values.TryGetValue(kind, out var mv) ? mv : MeasureValue.CouldNotMeasure;
                    if (!v.measured) continue;
                    anyMeasured = true;
                    if (!v.IsFlagged(kind, t)) continue;
                    float excess = Excess(kind, v.value, t);
                    if (worst == null || excess > worstExcess)
                    {
                        worst = kind;
                        worstExcess = excess;
                    }
                }
                if (!anyMeasured) (notChecked != null && notChecked.Contains(sign) ? result.notChecked : result.notMeasured).Add(sign);
                if (worst != null) result.findings.Add(new Finding(sign, LineFor(sign, worst.Value, values[worst.Value].value, t)));
            }

            result.outcome = result.findings.Count > 0 ? Outcome.SignsFound
                           : result.notMeasured.Count > 0 ? Outcome.Incomplete
                           : Outcome.LooksGood;
            return result;
        }

        /// <summary>How far past its limit a flagged value is (to pick the side that describes a pair).</summary>
        static float Excess(MeasureKind kind, float v, AppConfig.ThresholdSettings t) => kind switch
        {
            MeasureKind.KneeLeft or MeasureKind.KneeRight => v > t.kneeMaxDeg ? v - t.kneeMaxDeg : t.kneeMinDeg - v,
            MeasureKind.FootLeft or MeasureKind.FootRight => v > t.footAngleMaxDeg ? v - t.footAngleMaxDeg : t.footAngleMinDeg - v,
            _ => System.Math.Abs(v),
        };

        /// <summary>Plain-words line for a flagged sign; knees and feet also say which way.</summary>
        static string LineFor(Sign sign, MeasureKind kind, float v, AppConfig.ThresholdSettings t) => sign switch
        {
            Sign.ShoulderTilt => "sign.ShoulderTilt",
            Sign.HipTilt => "sign.HipTilt",
            Sign.HeadForward => "sign.HeadForward",
            Sign.Knees => v > t.kneeMaxDeg ? "sign.KneesIn" : "sign.KneesOut",
            _ => v > t.footAngleMaxDeg ? "sign.FeetOut" : "sign.FeetIn",
        };
    }
}
