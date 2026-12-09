using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;

namespace PostureCheck
{
    /// <summary>
    /// Everything the design team can change without touching code:
    /// StreamingAssets/config.json (names, colours, text lines, thresholds, camera field of view,
    /// image file names) and the images in StreamingAssets/Content.
    /// Missing keys or files fall back to the built-in defaults below.
    /// </summary>
    [Serializable]
    public class AppConfig
    {
        [Serializable]
        public class ColorSettings
        {
            public string ui = "#9E9E9E";
            public string postureLine = "#FFFFFF";
            public string postureLineOutOfRange = "#FF8C00";
            public string ghost = "#FFFFFF80";
            public string ghostMatched = "#4CD964E6";
            /// <summary>Speech bubble edge; it turns postureLineOutOfRange while a copied tilt is out of range.</summary>
            public string bubbleBorder = "#14B8A6";
            /// <summary>Full-screen backgrounds (start and turn screens) and the results panel.</summary>
            public string background = "#0F172A";
        }

        /// <summary>One limb segment's target angle in a guided pose (see <see cref="PoseGuide.Segment"/>).</summary>
        [Serializable]
        public class PoseTarget
        {
            /// <summary>leftUpperArm, leftForearm, rightUpperArm, rightForearm, leftThigh, leftShin, rightThigh or rightShin.</summary>
            public string segment;
            /// <summary>Degrees from hanging straight down: 0 = down, 90 = straight out to the side, 180 = straight up.</summary>
            public float angleDeg;
        }

        /// <summary>A guided pose: the mascot's line, the target limb angles and how long to hold it.</summary>
        [Serializable]
        public class PoseSettings
        {
            public string id = "pose";
            /// <summary>Key of the mascot's line in "lines".</summary>
            public string line = "";
            public float holdSeconds = 3f;
            public float toleranceDeg = 35f;
            /// <summary>Seconds in view before the pose is skipped.</summary>
            public float timeoutSeconds = 20f;
            public PoseTarget[] targets = Array.Empty<PoseTarget>();
        }

        static PoseTarget T(string segment, float angle) => new() { segment = segment, angleDeg = angle };

        static PoseSettings[] DefaultPoses() => new[]
        {
            new PoseSettings { id = "airplane", line = "poses.airplane", targets = new[]
                { T("leftUpperArm", 90), T("leftForearm", 90), T("rightUpperArm", 90), T("rightForearm", 90) } },
            new PoseSettings { id = "reachUp", line = "poses.reachUp", targets = new[]
                { T("leftUpperArm", 180), T("leftForearm", 180), T("rightUpperArm", 180), T("rightForearm", 180) } },
            new PoseSettings { id = "star", line = "poses.star", targets = new[]
                { T("leftUpperArm", 135), T("leftForearm", 135), T("rightUpperArm", 135), T("rightForearm", 135),
                  T("leftThigh", 20), T("rightThigh", 20) } },
        };

        [Serializable]
        public class AssetSettings
        {
            public string mascotIdle = "mascot_idle.png";
            /// <summary>Mood images; empty or missing = use the idle image.</summary>
            public string mascotCopying = "";
            public string mascotHappy = "";
            public string mascotWaving = "";
            /// <summary>Stepping stone image; empty or missing = a plain round stone.</summary>
            public string steppingStone = "";
            public string floorMarker = "floor_circle.png";
            /// <summary>The child's badge at the end; empty or missing = a medal drawn in code.</summary>
            public string badge = "";
        }

        [Serializable]
        public class MascotSettings
        {
            /// <summary>The mascot's tilt is the child's tilt times this, so small tilts are easy to see.</summary>
            public float copyGain = 2f;
            /// <summary>Largest tilt the mascot copies, in degrees.</summary>
            public float copyMaxDeg = 20f;
            /// <summary>How quickly the mascot follows (seconds; the live values are already smoothed).</summary>
            public float copyFollowSeconds = 0.15f;

