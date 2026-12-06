using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SilentSignal
{
    /// <summary>Makes the survivor's voice clear. The wake-up dialogue recording is very quiet (peak ~0.25), so a
    /// louder copy (gain with a soft limiter) is used at runtime; the recording file is not changed. While he speaks,
    /// the island's ambience ducks further (the environment zones through WakeUpIntro, the surf and gulls through
    /// Duck), and comes back when he is done.</summary>
    public class SurvivorVoice : MonoBehaviour
    {
        /// <summary>1 normally, lower while the survivor speaks. Ambience sources multiply their volume by it.</summary>
        public static float Duck { get; private set; } = 1f;

        public float dialoguePeak = 0.95f;
        public float breathingPeak = 0.75f;
        [Range(0f, 1f)] public float ambienceWhileSpeaking = 0.32f;

        static readonly Dictionary<AudioClip, AudioClip> Louder = new Dictionary<AudioClip, AudioClip>();
        WakeUpIntro intro;
        AudioSource dialogue;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatic() { Duck = 1f; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook()
        {
            SceneManager.sceneLoaded += (scene, mode) =>
            {
                foreach (WakeUpIntro w in Object.FindObjectsByType<WakeUpIntro>())
                    if (w.GetComponent<SurvivorVoice>() == null) w.gameObject.AddComponent<SurvivorVoice>();
            };
        }

        void Awake()
        {
            intro = GetComponent<WakeUpIntro>();
            intro.awakeningDialogueClip = Boost(intro.awakeningDialogueClip, dialoguePeak);
            intro.breathingClip = Boost(intro.breathingClip, breathingPeak);
            intro.dialogueVolume = 1f;
            intro.dialogueAmbientVolumeScale = ambienceWhileSpeaking;
        }

        void Update()
        {
            if (dialogue == null)
            {
                Transform t = transform.Find("Awakening Dialogue");
                if (t != null) dialogue = t.GetComponent<AudioSource>();
            }
            bool speaking = (dialogue != null && dialogue.isPlaying) || VoiceLines.Speaking;
            Duck = Mathf.MoveTowards(Duck, speaking ? ambienceWhileSpeaking : 1f, Time.unscaledDeltaTime * (speaking ? 1.5f : 0.5f));
        }

        void OnDestroy() { Duck = 1f; }

        /// <summary>A copy raised to the wanted peak; peaks above 70% are rounded off so it never clips.</summary>
        public static AudioClip Boost(AudioClip clip, float peak)
        {
            if (clip == null) return null;
            if (Louder.TryGetValue(clip, out AudioClip done)) return done;
            if (clip.loadType != AudioClipLoadType.DecompressOnLoad || Louder.ContainsValue(clip)) return clip;
            if (clip.loadState != AudioDataLoadState.Loaded) clip.LoadAudioData();
            var data = new float[clip.samples * clip.channels];
            if (!clip.GetData(data, 0)) return clip;
            float max = 0f;
            foreach (float v in data) max = Mathf.Max(max, Mathf.Abs(v));
            if (max <= 0.0001f) return clip;
            float gain = Mathf.Min(peak / max * 1.25f, 6f); // a little extra, the limiter takes it back
            const float knee = 0.7f;
            for (int i = 0; i < data.Length; i++)
            {
                float x = data[i] * gain;
                float a = Mathf.Abs(x);
                if (a > knee)
                {
                    // Soft knee: approaches the peak smoothly instead of clipping.
                    a = knee + (peak - knee) * (1f - Mathf.Exp(-(a - knee) / (peak - knee)));
                    x = Mathf.Sign(x) * a;
                }
                data[i] = x;
            }
            var louder = AudioClip.Create(clip.name + " (clear)", clip.samples, clip.channels, clip.frequency, false);
            louder.SetData(data, 0);
            Louder[clip] = louder;
            return louder;
        }
    }
}
