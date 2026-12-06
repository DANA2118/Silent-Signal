using UnityEngine;

namespace SilentSignal
{
    /// <summary>Sounds of the survivor's body: footsteps per surface, jump, landing, wading and running breath.
    /// Lives in a Resources folder so PlayerFootsteps can find it in every scene.</summary>
    [CreateAssetMenu(menuName = "Silent Signal/Player Audio Settings", fileName = "PlayerAudioSettings")]
    public class PlayerAudioSettings : ScriptableObject
    {
        [Header("Footstep recordings (cut into single steps at runtime)")]
        public AudioClip sandSteps;
        public AudioClip rockSteps;
        public AudioClip grassSteps;
        [Tooltip("Optional splash recording (Decompress On Load). Empty or streamed: splashes are generated.")]
        public AudioClip water;

        [Header("Body")]
        public AudioClip jump;
        public AudioClip land;
        public AudioClip breathing;

        [Header("Look")]
        [Tooltip("Bakes scratches and grime onto the survivor's skin (Hidden/SilentSignal/Skin Wounds Bake).")]
        public Shader skinWoundsShader;
        public bool scratches = true;
        [Tooltip("Skin shader for the survivor's body (SilentSignal/Survivor Skin). Empty = keep the model's material.")]
        public Shader skinShader;
        [Tooltip("The model's glossiness map (Ch42_1001_Glossiness), used by the skin shader.")]
        public Texture2D skinGloss;
        [Range(0f, 1f)] public float startWetness = 0.75f;
        [Tooltip("Seconds for the skin to dry from the sea to just damp.")]
        public float dryTime = 240f;

        [Header("Mix")]
        [Range(0f, 1f)] public float stepVolume = 0.55f;
        [Range(0f, 1f)] public float runStepVolume = 0.8f;
        [Range(0f, 1f)] public float jumpVolume = 0.55f;
        [Range(0f, 1f)] public float landVolume = 0.75f;
        [Range(0f, 1f)] public float wadeVolume = 0.6f;
        [Range(0f, 1f)] public float breathVolume = 0.35f;
        [Tooltip("Metres per step when walking and when running.")]
        public Vector2 stride = new Vector2(0.72f, 1.2f);
        [Tooltip("Seconds of running before he starts to breathe hard.")]
        public float breathAfter = 5f;

        static PlayerAudioSettings cached;
        public static PlayerAudioSettings Load()
        {
            if (cached == null) cached = Resources.Load<PlayerAudioSettings>("PlayerAudioSettings");
            return cached;
        }
    }
}