            /// <summary>Frame animations; a mood or line without one uses the mood images in "assets".</summary>
            public MascotClip[] clips = Array.Empty<MascotClip>();
            /// <summary>Clip id per mood; empty = the mood image.</summary>
            public string idleClip = "", copyingClip = "", happyClip = "", wavingClip = "";
            /// <summary>Clips shown while a line is up; they win over the mood's clip.</summary>
            public MascotLineClip[] lineClips = Array.Empty<MascotLineClip>();
        }

        /// <summary>A mascot frame animation from images in StreamingAssets/Content.</summary>
        [Serializable]
        public class MascotClip
        {
            public string id = "";
            /// <summary>Folder under Content holding the frames.</summary>
            public string folder = "";
            /// <summary>Frames are frame0000.png, frame0001.png, ... up to this count (ignored when "files" is set).</summary>
            public int frames;
            /// <summary>Explicit file names in the folder, in order (e.g. one still image).</summary>
            public string[] files = Array.Empty<string>();
            public float fps = 10f;
            /// <summary>False = stop on the last frame.</summary>
            public bool loop = true;
        }

        /// <summary>Shows a clip while a line is up; with "pose" set, only during that guided pose.</summary>
        [Serializable]
        public class MascotLineClip
        {
            public string line = "";
            public string pose = "";
            public string clip = "";
        }

        [Serializable]
        public class ThresholdSettings
        {
            public float shoulderTiltDeg = 5f;
            public float shoulderTiltMarginDeg = 0.5f;
            public float hipTiltDeg = 5f;
            public float hipTiltMarginDeg = 0.5f;
            /// <summary>Knee bend range in the front view (positive = knock-knee, negative = bow-leg); outside it is flagged.</summary>
            public float kneeMinDeg = 0f;
            public float kneeMaxDeg = 12f;
            /// <summary>Head forward (shoulder-to-ear line from vertical, degrees, positive = forward) above this is flagged.</summary>
            public float headForwardMaxDeg = 20f;
            public float headForwardMarginDeg = 2f;
            /// <summary>Foot angle to the walking direction (positive = toes out); outside this range is flagged.</summary>
            public float footAngleMinDeg = 0f;
            public float footAngleMaxDeg = 20f;
            public float smoothingSeconds = 0.5f;
            public float minVisibility = 0.6f;
        }

        [Serializable]
        public class MeasurementSettings
        {
            /// <summary>A value is the median over this many seconds of standing still.</summary>
            public float stillWindowSeconds = 2f;
            /// <summary>Still = no watched point moves more than this fraction of the torso length.</summary>
            public float stillTolerance = 0.06f;
            /// <summary>Active seconds one try may take before it counts as failed.</summary>
            public float tryTimeoutSeconds = 10f;
            /// <summary>After this many failed tries the missing values become "could not measure".</summary>
            public int maxTries = 2;
            /// <summary>Share of frames in the window where a value must be measurable.</summary>
            public float minValidFraction = 0.6f;
            /// <summary>Sideways = shoulder width on screen below this fraction of torso length (front view is about 0.7–0.9).</summary>
            public float sideMaxShoulderRatio = 0.35f;
            /// <summary>In-view seconds to wait for the child to turn sideways before giving up on the side view.</summary>
            public float sideTurnTimeoutSeconds = 20f;
        }

