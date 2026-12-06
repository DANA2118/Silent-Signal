using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SilentSignal.World
{
    /// <summary>Waves breaking on the rocks: at points where deep-ish water meets steep land, spray bursts up
    /// each time the main swell crest arrives (timed with the ocean's own wave maths), drifts on the wind and
    /// falls back. One world-space particle system; bursts only near the player.</summary>
    public class ShoreSurf : MonoBehaviour
    {
        class Spot { public Vector3 p; public Vector3 toLand; public float lastSin; public float strength; }

        readonly List<Spot> spots = new List<Spot>();
        IslandAmbience a;
        IslandAmbienceSettings s;
        ParticleSystem ps;
        Material material;
        Texture2D dot;

        void Start()
        {
            a = IslandAmbience.Active;
            s = a.Settings;
            var center = new Vector2(a.WakePoint.x, a.WakePoint.z);
            foreach (Vector3 p in a.Shore.ShorePoints(center, s.surfRadius, s.surfPoints, 5))
            {
                // Which way is land? Sample the depth map around the point.
                Vector3 best = Vector3.forward; float lowest = float.MaxValue;
                for (int i = 0; i < 12; i++)
                {
                    float ang = i * Mathf.PI / 6f;
                    var d = new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang));
                    float depth = a.Shore.Depth(p.x + d.x * 5f, p.z + d.z * 5f);
                    if (depth < lowest) { lowest = depth; best = d; }
                }
                // Spray only where the swell hits rock that rises out of the water; on sand the ocean shader's
                // breakers and foam do the work.
                if (lowest > -2.5f) continue;
                spots.Add(new Spot { p = p, toLand = best, strength = Mathf.Clamp01(-lowest / 6f) * 0.6f + 0.4f });
            }

            Shader shader = s.Find(s.particleShader, "SilentSignal/Island Particle");
            if (shader == null || spots.Count == 0) { enabled = false; return; }
            dot = IslandAmbience.SoftDot(64, 0.15f);
            material = new Material(shader) { name = "Surf Spray (runtime)", hideFlags = HideFlags.DontSave, mainTexture = dot };
            material.SetFloat("_SoftDistance", 0.8f);
            material.SetFloat("_NearFade", 6f);
            ps = BuildSystem(gameObject, material);
        }

        static ParticleSystem BuildSystem(GameObject go, Material material)
        {
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.8f, 2.6f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 0.55f;
            main.maxParticles = 3000;
            main.playOnAwake = false;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.5f), new Keyframe(0.4f, 1.1f), new Keyframe(1, 1.8f)));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(0.85f, 0.08f), new GradientAlphaKey(0.4f, 0.5f), new GradientAlphaKey(0, 1) });
            col.color = grad;

            var limit = ps.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.drag = 0.6f;
            limit.multiplyDragByParticleSize = true;

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.6f;
            noise.frequency = 0.4f;

            var force = ps.forceOverLifetime;
            force.enabled = true;
            force.space = ParticleSystemSimulationSpace.World;
            force.x = 0.8f;
            force.z = 0.3f;

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = material;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sortMode = ParticleSystemSortMode.Distance;
            ps.Play();
            return ps;
        }

        void Update()
        {
            OceanSurface ocean = OceanSurface.Instance;
            if (ocean == null || s.waves.Length == 0) return;
            Vector4 w = s.waves[0];
            float k = 2f * Mathf.PI / w.w;
            float c = Mathf.Sqrt(9.8f / k);
            var d = new Vector2(w.x, w.y).normalized;
            Camera cam = IslandAmbience.ViewCamera();
            Vector3 eye = cam != null ? cam.transform.position : a.WakePoint;

            foreach (Spot spot in spots)
            {
                float sin = Mathf.Sin(k * (d.x * spot.p.x + d.y * spot.p.z - c * ocean.WaveTime) + spot.p.x * 0.37f);
                bool crest = spot.lastSin < 0.92f && sin >= 0.92f;
                spot.lastSin = sin;
                if (!crest) continue;
                float dist = Vector3.Distance(eye, spot.p);
                if (dist > s.surfRadius * 1.4f) continue;
                Burst(spot, Random.Range(0.6f, 1f) * spot.strength);
            }
        }

        void Burst(Spot spot, float power)
        {
            int count = Mathf.RoundToInt(Mathf.Lerp(12, 46, power));
            Vector3 side = Vector3.Cross(Vector3.up, spot.toLand);
            var e = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                Vector3 pos = spot.p + side * Random.Range(-3.5f, 3.5f) + spot.toLand * Random.Range(-0.5f, 1.5f) + Vector3.up * 0.3f;
                Vector3 vel = Vector3.up * Random.Range(2.5f, 8f) * power + spot.toLand * Random.Range(0.5f, 2.5f) + side * Random.Range(-1f, 1f);
                e.position = pos;
                e.velocity = vel;
                e.startSize = Random.Range(0.8f, 2.8f) * Mathf.Lerp(0.7f, 1.2f, power);
                e.startColor = new Color(1f, 1f, 1f, Random.Range(0.35f, 0.75f));
                ps.Emit(e, 1);
            }
        }

        void OnDestroy()
        {
            if (material != null) Destroy(material);
            if (dot != null) Destroy(dot);
        }
    }
}
