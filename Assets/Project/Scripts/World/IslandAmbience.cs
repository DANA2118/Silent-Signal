using UnityEngine;
using UnityEngine.SceneManagement;

namespace SilentSignal.World
{
    /// <summary>Brings the island to life: sky, ocean, birds, surf, sea mist, wreckage and graphics.
    /// Installs itself when the environment scene (Ch01_Env) loads, so no scene has to be edited. The Island is only
    /// levelled at runtime (see IslandLevel). Tune everything in Resources/IslandAmbienceSettings.</summary>
    public class IslandAmbience : MonoBehaviour
    {
        public static IslandAmbience Active { get; private set; }

        public IslandAmbienceSettings Settings { get; private set; }
        public ShoreMap Shore { get; private set; }
        public float SeaLevel { get; private set; }
        /// <summary>Ground where the player wakes (story coordinates).</summary>
        public Vector3 WakePoint { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            IslandAmbienceSettings settings = IslandAmbienceSettings.Load();
            if (scene.name != settings.environmentScene || Active != null) return;
            var go = new GameObject("IslandAmbience (runtime)");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent<IslandAmbience>().Init(settings, scene);
        }

        static GameObject FindRoot(Scene scene, string name)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
                if (root.name == name) return root;
            return null;
        }

        void Init(IslandAmbienceSettings settings, Scene scene)
        {
            Active = this;
            Settings = settings;

            GameObject sea = FindRoot(scene, "Sea");
            SeaLevel = sea != null ? sea.transform.position.y : 173.7f;
            if (settings.seaLevel > 0f)
            {
                // Runtime only: the sea rises to meet the island's real shoreline. SeaBoundary follows it.
                SeaLevel = settings.seaLevel;
                if (sea != null) { Vector3 p = sea.transform.position; p.y = SeaLevel; sea.transform.position = p; }
            }

            IslandLevel.Ensure(scene, SeaLevel); // the scan is tilted: level its waterline onto the sea first
            Physics.SyncTransforms();
            GameObject island = FindRoot(scene, "MODELS_GO_HERE");
            Vector2 center = settings.wakeSite;
            if (island != null)
            {
                var r = island.GetComponentsInChildren<Renderer>();
                if (r.Length > 0)
                {
                    Bounds b = r[0].bounds;
                    foreach (Renderer x in r) b.Encapsulate(x.bounds);
                    center = new Vector2(b.center.x, b.center.z);
                }
            }
            Shore = ShoreMap.Bake(center, settings.shoreMapSize, settings.shoreMapResolution, SeaLevel);

            Vector3 top = new Vector3(settings.wakeSite.x, SeaLevel + 500f, settings.wakeSite.y);
            WakePoint = Physics.Raycast(top, Vector3.down, out RaycastHit hit, 1000f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                ? hit.point
                : new Vector3(settings.wakeSite.x, SeaLevel + 50f, settings.wakeSite.y);

            if (settings.replaceSky) Add<IslandSky>("Sky");
            if (settings.replaceOcean)
            {
                if (sea != null && sea.TryGetComponent(out Renderer seaRenderer)) seaRenderer.enabled = false; // SeaBoundary keeps working
                Add<OceanSurface>("Ocean");
            }
            if (settings.shoreline) Add<IslandShoreline>("Shoreline");
            if (settings.surfSound != null) Add<ShoreSound>("Surf Sound");
            if (settings.upgradeGraphics) Add<IslandGraphics>("Graphics");
            if (settings.birds) Add<SeaBirds>("Birds");
            if (settings.surf) Add<ShoreSurf>("Surf");
            if (settings.seaMist) Add<SeaMist>("Sea Mist");
            if (settings.debris) Add<FloatingDebris>("Wreckage");
        }

        T Add<T>(string name) where T : Component
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            return go.AddComponent<T>();
        }

        void OnDestroy()
        {
            if (Active == this) Active = null;
            if (Shore?.Texture != null) Destroy(Shore.Texture);
        }

        /// <summary>Height of the water's edge as it reads near p. Most of the scan's shore meets the sea, but its south
        /// beaches lie on a raised shelf (the scan is not level) where the painted shallows are the visible waterline:
        /// there the lowest ground within the radius, a few metres below p at most, stands in for the sea.</summary>
        public static float WaterlineNear(Vector3 p, float sea, float radius = 16f)
        {
            if (p.y - sea < 3f) return sea;
            float low = p.y;
            for (float dx = -radius; dx <= radius; dx += 2f)
                for (float dz = -radius; dz <= radius; dz += 2f)
                {
                    if (dx * dx + dz * dz > radius * radius) continue;
                    if (!Physics.Raycast(new Vector3(p.x + dx, p.y + 30f, p.z + dz), Vector3.down, out RaycastHit hit, 40f,
                            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                    if (hit.point.y > p.y - 4f) low = Mathf.Min(low, hit.point.y); // ignore the skirt's drop to the real sea
                }
            return low + 0.3f;
        }

        /// <summary>The camera the player looks through.</summary>
        public static Camera ViewCamera()
        {
            Camera c = Camera.main;
            if (c != null && c.isActiveAndEnabled) return c;
            foreach (Camera cam in Camera.allCameras) if (cam.cameraType == CameraType.Game) return cam;
            return null;
        }

        /// <summary>Soft round sprite shared by spray and mist.</summary>
        public static Texture2D SoftDot(int size, float hardness)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "SoftDot", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float n = Mathf.PerlinNoise(x * 0.09f, y * 0.09f) * 0.35f + 0.65f;
                float a = Mathf.Clamp01(1f - Mathf.Pow(d, 1f + hardness * 3f)) * n;
                px[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.SmoothStep(0, 1, a) * 255));
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }
    }
}