        [Serializable]
        public class WalkSettings
        {
            /// <summary>Stones between the star and the end of the path.</summary>
            public int stones = 4;
            /// <summary>The path goes from the star this fraction of the way towards the phone.</summary>
            public float pathFraction = 0.5f;
            /// <summary>Stone width as a fraction of the path length.</summary>
            public float stoneSizeOfPath = 0.22f;
            /// <summary>Walks towards the phone that are measured (the child walks back to the star in between).</summary>
            public int passes = 3;
            public int minStepsPerFoot = 2;
            /// <summary>Seconds with the feet in view before the walk ends with whatever it has.</summary>
            public float timeoutSeconds = 60f;
            /// <summary>Total seconds (feet in view or not) before the walk ends anyway, so it can never hang.</summary>
            public float maxSeconds = 120f;
            /// <summary>The path's end stays this far (fraction of frame height) above the bottom of the camera image, so the feet stay in view.</summary>
            public float bottomMargin = 0.1f;
            /// <summary>Visibility needed for the heel and toe points used for the foot angle (capped at minVisibility).</summary>
            public float footMinVisibility = 0.3f;
            /// <summary>A heel or toe unsure for up to this long (seconds) does not end the step being measured.</summary>
            public float footLostSeconds = 0.4f;
            /// <summary>A heel slower than this (path lengths per second) is planted; faster than swingSpeed it is moving.</summary>
            public float stanceSpeed = 0.35f;
            public float swingSpeed = 0.8f;
            /// <summary>Seconds of a planted foot used for its angle.</summary>
            public float stanceSampleSeconds = 0.3f;
        }

        [Serializable]
        public class CameraSettings
        {
            /// <summary>Front camera vertical field of view (degrees) of the upright portrait image; tune per phone.</summary>
            public float frontVerticalFovDeg = 60f;
        }

        [Serializable]
        public class VoiceSettings
        {
            public bool enabled = true;
            /// <summary>Recorded lines in StreamingAssets/Content/{clipFolder}/{line id}{ext}, e.g. Voice/scan.found.mp3.</summary>
            public string clipFolder = "Voice";
            public string[] clipExtensions = { ".mp3", ".wav", ".ogg" };
            /// <summary>Lines without a recording are read out by the phone's text-to-speech.</summary>
            public bool textToSpeech = true;
            /// <summary>BCP-47 language tag for text-to-speech, e.g. "en-US".</summary>
            public string language = "en-US";
            /// <summary>1 = normal; children follow a slightly slower, higher voice more easily.</summary>
            public float speechRate = 0.9f;
            public float pitch = 1.15f;
            public float volume = 1f;
            /// <summary>A new instruction is spoken once it has been on screen this long (stops flicker chatter).</summary>
            public float stableSeconds = 0.6f;
            /// <summary>An instruction still on screen is repeated after this many seconds of silence (0 = never).</summary>
            public float repeatSeconds = 9f;
            /// <summary>Short sound on success moments (spot locked, pose held, step done); empty = built-in chime.</summary>
            public string successSound = "";
            public bool sounds = true;
        }

        /// <summary>The next-check reminder (a local notification the parent can ask for on the result screen).</summary>
        /// <summary>The "keep going?" question before the poses and walk, answered by holding a hand over a button.</summary>
        [Serializable]
        public class ChoiceSettings
        {
            /// <summary>Seconds a hand must stay over a button to pick it.</summary>
            public float dwellSeconds = 1.5f;
            /// <summary>Button centres from the screen's left and right edges (fraction of width).</summary>
            public float buttonX = 0.17f;
            /// <summary>Button centres from the bottom (fraction of height): about shoulder height of a child in view.</summary>
            public float buttonY = 0.6f;
        }

        /// <summary>A "learn more" sheet for one sign on the parent result screen.</summary>
        [Serializable]
        public class InfoEntry
        {
            /// <summary>The sign it is about: ShoulderTilt, HipTilt, Knees, HeadForward or Feet.</summary>
            public string sign = "";
            public string title = "";
            public string what = "";
            public string common = "";
            public string[] causes = Array.Empty<string>();
            public string[] effects = Array.Empty<string>();
            public string doctor = "";
            public SourceEntry[] sources = Array.Empty<SourceEntry>();
        }

        /// <summary>One cited source: a paper, model, library or document the app is built on.</summary>
        [Serializable]
        public class SourceEntry
        {
            public string title = "";
            /// <summary>Authors, venue and year, and what the app uses it for.</summary>
            public string detail = "";
            public string url = "";
        }

