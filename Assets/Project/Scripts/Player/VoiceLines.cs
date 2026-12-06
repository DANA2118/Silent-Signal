using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SilentSignal
{
    /// <summary>Voices for the game's subtitles. Each entry pairs the exact subtitle text with a recording; when that
    /// subtitle appears (from any script: GameEvents.Subtitle or AudioManager.PlayVO with no clip), the recording
    /// plays. Lines without a clip simply stay subtitle-only, so recordings can be added one at a time.
    ///  - Survivor lines are made clear the same way as the wake-up dialogue (gain + soft limiter) and duck the
    ///    island's ambience while he speaks.
    ///  - Radio lines (Speaker.Radio) are band-limited and slightly crushed, like a voice over a marine radio.
    /// Asset: Resources/VoiceLines. To add a voice: put the audio file in Audio/VO and drag it onto its line.</summary>
    [CreateAssetMenu(menuName = "Silent Signal/Voice Lines", fileName = "VoiceLines")]
    public class VoiceLines : ScriptableObject
    {
        public enum Speaker { Survivor, Radio }

        [System.Serializable]
        public class Line
        {
            [Tooltip("Audio file name (no extension) under Audio/VO. A file with this name is linked automatically on import.")]
            public string file;
            [TextArea(1, 3)] public string text;
            [Tooltip("How it should be said (for whoever records or generates it).")]
            [TextArea(1, 3)] public string direction;
            public AudioClip clip;
            public Speaker speaker;
            [Range(0f, 1.5f)] public float volume = 1f;
        }

        public List<Line> lines = new List<Line>();

        /// <summary>True while a voice line is playing (ambience ducks).</summary>
        public static bool Speaking => player != null && player.source != null && player.source.isPlaying;

        static VoiceLines asset;
        static VoicePlayer player;

        public static VoiceLines Load()
        {
            if (asset == null) asset = Resources.Load<VoiceLines>("VoiceLines");
            return asset;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { asset = null; player = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (Load() == null || player != null) return;
            var go = new GameObject("Voice Lines");
            DontDestroyOnLoad(go);
            player = go.AddComponent<VoicePlayer>();
        }

        /// <summary>Speaker prefixes like "PROTAGONIST:" are ignored when matching.</summary>
        public static string Key(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            int colon = text.IndexOf(':');
            if (colon > 0 && colon < 24 && text.Substring(0, colon).ToUpperInvariant() == text.Substring(0, colon)) text = text.Substring(colon + 1);
            var sb = new System.Text.StringBuilder(text.Length);
            foreach (char c in text.ToLowerInvariant()) if (char.IsLetterOrDigit(c)) sb.Append(c);
            return sb.ToString();
        }

        public Line Find(string text)
        {
            string key = Key(text);
            if (key.Length == 0) return null;
            foreach (Line l in lines) if (l.clip != null && Key(l.text) == key) return l;
            return null;
        }

        class VoicePlayer : MonoBehaviour
        {
            public AudioSource source;
            AudioLowPassFilter low;
            AudioHighPassFilter high;
            AudioDistortionFilter crush;
            readonly Dictionary<AudioClip, AudioClip> prepared = new Dictionary<AudioClip, AudioClip>();
            string lastKey;
            float lastTime;

            void Awake()
            {
                source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                source.priority = 10;
                low = gameObject.AddComponent<AudioLowPassFilter>();
                high = gameObject.AddComponent<AudioHighPassFilter>();
                crush = gameObject.AddComponent<AudioDistortionFilter>();
                GameEvents.OnSubtitle += OnSubtitle;
            }

            void OnDestroy() { GameEvents.OnSubtitle -= OnSubtitle; }

            void OnSubtitle(string text, float seconds)
            {
                VoiceLines v = Load();
                Line line = v != null ? v.Find(text) : null;
                if (line == null) return;
                // The same line raised twice in a row (e.g. a subtitle refreshed) plays once.
                string key = Key(text);
                if (key == lastKey && Time.unscaledTime - lastTime < 3f && source.isPlaying) return;
                lastKey = key;
                lastTime = Time.unscaledTime;

                bool radio = line.speaker == Speaker.Radio;
                low.cutoffFrequency = radio ? 3400f : 22000f;
                high.cutoffFrequency = radio ? 380f : 10f;
                crush.distortionLevel = radio ? 0.35f : 0f;
                source.Stop();
                source.clip = Prepare(line.clip);
                source.volume = line.volume;
                source.Play();
            }

            AudioClip Prepare(AudioClip clip)
            {
                if (!prepared.TryGetValue(clip, out AudioClip ready))
                {
                    ready = SurvivorVoice.Boost(clip, 0.95f);
                    prepared[clip] = ready;
                }
                return ready;
            }
        }
    }
}
