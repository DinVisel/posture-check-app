using System.Collections.Generic;
using UnityEngine;

namespace PostureCheck
{
    /// <summary>
    /// Walking check (step 2.6). Stepping stones run along the floor from the star towards the phone.
    /// The child walks towards the phone on them, walks back to the star, and does it again
    /// (config "walk.passes" measured walks). Only walks towards the phone are measured: facing away,
    /// the pose model can mix up left and right.
    ///
    /// Every heel and toe is hit with the floor plane, so the foot angle is a real angle on the floor,
    /// not a foreshortened one on screen. Angles on the floor do not depend on how high the camera is,
    /// so without a scanned floor the plane comes from gravity alone (the height is then set to 1 and
    /// every distance is measured in path lengths).
    ///
    /// Steps: a heel that has been moving and then slows below "stanceSpeed" is planted. Its foot
    /// direction (heel → toe on the floor) is averaged over "stanceSampleSeconds" of that stance; that
    /// is one step. Each step's angle is taken against the walk's real direction (where the feet went
    /// during that walk). A foot's value is the average over its steps; with fewer than
    /// "minStepsPerFoot" steps it is "could not measure".
    /// </summary>
    public class WalkCheck : MonoBehaviour
    {
        [SerializeField] FrontCamera frontCamera;
        [SerializeField] PoseSmoother pose;
        [SerializeField] Measure measure;
        [SerializeField] FloorStar floorStar;

        public enum Phase { Off, ToStart, Toward, Back, Done }

        /// <summary>Why a walk gave too few steps (said to the child after the walk, and to the parent if the feet could not be measured).</summary>
        public enum Problem { None, FeetOutOfView, NotFacing, FeetUnclear, NoSteps, NotAtStart }

        public Phase Current { get; private set; } = Phase.Off;
        /// <summary>True once the path is laid out (needs the feet in view once).</summary>
        public bool HasPath { get; private set; }
        /// <summary>Both ankles visible on the floor this frame.</summary>
        public bool FeetVisible { get; private set; }
        /// <summary>A person is tracked this frame (even if the feet are not in view).</summary>
        public bool PersonSeen => pose.HasPose && frontCamera.Frame != null;
        /// <summary>The child faces the camera (nose visible, not sideways); walks only count when true.</summary>
        public bool Facing { get; private set; }
        /// <summary>Measured walks towards the phone so far.</summary>
        public int PassesDone { get; private set; }
        /// <summary>Steps counted so far in the walk going on now (both feet).</summary>
        public int PassSteps => m_Left.passSteps.Count + m_Right.passSteps.Count;
        /// <summary>Both feet's heel and toe seen clearly enough this frame for a step angle.</summary>
        public bool FeetClear { get; private set; }
        /// <summary>Why the last finished walk had too few steps (None if it was fine).</summary>
        public Problem LastProblem { get; private set; }
        /// <summary>Goes up by one every time a finished walk had a problem.</summary>
        public int ProblemCount { get; private set; }

        /// <summary>Floor "up" and the path in device coordinates; distances in metres with a scanned floor.</summary>
        public Vector3 Up { get; private set; }
        public Vector3 PathStart { get; private set; }
        public Vector3 PathDir { get; private set; }
        public float PathLength { get; private set; }
        /// <summary>Stone centres along the path (device coordinates) and which ones the child has reached.</summary>
        public Vector3[] Stones { get; private set; } = System.Array.Empty<Vector3>();
        public bool[] StoneReached { get; private set; } = System.Array.Empty<bool>();
        public float StoneSize { get; private set; }

        public string DebugText { get; private set; } = "";

        /// <summary>One foot's stance tracking.</summary>
        class Foot
        {
            public readonly BodyPoint heel, toe;
            public readonly bool left;
            public Foot(BodyPoint heel, BodyPoint toe, bool left) { this.heel = heel; this.toe = toe; this.left = left; }

            public bool hasLast, moving, swung, sampling;
            public Vector3 lastHeel, sum;
            public float stanceTime, lostTime;
            public int frames;
            /// <summary>Foot directions of this foot's finished steps in the current walk.</summary>
            public readonly List<Vector3> passSteps = new();
            /// <summary>Angles of all measured steps, degrees.</summary>
            public readonly List<float> angles = new();

            public void ResetStance() { sampling = false; sum = Vector3.zero; frames = 0; stanceTime = 0f; }
            public void ResetTracking() { hasLast = false; moving = false; swung = false; lostTime = 0f; ResetStance(); }
        }

