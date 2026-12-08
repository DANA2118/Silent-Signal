using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SilentSignal.World
{
    /// <summary>Makes the opening objectives (IslandSurvivalEpisode, Agent.md) feel lived-through without
    /// changing them:
    ///  - the survivor thinks out loud the first time he reaches the boat, the crate, the survey post, the pump
    ///    box and the spillway door, the way a real castaway would reason about each,
    ///  - if he wanders off before searching the crate, he reminds himself where to look,
    ///  - the floating sign labels become painted boards, the survey post becomes a real post with a weatherproof
    ///    document sleeve,
    ///  - taking a document makes a paper sound.
    /// It only adds visuals, sounds and subtitles to the props the episode builds; objectives, items and
    /// interactions are untouched. Installs with the IslandSurvival scene.</summary>
    public class StoryMoments : MonoBehaviour
    {
        class Moment
        {
            public string objectName;
            public float radius;
            public ObjectiveId[] when;
            public string thought;
            public Transform target;
            public bool done;
        }

        readonly List<Moment> moments = new List<Moment>
        {
            new Moment { objectName = "Stranded boat", radius = 6f, thought = "My boat... the wheelhouse is smashed in. The radio's crushed under all of it. I can't call anyone from here." },
            new Moment { objectName = "Field crate", radius = 4f, when = new[] { ObjectiveId.FindIslandSurvey },
                thought = "This crate isn't from my boat. Sealed, like field equipment... Someone works on this island." },
            new Moment { objectName = "Survey post", radius = 6f, when = new[] { ObjectiveId.FindSurveyClues },
                thought = "A survey marker. There's something pinned to it in a plastic sleeve." },
            new Moment { objectName = "Pump log box", radius = 6f, when = new[] { ObjectiveId.FindSurveyClues },
                thought = "A maintenance box by the old pipes. Whoever ran the pumps kept records." },
            new Moment { objectName = "Bridge tunnel entrance", radius = 9f, when = new[] { ObjectiveId.ReachSpillway },
                thought = "Cold air is coming out of that doorway. The tunnel must run under the hill." },
        };

        Transform player;
        Transform crate;
        float started, lastThought = -99f;
        bool remindedCrate, dressed;
        AudioSource paper;
        AudioClip rustle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook()
        {
            SceneManager.sceneLoaded += (scene, mode) =>
            {
                if (scene.name != IslandSurvivalEpisode.SceneName) return;
                var go = new GameObject("Story Moments (runtime)");
                SceneManager.MoveGameObjectToScene(go, scene);
                go.AddComponent<StoryMoments>();
            };
        }

        void OnEnable() { GameEvents.OnItemCollected += OnItem; }
        void OnDisable() { GameEvents.OnItemCollected -= OnItem; }

        void Start()
        {
            started = Time.time;
            paper = gameObject.AddComponent<AudioSource>();
            paper.playOnAwake = false;
            paper.spatialBlend = 0f;
            rustle = MakeRustle();
        }

        void Update()
        {
            if (player == null)
            {
                IChapterPlayer p = ChapterPlayerLookup.Find();
                if (p == null) return;
                player = p.RootTransform;
            }

            if (!dressed && Time.frameCount % 30 == 0) dressed = Dress();

            // Nothing to say while he is still coming round (the wake-up has its own lines), nor right after.
            bool woke = WakeUpLookAround.FinishedAt >= 0f ? Time.time - WakeUpLookAround.FinishedAt > 6f : Time.timeSinceLevelLoad > 60f;
            if (!woke) return;

            Vector3 pos = player.position;
            foreach (Moment m in moments)
            {
                if (m.done) continue;
                if (m.target == null)
                {
                    GameObject go = GameObject.Find(m.objectName);
                    if (go == null) continue;
                    m.target = go.transform;
                }
                if (m.when != null && System.Array.IndexOf(m.when, ObjectiveManager.Current) < 0) continue;
                if ((m.target.position - pos).sqrMagnitude > m.radius * m.radius) continue;
                if (Time.time - lastThought < 5f) continue;
                m.done = true;
                Think(m.thought);
            }

            // Wandering off before searching the crate: a gentle reminder, once.
            if (!remindedCrate && ObjectiveManager.Current == ObjectiveId.FindIslandSurvey && Time.time - started > 40f)
            {
                if (crate == null) crate = GameObject.Find("Field crate")?.transform;
                if (crate != null && (crate.position - pos).sqrMagnitude > 50f * 50f)
                {
                    remindedCrate = true;
                    Think("I shouldn't wander off yet. Whatever washed up by the boat might help me.");
                }
            }
        }

        void Think(string text)
        {
            lastThought = Time.time;
            GameEvents.Subtitle(text, Mathf.Clamp(text.Length * 0.065f, 3f, 6f));
        }

        void OnItem(ItemId item)
        {
            bool isPaper = item == ItemId.MapPiece1 || item == ItemId.MapPiece2 || item == ItemId.MapPiece3 || item == ItemId.MaintenanceCard;
            if (isPaper && rustle != null && paper != null)
            {
                paper.pitch = Random.Range(0.9f, 1.1f);
                paper.PlayOneShot(rustle, 0.6f);
            }
            // Reading the papers replaces the "approach" thought for that prop.
            foreach (Moment m in moments)
                if ((item == ItemId.MapPiece1 && m.objectName == "Field crate") ||
                    (item == ItemId.MapPiece2 && m.objectName == "Survey post") ||
                    (item == ItemId.MapPiece3 && m.objectName == "Pump log box")) m.done = true;
        }

        // ---------- set dressing

        /// <summary>Returns true once the episode's props exist and have been dressed.</summary>
        bool Dress()
        {
            GameObject post = GameObject.Find("Survey post");
            if (post == null) return false;

            // The wrecked boat model is fitted into a small box and comes out ~1.4 m long, like a toy.
            // Give it the size of a real small boat, still resting on the rocks where the episode put it.
            GameObject boat = GameObject.Find("Stranded boat");
            GameObject wreckModel = IslandAmbienceSettings.Load() != null ? IslandAmbienceSettings.Load().wreckedBoat : null;
            if (boat != null && wreckModel != null) PlaceWreck(boat, wreckModel);
            else if (boat != null && boat.transform.childCount > 0)
            {
                Transform visual = boat.transform.GetChild(0);
                // The model's import turns it onto its side (keel facing sideways). Beached boats lean over on
                // their bilge: stand it up with a heavy list instead.
                Renderer hull = null;
                foreach (Renderer r in visual.GetComponentsInChildren<Renderer>())
                    if (r.name.StartsWith("Boat_Outside")) { hull = r; break; }
                if (hull != null && Vector3.Angle(hull.transform.up, Vector3.up) > 50f)
                {
                    Vector3 along = Vector3.ProjectOnPlane(hull.transform.right, Vector3.up).normalized;
                    Vector3 wantedUp = Quaternion.AngleAxis(28f, along) * Vector3.up;
                    VisualBounds(visual, out Bounds pre);
                    Quaternion turn = Quaternion.FromToRotation(hull.transform.up, wantedUp);
                    visual.SetPositionAndRotation(pre.center + turn * (visual.position - pre.center), turn * visual.rotation);
                }
                if (VisualBounds(visual, out Bounds before))
                {
                    float length = Mathf.Max(before.size.x, before.size.z);
                    if (length > 0.2f && length < 3f)
                    {
                        float ground = before.min.y;
                        if (Physics.Raycast(before.center + Vector3.up * 20f, Vector3.down, out RaycastHit hit, 40f,
                                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                            ground = hit.point.y;
                        Vector3 rest = new Vector3(before.center.x, ground - 0.25f, before.center.z); // settled into the ground
                        visual.localScale *= 4.2f / length;
                        VisualBounds(visual, out Bounds after);
                        visual.position += rest - new Vector3(after.center.x, after.min.y, after.center.z);
                    }
                }
            }

            Color timber = new Color(0.30f, 0.23f, 0.16f);
            Color board = new Color(0.36f, 0.30f, 0.22f);
            // The post: a weathered timber pole with a board on top and an orange document sleeve.
            if (post.TryGetComponent(out Renderer postRenderer) && postRenderer.enabled)
            {
                postRenderer.enabled = false; // its collider stays for the interaction
                Vector3 baseP = post.transform.position - Vector3.up * post.transform.localScale.y * 0.5f;
                Quaternion rot = post.transform.rotation;
                Block("Post pole", baseP + Vector3.up * 0.8f, rot * Quaternion.Euler(0f, 0f, 2f), new Vector3(0.11f, 1.6f, 0.11f), timber);
                Block("Post board", baseP + Vector3.up * 1.36f + rot * Vector3.forward * 0.07f, rot * Quaternion.Euler(-6f, 0f, 0f),
                    new Vector3(0.62f, 0.42f, 0.035f), board);
                Block("Document sleeve", baseP + Vector3.up * 1.14f + rot * Vector3.forward * 0.1f, rot * Quaternion.Euler(-6f, 0f, 3f),
                    new Vector3(0.24f, 0.3f, 0.012f), new Color(0.85f, 0.42f, 0.12f));
                Block("Report pages", baseP + Vector3.up * 1.14f + rot * Vector3.forward * 0.108f, rot * Quaternion.Euler(-6f, 0f, 3f),
                    new Vector3(0.2f, 0.26f, 0.004f), new Color(0.86f, 0.84f, 0.76f));
            }

            // Floating labels become paint on boards.
            foreach (string label in new[] { "SURVEY POST sign", "PUMP LOG sign" })
            {
                GameObject sign = GameObject.Find(label);
                if (sign == null || !sign.TryGetComponent(out TextMesh text)) continue;
                text.color = new Color(0.92f, 0.9f, 0.82f);
                Renderer tr = sign.GetComponent<Renderer>();
                float width = tr != null ? Mathf.Max(tr.bounds.size.x, tr.bounds.size.z) + 0.14f : 0.7f;
                Block(label + " board", sign.transform.position + sign.transform.forward * 0.02f, sign.transform.rotation,
                    new Vector3(width, 0.2f, 0.025f), label.StartsWith("PUMP") ? new Color(0.25f, 0.30f, 0.30f) : board);
            }
            return true;
        }

        /// <summary>The scanned smashed boat in place of the episode's placeholder: beached side-on to the field crate,
        /// stern to the sea, settled and tilted to the ground under it. The "Stranded boat" object keeps its name
        /// (other scripts find it) and only changes what it looks like. The prefab's bow is +Z, hull centred.</summary>
        void PlaceWreck(GameObject boat, GameObject model)
        {
            if (boat.transform.Find("Smashed boat") != null) return;
            for (int i = boat.transform.childCount - 1; i >= 0; i--) Destroy(boat.transform.GetChild(i).gameObject);
            if (boat.TryGetComponent(out Renderer placeholder)) placeholder.enabled = false;

            // He washed up with it: the boat lies at the water's edge a few metres from where he wakes, stern in the
            // surf, bow run up onto the shore, roughly in front of him so the wake-up look ends on it.
            var player = FindAnyObjectByType<FirstPersonController>();
            Vector3 man = player != null ? player.transform.position : boat.transform.position;
            Vector3 facing = player != null ? Flat(player.transform.forward).normalized : Vector3.forward;
            Vector3 cratePos = GameObject.Find("Field crate") is GameObject crate ? crate.transform.position : man + Vector3.left * 50f;
            var ambience = IslandAmbience.Active;
            float sea = ambience != null ? ambience.SeaLevel : man.y - 0.5f;
            sea = IslandAmbience.WaterlineNear(man, sea); // the south beach's shallows, not the sea below its shelf

            float bestScore = float.MaxValue;
            Vector3 centre = boat.transform.position, forward = Vector3.forward, up = Vector3.up;
            float y = centre.y;
            bool found = false;
            var samples = new List<Vector3>();
            for (float dx = -10f; dx <= 10.01f; dx += 1f)
                for (float dz = -10f; dz <= 10.01f; dz += 1f)
                {
                    Vector3 c = man + new Vector3(dx, 0f, dz);
                    float range = new Vector2(dx, dz).magnitude;
                    if (range < 4.5f || range > 10f) continue;
                    for (int a = 0; a < 16; a++)
                    {
                        Vector3 f = Quaternion.Euler(0f, a * 22.5f, 0f) * Vector3.forward;
                        Quaternion inv = Quaternion.Inverse(Quaternion.LookRotation(f));
                        Vector3 toMan = inv * Flat(man - c), toCrate = inv * Flat(cratePos - c);
                        if (Mathf.Abs(toMan.x) < 2.8f && Mathf.Abs(toMan.z) < 4.8f) continue;     // not on top of him
                        if (Mathf.Abs(toCrate.x) < 2.6f && Mathf.Abs(toCrate.z) < 4.6f) continue; // clear of the crate
                        if (!Shoreline(c, f, sea, samples, out float rest, out float spread, out Vector3 n)) continue;
                        float view = Vector3.Angle(facing, Flat(c - man)) / 180f;
                        float score = spread + view * 0.25f + range * 0.01f;
                        if (score < bestScore) { bestScore = score; centre = c; forward = f; up = n; y = rest; found = true; }
                    }
                }
            if (!found) { centre = boat.transform.position; y = centre.y; }
            Quaternion yaw = Quaternion.LookRotation(forward, Vector3.up);
            // Sunk a little: the scan's hull was cut off just above its grass.
            Vector3 at = new Vector3(centre.x, y - 0.12f, centre.z);

            boat.transform.SetPositionAndRotation(at, Quaternion.FromToRotation(Vector3.up, up) * yaw);
            boat.transform.localScale = Vector3.one;
            if (boat.TryGetComponent(out BoxCollider box)) box.enabled = false;
            GameObject wreck = Instantiate(model, boat.transform);
            wreck.name = "Smashed boat";
            wreck.transform.localPosition = Vector3.zero;
            wreck.transform.localRotation = Quaternion.identity;
            // Solid hull for walking around it (the model itself has no colliders).
            var hullBox = wreck.AddComponent<BoxCollider>();
            hullBox.center = new Vector3(0.1f, 0.85f, 0f);
            hullBox.size = new Vector3(2.6f, 1.7f, 6.6f);
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// <summary>A hull (3 m beam, 7 m long) at c with its bow along f, beached: the stern end must be in the water
        /// or the wet edge, the bow on shore above it. Rest height and tilt come from the ground above the sea;
        /// spread is how uneven that ground is.</summary>
        static bool Shoreline(Vector3 c, Vector3 f, float sea, List<Vector3> pts, out float rest, out float spread, out Vector3 normal)
        {
            rest = c.y; spread = float.MaxValue; normal = Vector3.up;
            Quaternion yaw = Quaternion.LookRotation(f, Vector3.up);
            float Ground(float x, float z)
            {
                Vector3 p = c + yaw * new Vector3(x, 0f, z);
                return Physics.Raycast(new Vector3(p.x, sea + 60f, p.z), Vector3.down, out RaycastHit hit, 120f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    ? hit.point.y : sea - 5f;
            }
            float stern = Mathf.Min(Ground(-0.6f, -3.3f), Ground(0.6f, -3.3f));
            float bow = Ground(0f, 3f);
            if (stern > sea + 0.15f) return false;          // stern must reach the water
            if (bow < sea + 0.1f || bow > sea + 2.2f) return false; // bow up on the beach, not a cliff
            if (!Footprint(c, f, pts, out _, out _, out _)) return false;
            pts.RemoveAll(p => p.y < sea - 0.4f);           // deep water under the stern: ignore
            if (pts.Count < 18) return false;
            double sx = 0, sz = 0, sy = 0, sxx = 0, sxz = 0, szz = 0, sxy = 0, szy = 0; int n = pts.Count;
            var loc = new Vector3[n];
            for (int i = 0; i < n; i++) { loc[i] = Quaternion.Inverse(yaw) * (pts[i] - c); sy += pts[i].y; }
            double my = sy / n;
            for (int i = 0; i < n; i++)
            {
                double lx = loc[i].x, lz = loc[i].z, ly = pts[i].y - my;
                sx += lx; sz += lz; sxx += lx * lx; sxz += lx * lz; szz += lz * lz; sxy += lx * ly; szy += lz * ly;
            }
            double mx = sx / n, mz = sz / n;
            sxx -= n * mx * mx; sxz -= n * mx * mz; szz -= n * mz * mz;
            double det = sxx * szz - sxz * sxz;
            double a = det != 0 ? (sxy * szz - szy * sxz) / det : 0, b = det != 0 ? (szy * sxx - sxy * sxz) / det : 0;
            double err = 0;
            for (int i = 0; i < n; i++) { double r = (pts[i].y - my) - (a * (loc[i].x - mx) + b * (loc[i].z - mz)); err += r * r; }
            spread = (float)System.Math.Sqrt(err / n);
            float tilt = Mathf.Atan(Mathf.Sqrt((float)(a * a + b * b))) * Mathf.Rad2Deg;
            spread += Mathf.Max(0f, tilt - 12f) * 0.03f;
            // Height of the fitted ground at the hull centre, a touch lower so the keel beds in.
            rest = Mathf.Max(sea - 0.25f, (float)(my - a * mx - b * mz) - 0.05f);
            normal = yaw * new Vector3((float)-a, 1f, (float)-b).normalized;
            normal = Vector3.RotateTowards(Vector3.up, normal, 12f * Mathf.Deg2Rad, 0f);
            return true;
        }

        /// <summary>Ground under a hull (3 m beam, 7 m long) at c heading f: mean height, unevenness after
        /// removing the best-fit slope, and that slope's normal (limited to 12 degrees).</summary>
        static bool Footprint(Vector3 c, Vector3 f, List<Vector3> pts, out float mean, out float spread, out Vector3 normal)
        {
            pts.Clear();
            mean = 0f; spread = float.MaxValue; normal = Vector3.up;
            Quaternion yaw = Quaternion.LookRotation(f, Vector3.up);
            for (float z = -3.3f; z <= 3.31f; z += 1.1f)
                for (float x = -1.3f; x <= 1.31f; x += 0.65f)
                {
                    Vector3 p = c + yaw * new Vector3(x, 0f, z);
                    if (Physics.Raycast(p + Vector3.up * 30f, Vector3.down, out RaycastHit hit, 60f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                        pts.Add(hit.point);
                }
            if (pts.Count < 25) return false;
            double sxx = 0, sxz = 0, szz = 0, sxy = 0, szy = 0, sy = 0;
            var local = new Vector3[pts.Count];
            for (int i = 0; i < pts.Count; i++) sy += pts[i].y;
            double my = sy / pts.Count;
            for (int i = 0; i < pts.Count; i++)
            {
                Vector3 l = pts[i] - c; l.y = (float)(pts[i].y - my); local[i] = l;
                sxx += l.x * l.x; sxz += l.x * l.z; szz += l.z * l.z; sxy += l.x * l.y; szy += l.z * l.y;
            }
            double det = sxx * szz - sxz * sxz;
            double a = det != 0 ? (sxy * szz - szy * sxz) / det : 0, b = det != 0 ? (szy * sxx - sxy * sxz) / det : 0;
            double err = 0;
            foreach (Vector3 l in local) { double r = l.y - (a * l.x + b * l.z); err += r * r; }
            spread = (float)System.Math.Sqrt(err / local.Length);
            float tilt = Mathf.Atan(Mathf.Sqrt((float)(a * a + b * b))) * Mathf.Rad2Deg;
            spread += Mathf.Max(0f, tilt - 12f) * 0.03f; // steep ground: the hull would slide or float
            mean = (float)my;
            normal = Vector3.RotateTowards(Vector3.up, new Vector3((float)-a, 1f, (float)-b).normalized, 12f * Mathf.Deg2Rad, 0f);
            return true;
        }

        static bool VisualBounds(Transform t, out Bounds b)
        {
            b = default;
            bool any = false;
            foreach (Renderer r in t.GetComponentsInChildren<Renderer>())
            {
                if (!any) { b = r.bounds; any = true; }
                else b.Encapsulate(r.bounds);
            }
            return any;
        }

        void Block(string name, Vector3 position, Quaternion rotation, Vector3 size, Color colour)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(position, rotation);
            go.transform.localScale = size;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", colour);
            block.SetColor("_Color", colour);
            block.SetFloat("_Smoothness", 0.15f);
            go.GetComponent<Renderer>().SetPropertyBlock(block);
        }

        static AudioClip sharedRustle;
        /// <summary>The paper sound, for other story scripts (reading cards and logs).</summary>
        public static AudioClip Rustle => sharedRustle != null ? sharedRustle : (sharedRustle = MakeRustle());

        /// <summary>A short burst of crackling, band-limited noise: paper being unfolded.</summary>
        static AudioClip MakeRustle()
        {
            const int rate = 44100;
            int len = (int)(rate * 0.7f);
            var data = new float[len];
            var rng = new System.Random(7);
            float lp = 0f, hp = 0f, prev = 0f, crackle = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)rate;
                if (rng.NextDouble() < 0.0016) crackle = 1f;
                crackle *= 0.9985f;
                float env = Mathf.Clamp01(t / 0.03f) * Mathf.Clamp01((0.7f - t) / 0.25f) * (0.35f + 0.65f * crackle);
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (n - lp) * 0.45f;           // soften the top
                hp = lp - prev; prev = lp;        // remove the rumble
                data[i] = hp * env * 1.6f;
            }
            var clip = AudioClip.Create("Paper rustle", len, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
