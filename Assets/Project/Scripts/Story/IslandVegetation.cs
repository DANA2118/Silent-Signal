using System.Collections.Generic;
using UnityEngine;

namespace SilentSignal.Story
{
    /// <summary>Placement rules for the dressing's plants, applied after the scrub is scattered and before batching.
    ///
    ///  - Bushes, ferns, nettles, sorrel (tall): only on soil or grass (the scan's vertex colour at the hit is green or
    ///    brown, not grey or white), slope under 25 degrees; a moved plant prefers the foot of a rock or a hollow.
    ///  - Moss, low grass and weed tufts may also sit on rock, but only in a crack (lower than four points around it),
    ///    0.3-0.6 m across and pressed in.
    ///  - Every plant: up blended 70% to the surface normal, random yaw, size +-20%, base 2-5 cm into the ground. Flat
    ///    patches must touch the ground under all four corners (else they read as floating leaf cards).
    ///  - Clusters of 3 to 7 (linked within 2.5 m): small ones get companions or go, big ones are thinned.
    ///  - Nothing below the sea, on or under the wreck or another object, within 1.5 m of a story prop or a path.
    /// Each original plant is counted kept (valid where it stood), moved (re-placed nearby) or removed.</summary>
    public partial class IslandDressing
    {
        public struct VegetationReport
        {
            public int before, kept, moved, removed, added, after;
            public int tallOnRock, tooSteep, floatingCards, nearStory, clusterTrim, clusterLonely, rockTufts;
            public override string ToString() =>
                $"Vegetation: {before} plants -> kept {kept}, moved {moved}, removed {removed}, companions added {added} = {after}. " +
                $"Fixed: tall on rock {tallOnRock}, too steep {tooSteep}, floating flat patches {floatingCards}, near story/paths {nearStory}; " +
                $"clusters thinned {clusterTrim}, lone plants removed {clusterLonely}; low tufts on rock {rockTufts}.";
        }

        public static VegetationReport LastVegetation { get; private set; }
        static IslandDressing instance;

        static readonly HashSet<string> Tall = new HashSet<string> { "shrub_02", "shrub_03", "shrub_04", "shrub_sorrel_01", "nettle_plant", "fern_02" };
        static readonly HashSet<string> Low = new HashSet<string> { "moss_01", "grass_bermuda_01", "weed_plant_02" };
        static readonly string[] Companions = { "grass_bermuda_01", "weed_plant_02", "fern_02" };   // not moss_01: it imports as upright grey cards

        const float MaxSlope = 25f, StoryClear = 1.5f, ClusterLink = 2.5f;

        enum Ground { Soil, Rock, Unsure }

        System.Random vrng;
        readonly Dictionary<Mesh, (int[] tris, Color32[] cols)> meshData = new Dictionary<Mesh, (int[], Color32[])>();
        readonly Collider[] near = new Collider[16];
        readonly RaycastHit[] above = new RaycastHit[16];

        float V() => (float)vrng.NextDouble();
        float V(float a, float b) => a + (b - a) * V();

        /// <summary>Throws the dressing away and builds it again (same seed), running the vegetation rules. Play mode.</summary>
        public static bool Rebuild()
        {
            if (instance == null || !instance.built) return false;
            instance.built = false;
            if (instance.root != null) Destroy(instance.root.gameObject);
            instance.placed.Clear();
            return true;
        }

