using System;
using System.Collections;
using SilentSignal.World;
using UnityEngine;

namespace SilentSignal.Story
{
    /// <summary>What lies behind the bridge door: the first thing the door does is give way with a rush of cold air and
    /// a rumble; the second is that it doesn't open onto the tunnel but onto the team's sealed survey vault (the cave
    /// model). Their last tape and notes are in it, and a service hatch leads on down into the old spillway tunnel.</summary>
    [DefaultExecutionOrder(5000)]   // after the island sky, which sets fog every frame
    public class Grotto : MonoBehaviour
    {
        public static Grotto Active { get; private set; }
        public static bool InVault { get; private set; }
        static readonly Vector3 Centre = new Vector3(0f, 760f, 0f);
        const float Backdrop = 70f;     // the photographed cave, seen from its middle at eye height
        const float WalkRadius = 8.6f;  // the real rock floor he can walk, ringed by boulders

        bool seen, built;
        float fade;
        Transform root, hatch;
        Vector3 shakeApplied;
        Action enterTunnel;
        Texture2D black;

        void OnEnable() { Active = this; }
        void OnDisable() { if (Active == this) Active = null; InVault = false; }

        /// <summary>The door gave way. True if the vault takes over from here (the first time only).</summary>
        public bool Intercept(Action tunnel)
        {
            if (seen || InVault) return seen && InVault;
            seen = true;
            enterTunnel = tunnel;
            StartCoroutine(Enter());
            return true;
        }

        public bool TryWaypoint(out Vector3 at, out string label)
        {
            at = hatch != null ? hatch.position : default; label = "SERVICE HATCH";
            return InVault && hatch != null;
        }

        IEnumerator Enter()
        {
            IChapterPlayer player = ChapterPlayerLookup.Find();
            ObjectiveManager.Advance(ObjectiveId.TraverseTunnel);
            Vector3 head = player.RootTransform.position + Vector3.up * 1.4f;
            // The door shifts: a groan, a rumble through the ground, dust shaken out of the frame.
            SynthAudio.At(SynthAudio.LeverClunk, head, 1f, 0.5f, 30f);
            for (float t = 0f; t < 2.8f; t += Time.deltaTime)
            {
                Shake(Mathf.Clamp01(t / 0.4f) * Mathf.Clamp01((2.8f - t) / 0.8f) * 0.05f);
                if (t > 0.3f && t < 0.35f) { SynthAudio.At(SynthAudio.BreakerTrip, head, 0.9f, 0.3f, 40f); Dust(head + player.RootTransform.forward * 1.2f); }
                yield return null;
            }
            Shake(0f);
            StoryKit.Think("Cold air... it smells of wet stone. That was no cellar door.");
            yield return Fade(1f, 0.7f);
            Build();
            IslandLimit boundary = FindFirstObjectByType<IslandLimit>();
            if (boundary != null) boundary.enabled = false;
            InVault = true;
            Physics.SyncTransforms();
            Vector3 floor = Floor(0f, 0f);
            player.Teleport(floor + Vector3.up * 0.12f, Quaternion.LookRotation(Vector3.forward));
            yield return new WaitForSeconds(0.4f);
            // He comes round looking up at the only daylight: a shaft from a crack far overhead.
            var fpc = player.RootTransform.GetComponent<FirstPersonController>();
            fpc?.SetPitch(-22f);
            yield return Fade(0f, 1.6f);
            StoryKit.Think("This isn't a tunnel. It's a room... and somebody lived down here.", 4f);
            for (float t = 0f; t < 2.5f; t += Time.deltaTime) { fpc?.SetPitch(Mathf.Lerp(-22f, 8f, Mathf.SmoothStep(0f, 1f, t / 2.5f))); yield return null; }
        }

        IEnumerator Fade(float to, float seconds)
        {
            float from = fade;
            for (float t = 0f; t < 1f; t += Time.deltaTime / seconds) { fade = Mathf.Lerp(from, to, t); yield return null; }
            fade = to;
        }

        void Shake(float amount)
        {
            Vector3 now = new Vector3(UnityEngine.Random.Range(-1f, 1f), UnityEngine.Random.Range(-1f, 1f), 0f) * amount;
            FirstPersonBodyFix.CameraOffset += now - shakeApplied;
            shakeApplied = now;
        }

