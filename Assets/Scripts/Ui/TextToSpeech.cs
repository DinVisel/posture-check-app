using System;
using UnityEngine;

namespace PostureCheck
{
    /// <summary>The phone's own text-to-speech, used for lines that have no recording.</summary>
    public interface ITextToSpeech : IDisposable
    {
        void Speak(string text);
        void Stop();
        bool Speaking { get; }
    }

    public static class TextToSpeech
    {
        /// <summary>The text-to-speech for this platform; null if there is none.</summary>
        public static ITextToSpeech Create(AppConfig.VoiceSettings s)
        {
            try
            {
#if UNITY_EDITOR_WIN || UNITY_EDITOR_OSX
                return new EditorTts(s);
#elif UNITY_ANDROID && !UNITY_EDITOR
                return new AndroidTts(s);
#elif UNITY_IOS && !UNITY_EDITOR
                return new IosTts(s);
#else
                return null;
#endif
            }
            catch (Exception e)
            {
                Debug.LogWarning($"TextToSpeech: not available ({e.Message})");
                return null;
            }
        }
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    /// <summary>
    /// android.speech.tts.TextToSpeech. The engine starts asynchronously; lines asked for before it is
    /// ready are kept and spoken once it is. Needs the TTS_SERVICE &lt;queries&gt; entry in the manifest
    /// on Android 11+ (added by Editor/AndroidTtsManifest.cs).
    /// </summary>
    sealed class AndroidTts : AndroidJavaProxy, ITextToSpeech
    {
        const int Success = 0, QueueFlush = 0;

        readonly AppConfig.VoiceSettings m_Settings;
        AndroidJavaObject m_Tts;
        volatile int m_InitStatus = int.MinValue; // set on the Android UI thread
        bool m_Configured;
        string m_Pending;
        float m_SpeakingCheck;
        bool m_Speaking;

        public AndroidTts(AppConfig.VoiceSettings settings) : base("android.speech.tts.TextToSpeech$OnInitListener")
        {
            m_Settings = settings;
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            // The engine binds to a system service; create it on the UI thread, which has a Looper.
            activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
            {
                m_Tts = new AndroidJavaObject("android.speech.tts.TextToSpeech", activity, this);
            }));
        }

        // Called by Android (UI thread) when the engine is ready or failed.
        public void onInit(int status) => m_InitStatus = status;

        bool Ready()
        {
            if (m_Tts == null || m_InitStatus != Success) return false;
            if (m_Configured) return true;
            m_Configured = true;
            try
            {
                using var localeClass = new AndroidJavaClass("java.util.Locale");
                using var locale = localeClass.CallStatic<AndroidJavaObject>("forLanguageTag", m_Settings.language ?? "en-US");
                int r = m_Tts.Call<int>("setLanguage", locale);
                if (r < 0) Debug.LogWarning($"TextToSpeech: language {m_Settings.language} not installed ({r}); using the phone's default.");
                m_Tts.Call<int>("setSpeechRate", Mathf.Clamp(m_Settings.speechRate, 0.3f, 2f));
                m_Tts.Call<int>("setPitch", Mathf.Clamp(m_Settings.pitch, 0.5f, 2f));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"TextToSpeech: setup failed ({e.Message})");
            }
            return true;
        }

        public void Speak(string text)
        {
            if (!Ready())
            {
                m_Pending = text;
                if (m_InitStatus != int.MinValue && m_InitStatus != Success) m_Pending = null; // engine failed
                return;
            }
            m_Pending = null;
            using var bundle = new AndroidJavaObject("android.os.Bundle");
            bundle.Call("putFloat", "volume", Mathf.Clamp01(m_Settings.volume));
            m_Tts.Call<int>("speak", text, QueueFlush, bundle, "line");
            m_Speaking = true;
            m_SpeakingCheck = Time.unscaledTime + 0.3f; // isSpeaking is false until the audio actually starts
        }

        public void Stop()
        {
            m_Pending = null;
            m_Speaking = false;
            if (Ready()) m_Tts.Call<int>("stop");
        }

        public bool Speaking
        {
            get
            {
                if (m_Pending != null && Ready()) Speak(m_Pending);
                if (m_Pending != null) return true;
                if (!m_Speaking || Time.unscaledTime < m_SpeakingCheck) return m_Speaking;
                m_SpeakingCheck = Time.unscaledTime + 0.1f;
                m_Speaking = m_Tts.Call<bool>("isSpeaking");
                return m_Speaking;
            }
        }

        public void Dispose()
        {
            if (m_Tts == null) return;
            try { m_Tts.Call("shutdown"); } catch (Exception) { }
            m_Tts.Dispose();
            m_Tts = null;
        }
    }