        void PlaceVegetation()
        {
            instance = this;
            vrng = new System.Random(4711);
            var r = new VegetationReport();
            var plants = new List<Transform>();
            foreach (Transform t in root) if (Tall.Contains(t.name) || Low.Contains(t.name)) plants.Add(t);
            r.before = plants.Count;
            var alive = new List<Transform>();
            var outcome = new Dictionary<Transform, bool>(); // original plant -> true kept / false moved
            baseScale.Clear();
            foreach (Transform t in plants) baseScale[t] = t.localScale;

            // 1. Every plant where it stands, or nearby, or gone.
            foreach (Transform t in plants)
            {
                bool tall = Tall.Contains(t.name);
                Vector2 at = new Vector2(t.position.x, t.position.z);
                string why = Check(tall, at, out RaycastHit h, out Ground g);
                if (why == null && Seat(t, h, tall, g)) { outcome[t] = true; alive.Add(t); if (!tall && g == Ground.Rock) r.rockTufts++; continue; }
                if (why == null) why = "card";
                switch (why) { case "rock": r.tallOnRock++; break; case "steep": r.tooSteep++; break; case "story": r.nearStory++; break; case "card": r.floatingCards++; break; }
                if (Relocate(t, tall, at, out Ground g2)) { outcome[t] = false; alive.Add(t); if (!tall && g2 == Ground.Rock) r.rockTufts++; }
                else Destroy(t.gameObject);
            }

            // 2. Clusters of 3 to 7.
            foreach (List<Transform> c in Clusters(alive))
            {
                if (c.Count > 7)
                {
                    // Thin from the outside in.
                    Vector3 mid = Vector3.zero; foreach (Transform t in c) mid += t.position; mid /= c.Count;
                    c.Sort((x, y) => (y.position - mid).sqrMagnitude.CompareTo((x.position - mid).sqrMagnitude));
                    while (c.Count > 7) { Remove(c[0], alive, outcome); c.RemoveAt(0); r.clusterTrim++; }
                    continue;
                }
                if (c.Count >= 3) continue;
                // Too few: grow low companions around it, else nothing grows here alone.
                int need = 3 - c.Count;
                var added = new List<Transform>();
                // Budget: never more plants than the scatter made (each model is tens of thousands of vertices).
                for (int tries = 0; tries < 24 && need > 0 && alive.Count < r.before; tries++)
                {
                    Transform anchor = c[tries % c.Count];
                    Vector2 q = new Vector2(anchor.position.x, anchor.position.z) + Random2(0.6f, 1.8f);
                    string id = Companions[vrng.Next(Companions.Length)];
                    bool tall = Tall.Contains(id);
                    if (Check(tall, q, out RaycastHit h, out Ground g) != null) continue;
                    GameObject go = StoryKit.SpawnVariant(id, vrng.Next(6), root, h.point, Quaternion.identity);
                    if (go == null) continue;
                    StoryKit.FitLargest(go, V(0.45f, 0.85f));
                    baseScale[go.transform] = go.transform.localScale;
                    if (!Seat(go.transform, h, tall, g)) { Destroy(go); continue; }
                    c.Add(go.transform); added.Add(go.transform); alive.Add(go.transform); need--;
                }
                if (c.Count < 3) { foreach (Transform t in c) { Remove(t, alive, outcome); r.clusterLonely++; } }
                else r.added += added.Count;
            }

            // 3. Final sweep: companions can bridge two groups or fail to arrive; settle every group to 3..7.
            foreach (List<Transform> c in Clusters(alive))
            {
                if (c.Count < 3) { foreach (Transform t in c) { Remove(t, alive, outcome); r.clusterLonely++; } continue; }
                if (c.Count <= 7) continue;
                Vector3 mid = Vector3.zero; foreach (Transform t in c) mid += t.position; mid /= c.Count;
                c.Sort((x, y) => (y.position - mid).sqrMagnitude.CompareTo((x.position - mid).sqrMagnitude));
                for (int i = 0; i < c.Count - 7; i++) { Remove(c[i], alive, outcome); r.clusterTrim++; }
            }
            // Trimming can leave a fragment of fewer than 3 behind: one more pass, removal only.
            foreach (List<Transform> c in Clusters(alive))
                if (c.Count < 3) foreach (Transform t in c) { Remove(t, alive, outcome); r.clusterLonely++; }

            foreach (var kv in outcome) { if (kv.Value) r.kept++; else r.moved++; }
            r.removed = r.before - r.kept - r.moved;
            r.after = alive.Count;
            LastVegetation = r;
            Debug.Log("[SilentSignal] " + r);
        }

        readonly Dictionary<Transform, Vector3> baseScale = new Dictionary<Transform, Vector3>();

        static void Remove(Transform t, List<Transform> alive, Dictionary<Transform, bool> outcome)
        {
            alive.Remove(t);
            outcome.Remove(t);
            Destroy(t.gameObject);
        }

        Vector2 Random2(float min, float max)
        {
            float a = V(0f, Mathf.PI * 2f), d = V(min, max);
            return new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d;
        }

        // ------------------------------------------------------------------ rules

        /// <summary>null if a plant of this kind may grow at p; otherwise why not (rock, steep, story, sea, blocked).</summary>
        string Check(bool tall, Vector2 p, out RaycastHit h, out Ground g)
        {
            g = Ground.Unsure;
            if (!Spot(p, out h, out float aboveSea) || aboveSea < 0.5f) return "sea";
            if (!Clear(p, 0f) || StationSevenRouteNear(p, StoryClear + 1f)) return "story";
            if (NearStoryProp(h.point) || Covered(h.point)) return "story";
            float slope = Vector3.Angle(h.normal, Vector3.up);
            g = Classify(h);
            if (tall)
            {
                if (g != Ground.Soil) return "rock";
                if (slope > MaxSlope) return "steep";
                return null;
            }
            if (g == Ground.Rock || g == Ground.Unsure)
            {
                // On rock only in a crack or a dip, and not on a cliff face.
                if (slope > 40f || !Concave(h.point)) return "rock";
                g = Ground.Rock;
                return null;
            }
            return slope > MaxSlope ? "steep" : null;
        }

