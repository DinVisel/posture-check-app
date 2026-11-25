using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace PostureCheck
{
    /// <summary>
    /// Voice lines and sounds (step 3.6), keyed by line id like the texts in config.json "lines".
    /// A line is played from a recording in StreamingAssets/Content/Voice/{line id}.mp3 (or .wav/.ogg) when the
    /// design team has supplied one, otherwise the phone's own text-to-speech reads the line's text
    /// (Android TextToSpeech, iOS AVSpeechSynthesizer; in the Editor the desktop's speech, for testing).
    ///
    /// Two ways to speak:
    /// <list type="bullet">
    /// <item><see cref="Show"/>: the instruction currently on screen, called every frame. It is spoken once it
    /// has stayed for a moment (so flickering hints do not chatter), and repeated after a pause while the child
    /// still has not done it.</item>
    /// <item><see cref="SayNow"/>: feedback for something that just happened ("Great pose!"), spoken at once.</item>
    /// </list>
    /// Created on first use; needs no scene object.
    /// </summary>
    public class AudioPlayer : MonoBehaviour
    {
        static AudioPlayer s_Instance;

        AudioSource m_Voice, m_Sfx;
        ITextToSpeech m_Tts;
        AudioClip m_Chime;
        readonly Dictionary<string, AudioClip> m_Clips = new(); // null value = no recording for this line
        readonly HashSet<string> m_Loading = new();

        string m_Shown;          // instruction on screen now
        float m_ShownSince;
        string m_Instruction;    // last instruction spoken (so it is not spoken twice)
        bool m_Repeat = true;    // repeat m_Instruction while it stays on screen
        bool m_Feedback;         // a feedback line is playing; instructions wait for it to finish
        float m_SilentSince;     // when the last speech ended (for repeats)
        bool m_WasSpeaking;
        string m_Waiting;        // line waiting for its recording lookup before it can be spoken

        static AppConfig.VoiceSettings Settings => AppConfig.Current.voice;

        static AudioPlayer Instance
        {
            get
            {
                if (s_Instance != null) return s_Instance;
                var go = new GameObject("AudioPlayer");
                DontDestroyOnLoad(go);
                s_Instance = go.AddComponent<AudioPlayer>();
                return s_Instance;
            }
        }

        /// <summary>True while a line is being spoken (the mascot's bubble pulses).</summary>
        public static bool Speaking => s_Instance != null && (s_Instance.IsSpeaking || s_Instance.m_Waiting != null);

        /// <summary>
        /// The instruction now on screen (null = none). Call it every frame while the line is shown;
        /// it speaks when the line is new and stable, and repeats it after <see cref="AppConfig.VoiceSettings.repeatSeconds"/>.
        /// </summary>
        public static void Show(string key)
        {
            if (!Settings.enabled) return;
            Instance.ShowLine(key);
        }

        /// <summary>
        /// Speaks a line at once, cutting off whatever is being said; the next instruction waits until it ends.
        /// By default it also counts as the line on screen, so showing the same line next does not speak it again.
        /// <paramref name="repeat"/>: repeat it like an instruction while it stays on screen.
        /// <paramref name="aside"/>: a quick word of encouragement over an instruction that stays on screen
        /// (that instruction is neither spoken again nor replaced).
        /// </summary>
        public static void SayNow(string key, bool repeat = false, bool aside = false)
        {
            if (!Settings.enabled || string.IsNullOrEmpty(key)) return;
            var p = Instance;
            if (!aside)
            {
                p.m_Shown = p.m_Instruction = key;
                p.m_ShownSince = Time.unscaledTime;
                p.m_Repeat = repeat;
            }
            p.Speak(key);
            p.m_Feedback = true;
        }

        /// <summary>A short happy sound for success moments.</summary>
        public static void Success()
        {
            if (!Settings.enabled || !Settings.sounds) return;
            var p = Instance;
            if (p.m_Chime != null) p.m_Sfx.PlayOneShot(p.m_Chime, Settings.volume * 0.8f);
        }

        /// <summary>Stops any speech now and forgets the line on screen (call when a screen closes).</summary>
        public static void Stop()
        {
            if (s_Instance == null) return;
            s_Instance.StopSpeech();
            s_Instance.m_Waiting = null;
            s_Instance.m_Shown = s_Instance.m_Instruction = null;
            s_Instance.m_Feedback = false;
        }

        void Awake()
        {
            if (FindAnyObjectByType<AudioListener>() == null) gameObject.AddComponent<AudioListener>();
            m_Voice = gameObject.AddComponent<AudioSource>();
            m_Voice.playOnAwake = false;
            m_Voice.spatialBlend = 0f;
            m_Sfx = gameObject.AddComponent<AudioSource>();
            m_Sfx.playOnAwake = false;
            m_Sfx.spatialBlend = 0f;

            m_Chime = MakeChime();
            if (!string.IsNullOrEmpty(Settings.successSound))
                StartCoroutine(LoadClip(ContentUri(Settings.successSound), c => { if (c != null) m_Chime = c; }));

            if (Settings.textToSpeech) m_Tts = TextToSpeech.Create(Settings);
            StartCoroutine(PreloadRecordings());
        }

        void OnDestroy()
        {
            m_Tts?.Dispose();
            m_Tts = null;
            if (s_Instance == this) s_Instance = null;
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) StopSpeech();
        }

        bool IsSpeaking => m_Voice.isPlaying || (m_Tts != null && m_Tts.Speaking);

        void ShowLine(string key)
        {
            if (key != m_Shown)
            {
                m_Shown = key;
                m_ShownSince = Time.unscaledTime;
                m_Repeat = true;
            }
        }

        void Update()
        {
            if (m_Waiting != null && m_Clips.ContainsKey(m_Waiting))
            {
                string key = m_Waiting;
                m_Waiting = null;
                Play(key);
            }

            bool speaking = IsSpeaking || m_Waiting != null;
            if (m_WasSpeaking && !speaking)
            {
                m_SilentSince = Time.unscaledTime;
                m_Feedback = false;
            }
            m_WasSpeaking = speaking;
            if (m_Feedback && speaking) return; // let feedback finish

            if (string.IsNullOrEmpty(m_Shown)) return;
            var s = Settings;
            float now = Time.unscaledTime;
            if (m_Shown != m_Instruction)
            {
                if (now - m_ShownSince >= s.stableSeconds) SpeakInstruction();
            }
            else if (m_Repeat && s.repeatSeconds > 0f && !speaking && now - m_SilentSince >= s.repeatSeconds &&
                     now - m_ShownSince >= s.repeatSeconds)
            {
                SpeakInstruction();
            }
        }

        void SpeakInstruction()
        {
            m_Instruction = m_Shown;
            m_Feedback = false;
            Speak(m_Shown);
        }

        void Speak(string key)
        {
            StopSpeech();
            m_WasSpeaking = true;
            m_SilentSince = Time.unscaledTime;
            if (m_Clips.ContainsKey(key)) Play(key);
            else
            {
                // Not looked up yet: find out whether there is a recording first (takes a frame or two).
                m_Waiting = key;
                if (!m_Loading.Contains(key)) StartCoroutine(FindRecording(key));
            }
        }

        void Play(string key)
        {
            if (m_Clips.TryGetValue(key, out var clip) && clip != null)
            {
                m_Voice.clip = clip;
                m_Voice.volume = Settings.volume;
                m_Voice.Play();
                return;
            }
            string text = AppConfig.Current.Line(key);
            if (m_Tts != null && !string.IsNullOrEmpty(text) && text != key) m_Tts.Speak(text);
        }

        void StopSpeech()
        {
            if (m_Voice != null) m_Voice.Stop();
            m_Tts?.Stop();
        }

        IEnumerator PreloadRecordings()
        {
            foreach (var key in AppConfig.Current.LineKeys)
                if (!m_Clips.ContainsKey(key) && !m_Loading.Contains(key))
                    yield return FindRecording(key);
        }

        IEnumerator FindRecording(string key)
        {
            m_Loading.Add(key);
            AudioClip found = null;
            foreach (var ext in Settings.clipExtensions ?? System.Array.Empty<string>())
            {
                if (string.IsNullOrEmpty(ext)) continue;
                yield return LoadClip(ContentUri(Path.Combine(Settings.clipFolder ?? "", key + ext)), c => found = c, quiet: true);
                if (found != null) break;
            }
            if (found != null) found.name = key;
            m_Clips[key] = found;
            m_Loading.Remove(key);
        }

        static IEnumerator LoadClip(string uri, System.Action<AudioClip> done, bool quiet = false)
        {
            var type = Path.GetExtension(uri).ToLowerInvariant() switch
            {
                ".mp3" => AudioType.MPEG,
                ".wav" => AudioType.WAV,
                ".ogg" => AudioType.OGGVORBIS,
                _ => AudioType.UNKNOWN,
            };
            using var req = UnityWebRequestMultimedia.GetAudioClip(uri, type);
            ((DownloadHandlerAudioClip)req.downloadHandler).streamAudio = false;
            yield return req.SendWebRequest();
            AudioClip clip = null;
            if (req.result == UnityWebRequest.Result.Success)
            {
                clip = DownloadHandlerAudioClip.GetContent(req);
                if (clip != null && clip.length <= 0f) clip = null;
            }
            else if (!quiet) Debug.LogWarning($"AudioPlayer: could not load {uri}: {req.error}");
            done(clip);
        }

        static string ContentUri(string relative)
        {
            string path = Path.Combine(Application.streamingAssetsPath, "Content", relative).Replace('\\', '/');
            return path.Contains("://") ? path : new System.Uri(path).AbsoluteUri; // Android paths are already jar: URIs
        }

        /// <summary>Two quick rising notes with a soft fade, made in code so no sound file is needed.</summary>
        static AudioClip MakeChime()
        {
            const int rate = 44100;
            float[] notes = { 1046.5f, 1568f }; // C6, G6
            const float noteLen = 0.14f;
            int n = (int)(rate * noteLen * notes.Length + rate * 0.2f);
            var data = new float[n];
            for (int k = 0; k < notes.Length; k++)
            {
                int start = (int)(k * noteLen * rate);
                for (int i = start; i < n; i++)
                {
                    float t = (i - start) / (float)rate;
                    float env = Mathf.Min(1f, t / 0.005f) * Mathf.Exp(-t * 9f);
                    data[i] += 0.35f * env * (Mathf.Sin(2f * Mathf.PI * notes[k] * t) + 0.3f * Mathf.Sin(4f * Mathf.PI * notes[k] * t));
                }
            }
            var clip = AudioClip.Create("Chime", n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
