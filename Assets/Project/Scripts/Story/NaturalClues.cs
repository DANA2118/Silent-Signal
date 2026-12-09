using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SilentSignal.Story
{
    /// <summary>Makes the opening clues look like things a field team would really leave on a wild island, with no
    /// painted stakes, signboards or floating labels:
    ///  - the amber stake line becomes small stone cairns topped with a pale stone,
    ///  - the pale-blue stake line becomes an old rusted pump pipe, half sunk in the turf, that runs to the pump,
    ///  - the survey post becomes a driftwood pole wedged in a cairn, the damage report kept in a tin in the stones,
    ///  - the pump log box becomes a ruined pump outfall (concrete pad, rusted housing, seized valve, barrel) with the
    ///    log in an ammo box,
    ///  - the box plank becomes a fallen trunk over the rock lip, and storm debris lies around the field crate.
    /// The episode's objects keep their names, colliders and pickups; only what they look like changes.</summary>
    public class NaturalClues : MonoBehaviour
    {
        // Same coordinates the episode uses for its two stake lines (IslandSurvivalEpisode.MarkRoutes).
        static readonly Vector2[] SurveyTrail =
            { new Vector2(118, -155), new Vector2(119, -148), new Vector2(121, -141), new Vector2(123, -134), new Vector2(126, -129) };
        static readonly Vector2[] PumpTrail =
            { new Vector2(88, -152), new Vector2(76, -150), new Vector2(64, -144), new Vector2(54, -134), new Vector2(48, -127) };
        static readonly Vector2 PumpSite = new Vector2(42f, -122f);

        bool done;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook()
        {
            SceneManager.sceneLoaded += (scene, mode) =>
            {
                if (scene.name != IslandSurvivalEpisode.SceneName) return;
                var go = new GameObject("Natural Clues (runtime)");
                SceneManager.MoveGameObjectToScene(go, scene);
                go.AddComponent<NaturalClues>();
            };
        }

        void Update()
        {
            if (done || Time.frameCount % 15 != 0) return;
            // Wait until the episode built its props and StoryMoments dressed them (its "Post pole").
            if (GameObject.Find("Survey post") == null || GameObject.Find("Post pole") == null) return;
            if (StoryKit.Art.models.Count == 0) { done = true; return; }
            done = true;
            Build();
        }

        void Build()
        {
            foreach (string n in new[] { "Post pole", "Post board", "Document sleeve", "Report pages",
                         "SURVEY POST sign", "PUMP LOG sign", "SURVEY POST sign board", "PUMP LOG sign board" })
            {
                GameObject g = GameObject.Find(n);
                if (g != null) g.SetActive(false);
            }

            // Stakes and blazes: hide, keep the objects (nothing else uses them).
            foreach (Renderer r in FindObjectsByType<Renderer>())
                if (r.name == "Painted trail stake" || r.name == "Trail blaze") r.enabled = false;

            Transform root = transform;
            int seed = 11;
            foreach (Vector2 p in SurveyTrail)
                if (StoryKit.Ground(p.x, p.y, out RaycastHit h))
                    StoryProps.Cairn(root, h.point, seed++, 0.7f + (seed % 3) * 0.08f);

            Material rust = StoryKit.Art.rustedMetal != null ? StoryKit.Art.rustedMetal : StoryKit.Colour(new Color(0.35f, 0.2f, 0.12f), 0.25f, 0.4f);
            var pipePath = new List<Vector2>(PumpTrail);
            pipePath.Insert(0, new Vector2(93f, -150f)); // from the top of the beach, by the wreck
            pipePath.Add(PumpSite + new Vector2(-1.1f, 0.3f));
            List<Vector3> pts = StoryProps.Drape(pipePath, 1f, 0.07f);
            StoryProps.Tube("Old pump pipe", root, pts, 0.11f, rust, 5, 0.02f, 5.5f);

            DressSurveyCairn(root);
            DressPumpOutfall(root, rust);
            DressPlank(root);
            DressCrate(root);
        }

        void DressSurveyCairn(Transform root)
        {
            GameObject post = GameObject.Find("Survey post");
            if (post == null) return;
            Vector3 basePoint = post.transform.position - Vector3.up * post.transform.localScale.y * 0.5f;
            if (StoryKit.Ground(basePoint.x, basePoint.z, out RaycastHit h)) basePoint = h.point;

            StoryProps.Cairn(root, basePoint, 3, 1.05f, false);
            // A bleached driftwood pole stood in the stones so the cairn can be seen from the beach.
            Vector3 top = basePoint + new Vector3(0.12f, 2.1f, 0.05f);
            StoryProps.Log("dead_tree_trunk", root, basePoint + Vector3.down * 0.2f, top, 0.13f);
            // The papers hang in a clear plastic sleeve lashed to the pole with twine, facing the path.
            Quaternion face = post.transform.rotation * Quaternion.Euler(-4f, 180f, 3f);
            Vector3 at = basePoint + Vector3.up * 1.32f + face * Vector3.forward * 0.085f;
            GameObject pages = StoryKit.Shape(PrimitiveType.Cube, "Report pages", root, at, face, new Vector3(0.2f, 0.27f, 0.006f),
                StoryKit.Colour(new Color(0.83f, 0.81f, 0.72f), 0.1f));
            GameObject sleeve = StoryKit.Shape(PrimitiveType.Cube, "Plastic sleeve", root, at + face * Vector3.forward * 0.004f, face,
                new Vector3(0.23f, 0.31f, 0.012f), StoryKit.Glass(new Color(0.9f, 0.92f, 0.9f, 0.28f)));
            Material twine = StoryKit.Colour(new Color(0.42f, 0.36f, 0.25f), 0.05f);
            var ties = new List<GameObject>();
            foreach (float y in new[] { 1.47f, 1.18f })
                ties.Add(StoryKit.Shape(PrimitiveType.Cylinder, "Twine", root, basePoint + new Vector3(0.05f, y, 0.02f), Quaternion.identity,
                    new Vector3(0.15f, 0.025f, 0.15f), twine));
            if (post.TryGetComponent(out Pickup pickup))
            {
                // Pick the twine loose with both hands (the upper tie, then the lower), then the sleeve comes away.
                pickup.interactionPrompt = "Untie the papers from the pole";
                pickup.holdSeconds = 3f;
                Vector3 hi = basePoint + new Vector3(0.05f, 1.47f, 0.02f), lo = basePoint + new Vector3(0.05f, 1.18f, 0.02f);
                pickup.grip = () => hi;
                pickup.grip2 = () => lo;
                Vector3 n = face * Vector3.forward, up = face * Vector3.up, across = face * Vector3.right;
                Vector3 pagesHome = pages.transform.position, sleeveHome = sleeve.transform.position;
                Quaternion pagesRot = pages.transform.rotation;
                bool loose = false;
                const float Untie = 0.55f, Lift = 0.62f;
                // Where the sheets are held to read them: in front of the chest, tilted up to the eyes (the camera
                // sits 0.41 m ahead of the shoulders, so this is a comfortable arm's length).
                Vector3 Chest(PlayerHands hands) =>
                    hands.View.position + StoryKit.Flat(hands.View.forward).normalized * 0.16f + Vector3.down * 0.3f;
                pickup.working = k =>
                {
                    // The upper knot works loose, then both ties drop away.
                    for (int i = 0; i < ties.Count; i++)
                        if (ties[i] != null) ties[i].transform.localScale = new Vector3(0.15f + Mathf.Min(k, Untie) * 0.06f, 0.025f, 0.15f + Mathf.Min(k, Untie) * 0.06f);
                    bool now = k >= Untie;
                    if (now != loose)
                    {
                        loose = now;
                        foreach (GameObject tie in ties) if (tie != null) tie.SetActive(!now);
                        if (now) SynthAudio.At(World.StoryMoments.Rustle, at, 0.4f, 1.3f, 6f);
                    }
                    PlayerHands h = PlayerHands.Active;
                    float lift = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Lift, 0.95f, k));
                    Vector3 to = h != null && h.View != null ? Chest(h) : pagesHome;
                    Quaternion rot = h != null && h.View != null
                        ? Quaternion.LookRotation(-(h.View.position - to).normalized, Vector3.up) : pagesRot;
                    pages.transform.SetPositionAndRotation(Vector3.Lerp(pagesHome, to, lift), Quaternion.Slerp(pagesRot, rot, lift));
                    sleeve.transform.SetPositionAndRotation(pages.transform.position + pages.transform.forward * 0.004f, pages.transform.rotation);
                };
                // Row 2 (Docs/HandSpecs.md): the left palm flat on the sheets holds them to the pole while the right
                // fingers pick at the knot with small twists; then both pinch the top corners and bring them in.
                pickup.hands = k =>
                {
                    PlayerHands h = PlayerHands.Active;
                    if (k < Untie)
                    {
                        h.Hold(true, pagesHome - up * 0.1f - across * 0.03f + n * 0.03f, up, -n, HandShape.Flat);
                        float twist = Mathf.Sin(Time.time * 9f) * 25f * (h.Reached(false) ? 1f : 0f);
                        Vector3 fingers = Quaternion.AngleAxis(twist, n) * (-across * 0.6f + up * 0.4f).normalized;
                        h.Hold(false, hi + n * 0.02f, fingers, -n, HandShape.Pinch);
                        return;
                    }
                    Transform p = pages.transform;
                    Vector3 corner = p.up * 0.12f, side = p.right * 0.085f;
                    h.Hold(true, p.position + corner - side, p.up, -p.forward, HandShape.Pinch);
                    h.Hold(false, p.position + corner + side, p.up, -p.forward, HandShape.Pinch);
                };
                pickup.collected = () =>
                {
                    loose = true;
                    foreach (GameObject tie in ties) if (tie != null) tie.SetActive(false);
                    pages.SetActive(false);
                    sleeve.SetActive(false);
                    SynthAudio.At(World.StoryMoments.Rustle, at, 0.6f, 1f, 6f);
                };
            }
        }

        void DressPumpOutfall(Transform root, Material rust)
        {
            GameObject box = GameObject.Find("Pump log box");
            if (box == null) return;
            foreach (Renderer r in box.GetComponentsInChildren<Renderer>()) r.enabled = false;
            Pickup pickup = box.GetComponent<Pickup>();
            if (pickup != null) pickup.interactionPrompt = "Unlatch the ammo box";
            Vector3 c = box.transform.position;
            if (!StoryKit.Ground(c.x, c.z, out RaycastHit h)) return;
            Vector3 g = h.point;
            Quaternion yaw = Quaternion.Euler(0f, 205f, 0f);
            Material concrete = StoryKit.Art.concreteFloor != null ? StoryKit.Art.concreteFloor : StoryKit.Colour(new Color(0.55f, 0.55f, 0.52f));

            // Cracked concrete plinth, half overgrown, tilted with the slope.
            Quaternion tilt = yaw; // a level plinth cut into the slope, its downhill edge standing proud
            float low = g.y;
            foreach (Vector2 o in new[] { new Vector2(-0.9f, -0.7f), new Vector2(0.9f, -0.7f), new Vector2(-0.9f, 0.7f), new Vector2(0.9f, 0.7f) })
            {
                Vector3 q = g + yaw * new Vector3(o.x, 0f, o.y);
                if (StoryKit.Ground(q.x, q.z, out RaycastHit qh)) low = Mathf.Min(low, qh.point.y);
            }
            float plinthTop = g.y + 0.12f;
            float depth = plinthTop - low + 0.25f;
            StoryKit.Slab("Pump plinth", root, new Vector3(g.x, plinthTop - depth * 0.5f, g.z), yaw, new Vector3(1.9f, depth, 1.4f), concrete, 1.5f, false);
            g.y = plinthTop - 0.18f;
            // The pump housing: a rusted utility cabinet with its door gone.
            GameObject housing = StoryKit.Spawn("utility_box_01", root, g + tilt * new Vector3(-0.35f, 0.18f, 0.2f), tilt);
            if (housing != null) StoryKit.SitOn(housing, g.y + 0.18f, 0.02f);
            // Pipe stub rising out of the ground into the housing, with its seized valve wheel.
            Vector3 stub = g + tilt * new Vector3(-1.1f, 0f, 0.3f);
            StoryKit.Shape(PrimitiveType.Cylinder, "Pipe riser", root, stub + Vector3.up * 0.3f, Quaternion.identity,
                new Vector3(0.17f, 0.32f, 0.17f), rust);
            StoryKit.Shape(PrimitiveType.Cylinder, "Valve wheel", root, stub + Vector3.up * 0.66f, Quaternion.Euler(0f, 0f, 0f),
                new Vector3(0.36f, 0.02f, 0.36f), rust);
            StoryKit.Shape(PrimitiveType.Cylinder, "Valve stem", root, stub + Vector3.up * 0.58f, Quaternion.identity,
                new Vector3(0.05f, 0.08f, 0.05f), rust);
            // A drum that rolled off the plinth long ago.
            GameObject drum = StoryKit.Spawn("Barrel_01", root, g + tilt * new Vector3(1.5f, 0.25f, -1.1f), tilt * Quaternion.Euler(84f, 30f, 0f));
            if (drum != null && StoryKit.Ground(drum.transform.position.x, drum.transform.position.z, out RaycastHit dh))
                StoryKit.SitOn(drum, dh.point.y, 0.14f);
            // The log is in the ammo box tucked against the housing.
            GameObject ammo = StoryKit.Spawn("ammo_box", root, g + tilt * new Vector3(0.35f, 0.18f, 0.35f), tilt * Quaternion.Euler(0f, -20f, 0f));
            if (ammo != null) StoryKit.SitOn(ammo, g.y + 0.19f, 0f);
            if (pickup != null && ammo != null)
            {
                // Thumbs on the two latches, flicked up before the lid comes off.
                Bounds ab = ammo.GetComponentInChildren<Renderer>().bounds;
                foreach (Renderer r in ammo.GetComponentsInChildren<Renderer>()) ab.Encapsulate(r.bounds);
                Vector3 across = ammo.transform.right * Mathf.Min(ab.extents.x, 0.18f);
                Vector3 top = new Vector3(ab.center.x, ab.max.y, ab.center.z);
                pickup.grip = () => top + across;
                pickup.grip2 = () => top - across;
                pickup.shape = HandShape.Pinch;
                pickup.collected = () => SynthAudio.At(SynthAudio.LeverClunk, top, 0.35f, 1.6f, 6f);
            }
            GameObject jerry = StoryKit.Spawn("metal_jerrycan", root, g + tilt * new Vector3(0.75f, 0.18f, 0.45f), tilt * Quaternion.Euler(0f, 70f, 90f));
            if (jerry != null) StoryKit.SitOn(jerry, g.y + 0.18f, 0f);
        }

        void DressPlank(Transform root)
        {
            GameObject plank = GameObject.Find("Service plank over the rock lip");
            if (plank == null) return;
            if (plank.TryGetComponent(out Renderer r)) r.enabled = false;
            Transform t = plank.transform;
            Vector3 half = t.forward * (t.localScale.z * 0.5f);
            Vector3 a = t.position - half + Vector3.up * 0.12f, b = t.position + half + Vector3.up * 0.12f;
            StoryProps.Log("dead_tree_trunk_02", root, a, b, 0.46f);
        }

        void DressCrate(Transform root)
        {
            GameObject crate = GameObject.Find("Field crate");
            if (crate == null) return;
            Vector3 c = crate.transform.position;
            void Lay(string id, Vector3 offset, Vector3 euler, float size)
            {
                Vector3 p = c + offset;
                if (!StoryKit.Ground(p.x, p.z, out RaycastHit h)) return;
                GameObject go = StoryKit.Spawn(id, root, h.point, Quaternion.FromToRotation(Vector3.up, h.normal) * Quaternion.Euler(euler));
                if (go == null) return;
                if (size > 0f) StoryKit.FitLargest(go, size);
                StoryKit.SitOn(go, h.point.y, 0.03f);
            }
            Lay("life_jacket", new Vector3(1.4f, 0f, -0.9f), new Vector3(90f, 40f, 0f), 0f);
            Lay("dry_branches_medium_01", new Vector3(-1.6f, 0f, 0.8f), new Vector3(0f, 110f, 0f), 1.2f);
            Lay("metal_jerrycan", new Vector3(2.2f, 0f, 1.1f), new Vector3(0f, 15f, 85f), 0f);
        }
    }
}
