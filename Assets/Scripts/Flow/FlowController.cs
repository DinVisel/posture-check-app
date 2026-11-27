using System.Collections;
using UnityEngine;

namespace PostureCheck
{
    /// <summary>
    /// Runs the check's states in order: start screen → floor scan (back camera) → turn the phone →
    /// setup (hints until the whole body is in view, star on the floor) → front scan (posture line,
    /// front measurements over a still window, mascot copying the tilt) → side scan (turn sideways, head forward) →
    /// guided poses → walking check on stepping stones (foot angle) → the child's badge → the grown-up's
    /// result (<see cref="ResultLogic"/>) → "Check again" starts over.
    /// </summary>
    public class FlowController : MonoBehaviour
    {
        public enum State { Start, FloorScan, TurnPhone, Setup, ScanFront, ScanSide, Poses, Walk, Badge, ParentResult, Done }

        /// <summary>How one guided pose went.</summary>
        public readonly struct PoseResult
        {
            public readonly string id;
            public readonly bool held;
            /// <summary>Active seconds until it was held (or until it was skipped).</summary>
            public readonly float seconds;

            public PoseResult(string id, bool held, float seconds)
            {
                this.id = id;
                this.held = held;
                this.seconds = seconds;
            }
        }

        [SerializeField] FloorScanner floorScanner;
        [SerializeField] TurnTracker turnTracker;
        [SerializeField] FrontCamera frontCamera;
        [SerializeField] Measure measure;
        [SerializeField] FloorStar floorStar;
        [SerializeField] Mascot mascot;
        [SerializeField] PoseGuide poseGuide;
        [SerializeField] WalkCheck walkCheck;
        [SerializeField] StartScreen startScreen;
        [Tooltip("The scene camera; switched off while the AR camera draws the back camera image.")]
        [SerializeField] Camera sceneCamera;
        [Tooltip("Editor only: go straight to the front camera (for testing pose and overlay on a webcam).")]
        [SerializeField] bool skipFloorScanInEditor;

        [Tooltip("Seconds in view to wait for the child to stand on the star before measuring anyway.")]
        [SerializeField] float starWaitSeconds = 6f;

        static readonly MeasureKind[] FrontKinds =
            { MeasureKind.ShoulderTilt, MeasureKind.HipTilt, MeasureKind.KneeLeft, MeasureKind.KneeRight };
        static readonly MeasureKind[] SideKinds = { MeasureKind.HeadForward };

        float m_StarWait;

        static string L(string key) => AppConfig.Current.Line(key);

        readonly System.Collections.Generic.Dictionary<MeasureKind, MeasureValue> m_Results = new();
        /// <summary>Every finished measurement of this check (shown to parents in Phase 3).</summary>
        public System.Collections.Generic.IReadOnlyDictionary<MeasureKind, MeasureValue> Results => m_Results;

        readonly System.Collections.Generic.List<PoseResult> m_PoseResults = new();

        readonly System.Collections.Generic.List<PositionSnapshot> m_Snapshots = new();
        /// <summary>Still pictures of the positions for the parent screen; memory only, released when the check ends.</summary>
        public System.Collections.Generic.IReadOnlyList<PositionSnapshot> Snapshots => m_Snapshots;
        /// <summary>How each guided pose went, in order.</summary>
        public System.Collections.Generic.IReadOnlyList<PoseResult> PoseResults => m_PoseResults;

        public State Current { get; private set; }
        /// <summary>The grown-up's result; set once the check is finished.</summary>
        public ResultLogic.CheckResult Result { get; private set; }
        /// <summary>The scanned floor in the front camera's view; not valid if the scan was skipped.</summary>
        public TurnTracker.FloorInFront Floor { get; private set; }

