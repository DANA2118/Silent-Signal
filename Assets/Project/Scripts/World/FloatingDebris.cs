using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SilentSignal.World
{
    /// <summary>Wreckage from the storm floating in the water below the wake site: planks, broken hull boards,
    /// a barrel and a crate. Each rides the ocean swell (same wave maths as the shader), tilts with the surface
    /// and drifts slowly around where it was washed up.</summary>
    public class FloatingDebris : MonoBehaviour
    {
        class Piece
        {
            public Transform t;
            public Vector3 home, pos;
            public float yaw, yawSpeed, sink, bobSeed, size;
            public Vector3 drift;
        }

        readonly List<Piece> pieces = new List<Piece>();
        readonly List<Object> owned = new List<Object>();
        IslandAmbience a;

        void Start()
        {
            a = IslandAmbience.Active;
            IslandAmbienceSettings s = a.Settings;
            var rng = new System.Random(11);
            Vector2 wake = new Vector2(a.WakePoint.x, a.WakePoint.z);
            // The scan has no seabed (cliffs drop into open sea), so any water near the cliffs will do.
            var spots = a.Shore.WaterPoints(wake, 18f, 130f, 0.8f, 1000f, s.debrisCount, rng);

            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null || spots.Count == 0) { enabled = false; return; }
            Material wet = MakeMaterial(lit, new Color(0.30f, 0.22f, 0.15f), 0.55f);
            Material pale = MakeMaterial(lit, new Color(0.52f, 0.44f, 0.34f), 0.4f);
            Material painted = MakeMaterial(lit, new Color(0.55f, 0.16f, 0.12f), 0.45f);
            Material barrel = MakeMaterial(lit, new Color(0.22f, 0.27f, 0.30f), 0.5f);

            for (int i = 0; i < spots.Count; i++)
            {
                GameObject go;
                float roll = (float)rng.NextDouble();
                float sink;
                if (i == 0) { go = Make(PrimitiveType.Cylinder, new Vector3(0.6f, 0.45f, 0.6f), barrel); go.transform.GetChild(0).localRotation = Quaternion.Euler(90, 0, 0); sink = 0.1f; }
                else if (i == 1) { go = Make(PrimitiveType.Cube, new Vector3(0.8f, 0.6f, 0.7f), pale); sink = 0.3f; }
                else if (roll < 0.25f) { go = Make(PrimitiveType.Cube, new Vector3(0.32f, 0.06f, Range(rng, 1.8f, 3.2f)), painted); sink = 0.02f; }
                else { go = Make(PrimitiveType.Cube, new Vector3(Range(rng, 0.14f, 0.3f), 0.05f, Range(rng, 0.9f, 2.6f)), roll < 0.6f ? wet : pale); sink = 0.015f; }
                var p = new Piece
                {
                    t = go.transform, home = spots[i], pos = spots[i], yaw = Range(rng, 0f, 360f),
                    yawSpeed = Range(rng, -4f, 4f), sink = sink, bobSeed = Range(rng, 0f, 50f),
                    drift = new Vector3(Range(rng, -0.25f, 0.25f), 0f, Range(rng, -0.25f, 0.25f))
                };
                pieces.Add(p);
            }
        }

        static float Range(System.Random r, float min, float max) => min + (float)r.NextDouble() * (max - min);

        Material MakeMaterial(Shader lit, Color c, float smooth)
        {
            var m = new Material(lit) { hideFlags = HideFlags.DontSave };
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            owned.Add(m);
            return m;
        }

        GameObject Make(PrimitiveType type, Vector3 scale, Material m)
        {
            var root = new GameObject("Wreckage");
            root.transform.SetParent(transform, false);
            GameObject shape = GameObject.CreatePrimitive(type);
            Destroy(shape.GetComponent<Collider>());
            shape.transform.SetParent(root.transform, false);
            shape.transform.localScale = scale;
            var r = shape.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.On;
            return root;
        }

        void Update()
        {
            OceanSurface ocean = OceanSurface.Instance;
            if (ocean == null) return;
            float dt = Time.deltaTime;
            foreach (Piece p in pieces)
            {
                // Slow drift with a soft leash so the wreckage stays in the cove.
                Vector3 pull = (p.home - p.pos) * 0.01f;
                float wander = Mathf.PerlinNoise(p.bobSeed, Time.time * 0.02f) - 0.5f;
                p.pos += (p.drift * (1f + wander) + pull) * dt;
                if (a.Shore.Depth(p.pos.x, p.pos.z) < 0.4f) p.pos = Vector3.MoveTowards(p.pos, p.home, dt * 0.5f);
                p.yaw += p.yawSpeed * dt;

                float h = ocean.HeightAt(p.pos.x, p.pos.z);
                Vector3 n = ocean.NormalAt(p.pos.x, p.pos.z);
                Quaternion tilt = Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, n, 0.85f));
                float bob = Mathf.Sin(Time.time * 1.3f + p.bobSeed) * 0.03f;
                Vector3 target = new Vector3(p.pos.x, h - p.sink + bob, p.pos.z);
                Quaternion rot = tilt * Quaternion.Euler(0f, p.yaw, 0f);
                // A little lag so pieces feel heavy instead of glued to the surface.
                p.t.SetPositionAndRotation(Vector3.Lerp(p.t.position == Vector3.zero ? target : p.t.position, target, 1f - Mathf.Exp(-dt * 4f)),
                    Quaternion.Slerp(p.t.rotation, rot, 1f - Mathf.Exp(-dt * 3f)));
            }
        }

        void OnDestroy()
        {
            foreach (Object o in owned) if (o != null) Destroy(o);
        }
    }
}