        [Serializable]
        public class ReminderSettings
        {
            public bool enabled = true;
            /// <summary>Months from the check to the reminder.</summary>
            public int months = 3;
            /// <summary>Hour of the day (0-23, phone's local time) the reminder shows.</summary>
            public int hour = 17;
        }

        public string appName = "App";
        public string mascotName = "Mascot";
        public ColorSettings colors = new();
        public AssetSettings assets = new();
        public MascotSettings mascot = new();
        public ThresholdSettings thresholds = new();
        public MeasurementSettings measurement = new();
        public PoseSettings[] poses = DefaultPoses();
        public WalkSettings walk = new();
        public CameraSettings camera = new();
        public VoiceSettings voice = new();
        public ReminderSettings reminder = new();
        public ChoiceSettings choice = new();
        /// <summary>Learn-more sheets, one per sign.</summary>
        public InfoEntry[] info = Array.Empty<InfoEntry>();
        /// <summary>Citations shown on the Sources screen.</summary>
        public SourceEntry[] sources = Array.Empty<SourceEntry>();

        // JsonUtility cannot read a dictionary, so "lines" is parsed separately.
        [NonSerialized] Dictionary<string, string> m_Lines = new();

        static readonly Dictionary<string, string> DefaultLines = new()
        {
            ["start.greeting"] = "Hi! I'm {mascot}. Let's check how you stand!",
            ["start.button"] = "Start check",
            ["scan.pointAtFloor"] = "Point the camera at the floor where your child will stand.",
            ["scan.noFloor"] = "Point at the floor in a lit area.",
            ["scan.found"] = "Floor found!",
            ["scan.useSpot"] = "Use this spot",
            ["scan.skip"] = "Skip",
            ["scan.unavailable"] = "Floor scan is not available on this phone. Skipping it.",
            ["scan.lookAround"] = "Move the phone slowly from side to side.",
            ["scan.locked"] = "Got it! That's the spot.",
            ["turn.instruction"] = "Turn the phone around and put it here, screen facing the room.",
            ["turn.continue"] = "Continue",
            ["turn.shelfHint"] = "Lean it on a shelf at chest height.",
            ["setup.stepIn"] = "Step in front of the camera.",
            ["setup.stepBack"] = "Step back",
            ["setup.moveLeft"] = "Move left",
            ["setup.moveRight"] = "Move right",
            ["setup.standOnStar"] = "Stand on the circle!",
            ["front.holdStill"] = "Stand still like a statue!",
            ["front.tryAgain"] = "Oops, you moved! Let's try once more.",
            ["front.done"] = "Great job!",
            ["front.almost"] = "Almost there, keep still!",
            ["side.turn"] = "Now turn sideways, like you are walking past me!",
            ["side.holdStill"] = "Stand still and look straight ahead!",
            ["side.tryAgain"] = "Oops, you moved! Let's try once more.",
            ["side.done"] = "Super! All done for now.",
            ["poses.faceMe"] = "Turn to face me again!",
            ["poses.airplane"] = "Be an airplane! Arms out wide.",
            ["poses.reachUp"] = "Reach up to the sky!",
            ["poses.star"] = "Make a big star! Arms and legs wide.",
            ["poses.hold"] = "Hold it...",
            ["poses.great"] = "Great pose!",
            ["poses.next"] = "Let's try the next one.",
            ["step.skip"] = "Skip step",
            ["poses.almost"] = "Almost! Keep holding!",
            ["walk.toStart"] = "Go back to the circle!",
            ["walk.towardMe"] = "Walk slowly to me on the stones!",
            ["walk.back"] = "Now walk back to the circle!",
            ["walk.done"] = "You walked like a pro!",
            ["walk.again"] = "Nice walking! One more time.",
            ["results.title"] = "Check results",
            ["results.ShoulderTilt"] = "Shoulder tilt",
            ["results.HipTilt"] = "Hip tilt",
            ["results.KneeLeft"] = "Left knee",
            ["results.KneeRight"] = "Right knee",
            ["results.HeadForward"] = "Head forward",
            ["results.FootLeft"] = "Left foot angle",
            ["results.FootRight"] = "Right foot angle",
            ["results.poses"] = "Poses held",
            ["results.flag"] = "(outside range)",
            ["results.note"] = "Limits from studies of healthy children (see Sources), not checked by a clinician. This is not a diagnosis.",
            ["badge.title"] = "You did it!",
            ["badge.name"] = "Super Stander badge",
            ["badge.say"] = "You earned a badge! Now show it to your grown-up.",
            ["badge.parentHold"] = "Grown-ups: press and hold",
            ["result.parentTitle"] = "Results for grown-ups",
            ["result.good"] = "Looks good. Next check in 3 months.",
            ["result.goodDetail"] = "Everything we checked was within the expected range.",
            ["result.signs"] = "We noticed a few signs. You may think of seeing a doctor.",
            ["result.incomplete"] = "No signs found in what we could measure, but some parts could not be measured. Please try the check again.",
            ["result.signsLabel"] = "What we noticed:",
            ["result.notMeasuredLabel"] = "Could not measure:",
            ["result.notDiagnosis"] = "This is not a diagnosis.",
            ["result.details"] = "Measured values",
            ["result.again"] = "Check again",
            ["result.close"] = "Close",
            ["reminder.button"] = "Remind me to check again in {months} months",
            ["reminder.set"] = "Reminder set for {date}.",
            ["reminder.denied"] = "Notifications are off for this app. Tap to open settings.",
            ["reminder.unavailable"] = "Reminders are not available on this phone.",
            ["reminder.title"] = "Time for a posture check!",
            ["reminder.text"] = "It has been {months} months. {mascot} is ready for another check.",
            ["reminder.channel"] = "Check reminders",
            ["reminder.channelInfo"] = "A reminder when the next posture check is due.",
            ["choice.say"] = "Great standing! Want to do some moves and walking too? Hold your hand on a button.",
            ["choice.title"] = "Standing check done!",
            ["choice.question"] = "Go on to the moves and walking?",
            ["choice.hint"] = "Hold a hand over a button, or tap it.",
            ["choice.yes"] = "Keep going",
            ["choice.no"] = "Finish",
            ["choice.finished"] = "All done! Great job!",
            ["poses.stepBack"] = "Take a step back so I can see your hands!",
            ["walk.intro"] = "Now let's walk! Watch the little walker. Walk slowly to me on the stones, facing me, then go back. Three times!",
            ["walk.guide.title"] = "How to walk",
            ["walk.guide.step1"] = "Stand at the start (the circle, or where you began).",
            ["walk.guide.step2"] = "Walk slowly to me on the stones, facing me.",
            ["walk.guide.step3"] = "Keep your feet in the picture: stop at the last stone.",
            ["walk.guide.step4"] = "Walk back to the start, then do it again.",
            ["walk.guide.count"] = "Walk {0} of {1}",
            ["walk.guide.steps"] = "{0} steps counted",
            ["walk.guide.feet.ok"] = "Feet seen",
            ["walk.guide.feet.bad"] = "Feet not in the picture",
            ["walk.guide.facing.ok"] = "Facing the phone",
            ["walk.guide.facing.bad"] = "Not facing the phone",
            ["walk.guide.clear.ok"] = "Heels and toes clear",
            ["walk.guide.clear.bad"] = "Heels and toes hard to see",
            ["walk.problem.FeetOutOfView"] = "I lost your feet! Keep them in the picture, and stop at the last stone.",
            ["walk.problem.NotFacing"] = "Walk facing me, so I can see your face!",
            ["walk.problem.FeetUnclear"] = "I couldn't see your heels and toes. Socks or shoes help, and more light!",
            ["walk.problem.NoSteps"] = "I couldn't count your steps. Walk slowly, with normal steps, no sliding or running!",
            ["walk.problem.NotAtStart"] = "Go all the way back to the start first!",
            ["walk.why.FeetOutOfView"] = "the feet were often outside the camera picture. Put the phone further away or a little lower, so the feet stay in view up to the last stone.",
            ["walk.why.NotFacing"] = "the child was not facing the phone while walking towards it.",
            ["walk.why.FeetUnclear"] = "the heels and toes were hard to see. More light, and socks or shoes that stand out from the floor, help.",
            ["walk.why.NoSteps"] = "no clear steps could be counted. Slow, normal steps work best; sliding, running or standing still give none.",
            ["walk.why.NotAtStart"] = "the child did not go back to the start between walks, so no walk began.",
            ["walk.why.Skipped"] = "the walk was skipped.",
            ["walk.why.None"] = "not enough steps were counted on both feet.",
            ["walk.toStartNoCircle"] = "Go back to where you started!",
            ["walk.backNoCircle"] = "Now walk back to where you started!",
            ["result.goodPartial"] = "Looks good for what we checked.",
            ["result.notCheckedLabel"] = "Not checked (finished early):",
            ["snap.walk"] = "Walking",
            ["detail.title"] = "What we measured here",
            ["detail.ok"] = "In the expected range",
            ["detail.flag"] = "Outside the expected range",
            ["detail.notMeasured"] = "Could not measure",
            ["range.within"] = "Expected: within ±{max} either way",
            ["range.between"] = "Expected: {min} to {max}",
            ["range.below"] = "Expected: up to {max} forward",
            ["about.ShoulderTilt"] = "How level the shoulders are, seen from the front. 0° is level; + means the left shoulder is higher.",
            ["about.HipTilt"] = "How level the hips are, seen from the front. 0° is level; + means the left hip is higher.",
            ["about.KneeLeft"] = "How much the left leg bends at the knee, seen from the front. + means the knee leans in (knock-knee), − means it bows out.",
            ["about.KneeRight"] = "How much the right leg bends at the knee, seen from the front. + means the knee leans in (knock-knee), − means it bows out.",
            ["about.HeadForward"] = "How far the head sits forward of the shoulder, seen from the side. 0° means the ear is straight above the shoulder.",
            ["about.FootLeft"] = "Which way the left foot points while walking. + means toes out, − means toes in.",
            ["about.FootRight"] = "Which way the right foot points while walking. + means toes out, − means toes in.",
            ["basis.ShoulderTilt"] = "Limit from healthy children aged 6–10 (Souza et al. 2022). See Sources.",
            ["basis.HipTilt"] = "Limit from healthy children aged 6–10 (Souza et al. 2022). See Sources.",
            ["basis.KneeLeft"] = "Limit from healthy children aged 2–11 (Heath & Staheli 1993). See Sources.",
            ["basis.KneeRight"] = "Limit from healthy children aged 2–11 (Heath & Staheli 1993). See Sources.",
            ["basis.HeadForward"] = "Placeholder limit, not taken from a study yet.",
            ["basis.FootLeft"] = "Limit from children and adults (Staheli 1983). See Sources.",
            ["basis.FootRight"] = "Limit from children and adults (Staheli 1983). See Sources.",
            ["detail.pose.held"] = "Held for {hold} seconds (after {seconds} seconds of trying).",
            ["detail.pose.notHeld"] = "Not held within the time limit ({timeout} seconds).",
            ["detail.pose.about"] = "Guided poses show balance and how the arms and legs move. They are not compared with health limits.",
            ["detail.pose.limbs"] = "Arm and leg angles when the picture was taken (0° = hanging down, 90° = straight out, 180° = straight up):",
            ["detail.pose.limb"] = "{name}: {angle} (aim {target} ± {tol})",
            ["detail.pose.limbOk"] = "matches",
            ["detail.pose.limbOff"] = "off",
            ["detail.pose.limbHidden"] = "not seen",
            ["segname.leftUpperArm"] = "Left upper arm",
            ["segname.leftForearm"] = "Left forearm",
            ["segname.rightUpperArm"] = "Right upper arm",
            ["segname.rightForearm"] = "Right forearm",
            ["segname.leftThigh"] = "Left thigh",
            ["segname.leftShin"] = "Left shin",
            ["segname.rightThigh"] = "Right thigh",
            ["segname.rightShin"] = "Right shin",
            ["info.learnLabel"] = "Learn about each sign",
            ["info.learnHint"] = "Tap one to see what it is, what can cause it and when to see a doctor.",
            ["info.noticed"] = "noticed",
            ["info.learnMore"] = "Learn more",
            ["info.section.what"] = "What it is",
            ["info.section.common"] = "How common is it?",
            ["info.section.causes"] = "What can cause it",
            ["info.section.effects"] = "What it can lead to",
            ["info.section.doctor"] = "When to see a doctor",
            ["info.section.sources"] = "Sources",
            ["info.disclaimer"] = "General information from the sources above, not advice about your child. This app does not diagnose; talk to a doctor if you are worried.",
            ["info.figureHint.ShoulderTilt"] = "The shoulder line tilts; it turns orange past the app's limit.",
            ["info.figureHint.HipTilt"] = "The hip line tilts; it turns orange past the app's limit.",
            ["info.figureHint.Knees"] = "Knees bowing out, straight, then leaning in (knock knees).",
            ["info.figureHint.HeadForward"] = "Seen from the side: the head moves forward of the shoulder.",
            ["info.figureHint.Feet"] = "Seen from above, walking up: feet turning out, then in.",
            ["sources.button"] = "Sources",
            ["sources.title"] = "Sources and credits",
            ["sources.intro"] = "The methods, models and tools this app is built on. Tap a source to open it.",
            ["sources.limitsNote"] = "Shoulder, hip, knee and foot limits come from the studies of healthy children listed above (Flag limits). The head-forward limit is still a placeholder. The limits have not been checked by a clinician, and the phone measures less precisely than the methods in these studies. This is not a diagnosis.",
            ["result.positions"] = "Positions",
            ["result.positionsHint"] = "Tap a picture to see it bigger, with what we measured there. Orange lines show what we noticed.",
            ["snap.front"] = "Standing, front",
            ["snap.side"] = "Standing, side",
            ["snap.held"] = "held",
            ["snap.notHeld"] = "not held",
            ["posename.airplane"] = "Airplane",
            ["posename.reachUp"] = "Reach up",
            ["posename.star"] = "Star",
            ["sign.ShoulderTilt"] = "One shoulder sits higher than the other.",
            ["sign.HipTilt"] = "One hip sits higher than the other.",
            ["sign.KneesIn"] = "The knees lean in towards each other.",
            ["sign.KneesOut"] = "The knees bow outwards.",
            ["sign.HeadForward"] = "The head sits forward of the shoulders.",
            ["sign.FeetOut"] = "The feet turn out a lot when walking.",
            ["sign.FeetIn"] = "The feet turn in when walking.",
            ["signName.ShoulderTilt"] = "Shoulders",
            ["signName.HipTilt"] = "Hips",
            ["signName.Knees"] = "Knees",
            ["signName.HeadForward"] = "Head position (side view)",
            ["signName.Feet"] = "Feet when walking",
        };