        readonly Foot m_Left = new(BodyPoint.LeftHeel, BodyPoint.LeftFootIndex, true);
        readonly Foot m_Right = new(BodyPoint.RightHeel, BodyPoint.RightFootIndex, false);

        TurnTracker.FloorInFront m_Floor;
        float m_Height, m_Progress;
        int m_LastVersion = -1;
        float m_LastTime = -1f;
        bool m_HasPassStart;
        Vector3 m_PassStart, m_PassEnd;
        /// <summary>Furthest progress this walk, and how long the feet have been out of view since last seen.</summary>
        float m_MaxProgress, m_FeetLostFor;
        /// <summary>This walk's time towards the phone, and how much of it went with feet out of view, not facing, or feet unclear.</summary>
        float m_PassTime, m_PassLost, m_PassNotFacing, m_PassUnclear;
        /// <summary>Total time spent going back to the start, and how often each problem came up.</summary>
        float m_ToStartTime;
        readonly int[] m_ProblemTimes = new int[6];

        /// <summary>A planted foot needs this many good frames for a step.</summary>
        const int MinStepFrames = 2;

        static AppConfig.WalkSettings Cfg => AppConfig.Current.walk;
        int StoneCount => Mathf.Max(1, Cfg.stones);
        /// <summary>Path progress at which a walk towards the phone ends.</summary>
        float ArriveAt => 1f - 0.5f / StoneCount;
        /// <summary>Path progress (one stone spacing) below which the child is back at the star.</summary>
        float StartBelow => 1f / StoneCount;
        /// <summary>Steps count from half a stone spacing on (before that the child is still turning round on the star).</summary>
        float StepsFrom => 0.5f / StoneCount;
        /// <summary>Past this, a walk that loses the feet at the bottom of the picture, or turns back, still counts as finished.</summary>
        float NearEnd => ArriveAt - 1f / StoneCount;

        /// <summary>Starts the walk. The path is laid out as soon as the feet are seen.</summary>
        public void Begin(TurnTracker.FloorInFront floor)
        {
            m_Floor = floor;
            HasPath = false;
            PassesDone = 0;
            LastProblem = Problem.None;
            ProblemCount = 0;
            m_ToStartTime = 0f;
            System.Array.Clear(m_ProblemTimes, 0, m_ProblemTimes.Length);
            m_Left.angles.Clear();
            m_Right.angles.Clear();
            StartWalk(Phase.ToStart);
        }

        /// <summary>Stops the walk and hides the stones.</summary>
        public void End()
        {
            Current = Phase.Off;
            HasPath = false;
        }

        /// <summary>The foot's average angle over its steps, or "could not measure".</summary>
        public MeasureValue Result(bool left)
        {
            var angles = (left ? m_Left : m_Right).angles;
            if (angles.Count < Mathf.Max(1, Cfg.minStepsPerFoot)) return MeasureValue.CouldNotMeasure;
            float sum = 0f;
            foreach (var a in angles) sum += a;
            return MeasureValue.Of(sum / angles.Count);
        }

        public int Steps(bool left) => (left ? m_Left : m_Right).angles.Count;

        void StartWalk(Phase phase)
        {
            Current = phase;
            m_HasPassStart = false;
            m_MaxProgress = 0f;
            m_FeetLostFor = 0f;
            m_PassTime = m_PassLost = m_PassNotFacing = m_PassUnclear = 0f;
            m_Left.ResetTracking();
            m_Right.ResetTracking();
            m_Left.passSteps.Clear();
            m_Right.passSteps.Clear();
        }

