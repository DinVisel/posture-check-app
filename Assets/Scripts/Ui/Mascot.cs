using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace PostureCheck
{
    /// <summary>
    /// The mascot: an image in the top-left corner with a speech bubble. It has a mood (idle, copying, happy,
    /// waving), each with its own image from config "assets" (falls back to the idle image), and while copying
    /// it mirrors the child's live shoulder and hip tilt.
    /// Frame animations from config "mascot.clips" play per mood, and per line ("mascot.lineClips", e.g. stepping
    /// back while it asks the child to step back); a mood without a clip shows its image.
    /// To copy the child, the picture is cut at the waist: the top half tilts with the shoulders and the bottom
    /// half with the hips. Without a clip, waving rocks and happy bounces.
    /// </summary>
    public class Mascot : MonoBehaviour
    {
        public enum Mood { Idle, Copying, Happy, Waving }

        const float Size = 260f;
        /// <summary>Gap from the top of the screen (reference pixels), clear of the status bar and notch.</summary>
        const float TopMargin = 90f;
        /// <summary>Width of the speech bubble's coloured edge (reference pixels).</summary>
        const float BubbleEdge = 3f * Ui.DesignScale;
        /// <summary>Corner radius of the speech bubble (reference pixels).</summary>
        const float BubbleRadius = 22f * Ui.DesignScale;

        Canvas m_Canvas;
        RectTransform m_Body;
        RawImage m_Top, m_Bottom;
        Image m_Bubble;
        RectTransform m_BubbleRoot;
        Text m_Text;
        string m_Line;

        Texture2D m_Idle;
        readonly Texture2D[] m_MoodImages = new Texture2D[4];
        float m_TopDeg, m_BottomDeg, m_MoodTime;

        readonly Dictionary<string, AppConfig.MascotClip> m_Clips = new();
        readonly Dictionary<string, Texture2D[]> m_Frames = new();
        string m_LineKey, m_Playing;
        float m_ClipTime;

        public Mood Current { get; private set; } = Mood.Idle;

        /// <summary>Set by the flow while the mascot should copy the child; null = stand straight.</summary>
        public Measure CopyFrom { get; set; }
        /// <summary>True when the camera image is shown mirrored, so the mascot copies like a mirror too.</summary>
        public bool CopyMirrored { get; set; } = true;
        /// <summary>The guided pose under way (its id), for line clips that belong to one pose; null otherwise.</summary>
        public string PoseId { get; set; }

        void Awake()
        {
            m_Canvas = Ui.Canvas("MascotCanvas", transform, 30);
            var root = Ui.SafeArea(m_Canvas.transform); // below the notch / Dynamic Island

            var assets = AppConfig.Current.assets;
            m_Idle = AppConfig.LoadContentImage(assets.mascotIdle);
            m_MoodImages[(int)Mood.Idle] = m_Idle;
            m_MoodImages[(int)Mood.Copying] = AppConfig.LoadContentImage(assets.mascotCopying) ?? m_Idle;
            m_MoodImages[(int)Mood.Happy] = AppConfig.LoadContentImage(assets.mascotHappy) ?? m_Idle;
            m_MoodImages[(int)Mood.Waving] = AppConfig.LoadContentImage(assets.mascotWaving) ?? m_Idle;
            foreach (var c in AppConfig.Current.mascot.clips ?? System.Array.Empty<AppConfig.MascotClip>())
                if (c != null && !string.IsNullOrEmpty(c.id)) m_Clips[c.id] = c;

            var bodyGo = new GameObject("MascotBody", typeof(RectTransform));
            bodyGo.transform.SetParent(root, false);
            m_Body = (RectTransform)bodyGo.transform;
            m_Body.anchorMin = m_Body.anchorMax = new Vector2(0f, 1f); // top-left corner
            m_Body.pivot = new Vector2(0.5f, 0f); // rock and bounce around the feet
            m_Body.anchoredPosition = BodyPosition(0f);
            m_Body.sizeDelta = new Vector2(Size, Size);

            // Both halves hinge at the waist (the middle of the image).
            m_Top = Half("Top", new Rect(0f, 0.5f, 1f, 0.5f), pivotY: 0f);
            m_Bottom = Half("Bottom", new Rect(0f, 0f, 1f, 0.5f), pivotY: 1f);

            // Rounded bubble: the outer panel is the coloured edge, the white panel sits inside it.
            // Look of the prototype's speech bubble (speech-bubble-spatial): white, 3 px teal edge, soft shadow.
            // The root holds the shadow behind the edge, so all of it moves, pulses and hides together.
            m_BubbleRoot = new GameObject("Bubble", typeof(RectTransform)).GetComponent<RectTransform>();
            m_BubbleRoot.SetParent(root, false);
            Ui.Place(m_BubbleRoot, new Vector2(0f, 1f), new Vector2(720, 240));
            var b = m_BubbleRoot;
            b.pivot = new Vector2(0f, 0.5f);
            b.anchoredPosition = new Vector2(300, -TopMargin - Size / 2); // level with the mascot's middle
            Ui.Shadow(b, Ui.Theme.A(Ui.Theme.Navy900, 0.24f), 30f, new Vector2(0f, -24f));
            m_Bubble = Ui.Panel(b, "Edge", new Vector2(0.5f, 0.5f), new Vector2(720, 240), AppConfig.Current.BubbleBorderColor);
            Ui.Round(m_Bubble, BubbleRadius);
            var inner = Ui.Panel(b, "Inside", new Vector2(0.5f, 0.5f), new Vector2(720 - 2 * BubbleEdge, 240 - 2 * BubbleEdge),
                                 new Color(1f, 1f, 1f, 0.97f));
            Ui.Round(inner, BubbleRadius - BubbleEdge);
            // Large text so a child 2-3 m away can read it; shrinks only for long lines.
            m_Text = Ui.Text(inner.rectTransform, "Line", new Vector2(0.5f, 0.5f), new Vector2(660, 210), 62);
            m_Text.resizeTextForBestFit = true;
            m_Text.resizeTextMinSize = 40;
            m_Text.resizeTextMaxSize = 62;
            m_Text.font = Ui.HeavyFont;
            m_Text.color = Ui.Theme.Navy900; // deep navy text

            SetMood(Mood.Idle);
            Say(null);
        }

        RawImage Half(string name, Rect uv, float pivotY)
        {
            var go = new GameObject(name, typeof(RawImage));
            go.transform.SetParent(m_Body, false);
            var img = go.GetComponent<RawImage>();
            img.uvRect = uv;
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, pivotY);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(Size, Size / 2);
            return img;
        }

        /// <summary>Changes the mascot's image and animation.</summary>
        public void SetMood(Mood mood)
        {
            if (mood != Current) m_MoodTime = 0f;
            Current = mood;
            var tex = m_MoodImages[(int)mood];
            ShowTexture(tex);
        }

        void ShowTexture(Texture2D tex)
        {
            if (m_Top.texture != tex) m_Top.texture = m_Bottom.texture = tex;
            m_Top.enabled = m_Bottom.enabled = tex != null;
        }

        /// <summary>Loads every clip in the background, one clip per frame, so none stalls when it first plays.</summary>
        IEnumerator Start()
        {
            foreach (var id in new List<string>(m_Clips.Keys))
            {
                Frames(id);
                yield return null;
            }
        }

        /// <summary>The clip's frames, loaded on first use; null if the clip is unknown or has no images.</summary>
        Texture2D[] Frames(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (m_Frames.TryGetValue(id, out var frames)) return frames;
            if (!m_Clips.TryGetValue(id, out var clip)) { m_Frames[id] = null; return null; }

            var names = new List<string>();
            if (clip.files != null && clip.files.Length > 0) names.AddRange(clip.files);
            else for (int i = 0; i < clip.frames; i++) names.Add($"frame{i:0000}.png");
            var list = new List<Texture2D>(names.Count);
            foreach (var n in names)
            {
                string file = string.IsNullOrEmpty(clip.folder) ? n : clip.folder.TrimEnd('/') + "/" + n;
                var tex = AppConfig.LoadContentImage(file, nonReadable: true); // GPU copy only
                if (tex != null) list.Add(tex);
            }
            frames = list.Count > 0 ? list.ToArray() : null;
            if (frames == null) Debug.LogWarning($"Mascot clip '{id}' has no images");
            m_Frames[id] = frames;
            return frames;
        }

        void OnDestroy()
        {
            // "Check again" reloads the scene; free the frames instead of loading a second set.
            foreach (var frames in m_Frames.Values)
                if (frames != null) foreach (var t in frames) Destroy(t);
            m_Frames.Clear();
        }

        string MoodClip(Mood mood)
        {
            var cfg = AppConfig.Current.mascot;
            return mood switch
            {
                Mood.Copying => cfg.copyingClip,
                Mood.Happy => cfg.happyClip,
                Mood.Waving => cfg.wavingClip,
                _ => cfg.idleClip,
            };
        }

        /// <summary>The clip for the line on show (one for the current pose first); null if none.</summary>
        string LineClip()
        {
            if (string.IsNullOrEmpty(m_LineKey)) return null;
            string any = null;
            foreach (var lc in AppConfig.Current.mascot.lineClips ?? System.Array.Empty<AppConfig.MascotLineClip>())
            {
                if (lc == null || lc.line != m_LineKey) continue;
                if (string.IsNullOrEmpty(lc.pose)) any ??= lc.clip;
                else if (lc.pose == PoseId) return lc.clip;
            }
            return any;
        }

        /// <summary>Picks the clip (line first, then mood) and shows its current frame; false = no clip, show the mood image.</summary>
        bool PlayClip(out bool lineClip)
        {
            string id = LineClip();
            lineClip = Frames(id) != null;
            if (!lineClip) id = MoodClip(Current);
            var frames = Frames(id);
            if (frames == null) { m_Playing = null; return false; }

            if (id != m_Playing) { m_Playing = id; m_ClipTime = 0f; }
            else m_ClipTime += Time.deltaTime;
            var clip = m_Clips[id];
            int i = Mathf.FloorToInt(m_ClipTime * Mathf.Max(0.01f, clip.fps));
            i = clip.loop ? i % frames.Length : Mathf.Min(i, frames.Length - 1);
            ShowTexture(frames[i]);
            return true;
        }

        void Update()
        {
            m_MoodTime += Time.deltaTime;
            var cfg = AppConfig.Current.mascot;
            bool clip = PlayClip(out bool lineClip);
            if (!clip) ShowTexture(m_MoodImages[(int)Current]);

            // Copy the child's tilt, exaggerated a little so small tilts show; ease back to straight otherwise.
            float topTarget = 0f, bottomTarget = 0f;
            if (Current == Mood.Copying && CopyFrom != null && !lineClip)
            {
                // Tilt is positive when the child's left side is higher. Mirrored, their left is on the
                // screen's left, and raising the left side of a UI element means turning it clockwise (-z).
                float sign = CopyMirrored ? -1f : 1f;
                if (CopyFrom.Shoulders.Valid) topTarget = Copy(CopyFrom.Shoulders.Deg, cfg) * sign;
                if (CopyFrom.Hips.Valid) bottomTarget = Copy(CopyFrom.Hips.Deg, cfg) * sign;
            }
            // The bubble's edge turns the out-of-range colour while the copied tilt is past its threshold.
            bool alert = Current == Mood.Copying && CopyFrom != null &&
                         ((CopyFrom.Shoulders.Valid && CopyFrom.Shoulders.OutOfRange) || (CopyFrom.Hips.Valid && CopyFrom.Hips.OutOfRange));
            m_Bubble.color = alert ? AppConfig.Current.PostureLineOutOfRangeColor : AppConfig.Current.BubbleBorderColor;

            float k = cfg.copyFollowSeconds <= 0f ? 1f : 1f - Mathf.Exp(-Time.deltaTime / cfg.copyFollowSeconds);
            m_TopDeg = Mathf.Lerp(m_TopDeg, topTarget, k);
            m_BottomDeg = Mathf.Lerp(m_BottomDeg, bottomTarget, k);
            m_Top.rectTransform.localRotation = Quaternion.Euler(0f, 0f, m_TopDeg);
            m_Bottom.rectTransform.localRotation = Quaternion.Euler(0f, 0f, m_BottomDeg);

            // Moods without a clip move the whole body instead.
            float rock = !clip && Current == Mood.Waving ? Mathf.Sin(m_MoodTime * 6f) * 6f : 0f;
            float hop = !clip && Current == Mood.Happy ? Mathf.Abs(Mathf.Sin(m_MoodTime * 7f)) * 18f : 0f;
            m_Body.localRotation = Quaternion.Euler(0f, 0f, rock);
            m_Body.anchoredPosition = BodyPosition(hop);

            // The bubble pulses gently while the line is being spoken.
            float talk = AudioPlayer.Speaking ? 1f + 0.025f * Mathf.Abs(Mathf.Sin(Time.time * 11f)) : 1f;
            var bs = m_BubbleRoot.localScale.x;
            m_BubbleRoot.localScale = Vector3.one * Mathf.Lerp(bs, talk, 1f - Mathf.Exp(-Time.deltaTime * 20f));
        }

        /// <summary>Where the mascot's feet go: under the top margin, lifted by <paramref name="hop"/>.</summary>
        static Vector2 BodyPosition(float hop) => new(30 + Size / 2, -TopMargin - Size + hop);

        static float Copy(float deg, AppConfig.MascotSettings cfg) =>
            Mathf.Clamp(deg * cfg.copyGain, -cfg.copyMaxDeg, cfg.copyMaxDeg);

        /// <summary>
        /// Shows the line with this id from config "lines" and speaks it (<see cref="AudioPlayer"/>).
        /// Call it every frame for an instruction: it is spoken once it stays, and repeated while it stays.
        /// <paramref name="now"/> = feedback for something that just happened: spoken at once, not repeated.
        /// Null hides the bubble.
        /// </summary>
        public void Line(string key, bool now = false)
        {
            Say(string.IsNullOrEmpty(key) ? null : AppConfig.Current.Line(key));
            m_LineKey = key;
            if (now) AudioPlayer.SayNow(key);
            else AudioPlayer.Show(key);
        }

        /// <summary>Shows a line in the speech bubble without speaking it; null or empty hides the bubble.</summary>
        public void Say(string line)
        {
            m_LineKey = null; // a line set by text has no clip; Line() sets its key after this
            if (line == m_Line) return;
            m_Line = line;
            bool show = !string.IsNullOrEmpty(line);
            m_BubbleRoot.gameObject.SetActive(show);
            if (show) m_Text.text = line;
        }

        /// <summary>Shows or hides the whole mascot (image and bubble).</summary>
        public void SetVisible(bool visible) => m_Canvas.gameObject.SetActive(visible);
    }
}