        static AppConfig s_Current;

        /// <summary>The loaded config; built-in defaults if the file is missing or broken.</summary>
        public static AppConfig Current => s_Current ??= Load();

        /// <summary>Every line id, from the built-in defaults and config.json (for preloading voice recordings).</summary>
        public IEnumerable<string> LineKeys
        {
            get
            {
                var keys = new HashSet<string>(DefaultLines.Keys);
                keys.UnionWith(m_Lines.Keys);
                return keys;
            }
        }

        /// <summary>A text line by key, with {app} and {mascot} filled in.</summary>
        public string Line(string key)
        {
            if (!m_Lines.TryGetValue(key, out var text) && !DefaultLines.TryGetValue(key, out text)) text = key;
            return text.Replace("{app}", appName).Replace("{mascot}", mascotName);
        }

        public static Color ParseColor(string hex, Color fallback) =>
            ColorUtility.TryParseHtmlString(hex, out var c) ? c : fallback;

        public Color UiColor => ParseColor(colors.ui, new Color(0.62f, 0.62f, 0.62f));
        public Color PostureLineColor => ParseColor(colors.postureLine, Color.white);
        public Color PostureLineOutOfRangeColor => ParseColor(colors.postureLineOutOfRange, new Color(1f, 0.55f, 0f));
        public Color GhostColor => ParseColor(colors.ghost, new Color(1f, 1f, 1f, 0.5f));
        public Color GhostMatchedColor => ParseColor(colors.ghostMatched, new Color(0.3f, 0.85f, 0.4f, 0.9f));
        public Color BubbleBorderColor => ParseColor(colors.bubbleBorder, new Color(0.08f, 0.72f, 0.65f));
        public Color BackgroundColor => ParseColor(colors.background, new Color(0.06f, 0.09f, 0.16f));