        void Update()
        {
            if (Current == Phase.Off || Current == Phase.Done) return;
            var frame = frontCamera.Frame;
            if (frame == null || !pose.HasPose)
            {
                FeetVisible = false;
                return;
            }
            if (pose.Version == m_LastVersion) return;
            m_LastVersion = pose.Version;
            float now = Time.realtimeSinceStartup;
            float dt = m_LastTime < 0f ? 0f : Mathf.Min(now - m_LastTime, 0.2f);
            m_LastTime = now;

            float minVis = AppConfig.Current.thresholds.minVisibility;
            float f = FloorMath.FocalPx(frame);
            if (!HasPath) Up = m_Floor.valid ? m_Floor.up.normalized : FloorMath.GravityUp();

            // Where the child is comes from the ankles (as reliable as in the other steps); the heel and toe
            // points are often less sure and are only needed for the foot angle of each step.
            FeetVisible = OnFloor(BodyPoint.LeftAnkle, frame, f, minVis, out var lAnkle) &
                          OnFloor(BodyPoint.RightAnkle, frame, f, minVis, out var rAnkle);
            float footVis = Mathf.Min(minVis, Mathf.Max(0f, Cfg.footMinVisibility));
            bool leftOk = OnFloor(m_Left.heel, frame, f, footVis, out var lHeel) & OnFloor(m_Left.toe, frame, f, footVis, out var lToe);
            bool rightOk = OnFloor(m_Right.heel, frame, f, footVis, out var rHeel) & OnFloor(m_Right.toe, frame, f, footVis, out var rToe);
            Facing = !measure.IsSideways &&
                     (pose[BodyPoint.Nose].visibility >= minVis ||
                      pose[BodyPoint.LeftShoulder].visibility >= minVis && pose[BodyPoint.RightShoulder].visibility >= minVis);

            if (!HasPath)
            {
                // A scanned floor gives the path from the star, so the stones show at once; without it the path
                // starts at the feet, which must be in view.
                bool laidOut = m_Floor.valid ? LayOutPath(default, default, frame, f)
                             : FeetVisible && LayOutPath(lAnkle, rAnkle, frame, f);
                if (!laidOut) return;
            }

            if (FeetVisible) m_Progress = Vector3.Dot((lAnkle + rAnkle) * 0.5f - PathStart, PathDir) / PathLength;
            FeetClear = leftOk && rightOk;
            if (Current == Phase.Toward)
            {
                // What goes wrong during this walk, so the child and the parent can be told why it did not count.
                m_PassTime += dt;
                if (!FeetVisible) m_PassLost += dt;
                else if (!Facing) m_PassNotFacing += dt;
                else if (!FeetClear) m_PassUnclear += dt;
            }
            else if (Current == Phase.ToStart || Current == Phase.Back) m_ToStartTime += dt;
            UpdatePhase(lAnkle, rAnkle, dt);
            if (Current == Phase.Done) return;

            if (Current == Phase.Toward && Facing)
            {
                Track(m_Left, leftOk, lHeel, lToe, dt);
                Track(m_Right, rightOk, rHeel, rToe, dt);
            }
            else
            {
                m_Left.ResetTracking();
                m_Right.ResetTracking();
            }

            if (PoseDebugView.Shown)
                DebugText = $"Walk {Current} {PassesDone}/{Cfg.passes}, progress {m_Progress:0.00}, feet {(FeetVisible ? "ok" : "lost")}" +
                        $"{(Facing ? "" : " not facing")}, steps L {m_Left.angles.Count} R {m_Right.angles.Count}" +
                        $"\nFoot angle L {MeasureValue.Format(MeasureKind.FootLeft, Average(m_Left.angles))}" +
                        $"  R {MeasureValue.Format(MeasureKind.FootRight, Average(m_Right.angles))}" +
                        $"  ({(m_Floor.valid ? "scanned floor" : "gravity floor")})";
        }

        /// <summary>A landmark hit with the floor plane; false if it is not visible enough or not on the floor.</summary>
        bool OnFloor(BodyPoint p, Texture frame, float f, float minVis, out Vector3 point)
        {
            point = default;
            var lm = pose[p];
            if (lm.visibility < minVis) return false;
            return FloorMath.HitFloor(FloorMath.Ray(lm.position, frame, f), Up, HasPath ? m_Height : FloorHeight(), out point);
        }

        /// <summary>Camera height above the floor: metres with a scanned floor, 1 without (angles do not depend on it).</summary>
        float FloorHeight()
        {
            if (!m_Floor.valid) return 1f;
            var spot = floorStar != null && floorStar.HasSpot ? floorStar.Spot : m_Floor.spot;
            float h = -Vector3.Dot(spot, Up);
            return h > 0.05f ? h : 1f;
        }