        IEnumerator Start()
        {
            // Portrait only, so the back and front camera views and the sensors share the same axes.
            Screen.orientation = ScreenOrientation.Portrait;
            // Phones default to 30 fps; aim for 60 so the mascot and overlay move smoothly (pose tracking
            // still follows the camera's 30 fps).
            Application.targetFrameRate = 60;

            Current = State.Start;
            mascot.SetVisible(true);
            mascot.SetMood(Mascot.Mood.Waving);
            mascot.Line("start.greeting", now: true);
            yield return startScreen.Run();
            AudioPlayer.Stop();
            mascot.SetVisible(false);

            bool scan = !(Application.isEditor && skipFloorScanInEditor);
            if (scan)
            {
                Current = State.FloorScan;
                if (sceneCamera != null) sceneCamera.enabled = false;
                yield return floorScanner.Run();
                var r = floorScanner.Result;
                Debug.Log($"Flow: floor scan {r.outcome}" + (r.secondsToFindFloor >= 0 ? $", floor after {r.secondsToFindFloor:0.0} s" : ""));
                yield return floorScanner.Shutdown(); // AR fully stopped before the front camera opens
                if (sceneCamera != null) sceneCamera.enabled = true;

                Current = State.TurnPhone;
                yield return turnTracker.Run(r);
                Floor = turnTracker.Floor;
            }

            frontCamera.Begin();
            mascot.SetVisible(true);
            // Front: the child stands still on the star while the mascot copies their shoulders and hips.
            mascot.CopyMirrored = frontCamera.MirrorDisplay;
            mascot.CopyFrom = measure;
            mascot.SetMood(Mascot.Mood.Copying);
            yield return RunScan(State.ScanFront, FrontKinds, FrontNotReady, "front", giveUpSeconds: 0f);
            mascot.CopyFrom = null;
            mascot.SetMood(Mascot.Mood.Happy);
            mascot.Line("front.done", now: true);
            AudioPlayer.Success();
            yield return new WaitForSeconds(1.5f);
            mascot.SetMood(Mascot.Mood.Idle);

            // Side: the child turns sideways and stands still.
            measure.SideView = true;
            yield return RunScan(State.ScanSide, SideKinds, SideNotReady, "side",
                                 AppConfig.Current.measurement.sideTurnTimeoutSeconds);
            LogResults();

            // Guided poses: facing the camera again, copy the ghost and hold it.
            measure.SideView = false;
            yield return RunPoses();

            // Walking: towards the phone on the stepping stones and back, a few times.
            yield return RunWalk();
            LogResults();

            mascot.SetMood(Mascot.Mood.Happy);
            mascot.Line("walk.done", now: true);
            AudioPlayer.Success();
            yield return new WaitForSeconds(2f);

            // The child gets the badge (never the result); a grown-up holds the button to see the result.
            Current = State.Badge;
            yield return BadgeScreen.Run(transform, mascot);

            Current = State.ParentResult;
            Result = ResultLogic.Evaluate(m_Results, AppConfig.Current.thresholds);
            Debug.Log($"Flow: result {Result.outcome}, signs [{string.Join(", ", Result.findings)}], not measured [{string.Join(", ", Result.notMeasured)}]");
            yield return ParentResultScreen.Run(this, Result, m_Results, m_PoseResults, m_Snapshots);

            Current = State.Done;
            AudioPlayer.Stop();
            UnityEngine.SceneManagement.SceneManager.LoadScene(gameObject.scene.buildIndex); // check again from the start
        }

        /// <summary>
        /// The walking check: stones from the star towards the phone; the child walks to the phone, back to the
        /// star, and again. Only the feet need to be in view (the head leaves the top near the phone).
        /// The time limit runs while the child is in the camera (feet in view or not), with a total cap (walk.maxSeconds)
        /// so it never hangs; then the foot angles are what was measured.
        /// </summary>
        IEnumerator RunWalk()
        {
            mascot.SetMood(Mascot.Mood.Idle);
            walkCheck.Begin(Floor);
            float active = 0f, total = 0f, cheerUntil = 0f;
            int passes = walkCheck.PassesDone;
            var walkCfg = AppConfig.Current.walk;
            // "active" counts while the child is seen; "total" always, so the walk can never hang.
            while (walkCheck.Current != WalkCheck.Phase.Done && active < walkCfg.timeoutSeconds && total < walkCfg.maxSeconds)
            {
                total += Time.deltaTime;
                bool feet = walkCheck.FeetVisible;
                bool seen = walkCheck.PersonSeen;
                Current = feet ? State.Walk : State.Setup;
                if (seen) active += Time.deltaTime; // the child is there, even if the feet are not in view
                if (walkCheck.PassesDone > passes)
                {
                    // A measured walk finished: cheer before asking for the walk back.
                    passes = walkCheck.PassesDone;
                    if (walkCheck.Current != WalkCheck.Phase.Done)
                    {
                        mascot.Line("walk.again", now: true);
                        AudioPlayer.Success();
                        cheerUntil = Time.time + 2f;
                    }
                }
                if (Time.time >= cheerUntil)
                    mascot.Line(!feet ? (seen ? HintKey(measure.Hint) ?? "setup.stepBack" : "setup.stepIn") : walkCheck.Current switch
                    {
                        WalkCheck.Phase.Toward => walkCheck.Facing ? "walk.towardMe" : "poses.faceMe",
                        WalkCheck.Phase.Back => "walk.back",
                        _ => "walk.toStart",
                    });
                yield return null;
            }
            if (walkCheck.Current != WalkCheck.Phase.Done) Debug.Log("Flow: walk timed out");
            m_Results[MeasureKind.FootLeft] = walkCheck.Result(left: true);
            m_Results[MeasureKind.FootRight] = walkCheck.Result(left: false);
            Debug.Log($"Flow: walk {walkCheck.PassesDone} passes, steps L {walkCheck.Steps(true)} R {walkCheck.Steps(false)}");
            walkCheck.End();
        }