        void Dust(Vector3 at)
        {
            var go = new GameObject("Door dust");
            go.transform.position = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 1f; main.loop = false; main.startLifetime = 3.5f; main.startSpeed = 0.6f; main.startSize = 0.5f;
            main.startColor = new Color(0.62f, 0.56f, 0.46f, 0.35f); main.gravityModifier = -0.01f;
            var emission = ps.emission; emission.rateOverTime = 0f; emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 90) });
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(1.6f, 2f, 0.4f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            var m = new Material(sh);
            m.SetFloat("_Surface", 1f); m.SetFloat("_SrcBlend", 5f); m.SetFloat("_DstBlend", 10f); m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = 3000;
            r.sharedMaterial = m;
            ps.Play();
            Destroy(go, 8f);
        }

        // ------------------------------------------------------------------ the vault

        readonly System.Collections.Generic.List<Vector3> perches = new System.Collections.Generic.List<Vector3>();

        /// <summary>Damp cave rock: layered noise in cold greys and browns, tiled.</summary>
        static Material RockMaterial()
        {
            const int N = 256;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, name = "Cave rock" };
            var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N, v = y / (float)N, n = 0f, a = 0.5f, f = 4f;
                    for (int o = 0; o < 5; o++, a *= 0.5f, f *= 2f)
                        n += a * Mathf.PerlinNoise(Mathf.Sin(u * Mathf.PI * 2f) * f * 0.3f + u * f, Mathf.Cos(v * Mathf.PI * 2f) * f * 0.3f + v * f);
                    float grit = Mathf.PerlinNoise(u * 60f, v * 60f) * 0.12f;
                    px[y * N + x] = Color.Lerp(new Color(0.16f, 0.17f, 0.17f), new Color(0.36f, 0.34f, 0.3f), n + grit - 0.15f);
                }
            tex.SetPixels(px);
            tex.Apply(true);
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Cave rock" };
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.28f);   // damp
            return m;
        }

        /// <summary>The floor: gently uneven rock, rising at the rim into the boulders like a cave's walls.</summary>
        void RockFloor(Material rock)
        {
            const int G = 48;
            const float Half = 12f;
            var verts = new Vector3[(G + 1) * (G + 1)];
            var uv = new Vector2[verts.Length];
            var tris = new int[G * G * 6];
            for (int z = 0, i = 0; z <= G; z++)
                for (int x = 0; x <= G; x++, i++)
                {
                    float px = -Half + 2f * Half * x / G, pz = -Half + 2f * Half * z / G;
                    float r = new Vector2(px, pz).magnitude;
                    float y = (Mathf.PerlinNoise(px * 0.35f + 11f, pz * 0.35f + 3f) - 0.5f) * 0.22f
                              + (Mathf.PerlinNoise(px * 1.7f, pz * 1.7f) - 0.5f) * 0.05f
                              + Mathf.Max(0f, r - WalkRadius) * 0.06f;   // barely rising: beyond, the photograph's floor carries on
                    verts[i] = new Vector3(px, y, pz);
                    uv[i] = new Vector2(px, pz) * 0.35f;
                }
            for (int z = 0, t = 0; z < G; z++)
                for (int x = 0; x < G; x++)
                {
                    int a = z * (G + 1) + x, b = a + G + 1;
                    tris[t++] = a; tris[t++] = b; tris[t++] = a + 1;
                    tris[t++] = a + 1; tris[t++] = b; tris[t++] = b + 1;
                }
            var mesh = new Mesh { name = "Cave floor", vertices = verts, uv = uv, triangles = tris };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var go = new GameObject("Cave floor");
            go.transform.SetParent(root, false);
            go.transform.position = Centre;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = rock;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        /// <summary>A ring of fallen boulders at the edge of the lamplight (and an unseen wall behind them), with
        /// smaller stones scattered across the floor. Their tops are where bats settle.</summary>
        void Boulders(Material rock)
        {
            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Mesh baseMesh = sphere.GetComponent<MeshFilter>().sharedMesh;
            Destroy(sphere);
            var rng = new System.Random(19);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

            void Stone(Vector3 at, Vector3 size, bool perch)
            {
                Mesh m = Instantiate(baseMesh);
                Vector3[] v = m.vertices;
                float seed = R(0f, 50f);
                for (int i = 0; i < v.Length; i++)
                {
                    Vector3 d = v[i].normalized;
                    float n = Mathf.PerlinNoise(d.x * 2.2f + seed, d.z * 2.2f + d.y * 1.3f) * 0.5f
                              + Mathf.PerlinNoise(d.x * 6f + seed, d.y * 6f) * 0.18f;
                    v[i] = d * 0.5f * (0.72f + n);
                    if (v[i].y < -0.1f) v[i].y *= 0.5f;   // flatter underside, settled into the floor
                }
                m.vertices = v;
                m.uv = System.Array.ConvertAll(v, p => new Vector2(p.x + p.y, p.z + p.y) * 1.5f);
                m.RecalculateNormals();
                m.RecalculateBounds();
                var go = new GameObject("Boulder");
                go.transform.SetParent(root, false);
                go.transform.SetPositionAndRotation(at, Quaternion.Euler(R(-8f, 8f), R(0f, 360f), R(-8f, 8f)));
                go.transform.localScale = size;
                go.AddComponent<MeshFilter>().sharedMesh = m;
                go.AddComponent<MeshRenderer>().sharedMaterial = rock;
                go.AddComponent<MeshCollider>().sharedMesh = m;
                if (perch) perches.Add(at + Vector3.up * size.y * 0.42f);
            }

            for (int i = 0; i < 26; i++)
            {
                float a = i / 26f * Mathf.PI * 2f + R(-0.08f, 0.08f), r = R(WalkRadius + 0.3f, WalkRadius + 2.2f);
                Vector3 size = new Vector3(R(1.6f, 3.4f), R(1.4f, 3.6f), R(1.6f, 3.2f));
                Vector3 at = Centre + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                at.y = Floor(at.x - Centre.x, at.z - Centre.z).y + size.y * 0.25f;
                Stone(at, size, i % 3 == 0);
            }
            for (int i = 0; i < 14; i++)
            {
                float a = R(0f, Mathf.PI * 2f), r = R(4.5f, WalkRadius - 0.6f);
                Vector3 size = Vector3.one * R(0.25f, 0.8f);
                Vector3 at = Centre + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                at.y = Floor(at.x - Centre.x, at.z - Centre.z).y + size.y * 0.15f;
                Stone(at, size, false);
            }
            // He cannot climb out over them to where the photograph begins.
            for (int i = 0; i < 36; i++)
            {
                float a = i / 36f * Mathf.PI * 2f;
                var wall = new GameObject("Vault limit").transform;
                wall.SetParent(root, false);
                wall.SetPositionAndRotation(Centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (WalkRadius + 0.2f) + Vector3.up * 2.5f,
                    Quaternion.LookRotation(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a))));
                wall.gameObject.AddComponent<BoxCollider>().size = new Vector3(1.7f, 6f, 0.4f);
            }
        }

        // While he is down here: cave fog and a dim ambient instead of the island's sky (which sets them each
        // frame), and the sun off. Put back as he leaves.
        readonly System.Collections.Generic.Dictionary<Light, float> suns = new System.Collections.Generic.Dictionary<Light, float>();

        void LateUpdate()
        {
            if (!InVault) return;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.015f, 0.03f, 0.035f);
            RenderSettings.fogDensity = 0.04f;
            RenderSettings.ambientIntensity = 0.35f;
            foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l.type != LightType.Directional) continue;
                if (!suns.ContainsKey(l)) suns[l] = l.intensity;
                l.intensity = 0f;
            }
        }

        void RestoreDaylight()
        {
            foreach (var kv in suns) if (kv.Key != null) kv.Key.intensity = kv.Value;
            suns.Clear();
        }

        Vector3 Floor(float x, float z)
        {
            Vector3 from = Centre + new Vector3(x, 4f, z);
            return Physics.Raycast(from, Vector3.down, out RaycastHit h, 10f, ~0, QueryTriggerInteraction.Ignore) && h.collider.transform.IsChildOf(root)
                ? h.point : Centre + new Vector3(x, 0f, z);
        }

        void Build()
        {
            if (built) { root.gameObject.SetActive(true); return; }
            built = true;
            root = new GameObject("Vault (runtime)").transform;
            root.SetParent(transform, false);
            // The photographed cave is a 360-degree dome: from its middle at eye height it reads true, but walked
            // across it bends into a bowl. So it is the distant backdrop (no colliders) and he walks a real rock
            // floor ringed by boulders, in dark fog that hides where the two meet.
            GameObject cave = StoryKit.Model("cave", root, Centre, 0f, Backdrop);   // the model's own upright rotation
            if (cave != null)
            {
                cave.transform.SetParent(root, true);
                if (StoryKit.Bounds(cave, out Bounds cb)) cave.transform.position += Centre + Vector3.up * 1.6f - cb.center;
                foreach (Collider c in cave.GetComponentsInChildren<Collider>()) Destroy(c);
            }
            Material rock = RockMaterial();
            perches.Clear();
            RockFloor(rock);
            Physics.SyncTransforms();
            Boulders(rock);
            Physics.SyncTransforms();

            // Lamps left burning (hurricane lanterns), and a cold seep of light from the far wall.
            Light(Floor(1.8f, 1.2f) + Vector3.up * 1.2f, new Color(1f, 0.62f, 0.28f), 9f, 2.2f);
            Light(Floor(-2.4f, -1.5f) + Vector3.up * 1.0f, new Color(1f, 0.55f, 0.25f), 8f, 1.6f);
            Light(Floor(0f, 4.5f) + Vector3.up * 2.2f, new Color(0.35f, 0.55f, 0.9f), 10f, 1.4f);

            Vector3 bench = Floor(1.9f, 1.4f);
            GameObject table = StoryKit.Model("old_military_crate", root, bench, 20f, 1f) ?? StoryKit.Spawn("old_military_crate", root, bench, Quaternion.identity);
            float top = table != null && StoryKit.Bounds(table, out Bounds tb) ? tb.max.y : bench.y + 0.5f;
            Prop("Barrel_01", Floor(2.9f, -0.2f), 0f);
            Prop("metal_toolbox", Floor(-1.2f, 2.6f), 70f);
            Prop("caged_hanging_light", Floor(-2.6f, -1.4f), 0f);
            Prop("Lantern_01", Floor(1.4f, 0.6f), 30f);

            // The last tape, still turning on a radio, reading names.
            GameObject radio = StoryKit.Spawn("station_radio", root, new Vector3(bench.x, top, bench.z), Quaternion.Euler(0f, 200f, 0f));
            if (radio != null) { StoryKit.FitLargest(radio, 0.42f); StoryKit.SitOn(radio, top, 0.01f); }
            var tape = new GameObject("Tape").transform;
            tape.SetParent(root, false);
            tape.position = new Vector3(bench.x, top, bench.z);
            SynthAudio.Source(tape, SynthAudio.StationBeeps, 0.35f, true, 0.8f, 12f, true);

            Page("Sealed log - T. Weber",
                new Vector3(bench.x - 0.35f, top + 0.006f, bench.z + 0.1f),
                "VAULT 7 - first survey cellar, under the bridge.\n" +
                "We sealed ourselves in on the 11th. The soil samples were giving off a carrier wave, and it answered when we keyed the set.\n" +
                "It repeated our own voices back, a day ahead.\n" +
                "The tape on the shelf is channel 09, played back from last night. Listen once. Do not answer it.\n" +
                "The hatch at the back goes down to the old spillway tunnel and out to the cable run. It's heavy: use both hands.\n" +
                "Whoever you are: take the tunnel, climb to the hub, and call the coast. Tell them what we found.");

            // The service hatch: a steel plate with a turning wheel, in the far side of the chamber.
            // It is not empty: bats roost in the roof and flicker through the lamplight, water drips somewhere.
            root.gameObject.AddComponent<CaveBats>().Init(Floor(0f, 0f), perches);
            var drip = new GameObject("Drip").transform;
            drip.SetParent(root, false);
            drip.position = Floor(-3f, 2.5f) + Vector3.up * 0.3f;
            SynthAudio.Source(drip, SynthAudio.CaveDrip, 0.5f, true, 1f, 14f, true);

            // Seated on the rock: level with its highest edge, tilted to the floor's slope (never half buried).
            // The flattest open patch of floor 2.5-5 m from where he wakes, at his own level.
            float home = Floor(0f, 0f).y, best = float.MaxValue;
            Vector3 hatchAt = Floor(0f, -4.2f);
            float rim = hatchAt.y;
            var ring = new[] { Vector2.zero, new Vector2(0.7f, 0f), new Vector2(-0.7f, 0f), new Vector2(0f, 0.7f), new Vector2(0f, -0.7f) };
            for (float r = 2.5f; r <= 5f; r += 0.5f)
                for (int a = 0; a < 16; a++)
                {
                    Vector2 c = new Vector2(Mathf.Sin(a * Mathf.PI / 8f), Mathf.Cos(a * Mathf.PI / 8f)) * r;
                    float lo = float.MaxValue, hi = float.MinValue;
                    foreach (Vector2 o in ring) { float y = Floor(c.x + o.x, c.y + o.y).y; lo = Mathf.Min(lo, y); hi = Mathf.Max(hi, y); }
                    float score = (hi - lo) + Mathf.Abs(hi - home) * 0.5f + Mathf.Abs(r - 4f) * 0.02f;
                    if (score < best) { best = score; hatchAt = Floor(c.x, c.y); rim = hi; }
                }
            Vector3 slope = Physics.Raycast(hatchAt + Vector3.up, Vector3.down, out RaycastHit fh, 3f) ? fh.normal : Vector3.up;
            hatchAt.y = rim - 0.02f;
            hatch = new GameObject("Service hatch").transform;
            hatch.SetParent(root, false);
            // Turned so its wheel's two grips lie across his way in from the middle of the room (both in reach).
            Vector3 towardHim = StoryKit.Flat(Centre - hatchAt);
            if (towardHim.sqrMagnitude < 0.01f) towardHim = Vector3.forward;
            hatch.SetPositionAndRotation(hatchAt, Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, slope, 0.5f))
                                                  * Quaternion.LookRotation(towardHim.normalized));
            Material steel = StoryKit.Art.metalPlate != null ? StoryKit.Art.metalPlate : StoryKit.Colour(new Color(0.3f, 0.32f, 0.3f), 0.4f, 0.7f);
            StoryKit.Shape(PrimitiveType.Cylinder, "Hatch plate", hatch, hatch.TransformPoint(Vector3.up * 0.05f), hatch.rotation, new Vector3(1.4f, 0.06f, 1.4f), steel);
            // The wheel stands on a spindle (as on a real valve hatch), at a crouching worker's hand height.
            StoryKit.Shape(PrimitiveType.Cylinder, "Hatch spindle", hatch, hatch.TransformPoint(Vector3.up * 0.4f), hatch.rotation,
                new Vector3(0.07f, 0.36f, 0.07f), steel);
            // A lantern someone left by it: the only warm light on this side of the room.
            Prop("Lantern_01", hatch.TransformPoint(new Vector3(0.75f, 0f, 0.35f)), 10f);
            Light(hatch.TransformPoint(new Vector3(0.75f, 0.5f, 0.35f)), new Color(1f, 0.6f, 0.28f), 6f, 1.8f);
            Transform wheel = StoryKit.Shape(PrimitiveType.Cylinder, "Hatch wheel", hatch, hatch.TransformPoint(Vector3.up * 0.76f), hatch.rotation,
                new Vector3(0.6f, 0.03f, 0.6f), StoryKit.Colour(new Color(0.35f, 0.08f, 0.05f), 0.4f, 0.6f)).transform;
            for (int i = 0; i < 4; i++)
                StoryKit.Shape(PrimitiveType.Cube, "Spoke", wheel, wheel.position, Quaternion.Euler(0f, i * 45f, 0f), new Vector3(0.64f, 0.03f, 0.04f), steel);
            Seal(hatch.TransformPoint(new Vector3(0f, 0f, 1.25f)));
            var use = HandsUse.Add(hatch.gameObject, () => sealOpen ? "Turn the hatch wheel" : "", UseMode.Hold, null);
            var box = hatch.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.28f, 0f); box.size = new Vector3(1.4f, 0.6f, 1.4f);
            use.walkThrough = true;   // he kneels at its rim, never stands on it
            // Grips on opposite sides of the rim (his right on his right: he faces the hatch's -Z), palms down,
            // fingers curling over towards the hub. They sit on their own mount, not on the wheel: hands work a
            // wheel round in short pulls, letting go and taking a fresh hold, so the mount swings 50 degrees with
            // the wheel and then springs back while the wheel keeps its turn.
            var grips = new GameObject("Hatch grips").transform;
            grips.SetParent(hatch, false);
            grips.position = wheel.position;
            for (int s = -1; s <= 1; s += 2)
            {
                var g = new GameObject(s < 0 ? "GripR" : "GripL").transform;
                g.SetParent(grips, false);
                g.localPosition = new Vector3(0.27f * s, 0.035f, 0f);
                g.localRotation = Quaternion.LookRotation(new Vector3(-s, 0f, 0f), Vector3.up);
                g.gameObject.AddComponent<HandGrip>().pose = HandGrip.Pose.Grip;
            }
            use.grip = () => grips.Find("GripR").position;
            use.grip2 = () => grips.Find("GripL").position;
            use.shape = HandShape.Grip;
            use.seconds = 2.6f;
            use.progress = k =>
            {
                wheel.localRotation = Quaternion.Euler(0f, k * 200f, 0f);
                grips.localRotation = Quaternion.Euler(0f, Mathf.Repeat(k * 200f, 50f) - 25f, 0f);
            };
            use.done = () => StartCoroutine(Leave());
        }

        bool sealOpen;

        /// <summary>The team's stone seal (riddle stones): five carved rings set in the floor before the hatch, turned
        /// out of line. He kneels, steadies it with one palm and works each ring round with the other until the
        /// carvings line up and point at the hatch; a bolt underneath slides back and the wheel will turn.</summary>
        void Seal(Vector3 at)
        {
            at = Floor(at.x - Centre.x, at.z - Centre.z);
            // Set on a low rock plinth, at the height a kneeling man works with his hands.
            StoryKit.Shape(PrimitiveType.Cylinder, "Seal plinth", root, at + Vector3.up * 0.24f, Quaternion.Euler(0f, 17f, 0f),
                new Vector3(0.9f, 0.27f, 0.9f), StoryKit.Colour(new Color(0.24f, 0.23f, 0.21f), 0.15f));
            at += Vector3.up * 0.5f;
            GameObject stone = StoryKit.Model("riddle_stones", root, at, hatch.eulerAngles.y, 0.8f);
            if (stone == null || !StoryKit.Bounds(stone, out Bounds sb)) { sealOpen = true; return; }
            stone.name = "Stone seal";
            Vector3 centre = sb.center;
            Renderer[] rings = stone.GetComponentsInChildren<Renderer>();
            System.Array.Sort(rings, (a, b) => b.bounds.size.x.CompareTo(a.bounds.size.x));   // outer ring first
            float[] off = new float[rings.Length];
            for (int i = 0; i < rings.Length; i++)
            {
                off[i] = (i % 2 == 0 ? 1f : -1f) * (70f + 37f * i);   // scrambled
                rings[i].transform.RotateAround(centre, Vector3.up, off[i]);
            }
            var box = stone.AddComponent<BoxCollider>();
            box.center = stone.transform.InverseTransformPoint(centre);
            box.size = stone.transform.InverseTransformVector(new Vector3(0.8f, 0.12f, 0.8f));
            var use = HandsUse.Add(stone, () => sealOpen ? "" : "Turn the carved rings", UseMode.Hold, null);
            use.walkThrough = true;
            use.seconds = 4f;
            use.easeBack = false;   // a ring that has clicked home stays home
            Vector3 toHim = StoryKit.Flat(Centre - centre).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, -toHim);
            int Active(float k) => Mathf.Min(rings.Length - 1, (int)(k * rings.Length));
            float Radius(int i) => rings[i].bounds.extents.x * 0.85f;
            // Right fingers on the edge of the ring being worked, drawing it round in short pulls; left palm flat on the stone.
            use.grip = () =>
            {
                int i = Active(use.Progress < 0f ? 0f : use.Progress);
                float pull = Mathf.Sin(Time.time * 5f) * 20f;
                return centre + Quaternion.AngleAxis(pull, Vector3.up) * (right * Radius(i)) + Vector3.up * 0.04f;
            };
            use.grip2 = () => centre - right * 0.3f + toHim * 0.12f + Vector3.up * 0.03f;
            use.shape = HandShape.Pinch;
            float[] left = (float[])off.Clone();
            int clicked = 0;
            use.progress = k =>
            {
                for (int i = 0; i < rings.Length; i++)
                {
                    float share = Mathf.Clamp01(k * rings.Length - i);           // ring i turns during its fifth
                    float want = off[i] * (1f - Mathf.SmoothStep(0f, 1f, share));
                    rings[i].transform.RotateAround(centre, Vector3.up, want - left[i]);
                    left[i] = want;
                }
                int home = Mathf.Min(rings.Length, (int)(k * rings.Length + 0.001f));
                if (home > clicked) { clicked = home; SynthAudio.At(SynthAudio.LeverClunk, centre, 0.45f, 1.5f + 0.1f * home, 10f); }
            };
            use.done = () =>
            {
                sealOpen = true;
                SynthAudio.At(SynthAudio.BreakerTrip, hatch.position, 1f, 0.7f, 20f);
                StoryKit.Think("The carvings line up... every one points at the hatch. Something under it just slid back.");
            };
        }

        void Prop(string id, Vector3 at, float yaw) => StoryKit.Spawn(id, root, at, Quaternion.Euler(0f, yaw, 0f));

        void Light(Vector3 at, Color c, float range, float intensity)
        {
            var l = new GameObject("Vault light").AddComponent<Light>();
            l.transform.SetParent(root, false);
            l.transform.position = at;
            l.type = LightType.Point; l.color = c; l.range = range; l.intensity = intensity;
            if (c.r > c.b) flames.Add((l, intensity));
        }

        readonly System.Collections.Generic.List<(Light light, float baseline)> flames = new System.Collections.Generic.List<(Light, float)>();

        void Update()
        {
            // Lamp flames gutter in the draught from the crack.
            foreach (var (light, baseline) in flames)
                if (light != null) light.intensity = baseline * (0.85f + Mathf.PerlinNoise(Time.time * 6f, baseline) * 0.3f);
        }

        void Page(string title, Vector3 at, string body)
        {
            GameObject page = StoryKit.Shape(PrimitiveType.Cube, title, root, at, Quaternion.Euler(0f, 24f, 0f), new Vector3(0.2f, 0.006f, 0.28f),
                StoryKit.Colour(new Color(0.76f, 0.7f, 0.55f), 0.08f));
            page.AddComponent<BoxCollider>().size = new Vector3(1.4f, 12f, 1.3f);
            var r = page.AddComponent<Readable>();
            r.title = title; r.body = body;
            bool done = false;
            r.onClosed = () =>
            {
                if (done) return;
                done = true;
                IslandSurveyNotebook.StationPages.Add((title, body));
                GameEvents.Toast(title + " added to your notebook [M]");
            };
        }

        IEnumerator Leave()
        {
            SynthAudio.At(SynthAudio.LeverClunk, hatch.position, 1f, 0.6f, 20f);
            yield return Fade(1f, 0.8f);
            root.gameObject.SetActive(false);
            InVault = false;
            RestoreDaylight();
            enterTunnel?.Invoke();
            yield return new WaitForSeconds(0.5f);
            yield return Fade(0f, 1.2f);
            StoryKit.Think("Down the spillway, then. Follow the water's old path.");
        }

        void OnGUI()
        {
            if (fade <= 0.001f) return;
            if (black == null) { black = new Texture2D(1, 1); black.SetPixel(0, 0, Color.black); black.Apply(); }
            GUI.depth = -1000;
            GUI.color = new Color(1f, 1f, 1f, fade);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), black);
            GUI.color = Color.white;
        }
    }
}