        /// <summary>
        /// The path runs from the star (or the feet, without a scanned floor) towards the point under the phone,
        /// but ends where the feet are still in the camera image: near the phone the floor is out of view,
        /// and a walk that ends there could never be finished.
        /// </summary>
        bool LayOutPath(Vector3 leftHeel, Vector3 rightHeel, Texture frame, float f)
        {
            m_Height = FloorHeight();
            Vector3 start;
            if (m_Floor.valid)
            {
                var spot = floorStar != null && floorStar.HasSpot ? floorStar.Spot : m_Floor.spot;
                start = Vector3.ProjectOnPlane(spot, Up) - Up * m_Height; // on the floor plane
            }
            else start = (leftHeel + rightHeel) * 0.5f;

            var underPhone = -Up * m_Height;
            var toPhone = underPhone - start;
            float length = toPhone.magnitude * Mathf.Clamp(Cfg.pathFraction, 0.1f, 0.9f);
            if (length < 1e-3f) return false;

            // Nearest floor the camera sees along the path: the bottom of the image, less a margin.
            var dir = toPhone.normalized;
            var bottom = new Vector2(frame.width * 0.5f, frame.height * Mathf.Clamp(Cfg.bottomMargin, 0f, 0.4f));
            if (FloorMath.HitFloor(FloorMath.Ray(bottom, frame, f), Up, m_Height, out var nearest))
            {
                float reach = Vector3.Dot(nearest - start, dir); // how far towards the phone the feet stay in view
                float visible = reach / ArriveAt; // the walk finishes at ArriveAt of the path
                if (visible > 0.2f * length && visible < length)
                {
                    Debug.Log($"Walk: path shortened from {length:0.00} to {visible:0.00} to keep the feet in view");
                    length = visible;
                }
            }

            PathStart = start;
            PathDir = toPhone.normalized;
            PathLength = length;
            int n = StoneCount;
            Stones = new Vector3[n];
            StoneReached = new bool[n];
            for (int i = 0; i < n; i++) Stones[i] = start + PathDir * (length * (i + 1) / n);
            StoneSize = length * Mathf.Max(0.05f, Cfg.stoneSizeOfPath);
            HasPath = true;
            Debug.Log($"Walk: path from {start} dir {PathDir} length {length:0.00} ({(m_Floor.valid ? "m" : "units")}), height {m_Height:0.00}");
            return true;
        }

        void UpdatePhase(Vector3 leftHeel, Vector3 rightHeel, float dt)
        {
            int n = StoneCount;
            switch (Current)
            {
                case Phase.ToStart:
                case Phase.Back:
                    for (int i = 0; i < n; i++) StoneReached[i] = m_Progress <= (i + 1f) / n + 0.5f / n;
                    if (FeetVisible && m_Progress <= StartBelow) StartWalk(Phase.Toward);
                    break;

                case Phase.Toward:
                    for (int i = 0; i < n; i++) StoneReached[i] = m_Progress >= (i + 1f) / n - 0.5f / n;
                    m_FeetLostFor = FeetVisible ? 0f : m_FeetLostFor + dt;
                    if (FeetVisible) m_MaxProgress = Mathf.Max(m_MaxProgress, m_Progress);
                    // Close to the end, the feet often leave the bottom of the picture, or the child turns back
                    // early: the walk still counts, instead of waiting for a last stone that is never reached.
                    if (m_MaxProgress >= NearEnd && (m_FeetLostFor > 0.6f || FeetVisible && m_Progress < m_MaxProgress - 0.3f))
                    {
                        FinishWalk();
                        break;
                    }
                    if (!Facing || !FeetVisible) break;
                    var mid = (leftHeel + rightHeel) * 0.5f;
                    if (!m_HasPassStart) { m_PassStart = mid; m_HasPassStart = true; }
                    m_PassEnd = mid;
                    if (m_Progress >= ArriveAt) FinishWalk();
                    break;
            }
        }

        /// <summary>Turns this walk's step directions into angles against the direction the child really walked.</summary>
        void FinishWalk()
        {
            var travel = Vector3.ProjectOnPlane(m_PassEnd - m_PassStart, Up);
            var dir = travel.magnitude > 0.3f * PathLength ? travel.normalized : PathDir;
            var leftSide = Vector3.Cross(Up, dir); // the walking child's left
            foreach (var foot in new[] { m_Left, m_Right })
                if (foot.sampling && foot.frames >= MinStepFrames) foot.passSteps.Add(foot.sum); // a step still being sampled

            // A walk with no step on one of the feet: find out why, so it can be said.
            LastProblem = m_Left.passSteps.Count > 0 && m_Right.passSteps.Count > 0 ? Problem.None : WhyNoSteps();
            if (LastProblem != Problem.None)
            {
                ProblemCount++;
                m_ProblemTimes[(int)LastProblem]++;
            }
            foreach (var foot in new[] { m_Left, m_Right })
            {
                var outward = foot.left ? leftSide : -leftSide;
                foreach (var v in foot.passSteps)
                    foot.angles.Add(Mathf.Atan2(Vector3.Dot(v, outward), Vector3.Dot(v, dir)) * Mathf.Rad2Deg);
            }
            PassesDone++;
            Debug.Log($"Walk: pass {PassesDone} done, steps L {m_Left.passSteps.Count} R {m_Right.passSteps.Count}, problem {LastProblem}" +
                      $" (of {m_PassTime:0.0}s: feet lost {m_PassLost:0.0}s, not facing {m_PassNotFacing:0.0}s, feet unclear {m_PassUnclear:0.0}s)");
            StartWalk(PassesDone >= Mathf.Max(1, Cfg.passes) ? Phase.Done : Phase.Back);
        }

