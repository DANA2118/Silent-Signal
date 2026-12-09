using UnityEngine;

namespace SilentSignal
{
    /// <summary>Health, fall damage and injury feedback tuning. Lives in a Resources folder
    /// (Settings/Resources/PlayerSurvivalSettings) so the runtime-installed player components find it in every scene.
    /// Empty audio slots use generated placeholder sounds.</summary>
    [CreateAssetMenu(menuName = "Silent Signal/Player Survival Settings", fileName = "PlayerSurvivalSettings")]
    public class PlayerSurvivalSettings : ScriptableObject
    {
        [Header("Health")]
        public float maxHealth = 100f;
        [Tooltip("Seconds without damage before health starts to come back.")]
        public float regenDelay = 8f;
        [Tooltip("Health per second while regenerating.")]
        public float regenPerSecond = 2f;

        [Header("Fall heights (metres from the highest point in the air to the landing point)")]
        [Tooltip("Below this a fall is safe: a small camera dip and a thud.")]
        public float hurtHeight = 2.5f;
        [Tooltip("From here a fall is severe.")]
        public float severeHeight = 5f;
        [Tooltip("From here a fall kills.")]
        public float deathHeight = 10f;

        [Header("Damage")]
        public Vector2 hurtDamage = new Vector2(15f, 40f);
        public Vector2 severeDamage = new Vector2(40f, 90f);

        [Header("Limp")]
        [Range(0.2f, 1f)] public float limpSpeed = 0.6f;
        [Tooltip("Seconds of limping after a hurt fall (low to high end of the band).")]
        public Vector2 hurtLimpSeconds = new Vector2(6f, 10f);
        [Tooltip("Seconds of limping after a severe fall. Running stays off until health is full again.")]
        public Vector2 severeLimpSeconds = new Vector2(25f, 40f);
        [Tooltip("Seconds he stays down after a severe fall.")]
        public float severeDownSeconds = 1.5f;

        [Header("Screen")]
        [Range(0f, 1f)] public float effectStrength = 1f;
        [Tooltip("Below this share of health the screen starts to show it (edges darken, colour drains).")]
        [Range(0f, 1f)] public float lowHealthStart = 0.6f;

        [Header("Audio: optional recordings (empty = FallAudio's generated sound). Everything is scaled by fall height.")]
        [Tooltip("The body hitting the ground (heavy, low). Pitched down and louder the higher the fall.")]
        public AudioClip bodyImpact;
        [Tooltip("A bone or joint crack, under the impact of severe and fatal falls.")]
        public AudioClip boneCrack;
        [Tooltip("The survivor's pain grunt on a hurt landing (short 'ugh' to a strained 'agh').")]
        public AudioClip hurtVoice;
        [Tooltip("Sharp inhale through the teeth a moment after a hurt landing.")]
        public AudioClip painHiss;
        [Tooltip("Breath forced out on a severe impact ('hhuh').")]
        public AudioClip windKnockedOut;
        [Tooltip("The desperate gasp when he can breathe again after a severe fall.")]
        public AudioClip gasp;
        [Tooltip("Long low groan while lying hurt.")]
        public AudioClip groan;
        [Tooltip("Small pained breath on a bad step while limping.")]
        public AudioClip limpPain;
        [Tooltip("Loop: laboured, shaky breathing after a fall.")]
        public AudioClip heavyBreathing;
        [Tooltip("Loop: ear ringing after a hard impact.")]
        public AudioClip earRinging;
        [Tooltip("Loop: one heartbeat ('lub-dub').")]
        public AudioClip heartbeat;
        [Tooltip("Body plunging into water from a height.")]
        public AudioClip waterPlunge;
        [Range(0f, 1f)] public float volume = 0.8f;

        static PlayerSurvivalSettings instance;

        public static PlayerSurvivalSettings Instance
        {
            get
            {
                if (instance == null) instance = Resources.Load<PlayerSurvivalSettings>("PlayerSurvivalSettings");
                if (instance == null)
                {
                    instance = CreateInstance<PlayerSurvivalSettings>();
                    instance.hideFlags = HideFlags.DontSave;
                }
                return instance;
            }
        }
    }
}