        /// <summary>
        /// One measuring step: setup hints until the whole body is in view, then <paramref name="notReady"/>'s
        /// line until the child is in place (null = ready), then hold still until every value has a median
        /// or is "could not measure". Leaving the view or the position pauses the measuring.
        /// Lines come from "<paramref name="lines"/>.holdStill", ".tryAgain" and ".almost" (half the still window done).
        /// If the child is in view but not in place for <paramref name="giveUpSeconds"/> in total (0 = never),
        /// the missing values become "could not measure".
        /// </summary>
        IEnumerator RunScan(State state, MeasureKind[] kinds, System.Func<string> notReady, string lines, float giveUpSeconds)
        {
            MeasureSession session = null;
            float tryAgainUntil = 0f, notReadyTime = 0f;
            int seenFails = 0;
            bool almostSaid = false;
            while (session == null || !session.Done)
            {
                bool inView = measure.BodyInView;
                string block = inView ? notReady() : null;
                Current = inView ? state : State.Setup;
                if (block != null)
                {
                    notReadyTime += Time.deltaTime;
                    if (giveUpSeconds > 0f && notReadyTime >= giveUpSeconds)
                    {
                        Debug.Log($"Flow: {state} gave up waiting for the child to get in place");
                        break;
                    }
                }
                if (inView && block == null && session == null) session = measure.BeginSession(kinds);
                measure.SessionPaused = !inView || block != null;

                if (session != null && session.FailedTries > seenFails)
                {
                    seenFails = session.FailedTries;
                    tryAgainUntil = Time.time + 2.5f;
                    almostSaid = false;
                    mascot.Line(lines + ".tryAgain", now: true);
                }

                if (!inView || block != null)
                    mascot.Line(!inView ? HintKey(measure.Hint) : block);
                else if (Time.time < tryAgainUntil)
                    mascot.Line(lines + ".tryAgain");
                else if (session != null && session.WindowProgress >= 0.5f && !almostSaid)
                {
                    // Halfway through standing still: one word of encouragement (the bubble keeps "hold still").
                    almostSaid = true;
                    mascot.Line(lines + ".holdStill");
                    AudioPlayer.SayNow(lines + ".almost", aside: true);
                }
                else
                {
                    if (session == null || session.WindowProgress < 0.05f) almostSaid = false;
                    mascot.Line(lines + ".holdStill");
                }
                yield return null;
            }

            // A picture of the still position the values came from.
            if (session != null && session.Done)
                Snap(state == State.ScanSide ? PositionSnapshot.Kind.Side : PositionSnapshot.Kind.Front,
                     L(state == State.ScanSide ? "snap.side" : "snap.front"));

            foreach (var kind in kinds)
                m_Results[kind] = session != null && session.Results.TryGetValue(kind, out var v) ? v : MeasureValue.CouldNotMeasure;
        }

