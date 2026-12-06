using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SilentSignal.World
{
    /// <summary>Seagulls. One flock wheels over the coast below the wake site, more circle far out over the sea,
    /// and now and then a single gull glides low over the player, calling. Gulls mostly glide and bank, flapping
    /// when they climb, like the real thing. Meshes are built in code; wings flap in the IslandBird shader.</summary>
    public class SeaBirds : MonoBehaviour
    {
        class Gull
        {
            public Transform t;
            public MeshRenderer r;
            public Vector3 pos, vel;
            public float speed, flapAngle, flap, flapBurst, roll;
            public Vector3 anchor;
            public float radius, angle, angularDir, altitude, noiseSeed, groundCheck;
            public bool flyby;
            public Vector3 flybyFrom, flybyTo;
            public float flybyT, flybyDuration;
            public AudioSource voice;
        }

        static readonly int FlapId = Shader.PropertyToID("_Flap");

        readonly List<Gull> gulls = new List<Gull>();
        IslandAmbienceSettings s;
        IslandAmbience a;
        Mesh gullMesh;
        Material material;
        MaterialPropertyBlock block;
        Gull flyer;
        float nextFlyby;
        Vector3 coastAnchor;
        Vector2 seaward;

        void Start()
        {
            a = IslandAmbience.Active;
            s = a.Settings;
            Shader shader = s.Find(s.birdShader, "SilentSignal/Island Bird");
            if (shader == null) { enabled = false; return; }
            material = new Material(shader) { name = "Gull (runtime)", hideFlags = HideFlags.DontSave };
            gullMesh = BuildGullMesh();
            block = new MaterialPropertyBlock();

            var rng = new System.Random(77);
            Vector2 wake = new Vector2(a.WakePoint.x, a.WakePoint.z);
            if (!a.Shore.NearestWater(wake, 3f, 300f, out Vector3 water, out seaward)) water = a.WakePoint;
            float cliff = a.WakePoint.y - a.SeaLevel;

            // Coast flock: below and around eye level over the water in front of the wake site.
            // Coast flock: wheeling just off the cliff edge, mostly around the player's eye level.
            coastAnchor = water + new Vector3(seaward.x, 0, seaward.y) * 12f;
            for (int i = 0; i < s.coastGulls; i++)
                gulls.Add(Spawn(coastAnchor, Range(rng, 12f, 48f), a.SeaLevel + Range(rng, cliff * 0.6f, cliff + 16f), rng));

            // Distant flocks far out over the sea, slowly drifting.
            int flocks = 3;
            for (int f = 0; f < flocks; f++)
            {
                float ang = Mathf.Atan2(seaward.y, seaward.x) + (f - 1) * 0.9f + Range(rng, -0.2f, 0.2f);
                Vector3 c = water + new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang)) * Range(rng, 160f, 360f);
                int count = s.seaGulls / flocks + (f < s.seaGulls % flocks ? 1 : 0);
                for (int i = 0; i < count; i++)
                    gulls.Add(Spawn(c, Range(rng, 35f, 110f), a.SeaLevel + Range(rng, 25f, 90f), rng));
            }

            flyer = Spawn(coastAnchor, 40f, a.WakePoint.y + 15f, rng);
            flyer.r.enabled = false;
            gulls.Add(flyer);
            if (s.gullCalls != null)
            {
                flyer.voice = flyer.t.gameObject.AddComponent<AudioSource>();
                flyer.voice.clip = s.gullCalls;
                flyer.voice.spatialBlend = 1f;
                flyer.voice.rolloffMode = AudioRolloffMode.Linear;
                flyer.voice.minDistance = 6f;
                flyer.voice.maxDistance = 90f;
                flyer.voice.playOnAwake = false;
            }
            nextFlyby = Time.time + Range(rng, 16f, 22f); // after the wake-up intro
        }

        static float Range(System.Random r, float min, float max) => min + (float)r.NextDouble() * (max - min);

        Gull Spawn(Vector3 anchor, float radius, float altitude, System.Random rng)
        {
            var go = new GameObject("Gull");
            go.transform.SetParent(transform, false);
            go.transform.localScale = Vector3.one * s.gullSize * Range(rng, 0.85f, 1.15f);
            go.AddComponent<MeshFilter>().sharedMesh = gullMesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            var g = new Gull
            {
                t = go.transform, r = r, anchor = anchor, radius = radius, altitude = altitude,
                angle = Range(rng, 0f, Mathf.PI * 2f), angularDir = rng.NextDouble() < 0.5 ? -1f : 1f,
                speed = Range(rng, 8f, 12f), noiseSeed = Range(rng, 0f, 100f), flapAngle = Range(rng, 0f, 6.28f)
            };
            g.pos = OrbitPoint(g, g.angle);
            g.vel = Vector3.Cross(Vector3.up, g.pos - anchor).normalized * g.speed * g.angularDir;
            return g;
        }

        Vector3 OrbitPoint(Gull g, float angle)
        {
            float t = Time.time * 0.05f + g.noiseSeed;
            float wobbleR = (Mathf.PerlinNoise(t, 0.3f) - 0.5f) * g.radius * 0.6f;
            float wobbleY = (Mathf.PerlinNoise(0.7f, t) - 0.5f) * 14f;
            float r = g.radius + wobbleR;
            return g.anchor + new Vector3(Mathf.Cos(angle) * r, 0f, Mathf.Sin(angle) * r) + Vector3.up * (g.altitude - g.anchor.y + wobbleY);
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (Time.time >= nextFlyby && !flyer.flyby) StartFlyby();

            foreach (Gull g in gulls)
            {
                if (g == flyer && !g.flyby) continue;
                Vector3 desired;
                if (g.flyby)
                {
                    g.flybyT += dt / g.flybyDuration;
                    // Gentle arc: dips over the player, then climbs away.
                    float k = Mathf.Clamp01(g.flybyT + 0.04f);
                    Vector3 target = Vector3.Lerp(g.flybyFrom, g.flybyTo, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * -6f);
                    desired = (target - g.pos).normalized * g.speed;
                    if (g.flybyT >= 1f) { g.flyby = false; g.r.enabled = false; nextFlyby = Time.time + Random.Range(s.flybyInterval.x, s.flybyInterval.y); continue; }
                }
                else
                {
                    g.angle += g.angularDir * g.speed / Mathf.Max(g.radius, 5f) * dt;
                    Vector3 target = OrbitPoint(g, g.angle + g.angularDir * 0.35f);
                    desired = (target - g.pos).normalized * g.speed;
                }

                // Keep clear of the cliffs.
                g.groundCheck -= dt;
                if (g.groundCheck <= 0f)
                {
                    g.groundCheck = 0.4f;
                    if (Physics.Raycast(g.pos + Vector3.up * 2f, Vector3.down, out RaycastHit hit, 14f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                        g.altitude = Mathf.Max(g.altitude, hit.point.y + 12f);
                }

                Vector3 before = g.vel;
                g.vel = Vector3.RotateTowards(g.vel, desired, 1.1f * dt, 4f * dt);
                g.pos += g.vel * dt;

                // Bank into turns, flap when climbing or slow; otherwise glide with a slight dihedral.
                float turn = Vector3.SignedAngle(Flat(before), Flat(g.vel), Vector3.up) / Mathf.Max(dt, 1e-4f);
                g.roll = Mathf.Lerp(g.roll, Mathf.Clamp(-turn * 0.55f, -50f, 50f), dt * 3f);
                float climb = g.vel.y / Mathf.Max(g.speed, 0.1f);
                g.flapBurst -= dt;
                if (g.flapBurst < -Random.Range(3f, 9f)) g.flapBurst = Random.Range(0.6f, 1.8f);
                float wantFlap = climb > 0.12f || g.flapBurst > 0f ? 1f : 0f;
                g.flap = Mathf.MoveTowards(g.flap, wantFlap, dt * 2.5f);
                g.flapAngle += dt * Mathf.Lerp(2f, 17f, g.flap);

                Vector3 fwd = g.vel.sqrMagnitude > 0.01f ? g.vel.normalized : g.t.forward;
                g.t.SetPositionAndRotation(g.pos, Quaternion.LookRotation(fwd) * Quaternion.Euler(0f, 0f, g.roll));
                block.SetVector(FlapId, new Vector4(g.flapAngle, Mathf.Lerp(0.05f, 0.55f, g.flap), Mathf.Lerp(0.16f, 0.05f, g.flap), 0.68f));
                g.r.SetPropertyBlock(block);
            }
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        void StartFlyby()
        {
            Camera cam = IslandAmbience.ViewCamera();
            if (cam == null) { nextFlyby = Time.time + 5f; return; }
            Vector3 p = cam.transform.position;
            // Cross in front of the player, from one side to the other, roughly along the coast.
            Vector3 along = Vector3.Cross(Vector3.up, new Vector3(seaward.x, 0, seaward.y)).normalized;
            if (Random.value < 0.5f) along = -along;
            Vector3 view = Flat(cam.transform.forward).normalized;
            Vector3 center = p + view * Random.Range(6f, 20f) + Vector3.up * Random.Range(9f, 16f);
            flyer.flybyFrom = center - along * 110f + new Vector3(seaward.x, 0, seaward.y) * Random.Range(-20f, 30f);
            flyer.flybyTo = center + along * 110f + Vector3.up * 12f;
            flyer.pos = flyer.flybyFrom;
            flyer.vel = (flyer.flybyTo - flyer.flybyFrom).normalized * flyer.speed;
            flyer.flybyDuration = 220f / flyer.speed;
            flyer.flybyT = 0f;
            flyer.flyby = true;
            flyer.r.enabled = true;
            if (flyer.voice != null && flyer.voice.clip != null)
            {
                flyer.voice.volume = s.gullCallVolume * SurvivorVoice.Duck;
                flyer.voice.time = Random.Range(0f, Mathf.Max(0f, flyer.voice.clip.length - 8f));
                flyer.voice.Play();
                flyer.voice.SetScheduledEndTime(AudioSettings.dspTime + flyer.flybyDuration * 0.8f);
            }
        }

        // ------------------------------------------------------------------ mesh

        static Mesh BuildGullMesh()
        {
            var v = new List<Vector3>();
            var c = new List<Color>();
            var uv = new List<Vector2>();
            var tri = new List<int>();
            Color white = new Color(0.93f, 0.93f, 0.92f);
            Color grey = new Color(0.60f, 0.65f, 0.72f);
            Color dark = new Color(0.08f, 0.08f, 0.09f);
            Color beak = new Color(0.95f, 0.75f, 0.2f);

            int V(Vector3 p, Color col, float w) { v.Add(p); c.Add(col); uv.Add(new Vector2(w, 0)); return v.Count - 1; }
            void T(int a, int b, int d) { tri.Add(a); tri.Add(b); tri.Add(d); }

            // Body: spindle with a diamond cross-section.
            float[] zs = { -0.20f, -0.04f, 0.10f, 0.19f };
            float[] wd = { 0.030f, 0.060f, 0.050f, 0.030f };
            float[] ht = { 0.030f, 0.065f, 0.055f, 0.040f };
            var rings = new int[zs.Length, 4];
            for (int i = 0; i < zs.Length; i++)
            {
                rings[i, 0] = V(new Vector3(0, ht[i], zs[i]), white, 0);
                rings[i, 1] = V(new Vector3(wd[i], 0, zs[i]), white, 0);
                rings[i, 2] = V(new Vector3(0, -ht[i], zs[i]), white, 0);
                rings[i, 3] = V(new Vector3(-wd[i], 0, zs[i]), white, 0);
            }
            for (int i = 0; i < zs.Length - 1; i++)
            for (int k = 0; k < 4; k++)
            {
                int a = rings[i, k], b = rings[i, (k + 1) % 4], d = rings[i + 1, k], e = rings[i + 1, (k + 1) % 4];
                T(a, d, b); T(b, d, e);
            }
            int tip = V(new Vector3(0, 0.005f, 0.30f), beak, 0);
            int last = zs.Length - 1;
            for (int k = 0; k < 4; k++) T(rings[last, k], tip, rings[last, (k + 1) % 4]);
            // Tail fan.
            int t0 = V(new Vector3(0, 0.01f, -0.18f), white, 0);
            int t1 = V(new Vector3(0.07f, 0.005f, -0.34f), grey, 0);
            int t2 = V(new Vector3(-0.07f, 0.005f, -0.34f), grey, 0);
            T(t0, t1, t2);

            // Wings: inner arm (grey) then the outer hand with black tips. uv.x = distance along the wing.
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 S(float x, float y, float z) => new Vector3(x * side, y, z);
                int rootF = V(S(0.04f, 0.02f, 0.07f), grey, 0.06f);
                int rootB = V(S(0.04f, 0.02f, -0.09f), grey, 0.06f);
                int elbF = V(S(0.30f, 0.03f, 0.06f), grey, 0.45f);
                int elbB = V(S(0.30f, 0.03f, -0.12f), grey, 0.45f);
                int handB = V(S(0.52f, 0.02f, -0.11f), Color.Lerp(grey, dark, 0.5f), 0.75f);
                int tipP = V(S(0.68f, 0.0f, -0.05f), dark, 1f);
                int handF = V(S(0.50f, 0.02f, 0.03f), Color.Lerp(grey, dark, 0.3f), 0.72f);
                if (side > 0)
                {
                    T(rootF, elbF, rootB); T(rootB, elbF, elbB);
                    T(elbF, handF, elbB); T(elbB, handF, handB); T(handF, tipP, handB);
                }
                else
                {
                    T(rootF, rootB, elbF); T(rootB, elbB, elbF);
                    T(elbF, elbB, handF); T(elbB, handB, handF); T(handF, handB, tipP);
                }
            }

            var mesh = new Mesh { name = "Gull", hideFlags = HideFlags.DontSave };
            mesh.SetVertices(v);
            mesh.SetColors(c);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tri, 0);
            mesh.RecalculateNormals();
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(1.6f, 1.2f, 0.8f));
            return mesh;
        }

        void OnDestroy()
        {
            if (material != null) Destroy(material);
            if (gullMesh != null) Destroy(gullMesh);
        }
    }
}
