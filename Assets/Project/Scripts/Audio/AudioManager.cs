using UnityEngine;

namespace SilentSignal
{
    /// <summary>Contract for Member C: PlayVO(clip, subtitle), PlaySFX(clip), SetMusic(clip).
    /// Works with null clips too (subtitle still shows), so voice lines can be wired before audio exists.</summary>
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }
        AudioSource music, sfx, vo;

        void Awake()
        {
            Instance = this;
            music = Make("Music", true);
            sfx = Make("SFX", false);
            vo = Make("VO", false);
        }

        AudioSource Make(string n, bool loop)
        {
            var go = new GameObject(n);
            go.transform.SetParent(transform);
            var a = go.AddComponent<AudioSource>();
            a.loop = loop;
            a.playOnAwake = false;
            return a;
        }

        public static void PlayVO(AudioClip clip, string subtitle = "")
        {
            float len = clip != null ? clip.length : 4f;
            if (Instance != null && clip != null) { Instance.vo.Stop(); Instance.vo.clip = clip; Instance.vo.Play(); }
            if (!string.IsNullOrEmpty(subtitle)) GameEvents.Subtitle(subtitle, len + 0.5f);
        }

        public static void PlaySFX(AudioClip clip, float volume = 1f)
        {
            if (Instance != null && clip != null) Instance.sfx.PlayOneShot(clip, volume);
        }

        public static void SetMusic(AudioClip clip, float volume = 0.6f)
        {
            if (Instance == null) return;
            Instance.music.volume = volume;
            if (Instance.music.clip == clip) return;
            Instance.music.clip = clip;
            if (clip != null) Instance.music.Play(); else Instance.music.Stop();
        }
    }
}