#endif

#if UNITY_IOS && !UNITY_EDITOR
    /// <summary>AVSpeechSynthesizer through Plugins/iOS/PostureTts.mm.</summary>
    sealed class IosTts : ITextToSpeech
    {
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void PostureTts_Speak(string text, string language, float rate, float pitch, float volume);
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void PostureTts_Stop();
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern bool PostureTts_IsSpeaking();

        readonly AppConfig.VoiceSettings m_Settings;
        float m_StartedAt = -1f;

        public IosTts(AppConfig.VoiceSettings settings) => m_Settings = settings;

        public void Speak(string text)
        {
            PostureTts_Speak(text, m_Settings.language ?? "en-US", m_Settings.speechRate, m_Settings.pitch, Mathf.Clamp01(m_Settings.volume));
            m_StartedAt = Time.unscaledTime;
        }

        public void Stop()
        {
            m_StartedAt = -1f;
            PostureTts_Stop();
        }

        // Count the short start-up gap as speaking too.
        public bool Speaking => PostureTts_IsSpeaking() || (m_StartedAt >= 0f && Time.unscaledTime - m_StartedAt < 0.3f);

        public void Dispose() => PostureTts_Stop();
    }
#endif

#if UNITY_EDITOR_WIN || UNITY_EDITOR_OSX
    /// <summary>
    /// Editor only, for trying the voice flow without a phone: Windows speech through PowerShell,
    /// or macOS "say". Each line starts a short-lived process (about half a second of delay).
    /// </summary>
    sealed class EditorTts : ITextToSpeech
    {
        readonly AppConfig.VoiceSettings m_Settings;
        System.Diagnostics.Process m_Process;

        public EditorTts(AppConfig.VoiceSettings settings) => m_Settings = settings;

        public void Speak(string text)
        {
            Stop();
            var info = new System.Diagnostics.ProcessStartInfo
            {
                UseShellExecute = false,
                CreateNoWindow = true,
            };
#if UNITY_EDITOR_WIN
            // SAPI rate is -10..10 around 0 = normal.
            int rate = Mathf.Clamp(Mathf.RoundToInt((m_Settings.speechRate - 1f) * 10f), -10, 10);
            int volume = Mathf.Clamp(Mathf.RoundToInt(m_Settings.volume * 100f), 0, 100);
            string script = "Add-Type -AssemblyName System.Speech; " +
                            "$s = New-Object System.Speech.Synthesis.SpeechSynthesizer; " +
                            $"$s.Rate = {rate}; $s.Volume = {volume}; $s.Speak('{text.Replace("'", "''")}')";
            info.FileName = "powershell.exe";
            info.Arguments = "-NoProfile -NonInteractive -EncodedCommand " +
                             Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(script));
#else
            int wpm = Mathf.RoundToInt(180f * m_Settings.speechRate);
            info.FileName = "/usr/bin/say";
            info.Arguments = $"-r {wpm} \"{text.Replace("\\", "").Replace("\"", "\\\"")}\"";
#endif
            try { m_Process = System.Diagnostics.Process.Start(info); }
            catch (Exception e) { Debug.LogWarning($"TextToSpeech (Editor): {e.Message}"); }
        }

        public void Stop()
        {
            if (m_Process == null) return;
            try { if (!m_Process.HasExited) m_Process.Kill(); } catch (Exception) { }
            m_Process.Dispose();
            m_Process = null;
        }

        public bool Speaking
        {
            get
            {
                try { return m_Process != null && !m_Process.HasExited; }
                catch (Exception) { return false; }
            }
        }

        public void Dispose() => Stop();
    }
#endif
}
