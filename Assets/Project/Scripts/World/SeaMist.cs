using UnityEngine;
using UnityEngine.Rendering;

namespace SilentSignal.World
{
    /// <summary>Banks of dawn mist drifting over the open sea, well away from the shore. The player now stands
    /// at sea level, so the banks face the camera (a flat layer would read as a hard stripe edge-on); they keep
    /// their distance and fade softly into the water, so the sea reads as cold and empty without hiding the view.</summary>
    public class SeaMist : MonoBehaviour
    {
        IslandAmbience a;
        IslandAmbienceSettings s;
        ParticleSystem ps;
        Material material;
        Texture2D dot;
        readonly System.Random rng = new System.Random(31);
        const int Target = 60;

        void Start()
        {
            a = IslandAmbience.Active;
            s = a.Settings;
            Shader shader = s.Find(s.particleShader, "SilentSignal/Island Particle");
            if (shader == null) { enabled = false; return; }
            dot = IslandAmbience.SoftDot(128, 0f);
            material = new Material(shader) { name = "Sea Mist (runtime)", hideFlags = HideFlags.DontSave, mainTexture = dot };
            material.SetFloat("_SoftDistance", 25f);
            material.SetFloat("_NearFade", 120f);
            material.SetFloat("_SunScatter", 1.2f);
            material.SetFloat("_LayerFade", 0f);

            ps = gameObject.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(50f, 80f);
            main.maxParticles = Target * 2;
            main.playOnAwake = false;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.2f), new GradientAlphaKey(1, 0.75f), new GradientAlphaKey(0, 1) });
            col.color = grad;
            var r = GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = material;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sortMode = ParticleSystemSortMode.Distance;
            ps.Play();

            for (int i = 0; i < Target; i++) EmitOne(Random.Range(0.2f, 0.8f));
        }

        void EmitOne(float startAge)
        {
            var center = new Vector2(a.WakePoint.x, a.WakePoint.z);
            var points = a.Shore.WaterPoints(center, 220f, 1100f, 12f, 1000f, 1, rng);
            if (points.Count == 0) return;
            float life = Random.Range(50f, 80f);
            var e = new ParticleSystem.EmitParams
            {
                position = points[0] + Vector3.up * Random.Range(8f, 22f),
                velocity = new Vector3(Random.Range(0.3f, 1.1f), 0f, Random.Range(-0.3f, 0.5f)),
                startSize = Random.Range(70f, 150f),
                startLifetime = life,
                rotation = Random.Range(0f, 360f),
                startColor = new Color(0.95f, 0.96f, 1f, s.mistOpacity * Random.Range(0.5f, 1.2f)),
            };
            ps.Emit(e, 1);
            // Pre-age the first batch so the mist is already there when the player wakes.
            if (startAge > 0f)
            {
                var arr = new ParticleSystem.Particle[ps.particleCount];
                int n = ps.GetParticles(arr);
                arr[n - 1].remainingLifetime = life * (1f - startAge);
                ps.SetParticles(arr, n);
            }
        }

        void Update()
        {
            if (ps.particleCount < Target) EmitOne(0f);
        }

        void OnDestroy()
        {
            if (material != null) Destroy(material);
            if (dot != null) Destroy(dot);
        }
    }
}