        /// <summary>Soil/grass (green or brown), rock (grey or white) or unclear, from the scan's vertex colour.</summary>
        Ground Classify(RaycastHit h)
        {
            if (!(h.collider is MeshCollider mc) || mc.sharedMesh == null || h.triangleIndex < 0) return Ground.Unsure;
            Mesh m = mc.sharedMesh;
            if (!meshData.TryGetValue(m, out var d))
            {
                d = m.isReadable ? (m.triangles, m.colors32) : (null, null);
                meshData[m] = d;
            }
            if (d.cols == null || d.cols.Length == 0 || d.tris == null) return Ground.Unsure;
            int i = h.triangleIndex * 3;
            if (i + 2 >= d.tris.Length) return Ground.Unsure;
            Vector3 b = h.barycentricCoordinate;
            Color c = (Color)d.cols[d.tris[i]] * b.x + (Color)d.cols[d.tris[i + 1]] * b.y + (Color)d.cols[d.tris[i + 2]] * b.z;
            Color.RGBToHSV(c, out float hue, out float sat, out float val);
            if (sat < 0.14f || (val > 0.72f && sat < 0.25f)) return Ground.Rock;          // grey or white
            if (sat >= 0.18f && hue >= 0.03f && hue <= 0.45f) return Ground.Soil;         // brown .. green
            return Ground.Unsure;
        }

        /// <summary>Lower than the ground 0.3 m around it (4 rays): a crack or a dip.</summary>
        bool Concave(Vector3 at)
        {
            float sum = 0f; int n = 0;
            for (int i = 0; i < 4; i++)
            {
                Vector3 o = at + Quaternion.Euler(0f, i * 90f + 45f, 0f) * Vector3.forward * 0.3f;
                if (!StoryKit.Ground(o.x, o.z, out RaycastHit h)) continue;
                sum += h.point.y; n++;
            }
            return n >= 3 && sum / n - at.y > 0.025f;
        }

        /// <summary>How sheltered a soil spot is: ground rising around it (the foot of a rock, a hollow).</summary>
        float Shelter(Vector3 at)
        {
            float score = 0f;
            for (int i = 0; i < 8; i++)
            {
                Vector3 o = at + Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * 1.4f;
                if (StoryKit.Ground(o.x, o.z, out RaycastHit h)) score += Mathf.Clamp(h.point.y - at.y, -0.5f, 1f);
            }
            return score;
        }

        /// <summary>A story prop, the wreck or any placed object with a collider within 1.5 m.</summary>
        bool NearStoryProp(Vector3 at)
        {
            int n = Physics.OverlapSphereNonAlloc(at + Vector3.up * 0.5f, StoryClear, near, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider c = near[i];
                if (StoryKit.IsTerrain(c) || c is CharacterController) continue;
                if (c.GetComponentInParent<FirstPersonController>() != null) continue;
                return true;
            }
            return false;
        }

