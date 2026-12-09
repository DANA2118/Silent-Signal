using System.Collections.Generic;
using SilentSignal.World;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SilentSignal.Story
{
    /// <summary>Sparse, deliberate set dressing over the island scan, placed at runtime (the Island and its scenes are
    /// never edited): storm wrack on the wreck cove's tide line, a bleached whale skeleton down the beach from the
    /// wreck, rocks on the rocky shore, low scrub in sheltered hollows, dead wood on the exposed ridges, a couple of
    /// goat carcasses picked clean, and old cable drums by the mast. Story sites and routes are kept clear.
    /// Deterministic (fixed seed), so every run looks the same.</summary>
    public partial class IslandDressing : MonoBehaviour
    {
        static readonly Vector2 Wake = new Vector2(115.5f, -172.5f);
        static readonly Vector2 Wreck = new Vector2(108f, -178.5f);
        static readonly (Vector2 at, float radius)[] Keep =
        {
            (new Vector2(115.5f, -172.5f), 6f), (new Vector2(108f, -178.5f), 9f), (new Vector2(119f, -162f), 4f),
            (new Vector2(130f, -125f), 5f), (new Vector2(42f, -122f), 6f), (new Vector2(16.5f, -55.9f), 8f),
            (new Vector2(52f, -77.8f), 6f), (StationSite.HubSite, 9f), (StationSite.PadCentre, 15f),
        };
        float cove; // the wreck cove's waterline: its beach lies on a raised shelf above the real sea
        Transform root;
        bool built;
        readonly List<Vector2> placed = new List<Vector2>();
        System.Random rng;
        IslandLimit limit;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook()
        {
            SceneManager.sceneLoaded += (scene, mode) =>
            {
                if (scene.name != IslandSurvivalEpisode.SceneName) return;
                var go = new GameObject("Island dressing (runtime)");
                SceneManager.MoveGameObjectToScene(go, scene);
                go.AddComponent<IslandDressing>();
            };
        }

        void Update()
        {
            if (!built)
            {
                if (Time.frameCount % 20 != 0 || StoryKit.Island == null || IslandAmbience.Active == null ||
                    IslandAmbience.Active.Shore == null || GameObject.Find("Stranded boat") == null) return;
                built = true;
                root = new GameObject("Dressing").transform;
                root.SetParent(transform, false);
                rng = new System.Random(1207);
                limit = FindAnyObjectByType<IslandLimit>();
                Build();
            }
            bool on = StoryKit.Island != null && StoryKit.Island.gameObject.activeInHierarchy;
            if (root.gameObject.activeSelf != on) root.gameObject.SetActive(on);
        }

        float R() => (float)rng.NextDouble();
        float R(float a, float b) => a + (b - a) * R();

        bool Clear(Vector2 p, float spacing)
        {
            foreach (var k in Keep) if (Vector2.Distance(p, k.at) < k.radius) return false;
            if (StationSevenRouteNear(p, 2.6f)) return false;
            foreach (Vector2 q in placed) if ((q - p).sqrMagnitude < spacing * spacing) return false;
            return limit == null || limit.Allows(new Vector3(p.x, 0f, p.y));
        }

        static readonly Vector2[] Route =
        {
            new Vector2(52f, -77.8f), new Vector2(60f, -71.8f), new Vector2(60f, -67.8f), new Vector2(52f, -59.8f), new Vector2(52f, -49.8f),
            new Vector2(8f, -1.8f), new Vector2(-22f, 16.2f), new Vector2(-20f, 28.2f), new Vector2(-24f, 30.2f),
            new Vector2(-30f, 22f), new Vector2(-18f, 12f), new Vector2(-6f, 8f), new Vector2(10f, -4f), new Vector2(52f, -50f),
            new Vector2(60f, -68f), new Vector2(62f, -84f), new Vector2(68f, -92f), new Vector2(98f, -92f), new Vector2(108f, -104f),
            new Vector2(114f, -108f), new Vector2(104f, -112f), new Vector2(108f, -124f), new Vector2(114f, -136f), new Vector2(118f, -140f),
            new Vector2(116f, -152f),
        };

        static bool StationSevenRouteNear(Vector2 p, float r)
        {
            for (int i = 1; i < Route.Length; i++)
            {
                Vector2 a = Route[i - 1], b = Route[i], ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                if (Vector2.Distance(p, a + ab * t) < r) return true;
            }
            return false;
        }

        /// <summary>Real ground (not a tree canopy top) at p with its height above the sea and slope.</summary>
        bool Spot(Vector2 p, out RaycastHit hit, out float above)
        {
            above = 0f;
            if (!StoryKit.Ground(p.x, p.y, out hit)) return false;
            if (StoryRoute.Overhang(p.x, p.y, hit.point.y)) return false;
            above = hit.point.y - StoryKit.SeaLevel;
            return true;
        }

        GameObject Put(string id, RaycastHit h, float size, float sink, bool alignToSlope = true, int variant = -1)
        {
            Quaternion yaw = Quaternion.Euler(0f, R(0f, 360f), 0f);
            Quaternion rot = alignToSlope ? Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, h.normal, 0.7f)) * yaw : yaw;
            GameObject go = variant >= 0
                ? StoryKit.SpawnVariant(id, variant, root, h.point, rot)
                : StoryKit.Spawn(id, root, h.point, rot);
            if (go == null) return null;
            StoryKit.FitLargest(go, size);
            StoryKit.SitOn(go, h.point.y, sink);
            placed.Add(new Vector2(h.point.x, h.point.z));
            return go;
        }

        void Build()
        {
            ShoreMap shore = IslandAmbience.Active.Shore;
            cove = StoryKit.Ground(Wreck.x, Wreck.y, out RaycastHit wh)
                ? IslandAmbience.WaterlineNear(wh.point, StoryKit.SeaLevel) : StoryKit.SeaLevel;
            TideLine(shore);
            Skeletons(shore);
            Inland();
            PlaceVegetation(); // the rules pass over the scrub (IslandVegetation.cs), before batching freezes it
            Summit();
            StaticBatchingUtility.Combine(root.gameObject);
        }

        // ------------------------------------------------------------------ beach

        void TideLine(ShoreMap shore)
        {
            // Wrack along the waterline either side of the wreck: driftwood, shells, the odd buoy or barrel.
            int buoys = 0, barrels = 0;
            void Drop(RaycastHit h)
            {
                float roll = R();
                if (roll < 0.34f) Put(roll < 0.17f ? "dead_tree_trunk" : "dead_tree_trunk_02", h, R(1.6f, 3.6f), 0.12f);
                else if (roll < 0.55f) Put("dry_branches_medium_01", h, R(0.8f, 1.6f), 0.05f, true, rng.Next(8));
                else if (roll < 0.8f) Put("lambis_shell", h, R(0.12f, 0.2f), 0.01f);
                else if (roll < 0.88f && buoys < 2) { buoys++; Put("ocean_buoy", h, 0.9f, 0.25f); }
                else if (roll < 0.93f && barrels < 1) { barrels++; GameObject b = Put("barrel_03", h, 0.9f, 0.18f); if (b) b.transform.Rotate(0f, 0f, 84f, Space.Self); }
                else Put("lambis_shell", h, R(0.12f, 0.2f), 0.01f);
            }

            if (cove > StoryKit.SeaLevel + 3f)
            {
                // The cove's beach is a raised shelf whose painted shallows are the waterline: strew the wrack along the
                // band of sand just above them, on open flat sand only.
                int placedHere = 0;
                for (int i = 0; i < 900 && placedHere < 34; i++)
                {
                    Vector2 p = Wreck + new Vector2(R(-70f, 70f), R(-45f, 45f));
                    if (!Clear(p, 3.4f) || !Spot(p, out RaycastHit h, out _)) continue;
                    float above = h.point.y - cove;
                    if (above < 0.1f || above > 1.3f || h.normal.y < 0.93f) continue;
                    Drop(h);
                    placedHere++;
                }
                return;
            }

            foreach (Vector3 w in shore.ShorePoints(Wreck, 95f, 60, 7))
            {
                // step inland from the water texel until we're on dry sand a little above the sea
                Vector2 c = new Vector2(w.x, w.z);
                Vector2 inland = (Wreck - c).normalized;
                if (shore.NearestWater(c, 0.3f, 6f, out _, out Vector2 seaward)) inland = -seaward;
                for (float s = 1f; s < 9f; s += 1f)
                {
                    Vector2 p = c + inland * s + new Vector2(R(-1f, 1f), R(-1f, 1f));
                    if (!Clear(p, 3.2f) || !Spot(p, out RaycastHit h, out _)) continue;
                    float above = h.point.y - cove;
                    if (above < 0.25f || above > 2.2f || h.normal.y < 0.8f) continue;
                    Drop(h);
                    break;
                }
            }
        }

        void Skeletons(ShoreMap shore)
        {
            // The hero: a whale on the sand 22-42 m along the beach from the wreck, in view of where he wakes.
            Vector2 best = Vector2.zero;
            Vector3 bestNormal = Vector3.up;
            float bestScore = float.MaxValue;
            for (float r = 22f; r <= 42f; r += 2f)
                for (int a = 0; a < 36; a++)
                {
                    float ang = a * 10f * Mathf.Deg2Rad;
                    Vector2 p = Wreck + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * r;
                    if (!Clear(p, 0f) || !Spot(p, out RaycastHit h, out _)) continue;
                    float above = h.point.y - cove;
                    if (above < 0.4f || above > 2.6f || h.normal.y < 0.9f) continue;
                    float flat = 0f;
                    for (int k = 0; k < 8; k++)
                    {
                        Vector2 o = p + new Vector2(Mathf.Cos(k * 0.785f), Mathf.Sin(k * 0.785f)) * 6f;
                        flat += Mathf.Abs(StoryKit.Height(o.x, o.y, h.point.y) - h.point.y);
                    }
                    Vector3 eye = new Vector3(Wake.x, StoryKit.Height(Wake.x, Wake.y) + 1.6f, Wake.y);
                    Vector3 to = h.point + Vector3.up * 1.2f - eye;
                    bool seen = !Physics.Raycast(eye, to.normalized, to.magnitude - 1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    float score = flat + (seen ? 0f : 12f) + Mathf.Abs(r - 30f) * 0.1f;
                    if (score < bestScore) { bestScore = score; best = p; bestNormal = h.normal; }
                }
            if (bestScore < float.MaxValue)
            {
                // washed up parallel to the waterline
                Vector2 seaward = Vector2.up;
                shore.NearestWater(best, 0.3f, 40f, out _, out seaward);
                Vector3 along = Vector3.Cross(Vector3.up, new Vector3(seaward.x, 0f, seaward.y));
                Vector3 c = new Vector3(best.x, StoryKit.Height(best.x, best.y), best.y);
                StoryProps.Skeleton(root, c, Quaternion.Euler(0f, 18f, 0f) * along, 15.5f, 5);
                placed.Add(best);
                Keep2(best, 10f);
            }

            // A seal on a rocky ledge on the north-west coast, where the rock shelves meet the sea.
            foreach (Vector3 w in shore.ShorePoints(new Vector2(-150f, 120f), 70f, 20, 11))
            {
                Vector2 c = new Vector2(w.x, w.z);
                shore.NearestWater(c, 0.3f, 6f, out _, out Vector2 seaward);
                Vector2 p = c - seaward * 4f;
                if (!Clear(p, 8f) || !Spot(p, out RaycastHit h, out float above) || above < 0.8f || above > 4f || h.normal.y < 0.88f) continue;
                StoryProps.Skeleton(root, h.point, new Vector3(-seaward.y, 0f, seaward.x), 2.1f, 9);
                placed.Add(p);
                break;
            }
        }

        void Keep2(Vector2 p, float r)
        {
            // fill the placed list with a ring so nothing lands inside the skeleton
            for (int i = 0; i < 12; i++) placed.Add(p + new Vector2(Mathf.Cos(i * 0.52f), Mathf.Sin(i * 0.52f)) * r * 0.5f);
        }

        // ------------------------------------------------------------------ inland

        void Inland()
        {
            int scrub = 0, deadwood = 0, goats = 0, rocks = 0;
            for (int i = 0; i < 4200 && (scrub < 150 || deadwood < 26 || rocks < 34); i++)
            {
                Vector2 p = new Vector2(R(-230f, 230f), R(-230f, 230f));
                if (!Spot(p, out RaycastHit h, out float above) || above < 2.5f) continue;
                if (OnCoveSand(p, h.point.y)) continue;
                float slope = Vector3.Angle(h.normal, Vector3.up);
                if (slope > 34f) continue;
                bool ridge = above > 40f;

                if (!ridge && scrub < 150 && slope < 28f)
                {
                    // scrub grows in clusters: a lead bush and a few smaller plants around it
                    if (!Clear(p, 7f)) continue;
                    scrub++;
                    string[] lead = { "shrub_02", "shrub_03", "shrub_04", "shrub_sorrel_01" };
                    Put(lead[rng.Next(lead.Length)], h, R(1.1f, 2.2f), 0.1f, true, rng.Next(4));
                    int around = rng.Next(2, 5);
                    for (int k = 0; k < around; k++)
                    {
                        Vector2 q = p + new Vector2(R(-2.5f, 2.5f), R(-2.5f, 2.5f));
                        if (!Spot(q, out RaycastHit hq, out float aq) || aq < 2.5f || hq.normal.y < 0.8f) continue;
                        string[] small = { "fern_02", "nettle_plant", "weed_plant_02", "grass_bermuda_01" };   // moss_01 imports as upright grey cards
                        string id = small[rng.Next(small.Length)];
                        Put(id, hq, R(0.45f, 0.9f), 0.03f, true, rng.Next(6));
                    }
                    continue;
                }
                if (deadwood < 26 && (ridge || R() < 0.15f))
                {
                    if (!Clear(p, 14f)) continue;
                    deadwood++;
                    float roll = R();
                    if (roll < 0.35f) Put(roll < 0.17f ? "tree_stump_01" : "tree_stump_02", h, R(0.7f, 1.2f), 0.12f, false);
                    else if (roll < 0.6f) Put("root_cluster_01", h, R(1.2f, 2.2f), 0.2f);
                    else if (roll < 0.85f) Put("dead_tree_trunk", h, R(2.5f, 4.5f), 0.12f);
                    else Put("dry_branches_medium_01", h, R(1f, 1.8f), 0.05f, true, rng.Next(8));
                    continue;
                }
                if (rocks < 34 && slope > 12f)
                {
                    if (!Clear(p, 10f)) continue;
                    rocks++;
                    float roll = R();
                    if (roll < 0.3f) Put("boulder_01", h, R(1.2f, 2.4f), 0.35f, false);
                    else Put(roll < 0.65f ? "rock_moss_set_01" : "rock_moss_set_02", h, R(0.9f, 2f), 0.2f, true, rng.Next(6));
                    // picked-clean goat remains in the lee of two of the rocks
                    if (goats < 2 && ridge && R() < 0.5f)
                    {
                        Vector2 q = p + new Vector2(R(-2f, 2f), R(-2f, 2f));
                        if (Spot(q, out RaycastHit hg, out _) && hg.normal.y > 0.85f) { goats++; Goat(hg.point); }
                    }
                }
            }
            if (goats == 0 && Spot(new Vector2(30f, -10f), out RaycastHit fallback, out _)) Goat(fallback.point);
        }

        /// <summary>The south beaches' open sand and painted shallows (low and flat, just above the cove's waterline):
        /// only the tide line's wrack belongs there, not bushes, stumps or boulders.</summary>
        bool OnCoveSand(Vector2 p, float y) => p.y < -100f && y - cove < 4f;

        /// <summary>Goat remains: skull with curled horns, jaw, a scatter of ribs and leg bones.</summary>
        void Goat(Vector3 at)
        {
            var g = new GameObject("Goat remains").transform;
            g.SetParent(root, false);
            g.position = at;
            Material bone = StoryProps.Bone;
            float yaw = R(0f, 360f);
            Quaternion q = Quaternion.Euler(0f, yaw, 0f);
            Vector3 skull = at + Vector3.up * 0.06f;
            StoryKit.Shape(PrimitiveType.Sphere, "Skull", g, skull, q * Quaternion.Euler(10f, 0f, 70f), new Vector3(0.13f, 0.11f, 0.26f), bone);
            StoryKit.Shape(PrimitiveType.Capsule, "Muzzle", g, skull + q * new Vector3(0f, -0.01f, 0.13f), q * Quaternion.Euler(80f, 0f, 0f),
                new Vector3(0.07f, 0.08f, 0.06f), bone);
            for (int s = -1; s <= 1; s += 2)
            {
                var horn = new List<Vector3>();
                for (int k = 0; k <= 10; k++)
                {
                    float t = k / 10f, a = t * Mathf.PI * 1.1f;
                    horn.Add(skull + q * new Vector3(s * (0.04f + t * 0.1f), 0.05f + Mathf.Sin(a) * 0.12f, -0.02f - (1f - Mathf.Cos(a)) * 0.09f));
                }
                StoryProps.TaperedBone("Horn", g, horn, 0.03f, 0.006f, StoryKit.Colour(new Color(0.32f, 0.28f, 0.22f), 0.35f));
            }
            var jaw = new List<Vector3> { at + q * new Vector3(0.25f, 0.02f, 0.1f), at + q * new Vector3(0.3f, 0.02f, 0.25f), at + q * new Vector3(0.28f, 0.02f, 0.4f) };
            StoryProps.TaperedBone("Jaw", g, jaw, 0.022f, 0.012f, bone);
            for (int i = 0; i < 7; i++)
            {
                Vector3 c = at + q * new Vector3(R(-0.6f, 0.6f), 0f, R(-0.9f, -0.2f));
                float ry = R(0f, 360f), len = R(0.18f, 0.32f);
                var rib = new List<Vector3>();
                for (int k = 0; k <= 6; k++)
                {
                    float t = k / 6f;
                    Vector3 o = Quaternion.Euler(0f, ry, 0f) * new Vector3(Mathf.Sin(t * 2f) * len * 0.5f, Mathf.Sin(t * Mathf.PI) * 0.04f, t * len);
                    rib.Add(c + o + Vector3.up * 0.015f);
                }
                StoryProps.TaperedBone(i < 5 ? "Rib" : "Leg bone", g, rib, i < 5 ? 0.012f : 0.02f, i < 5 ? 0.007f : 0.016f, bone);
            }
            placed.Add(new Vector2(at.x, at.z));
        }

        // ------------------------------------------------------------------ summit

        void Summit()
        {
            // Two old cable drums and a spent barrel left by the crew that strung the mast.
            Material wood = StoryKit.Art.oldPlanks != null ? StoryKit.Art.oldPlanks : StoryKit.Colour(new Color(0.4f, 0.32f, 0.24f));
            Vector2 pad = StationSite.PadCentre;
            Vector2[] drums = { pad + new Vector2(-13f, 5f), pad + new Vector2(-4f, 13.5f) }; // outside the fence
            for (int i = 0; i < drums.Length; i++)
            {
                if (!Spot(drums[i], out RaycastHit h, out _)) continue;
                var d = new GameObject("Cable drum").transform;
                d.SetParent(root, false);
                bool onSide = i == 1;
                float r = 0.55f, w = 0.7f;
                d.SetPositionAndRotation(h.point + Vector3.up * (onSide ? 0.06f : r - 0.04f),
                    Quaternion.Euler(0f, R(0f, 360f), 0f) * (onSide ? Quaternion.identity : Quaternion.Euler(0f, 0f, 90f)));
                for (int s = -1; s <= 1; s += 2)
                    StoryKit.Shape(PrimitiveType.Cylinder, "Flange", d, d.TransformPoint(new Vector3(0f, s * w * 0.5f, 0f)), d.rotation,
                        new Vector3(r * 2f, 0.03f, r * 2f), wood);
                StoryKit.Shape(PrimitiveType.Cylinder, "Core", d, d.position, d.rotation, new Vector3(0.6f, w * 0.5f, 0.6f),
                    StoryKit.Colour(new Color(0.05f, 0.05f, 0.05f), 0.25f));
                placed.Add(drums[i]);
            }
            if (Spot(pad + new Vector2(-12.5f, 8f), out RaycastHit hb, out _)) Put("Barrel_01", hb, 0.95f, 0.08f, false);
        }
    }
}