        /// <summary>The biggest reason this walk gave no steps on a foot.</summary>
        Problem WhyNoSteps()
        {
            float t = Mathf.Max(0.5f, m_PassTime);
            if (m_PassLost / t > 0.3f) return Problem.FeetOutOfView;
            if (m_PassNotFacing / t > 0.3f) return Problem.NotFacing;
            if (m_PassUnclear / t > 0.3f) return Problem.FeetUnclear;
            return Problem.NoSteps;
        }

        /// <summary>
        /// Why the feet could not be measured, for the parent: the problem seen most often in the walks, or, if no
        /// walk was finished, what was going on (feet never in view, not back at the start, or this walk's problem).
        /// </summary>
        public Problem Diagnose()
        {
            int best = 0;
            for (int i = 1; i < m_ProblemTimes.Length; i++) if (m_ProblemTimes[i] > m_ProblemTimes[best]) best = i;
            if (best != 0 && m_ProblemTimes[best] > 0) return (Problem)best;
            if (!HasPath) return Problem.FeetOutOfView;
            if (PassesDone == 0 && Current != Phase.Toward && m_ToStartTime > 5f) return Problem.NotAtStart;
            if (Current == Phase.Toward && m_PassTime > 1f) return WhyNoSteps();
            return Problem.NoSteps;
        }

        void Track(Foot foot, bool ok, Vector3 heel, Vector3 toe, float dt)
        {
            if (!ok)
            {
                // A heel or toe that is unsure for a moment does not end the step; lost for longer, the foot
                // must be seen moving again before its next step counts.
                foot.lostTime += dt;
                if (foot.lostTime > Mathf.Max(0f, Cfg.footLostSeconds)) foot.ResetTracking();
                return;
            }
            foot.lostTime = 0f;
            if (!foot.hasLast || dt <= 0f)
            {
                foot.lastHeel = heel;
                foot.hasLast = true;
                return;
            }

            float speed = Vector3.Distance(heel, foot.lastHeel) / dt / PathLength;
            foot.lastHeel = heel;

            if (speed > Cfg.swingSpeed)
            {
                // Lifted: a step still being sampled ends here.
                if (foot.sampling && foot.frames >= MinStepFrames) foot.passSteps.Add(foot.sum);
                foot.ResetStance();
                foot.moving = true;
                foot.swung = true;
                return;
            }
            if (speed < Cfg.stanceSpeed && foot.moving)
            {
                foot.moving = false;
                // A step counts only after the foot swung, and not on the star where the child turns round.
                float footProgress = Vector3.Dot(heel - PathStart, PathDir) / PathLength;
                if (foot.swung && footProgress > StepsFrom)
                {
                    foot.ResetStance();
                    foot.sampling = true;
                }
            }
            if (!foot.sampling) return;

            var v = Vector3.ProjectOnPlane(toe - heel, Up);
            float len = v.magnitude / PathLength;
            if (len > 0.03f && len < 0.6f) // a plausible foot length; otherwise a bad landmark frame
            {
                foot.sum += v / v.magnitude;
                foot.frames++;
            }
            foot.stanceTime += dt;
            if (foot.stanceTime >= Cfg.stanceSampleSeconds)
            {
                if (foot.frames >= MinStepFrames) foot.passSteps.Add(foot.sum);
                foot.ResetStance(); // standing on: no more samples until the foot lifts again
                foot.swung = false;
            }
        }

        static float Average(List<float> values)
        {
            if (values.Count == 0) return float.NaN;
            float s = 0f;
            foreach (var v in values) s += v;
            return s / values.Count;
        }
    }
}
