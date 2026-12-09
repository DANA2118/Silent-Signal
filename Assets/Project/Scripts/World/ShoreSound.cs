using UnityEngine;

namespace SilentSignal.World
{
    /// <summary>The sound of the sea depends on how far you are from it.
    ///  - Two looping surf sources follow the waterline closest to the listener (one either side), so walking
    ///    along the shore the waves are always beside you, loudest at the water's edge.
    ///  - The scene's wide ocean ambience (EnvironmentalAudio_Ocean, a flat 2D bed over the whole coast) is
    ///    scaled by the distance to the nearest water, so it fades away gradually as you walk inland.
    ///  - Both duck while the survivor speaks.</summary>
    public class ShoreSound : MonoBehaviour
    {
        [Tooltip("Distance to the water where the sea is at full level, and where it has faded to its minimum.")]
        public Vector2 fadeDistance = new Vector2(8f, 150f);
        [Range(0f, 1f)] public float inlandLevel = 0.08f;

        IslandAmbience a;
        readonly AudioSource[] sources = new AudioSource[2];
        readonly Vector3[] targets = new Vector3[2];
        float searchTimer, waterDistance = 999f, smoothDistance = -1f;
        EnvironmentalAudioZone oceanZone;
        float oceanTarget;
        bool placed;

        void Start()
        {
            a = IslandAmbience.Active;
            AudioClip clip = a.Settings.surfSound;
            // Close surf falls off fast at first, then lingers faintly.
            var rolloff = new AnimationCurve(
                new Keyframe(0f, 1f), new Keyframe(0.06f, 0.75f), new Keyframe(0.2f, 0.32f),
                new Keyframe(0.45f, 0.1f), new Keyframe(1f, 0f));
            for (int i = 0; i < sources.Length; i++)
            {
                var go = new GameObject("Surf " + i);
                go.transform.SetParent(transform, false);
                var s = go.AddComponent<AudioSource>();
                s.clip = clip;
                s.loop = true;
                s.spatialBlend = 1f;
                s.rolloffMode = AudioRolloffMode.Custom;
                s.SetCustomCurve(AudioSourceCurveType.CustomRolloff, rolloff);
                s.minDistance = 4f;
                s.maxDistance = 160f;
                s.dopplerLevel = 0f;
                s.spread = 120f;
                s.volume = 0f;
                s.time = Random.Range(0f, clip.length * 0.9f);
                s.Play();
                sources[i] = s;
            }

            foreach (EnvironmentalAudioZone z in FindObjectsByType<EnvironmentalAudioZone>())
                if (z.audioClip == clip || z.name.Contains("Ocean")) { oceanZone = z; oceanTarget = z.targetVolume; break; }
        }

        void Update()
        {
            Camera cam = IslandAmbience.ViewCamera();
            if (a == null || a.Settings == null) return;
            if (cam == null) return;
            Vector3 listener = cam.transform.position;
            searchTimer -= Time.deltaTime;
            if (searchTimer <= 0f)
            {
                searchTimer = 0.35f;
                FindShore(listener);
            }
            smoothDistance = smoothDistance < 0f ? waterDistance : Mathf.Lerp(smoothDistance, waterDistance, 1f - Mathf.Exp(-Time.deltaTime * 1.2f));
            float near = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(fadeDistance.x, fadeDistance.y, smoothDistance));

            for (int i = 0; i < sources.Length; i++)
            {
                if (sources[i] == null) continue;
                Transform t = sources[i].transform;
                t.position = Vector3.Lerp(t.position, targets[i], 1f - Mathf.Exp(-Time.deltaTime * 1.5f));
                float target = a.Settings.surfVolume * (i == 0 ? 1f : 0.7f) * SurvivorVoice.Duck;
                sources[i].volume = Mathf.MoveTowards(sources[i].volume, target, Time.deltaTime * 0.3f);
            }

            // The wide coastal bed: full by the water, a faint distant hush inland.
            if (oceanZone != null) oceanZone.targetVolume = oceanTarget * Mathf.Lerp(inlandLevel, 1f, near) * SurvivorVoice.Duck;
        }

        void OnDestroy()
        {
            if (oceanZone != null) oceanZone.targetVolume = oceanTarget;
        }

        /// <summary>Nearest waterline texels to the listener (the second at least 25 m from the first), and the
        /// distance to the nearest water of any depth.</summary>
        void FindShore(Vector3 listener)
        {
            if (a == null) a = IslandAmbience.Active;
            ShoreMap map = a != null ? a.Shore : null;
            if (map == null) return;
            float cell = map.CellSize;
            int r = Mathf.CeilToInt(fadeDistance.y / cell);
            int cx = Mathf.FloorToInt((listener.x - map.Min.x) / cell);
            int cz = Mathf.FloorToInt((listener.z - map.Min.y) / cell);
            float best = float.MaxValue, second = float.MaxValue, anyWater = float.MaxValue;
            Vector3 bestP = listener + Vector3.forward * 60f, secondP = bestP;
            int step = 2;
            for (int z = cz - r; z <= cz + r; z += step)
            for (int x = cx - r; x <= cx + r; x += step)
            {
                float d = map.DepthAtTexel(x, z);
                if (d < 0.05f) continue;
                Vector2 p2 = map.TexelPosition(x, z);
                var p = new Vector3(p2.x, map.SeaLevel + 0.3f, p2.y);
                float dist = (p - listener).sqrMagnitude;
                anyWater = Mathf.Min(anyWater, dist);
                if (d > 1.2f) continue; // surf sources sit on the waterline
                if (dist < best)
                {
                    if ((bestP - p).sqrMagnitude > 625f) { second = best; secondP = bestP; }
                    best = dist; bestP = p;
                }
                else if (dist < second && (bestP - p).sqrMagnitude > 625f) { second = dist; secondP = p; }
            }
            waterDistance = anyWater < float.MaxValue ? Mathf.Sqrt(anyWater) : fadeDistance.y * 1.2f;
            targets[0] = bestP;
            targets[1] = second < float.MaxValue ? secondP : bestP;
            if (!placed)
            {
                placed = true;
                for (int i = 0; i < sources.Length; i++) sources[i].transform.position = targets[i];
            }
        }
    }
}