        /// <summary>
        /// Each pose from config.json in turn: the mascot names it, the ghost shows it on the child's body,
        /// and the ring fills while the child holds it. A pose not held within its time limit is skipped.
        /// Out of view or sideways pauses the pose (the timer resets, the time limit stops).
        /// </summary>
        IEnumerator RunPoses()
        {
            foreach (var p in AppConfig.Current.poses ?? System.Array.Empty<AppConfig.PoseSettings>())
            {
                if (p == null) continue;
                poseGuide.Begin(p);
                mascot.PoseId = p.id; // pose-specific mascot clips (e.g. holding the airplane)
                mascot.Say(L(p.line));
                AudioPlayer.SayNow(p.line, repeat: true); // name the pose straight away; repeat it until it is done
                float active = 0f, total = 0f;
                bool almostSaid = false;
                // "total" also counts out of view, so a pose is skipped after a while even if the child is never seen.
                while (!poseGuide.Held && active < p.timeoutSeconds && total < 3f * p.timeoutSeconds)
                {
                    total += Time.deltaTime;
                    bool inView = measure.BodyInView;
                    bool facing = inView && !measure.IsSideways;
                    Current = inView ? State.Poses : State.Setup;
                    poseGuide.Paused = !facing;
                    if (facing) active += Time.deltaTime;
                    if (facing && poseGuide.Matched && poseGuide.HoldProgress >= 0.5f && !almostSaid)
                    {
                        almostSaid = true;
                        mascot.Line("poses.hold");
                        AudioPlayer.SayNow("poses.almost", aside: true);
                    }
                    else
                    {
                        if (!poseGuide.Matched) almostSaid = false;
                        mascot.Line(!inView ? HintKey(measure.Hint)
                                  : !facing ? "poses.faceMe"
                                  : poseGuide.Matched ? "poses.hold"
                                  : p.line);
                    }
                    yield return null;
                }

                bool held = poseGuide.Held;
                Snap(PositionSnapshot.Kind.Pose, $"{PoseName(p.id)} ({L(held ? "snap.held" : "snap.notHeld")})", held);
                poseGuide.End();
                m_PoseResults.Add(new PoseResult(p.id, held, active));
                Debug.Log($"Flow: pose {p.id} {(held ? "held" : "skipped")} after {active:0.0} s");
                mascot.SetMood(held ? Mascot.Mood.Happy : Mascot.Mood.Idle);
                mascot.Line(held ? "poses.great" : "poses.next", now: true);
                if (held) AudioPlayer.Success();
                yield return new WaitForSeconds(1.5f);
                mascot.SetMood(Mascot.Mood.Idle);
                mascot.PoseId = null;
            }
        }

        /// <summary>Front scan: wait for the child to stand on the star, but not forever, since the star may be a little off.
        /// Returns the line id to show, or null when ready.</summary>
        string FrontNotReady()
        {
            if (!floorStar.Visible || floorStar.FeetOnStar) return null;
            m_StarWait += Time.deltaTime;
            return m_StarWait < starWaitSeconds ? "setup.standOnStar" : null;
        }

        void Snap(PositionSnapshot.Kind kind, string caption, bool held = true)
        {
            var snap = PositionSnapshot.Capture(frontCamera, measure, kind, caption, held);
            if (snap != null) m_Snapshots.Add(snap);
            else Debug.Log($"Flow: no picture for {caption} (no pose at that moment)");
        }

        /// <summary>Short pose name for captions: "posename.{id}" in lines, or the id itself.</summary>
        static string PoseName(string id)
        {
            string key = "posename." + id;
            string name = L(key);
            return name == key ? id : name;
        }

        void OnDestroy()
        {
            foreach (var s in m_Snapshots) s.Release();
            m_Snapshots.Clear();
        }

        string SideNotReady() => measure.IsSideways ? null : "side.turn";

        void LogResults()
        {
            var t = AppConfig.Current.thresholds;
            var log = new System.Text.StringBuilder("Flow: check results");
            foreach (var kv in m_Results)
                log.Append($", {kv.Key} {kv.Value.Format(kv.Key)}{(kv.Value.IsFlagged(kv.Key, t) ? " (flag)" : "")}");
            Debug.Log(log.ToString());
        }

        /// <summary>The setup line id for a hint (null = nothing to say).</summary>
        string HintKey(Measure.SetupHint hint) => hint switch
        {
            Measure.SetupHint.StepBack => "setup.stepBack",
            Measure.SetupHint.MoveLeft => "setup.moveLeft",
            Measure.SetupHint.MoveRight => "setup.moveRight",
            Measure.SetupHint.None => floorStar.Visible ? "setup.standOnStar" : null,
            _ => "setup.stepIn",
        };
    }
}