        /// <summary>Loads an image from StreamingAssets/Content; null if missing.</summary>
        public static Texture2D LoadContentImage(string fileName, bool nonReadable = false)
        {
            if (string.IsNullOrEmpty(fileName)) return null;
            string path = Path.Combine(Application.streamingAssetsPath, "Content", fileName);
            try
            {
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = fileName };
                if (tex.LoadImage(ReadBytes(path), nonReadable)) return tex;
                UnityEngine.Object.Destroy(tex);
                Debug.LogWarning($"Not an image: {path}");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Could not load {path}: {e.Message}");
            }
            return null;
        }

        static AppConfig Load()
        {
            string path = Path.Combine(Application.streamingAssetsPath, "config.json");
            var config = new AppConfig();
            try
            {
                string json = Encoding.UTF8.GetString(ReadBytes(path));
                JsonUtility.FromJsonOverwrite(json, config); // keys missing from the file keep their defaults
                config.m_Lines = ParseLines(json);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Could not read {path}, using defaults: {e.Message}");
            }
            return config;
        }

        /// <summary>Reads the flat "lines": { "key": "text", ... } object.</summary>
        static Dictionary<string, string> ParseLines(string json)
        {
            var lines = new Dictionary<string, string>();
            var block = Regex.Match(json, "\"lines\"\\s*:\\s*\\{(?<body>[^{}]*)\\}");
            if (!block.Success) return lines;
            foreach (Match m in Regex.Matches(block.Groups["body"].Value,
                         "\"(?<key>(?:[^\"\\\\]|\\\\.)*)\"\\s*:\\s*\"(?<value>(?:[^\"\\\\]|\\\\.)*)\""))
                lines[Unescape(m.Groups["key"].Value)] = Unescape(m.Groups["value"].Value);
            return lines;
        }

        static string Unescape(string s)
        {
            if (s.IndexOf('\\') < 0) return s;
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c != '\\' || i + 1 >= s.Length) { sb.Append(c); continue; }
                char n = s[++i];
                switch (n)
                {
                    case 'n': sb.Append('\n'); break;
                    case 't': sb.Append('\t'); break;
                    case 'u' when i + 4 < s.Length:
                        sb.Append((char)Convert.ToInt32(s.Substring(i + 1, 4), 16));
                        i += 4;
                        break;
                    default: sb.Append(n); break; // \" \\ \/
                }
            }
            return sb.ToString();
        }

        static byte[] ReadBytes(string path)
        {
            // On Android StreamingAssets sits inside the APK, so it has to be read as a web request.
            if (!path.Contains("://")) return File.ReadAllBytes(path);
            using var request = UnityWebRequest.Get(path);
            var op = request.SendWebRequest();
            while (!op.isDone) { } // small local file, done within milliseconds
            if (request.result != UnityWebRequest.Result.Success) throw new Exception(request.error);
            return request.downloadHandler.data;
        }
    }
}
