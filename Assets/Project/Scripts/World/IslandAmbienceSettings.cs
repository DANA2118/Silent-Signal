using UnityEngine;

namespace SilentSignal.World
{
    /// <summary>Every tunable value of the island's living environment (sky, ocean, birds, surf, mist, debris,
    /// graphics). The asset lives in a Resources folder so it is found at runtime and its shaders go into builds.
    /// Edit it while playing: most values are read every frame.</summary>
    [CreateAssetMenu(menuName = "Silent Signal/Island Ambience Settings", fileName = "IslandAmbienceSettings")]
    public class IslandAmbienceSettings : ScriptableObject
    {
        [Header("Scene")]
        [Tooltip("The ambience installs itself when this scene loads.")]
        public string environmentScene = "Ch01_Env";
        [Tooltip("Story position the player wakes at (x, z). Birds, surf and debris gather around it.")]
        public Vector2 wakeSite = new Vector2(-110f, 171f);
        public Shader skyShader;
        public Shader oceanShader;
        public Shader birdShader;
        public Shader particleShader;
        public Shader shoreShader;
        [Tooltip("Sea height used at runtime (the scene's Sea plane is moved there while playing; the scene file is not changed). " +
                 "The scan's lowest shores sit ~227 m, so the sea meets the island there. 0 = keep the scene's sea.")]
        public float seaLevel = 227.4f;

        [Tooltip("The wrecked boat shown at the episode's \"Stranded boat\" (replaces its placeholder model). Empty = keep it.")]
        public GameObject wreckedBoat;

        [Header("Sky")]
        public bool replaceSky = true;
        [ColorUsage(false, true)] public Color skyZenith = new Color(0.16f, 0.30f, 0.52f);
        [ColorUsage(false, true)] public Color skyHorizon = new Color(0.58f, 0.64f, 0.72f);
        [ColorUsage(false, true)] public Color skyHorizonSun = new Color(1.25f, 0.72f, 0.42f);
        [ColorUsage(false, true)] public Color sunColor = new Color(1.9f, 1.25f, 0.78f);
        [Tooltip("Height of the sun above the horizon in degrees. The story starts at dawn.")]
        [Range(-2f, 60f)] public float sunElevation = 9f;
        [Tooltip("Compass direction of the sun (degrees). Leave at -1 to keep the scene's sun direction.")]
        public float sunAzimuth = -1f;
        public float sunLightIntensity = 1.6f;
        [Range(0f, 2f)] public float hazeAmount = 0.85f;
        public float hazeFalloff = 14f;
        public float sunDisk = 22f;
        public float sunGlow = 1f;
        [Range(0f, 1f)] public float cloudCover = 0.48f;
        [Range(0.01f, 1f)] public float cloudSoftness = 0.32f;
        public float cloudScale = 1.4f;
        [Range(0f, 1f)] public float cloudOpacity = 0.9f;
        public Vector2 cloudWind = new Vector2(0.012f, 0.004f);
        [ColorUsage(false, true)] public Color cloudLight = new Color(1.25f, 1.02f, 0.90f);
        [ColorUsage(false, true)] public Color cloudShadow = new Color(0.42f, 0.42f, 0.50f);

        [Header("Fog (matched to the sky haze)")]
        [ColorUsage(false, true)] public Color fogColor = new Color(0.62f, 0.64f, 0.68f);
        public float fogDensity = 0.0011f;
        [Range(0f, 2f)] public float ambientIntensity = 1.0f;

        [Header("Ocean")]
        public bool replaceOcean = true;
        public Color shallowColor = new Color(0.10f, 0.42f, 0.42f);
        public Color deepColor = new Color(0.012f, 0.065f, 0.10f);
        public Color scatterColor = new Color(0.10f, 0.50f, 0.42f);
        public float clarity = 2.5f;
        public float depthFade = 8f;
        [Tooltip("Gerstner swells: x, y = direction, z = steepness (0-1 summed), w = wavelength in metres.")]
        public Vector4[] waves =
        {
            new Vector4(1f, 0.35f, 0.12f, 71f),
            new Vector4(0.55f, 1f, 0.085f, 37.3f),
            new Vector4(-0.6f, 1f, 0.06f, 21.7f),
            new Vector4(1f, -0.85f, 0.045f, 11.3f),
        };
        public float waveSpeed = 1f;
        public float oceanRadius = 4000f;
        [Range(64, 320)] public int oceanResolution = 256;
        public float shoreFoamDepth = 1.6f;
        [Range(0f, 2f)] public float crestFoam = 0.6f;
        [Tooltip("Size of the baked shore-depth map around the island, in metres.")]
        public float shoreMapSize = 720f;
        [Range(64, 512)] public int shoreMapResolution = 320;

        [Header("Shoreline")]
        [Tooltip("Builds the beach, seabed and cliff faces the island scan is missing, so the sea meets real ground.")]
        public bool shoreline = true;
        public AudioClip surfSound;
        [Range(0f, 1f)] public float surfVolume = 0.85f;

        [Header("Birds")]
        public bool birds = true;
        [Range(0, 30)] public int coastGulls = 11;
        [Range(0, 30)] public int seaGulls = 14;
        [Tooltip("A gull glides low over the player every this many seconds (random range).")]
        public Vector2 flybyInterval = new Vector2(18f, 40f);
        public float gullSize = 1.35f;
        public AudioClip gullCalls;
        [Range(0f, 1f)] public float gullCallVolume = 0.55f;

        [Header("Surf, mist and wreckage")]
        public bool surf = true;
        [Range(0, 40)] public int surfPoints = 26;
        public float surfRadius = 260f;
        public bool seaMist = true;
        [Range(0f, 0.3f)] public float mistOpacity = 0.09f;
        public bool debris = true;
        [Range(0, 30)] public int debrisCount = 14;

        [Header("Graphics")]
        public bool upgradeGraphics = true;
        public float cameraFarClip = 3200f;
        public float postExposure = 0.15f;
        public float contrast = 14f;
        public float saturation = 8f;
        public float whiteBalanceTemperature = 9f;
        public float bloomIntensity = 0.55f;
        public float vignette = 0.24f;
        public float filmGrain = 0.12f;

        static IslandAmbienceSettings cached;

        public static IslandAmbienceSettings Load()
        {
            if (cached != null) return cached;
            cached = Resources.Load<IslandAmbienceSettings>("IslandAmbienceSettings");
            if (cached == null) cached = CreateInstance<IslandAmbienceSettings>();
            return cached;
        }

        public Shader Find(Shader assigned, string name) => assigned != null ? assigned : Shader.Find(name);
    }
}