        /// <summary>Something other than the ground over this spot (the wreck, a roof, a prop).</summary>
        bool Covered(Vector3 at)
        {
            int n = Physics.RaycastNonAlloc(at + Vector3.up * 6f, Vector3.down, above, 6.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (!StoryKit.IsTerrain(above[i].collider) && above[i].collider.GetComponentInParent<FirstPersonController>() == null) return true;
            return false;
        }

        // ------------------------------------------------------------------ seating

        /// <summary>Stands the plant on h: tilt 70% to the normal, random yaw, size +-20% (rock tufts 0.3-0.6 m), base
        /// 2-5 cm in. False if a flat patch would not touch the ground under its corners.</summary>
        bool Seat(Transform t, RaycastHit h, bool tall, Ground g)
        {
            Quaternion yaw = Quaternion.Euler(0f, V(0f, 360f), 0f);
            Quaternion tilt = Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, h.normal, 0.7f));
            t.SetPositionAndRotation(h.point, tilt * yaw);
            if (!tall && g == Ground.Rock) { t.localScale = baseScale.TryGetValue(t, out Vector3 r0) ? r0 : t.localScale; StoryKit.FitLargest(t.gameObject, V(0.3f, 0.6f)); }
            else t.localScale = (baseScale.TryGetValue(t, out Vector3 s0) ? s0 : t.localScale) * V(0.8f, 1.2f);
            // Seat on the real geometry: the lowest band of vertices (the stems) must each end at or below its own ground.
            // (A world bounding box of a yawed, tilted mesh hangs far below it and left plants up to 0.4 m in the air.)
            float sink = !tall && g == Ground.Rock ? V(0.04f, 0.05f) : V(0.02f, 0.05f);
            float lift = float.MaxValue, devMin = float.MaxValue, devMax = float.MinValue, height = 0f; int n = 0;
            foreach (MeshFilter f in t.GetComponentsInChildren<MeshFilter>())
            {
                Vector3[] roots = RootPoints(f.sharedMesh, out float h0);
                height = Mathf.Max(height, h0 * f.transform.lossyScale.y);
                foreach (Vector3 v in roots)
                {
                    Vector3 w = f.transform.TransformPoint(v);
                    if (!StoryKit.Ground(w.x, w.z, out RaycastHit hc)) return false;
                    float dev = hc.point.y - w.y;
                    devMin = Mathf.Min(devMin, dev); devMax = Mathf.Max(devMax, dev);
                    lift = Mathf.Min(lift, dev);
                    n++;
                }
            }
            if (n == 0) return false;
            // Flat patches (fern, low grass, weed) must lie on the ground, not bridge a step: that is the floating card.
            if (!tall || t.name == "fern_02")
                if (devMax - devMin > Mathf.Max(0.08f, height * 0.6f)) return false;
            t.position += Vector3.up * (lift - sink);
            return true;
        }

        static readonly Dictionary<Mesh, (Vector3[] pts, float height)> rootCache = new Dictionary<Mesh, (Vector3[], float)>();

        /// <summary>Up to 16 vertices from the bottom 10% of the mesh (its stems / base), in mesh space.</summary>
        static Vector3[] RootPoints(Mesh m, out float height)
        {
            height = 0f;
            if (m == null) return System.Array.Empty<Vector3>();
            if (rootCache.TryGetValue(m, out var c)) { height = c.height; return c.pts; }
            Bounds b = m.bounds;
            Vector3[] pts;
            if (m.isReadable)
            {
                Vector3[] v = m.vertices;
                float cut = b.min.y + b.size.y * 0.1f;
                var low = new List<Vector3>();
                foreach (Vector3 p in v) if (p.y <= cut) low.Add(p);
                int step = Mathf.Max(1, low.Count / 16);
                var pick = new List<Vector3>();
                for (int i = 0; i < low.Count && pick.Count < 16; i += step) pick.Add(low[i]);
                pts = pick.ToArray();
            }
            else pts = new[] { new Vector3(b.center.x, b.min.y, b.center.z) };
            rootCache[m] = (pts, b.size.y);
            height = b.size.y;
            return pts;
        }

        /// <summary>Looks within 4 m for a place that keeps the rules (soil plants: the most sheltered one).</summary>
        bool Relocate(Transform t, bool tall, Vector2 from, out Ground ground)
        {
            ground = Ground.Unsure;
            RaycastHit best = default; Ground bestG = Ground.Unsure; float bestScore = float.MinValue; bool found = false;
            for (int i = 0; i < 18; i++)
            {
                Vector2 q = from + Random2(0.8f, 4f);
                if (Check(tall, q, out RaycastHit h, out Ground g) != null) continue;
                float s = g == Ground.Soil ? Shelter(h.point) : 0f;
                if (s <= bestScore) continue;
                bestScore = s; best = h; bestG = g; found = true;
            }
            if (!found) return false;
            ground = bestG;
            return Seat(t, best, tall, bestG);
        }

        List<List<Transform>> Clusters(List<Transform> plants)
        {
            var groups = new List<List<Transform>>();
            var seen = new HashSet<Transform>();
            foreach (Transform s in plants)
            {
                if (seen.Contains(s)) continue;
                var g = new List<Transform>();
                var open = new Stack<Transform>();
                open.Push(s); seen.Add(s);
                while (open.Count > 0)
                {
                    Transform a = open.Pop();
                    g.Add(a);
                    foreach (Transform b in plants)
                        if (!seen.Contains(b) && (a.position - b.position).sqrMagnitude < ClusterLink * ClusterLink) { seen.Add(b); open.Push(b); }
                }
                groups.Add(g);
            }
            return groups;
        }
    }
}
