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
            if (StoryKit.Ground(basePoint.x, basePoint.z, out RaycastHit hit)) basePoint = hit.point;

            StoryProps.Cairn(root, basePoint, 3, 1.05f, false);
            // A bleached driftwood pole stood in the stones so the cairn can be seen from the beach.
            Vector3 poleA = basePoint + Vector3.down * 0.2f;
            Vector3 poleB = basePoint + new Vector3(0.12f, 2.1f, 0.05f);
            StoryProps.Log("dead_tree_trunk", root, poleA, poleB, 0.13f);
            Vector3 PoleAt(float y) => Vector3.Lerp(poleA, poleB, Mathf.InverseLerp(poleA.y, poleB.y, y));

            // The report hangs against the pole itself (not in the air beside it), facing the path.
            Quaternion face = post.transform.rotation * Quaternion.Euler(-4f, 180f, 3f);
            Vector3 n = face * Vector3.forward, up = face * Vector3.up, across = face * Vector3.right;
            Vector3 nFlat = Vector3.ProjectOnPlane(n, Vector3.up).normalized;
            Vector3 sideFlat = Vector3.Cross(Vector3.up, nFlat);
            Vector3 at = PoleAt(basePoint.y + 1.32f) + nFlat * 0.074f;
            GameObject pages = StoryKit.Shape(PrimitiveType.Cube, "Report pages", root, at, face, new Vector3(0.2f, 0.27f, 0.006f),
                StoryKit.Colour(new Color(0.83f, 0.81f, 0.72f), 0.1f));
            GameObject sleeve = StoryKit.Shape(PrimitiveType.Cube, "Plastic sleeve", root, at + n * 0.004f, face,
                new Vector3(0.23f, 0.31f, 0.012f), StoryKit.Glass(new Color(0.9f, 0.92f, 0.9f, 0.28f)));
            ReadingPaper.Dress(pages);

            // Everything that hangs on the cord swings together about the two top eyelets.
            Transform holder = new GameObject("Report hanger").transform;
            holder.SetParent(root, false);
            holder.SetPositionAndRotation(at + up * 0.147f, face);
            pages.transform.SetParent(holder, true);
            sleeve.transform.SetParent(holder, true);

            // ---- twine: three turns round the pole, tied off with a knot, and a cord down to each top corner
            Material cord = StoryKit.Colour(new Color(0.3f, 0.23f, 0.14f), 0.05f);
            Vector3 lashC = PoleAt(basePoint.y + 1.515f);
            var turns = new List<Vector3>();
            for (int i = 0; i <= 84; i++)
            {
                float a = i / 28f * Mathf.PI * 2f;
                float rr = 0.069f + Mathf.Sin(i * 1.7f) * 0.0012f;
                turns.Add(lashC + Vector3.up * (i / 84f * 0.03f) + nFlat * (Mathf.Cos(a) * rr) + sideFlat * (Mathf.Sin(a) * rr));
            }
            StoryProps.Tube("Twine lashing", root, turns, 0.0027f, cord);
            Vector3 knotAt = lashC + Vector3.up * 0.03f + nFlat * 0.072f;
            StoryKit.Shape(PrimitiveType.Sphere, "Twine knot", root, knotAt, Quaternion.identity, new Vector3(0.017f, 0.013f, 0.017f), cord);
            StoryKit.Shape(PrimitiveType.Cylinder, "Twine end", root, knotAt + Vector3.up * 0.011f + sideFlat * 0.007f,
                Quaternion.FromToRotation(Vector3.up, (Vector3.up * 0.8f + sideFlat * 0.5f).normalized), new Vector3(0.0045f, 0.013f, 0.0045f), cord);
            StoryKit.Shape(PrimitiveType.Cylinder, "Twine end", root, knotAt + Vector3.up * 0.008f - sideFlat * 0.008f,
                Quaternion.FromToRotation(Vector3.up, (Vector3.up * 0.6f - sideFlat * 0.7f).normalized), new Vector3(0.0045f, 0.009f, 0.0045f), cord);
            Material metal = StoryKit.Colour(new Color(0.42f, 0.4f, 0.37f), 0.45f, 0.6f);
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 corner = at + across * (side * 0.098f) + up * 0.147f + n * 0.0106f;
                var sag = new List<Vector3>();
                for (int i = 0; i <= 8; i++)
                {
                    float t = i / 8f;
                    sag.Add(Vector3.Lerp(corner, knotAt, t) + Vector3.down * (Mathf.Sin(t * Mathf.PI) * 0.014f));
                }
                StoryProps.Tube("Hanging cord", root, sag, 0.0021f, cord);
                GameObject eyelet = StoryKit.Shape(PrimitiveType.Cylinder, "Eyelet", root, corner, face * Quaternion.Euler(90f, 0f, 0f),
                    new Vector3(0.016f, 0.0008f, 0.016f), metal);
                eyelet.transform.SetParent(holder, true);
            }

            // Old grey tape over the torn top corner of the sleeve, one end curling up.
            Material tape = StoryKit.Colour(new Color(0.5f, 0.5f, 0.47f), 0.35f);
            Vector3 tapeAt = at + up * 0.136f + across * 0.06f + n * 0.0108f;
            StoryKit.Shape(PrimitiveType.Cube, "Sleeve tape", root, tapeAt, face * Quaternion.Euler(0f, 0f, -7f), new Vector3(0.07f, 0.022f, 0.0012f), tape)
                .transform.SetParent(holder, true);
            StoryKit.Shape(PrimitiveType.Cube, "Sleeve tape curl", root, tapeAt + across * 0.039f + n * 0.004f,
                face * Quaternion.Euler(28f, 0f, -10f), new Vector3(0.016f, 0.02f, 0.0012f), tape).transform.SetParent(holder, true);
            // Tide stains on the paper itself, under the plastic (wiping never touches them).
            Material stain = StoryKit.Glass(new Color(0.5f, 0.38f, 0.2f, 0.32f));
            StoryKit.Shape(PrimitiveType.Cylinder, "Page stain", root, at - across * 0.05f + up * 0.075f + n * 0.0036f,
                face * Quaternion.Euler(90f, 0f, 0f), new Vector3(0.085f, 0.0004f, 0.06f), stain).transform.SetParent(holder, true);
            StoryKit.Shape(PrimitiveType.Cylinder, "Page stain", root, at + across * 0.062f - up * 0.095f + n * 0.0036f,
                face * Quaternion.Euler(90f, 0f, 0f), new Vector3(0.05f, 0.0004f, 0.04f), stain).transform.SetParent(holder, true);

            // The sleeve itself is old: fog and droplets on the inside, scratches, a crease, yellowed edges.
            Vector3 pagesHome = pages.transform.position;
            GameObject wear = Panel("Sleeve wear", holder, pagesHome + n * 0.0107f, face, 0.23f, 0.31f, Film(MakeWear(176, 238, 7), 0.8f));

            DressCairnFoot(root, basePoint, nFlat, across);

            if (post.TryGetComponent(out Pickup pickup))
            {
                Vector3 PagePoint(Vector2 p, float lift) => pagesHome + across * p.x + up * p.y + n * lift;
                pickup.interactionPrompt = "Wipe the dust off the report";
                pickup.holdSeconds = 4.5f;
                pickup.grip = () => pagesHome + up * 0.1f;
                pickup.grip2 = () => pagesHome - up * 0.1f;

                // Salt and sand caked on the sleeve: ONE soft texture (heavier at the bottom and rim, streaked by old
                // rain, fine salt grains, three crusted patches). The palm really erases it where it passes.
                const int Passes = 3;
                const float Strokes = 0.6f, PassTwo = 0.3f, Final = 0.94f;   // Final: both hands take the edges again
                var crustAt = new[] { new Vector2(-0.072f, 0.098f), new Vector2(0.004f, -0.002f), new Vector2(0.07f, -0.1f) };
                var film = new Grime(192, 256, 0.23f, 0.31f, crustAt, 41);
                GameObject dustPanel = Panel("Report grime", holder, pagesHome + n * 0.0125f, face, 0.23f, 0.31f, Film(film.Tex, 0.06f));
                Material gritMat = StoryKit.Colour(new Color(0.5f, 0.42f, 0.3f), 0.1f);

                // Three strokes: right to left, back again, and once more, working downwards.
                float Along(float k, out int row)
                {
                    float s = Mathf.Clamp01(k / Strokes) * Passes;
                    row = Mathf.Min(Passes - 1, (int)s);
                    float u = Mathf.SmoothStep(0f, 1f, s - row);
                    return row % 2 == 0 ? u : 1f - u;   // 0 = viewer's right edge, 1 = left edge
                }
                // After the strokes: a quick second pass (PassTwo), then the crusts one by one.
                float Late(float k) => Mathf.InverseLerp(Strokes, Final, k);
                void CrustTurn(float u, out int which, out float within)
                {
                    float s = Mathf.Clamp01((u - PassTwo) / (1f - PassTwo)) * 3f;
                    which = Mathf.Min(2, (int)s);
                    within = s - which;
                }
                // Where the palm is (across, up from the sheet's centre), the same every time for a given progress.
                Vector2 Palm(float kk, out int phase, out int which, out float rub, out float away)
                {
                    which = -1; rub = 0f; away = 0.045f;
                    if (kk <= Strokes)
                    {
                        phase = 0;
                        float along = Along(kk, out int row);
                        float drop = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(kk / Strokes * Passes - 0.85f))
                                   + Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(kk / Strokes * Passes - 1.85f));
                        away = 0.045f + Mathf.Sin(kk * 34.7f) * 0.004f;   // pressing and easing
                        return new Vector2((along - 0.5f) * 0.18f + Mathf.Sin(kk * 27.5f) * 0.005f,
                                           0.09f - drop * 0.09f + Mathf.Sin(kk * 41.9f) * 0.011f);
                    }
                    float late = Late(kk);
                    if (late < PassTwo)
                    {
                        phase = 1;
                        float back = Mathf.SmoothStep(0f, 1f, late / PassTwo);
                        away = 0.05f;
                        return new Vector2((1f - back - 0.5f) * 0.18f, Mathf.Sin(back * Mathf.PI * 3f) * 0.06f);
                    }
                    phase = 2;
                    CrustTurn(late, out which, out float within);
                    Vector2 from = which == 0 ? new Vector2(-0.09f, 0f) : crustAt[which - 1];
                    Vector2 p2 = Vector2.Lerp(from, crustAt[which], Mathf.SmoothStep(0f, 1f, within / 0.3f));
                    rub = within > 0.3f ? 1f : 0f;
                    away = rub > 0f ? 0.034f : 0.05f;
                    return p2 + new Vector2(Mathf.Cos(kk * 72f), Mathf.Sin(kk * 72f)) * (0.009f * rub);
                }

                float lastK = 0f, gritRun = 0f, rustleK = -1f;
                Vector2 lastSpot = new Vector2(-0.09f, 0.09f);
                var crustGone = new bool[3];
                pickup.working = k =>
                {
                    if (k <= lastK) { lastK = k; return; }   // letting go drains the progress; wiping resumes from where he is
                    int steps = Mathf.Max(1, Mathf.CeilToInt((k - lastK) / 0.004f));
                    for (int s = 1; s <= steps; s++)
                    {
                        float kk = Mathf.Lerp(lastK, k, s / (float)steps);
                        Vector2 spot = Palm(kk, out int phase, out int which, out float rub, out float away);
                        if (phase == 0) film.Wipe(spot, 0.047f, 0.062f, 0.72f, true);          // smears it to a haze
                        else if (phase == 1) film.Wipe(spot, 0.047f, 0.062f, 0.97f, true);     // takes the haze off
                        else
                        {
                            CrustTurn(Late(kk), out int turn, out float within);
                            if (rub > 0f) film.Wipe(spot, 0.024f, 0.02f, Mathf.Clamp01((within - 0.3f) / 0.5f), false);
                            if (within >= 0.8f && !crustGone[turn])
                            {
                                crustGone[turn] = true;
                                StartCoroutine(Grit(PagePoint(crustAt[turn], 0.014f), n * 0.05f, 5, gritMat));
                                SynthAudio.At(World.StoryMoments.Rustle, at, 0.35f, 1.2f, 5f);
                            }
                        }
                        if (phase < 2)
                        {
                            gritRun += Vector2.Distance(spot, lastSpot);
                            if (gritRun > 0.035f)
                            {
                                gritRun = 0f;
                                StartCoroutine(Grit(PagePoint(spot, 0.014f), n * 0.04f, 2, gritMat));
                            }
                        }
                        lastSpot = spot;
                    }
                    if (k >= Final) for (int q = 0; q < 3; q++) film.Wipe(crustAt[q], 0.045f, 0.045f, 1f, false);
                    if (k - rustleK > 0.07f && k < Final)
                    {
                        rustleK = k;
                        SynthAudio.At(World.StoryMoments.Rustle, at, 0.2f, 0.8f + Mathf.Repeat(k * 7f, 0.3f), 5f);
                    }
                    film.Apply();
                    lastK = k;
                };

                // He is careful: the sleeve is held still under the palm (it flutters in the wind when he lets go),
                // the hand is never pressed hard, and the left hand steadies the sleeve by its edge, shifting its grip.
                float pressStamp = -10f;
                bool hanging = true;
                System.Collections.IEnumerator Hang()
                {
                    float press = 0f;
                    while (hanging && holder != null)
                    {
                        float busy = Time.time - pressStamp < 0.15f ? 1f : 0f;
                        press = Mathf.Lerp(press, busy, 1f - Mathf.Exp(-6f * Time.deltaTime));
                        float wind = 1f - press;
                        float pitch = -Mathf.PerlinNoise(Time.time * 0.5f, 3.7f) * 2.4f * wind + 0.8f * press;   // bottom swings out, never into the pole
                        float roll = (Mathf.PerlinNoise(Time.time * 0.37f, 9.1f) - 0.5f) * 2.4f * wind;
                        holder.rotation = face * Quaternion.Euler(pitch, 0f, roll);
                        yield return null;
                    }
                }
                StartCoroutine(Hang());

                pickup.hands = k =>
                {
                    PlayerHands hand = PlayerHands.Active;
                    float shift = Mathf.Sin(Time.time * 1.3f) * 0.006f;
                    hand.HoldPage(true, pagesHome + across * (0.095f + shift) - up * (0.07f + shift * 1.5f), -across + up * 0.45f, n);
                    if (k > Final)
                    {
                        hand.HoldPage(false, pagesHome - across * 0.095f - up * 0.07f, across + up * 0.45f, n);
                        return;
                    }
                    Vector2 spot = Palm(k, out int phase, out int which, out float rub, out float away);
                    Vector3 fingers = phase == 2
                        ? (across * 0.3f + up * 0.9f + n * 0.1f).normalized
                        : (across * (0.7f + Mathf.Sin(k * 14f) * 0.12f) + up * 0.6f + n * 0.1f).normalized;
                    pressStamp = Time.time;
                    // An open hand is not snapped to colliders, so it stays on the sleeve; this is the wrist.
                    hand.Hold(false, PagePoint(spot, away) - fingers * 0.08f, fingers, -n, HandShape.Open);
                };

                // Clean: he slides the report out, the empty sleeve drops into the stones, and he reads it.
                pickup.readFirst = () =>
                {
                    hanging = false;
                    holder.rotation = face;
                    dustPanel.SetActive(false);
                    wear.SetActive(false);
                    StartCoroutine(Drop(sleeve.transform, basePoint));
                    Readable report = pages.AddComponent<Readable>();
                    report.title = "DAMAGE REPORT  14 OCT";
                    report.body = "Ridge trail: LANDSLIDE across the upper switchbacks after the storm. Trail to the Ridge Door " +
                        "gone, slope unstable, do not attempt. Markers 4-7 buried. Recommend spillway route until survey team " +
                        "can cut a new path.  T. Weber";
                    report.closeVerb = "Keep it";
                    report.keep = true;
                    return report;
                };
                pickup.collected = () =>
                {
                    pages.SetActive(false);
                    SynthAudio.At(World.StoryMoments.Rustle, at, 0.6f, 1f, 6f);
                };
            }
        }

        /// <summary>What the wind and tide leave at the foot of a survey cairn: a drift of sand, tufts of dry grass,
        /// a shell and a couple of bleached twigs.</summary>
        void DressCairnFoot(Transform root, Vector3 basePoint, Vector3 nFlat, Vector3 across)
        {
            var rng = new System.Random(19);
            float R() => (float)rng.NextDouble();
            Vector3 side = Vector3.Cross(Vector3.up, nFlat);
            Material sand = StoryKit.Colour(new Color(0.74f, 0.66f, 0.52f), 0.04f);
            Material straw = StoryKit.Colour(new Color(0.63f, 0.56f, 0.34f), 0.05f);
            Material dry = StoryKit.Colour(new Color(0.45f, 0.4f, 0.26f), 0.05f);
            bool OnGround(Vector3 p, out Vector3 g)
            {
                bool ok = StoryKit.Ground(p.x, p.z, out RaycastHit gh);
                g = ok ? gh.point : p;
                return ok;
            }
            // Wind-blown sand banked against the windward side of the stones.
            if (OnGround(basePoint + nFlat * 0.55f + side * 0.25f, out Vector3 drift))
                StoryKit.Shape(PrimitiveType.Sphere, "Sand drift", root, drift + Vector3.down * 0.015f,
                    Quaternion.Euler(0f, R() * 360f, 0f), new Vector3(0.85f, 0.1f, 0.5f), sand);
            // Tufts of dry grass in the gaps.
            for (int t = 0; t < 4; t++)
            {
                float ang = (t / 4f + R() * 0.15f) * Mathf.PI * 2f;
                Vector3 at = basePoint + (nFlat * Mathf.Cos(ang) + side * Mathf.Sin(ang)) * (0.5f + R() * 0.2f);
                if (!OnGround(at, out Vector3 g)) continue;
                for (int b = 0; b < 9; b++)
                {
                    float lean = 12f + R() * 28f, dir = R() * 360f, len = 0.14f + R() * 0.16f;
                    Quaternion q = Quaternion.Euler(0f, dir, 0f) * Quaternion.Euler(lean, 0f, 0f);
                    StoryKit.Shape(PrimitiveType.Cube, "Dry grass", root, g + q * Vector3.up * (len * 0.5f) + Vector3.down * 0.02f,
                        q, new Vector3(0.006f, len, 0.002f), R() < 0.3f ? dry : straw);
                }
            }
            // A shell and two bleached twigs.
            if (OnGround(basePoint + nFlat * 0.62f - side * 0.3f, out Vector3 sg))
            {
                GameObject shell = StoryKit.Spawn("lambis_shell", root, sg, Quaternion.Euler(0f, R() * 360f, 80f));
                if (shell != null) { StoryKit.FitLargest(shell, 0.11f); StoryKit.SitOn(shell, sg.y, 0.02f); }
            }
            for (int t = 0; t < 2; t++)
                if (OnGround(basePoint + nFlat * (0.5f + R() * 0.2f) + side * (R() - 0.5f) * 0.8f, out Vector3 tg))
                {
                    GameObject twig = StoryKit.Spawn("dry_branches_medium_01", root, tg, Quaternion.Euler(0f, R() * 360f, 0f));
                    if (twig != null) { StoryKit.FitLargest(twig, 0.4f + R() * 0.25f); StoryKit.SitOn(twig, tg.y, 0.03f); }
                }
        }

        // ------------------------------------------------------------------ sleeve film (dust and wear)

        /// <summary>A flat panel facing +Z (its front), UV 0..1, no shadows.</summary>
        static GameObject Panel(string name, Transform parent, Vector3 position, Quaternion rotation, float width, float height, Material material)
        {
            var go = new GameObject(name);
            var mesh = new Mesh { name = name };
            mesh.vertices = new[] { new Vector3(-width / 2, -height / 2, 0f), new Vector3(width / 2, -height / 2, 0f),
                                    new Vector3(width / 2, height / 2, 0f), new Vector3(-width / 2, height / 2, 0f) };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = material;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, rotation);
            return go;
        }

        /// <summary>Transparent matt-ish URP Lit showing a texture's own alpha (drawn from both sides).</summary>
        static Material Film(Texture2D texture, float smoothness)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Story film" };
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            m.SetColor("_BaseColor", Color.white);
            m.SetTexture("_BaseMap", texture);
            return m;
        }

        static float Soft(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        static void Over(Color[] buf, int i, float r, float g, float b, float a)
        {
            if (a <= 0.001f) return;
            Color d = buf[i];
            float keep = d.a * (1f - a), oa = a + keep;
            buf[i] = new Color((r * a + d.r * keep) / oa, (g * a + d.g * keep) / oa, (b * a + d.b * keep) / oa, oa);
        }

        /// <summary>The permanent wear of an old plastic sleeve: fog, a yellowed rim, a crease, scratches, droplets inside.</summary>
        static Texture2D MakeWear(int tw, int th, int seed)
        {
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();
            var buf = new Color[tw * th];
            float ox = R() * 50f, oy = R() * 50f;
            for (int y = 0; y < th; y++)
                for (int x = 0; x < tw; x++)
                {
                    int i = y * tw + x;
                    float u = (x + 0.5f) / tw, v = (y + 0.5f) / th;
                    float fog = Mathf.PerlinNoise(u * 2.5f + ox, v * 3f + oy);
                    Over(buf, i, 0.86f, 0.88f, 0.86f, Mathf.Clamp01((fog - 0.35f) * 0.3f));
                    float edge = Mathf.Min(Mathf.Min(u, 1f - u) * 0.23f, Mathf.Min(v, 1f - v) * 0.31f);   // metres from the edge
                    Over(buf, i, 0.72f, 0.62f, 0.36f, Mathf.Clamp01(1f - edge / 0.014f) * 0.38f);
                    float crease = 0.58f + Mathf.Sin(u * 6f) * 0.004f;
                    float d = Mathf.Abs(v - crease) * th;
                    if (d < 1.7f) Over(buf, i, 0.96f, 0.96f, 0.93f, (1f - d / 1.7f) * 0.24f);
                    else if (d < 4f && v < crease) Over(buf, i, 0.1f, 0.1f, 0.08f, 0.07f * (1f - (d - 1.7f) / 2.3f));
                }
            for (int s = 0; s < 18; s++)
            {
                float px = R() * tw, py = R() * th, ang = R() * Mathf.PI, len = 10f + R() * 34f;
                for (float t = 0f; t < len; t += 0.6f)
                {
                    int x = Mathf.RoundToInt(px + Mathf.Cos(ang) * t), y = Mathf.RoundToInt(py + Mathf.Sin(ang) * t);
                    if (x >= 0 && x < tw && y >= 0 && y < th) Over(buf, y * tw + x, 0.95f, 0.95f, 0.93f, 0.22f * (1f - t / len * 0.6f));
                }
            }
            for (int dd = 0; dd < 80; dd++)
            {
                float cx = R() * tw, cy = R() < 0.6f ? R() * th * 0.4f : th * (0.65f + R() * 0.35f), rad = 1.3f + R() * 2.5f;
                for (int y = Mathf.Max(0, (int)(cy - rad - 1)); y <= Mathf.Min(th - 1, (int)(cy + rad + 1)); y++)
                    for (int x = Mathf.Max(0, (int)(cx - rad - 1)); x <= Mathf.Min(tw - 1, (int)(cx + rad + 1)); x++)
                    {
                        float dist = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / rad;
                        if (dist > 1f) continue;
                        Over(buf, y * tw + x, 0.88f, 0.94f, 0.98f, 0.08f + 0.28f * dist * dist * dist);
                        float hl = Mathf.Sqrt((x - (cx - rad * 0.35f)) * (x - (cx - rad * 0.35f)) + (y - (cy + rad * 0.35f)) * (y - (cy + rad * 0.35f))) / rad;
                        if (hl < 0.3f) Over(buf, y * tw + x, 1f, 1f, 1f, 0.55f * (1f - hl / 0.3f));
                    }
            }
            var tex = new Texture2D(tw, th, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "Sleeve wear" };
            tex.SetPixels(buf);
            tex.Apply(false);
            return tex;
        }

        /// <summary>The caked salt and sand on the sleeve: a texture whose pixels the palm really wipes away.
        /// Pixels in crusts and along the rim resist the palm (only a harder rub takes them off).</summary>
        sealed class Grime
        {
            public readonly Texture2D Tex;
            readonly int tw, th;
            readonly float w, h;
            readonly Color32[] px;
            readonly float[] baseA, clear, resist, grain;
            bool dirty;

            public Grime(int tw, int th, float w, float h, Vector2[] crusts, int seed)
            {
                this.tw = tw; this.th = th; this.w = w; this.h = h;
                px = new Color32[tw * th];
                baseA = new float[tw * th]; clear = new float[tw * th]; resist = new float[tw * th]; grain = new float[tw * th];
                var rng = new System.Random(seed);
                float R() => (float)rng.NextDouble();
                float o1 = R() * 90f, o2 = R() * 90f, o3 = R() * 90f, o4 = R() * 90f;
                for (int y = 0; y < th; y++)
                    for (int x = 0; x < tw; x++)
                    {
                        int i = y * tw + x;
                        float u = (x + 0.5f) / tw, v = (y + 0.5f) / th;       // v = 0 is the bottom edge
                        float lx = u * w - w * 0.5f, ly = v * h - h * 0.5f;
                        float bottom = 1f - v;
                        float edge = Mathf.Min(Mathf.Min(u, 1f - u) * w, Mathf.Min(v, 1f - v) * h);
                        float rim = Mathf.Clamp01(1f - edge / 0.03f);
                        float blotch = Mathf.PerlinNoise(u * 3.2f + o1, v * 4.1f + o1);
                        float mottle = Mathf.PerlinNoise(u * 9f + o2, v * 11f + o2);
                        float streak = Mathf.PerlinNoise(u * 26f + o3, v * 2.2f + o3);   // old rain runs, straight down
                        float a = 0.16f + 0.3f * Mathf.Pow(bottom, 1.4f) + 0.28f * rim * rim
                                + (blotch - 0.5f) * 0.55f + (mottle - 0.5f) * 0.25f + (streak - 0.5f) * 0.32f * (0.4f + bottom);
                        float salt = R();
                        if (salt < 0.03f) a += 0.2f + R() * 0.3f;               // fine grains
                        a += (R() - 0.5f) * 0.07f;

                        float crust = 0f;
                        for (int q = 0; q < crusts.Length; q++)
                        {
                            float dx = (lx - crusts[q].x) / 0.03f, dy = (ly - crusts[q].y) / 0.021f;
                            float dd = Mathf.Sqrt(dx * dx + dy * dy) * (0.85f + 0.4f * Mathf.PerlinNoise(u * 30f + q, v * 30f));
                            crust = Mathf.Max(crust, 1f - Soft(0.35f, 1f, dd));
                        }
                        a = Mathf.Clamp(a + crust * 0.8f, 0.05f, 0.93f);

                        Color sand = new Color(0.5f, 0.42f, 0.3f), pale = new Color(0.82f, 0.79f, 0.72f), dark = new Color(0.3f, 0.24f, 0.16f);
                        Color c = Color.Lerp(sand, pale, Soft(0.55f, 0.8f, Mathf.PerlinNoise(u * 14f + o4, v * 14f + o4)));
                        c = Color.Lerp(c, dark, Mathf.Clamp01((a - 0.5f) * 0.9f) * (1f - crust));
                        c = Color.Lerp(c, pale, crust * 0.85f);
                        baseA[i] = a;
                        resist[i] = Mathf.Max(crust, rim * 0.5f);
                        grain[i] = 0.8f + 0.35f * Mathf.PerlinNoise(u * 40f + o3, v * 3f);   // fingers leave streaks
                        px[i] = new Color32((byte)(c.r * 255f), (byte)(c.g * 255f), (byte)(c.b * 255f), (byte)(a * 255f));
                    }
                Tex = new Texture2D(tw, th, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "Sleeve grime" };
                Tex.SetPixels32(px);
                Tex.Apply(false);
            }

            /// <summary>Wipe an ellipse (page space, metres from the centre). target 0..1 is how clean it gets; capped
            /// means crusts and the rim hold on to most of their grime.</summary>
            public void Wipe(Vector2 centre, float rx, float ry, float target, bool capped)
            {
                int x0 = Mathf.Max(0, Mathf.FloorToInt((centre.x - rx + w * 0.5f) / w * tw)), x1 = Mathf.Min(tw - 1, Mathf.CeilToInt((centre.x + rx + w * 0.5f) / w * tw));
                int y0 = Mathf.Max(0, Mathf.FloorToInt((centre.y - ry + h * 0.5f) / h * th)), y1 = Mathf.Min(th - 1, Mathf.CeilToInt((centre.y + ry + h * 0.5f) / h * th));
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float dx = ((x + 0.5f) / tw * w - w * 0.5f - centre.x) / rx, dy = ((y + 0.5f) / th * h - h * 0.5f - centre.y) / ry;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        if (d >= 1f) continue;
                        int i = y * tw + x;
                        float t = target * (1f - Soft(0.5f, 1f, d)) * (capped ? Mathf.Lerp(1f, 0.1f, resist[i]) * grain[i] : 1f);
                        t = Mathf.Min(1f, t);
                        if (t <= clear[i]) continue;
                        clear[i] = t;
                        Color32 p = px[i];
                        p.a = (byte)Mathf.RoundToInt(baseA[i] * (1f - t) * 255f);
                        px[i] = p;
                        dirty = true;
                    }
            }

            public void Apply()
            {
                if (!dirty) return;
                Tex.SetPixels32(px);
                Tex.Apply(false);
                dirty = false;
            }
        }

        /// <summary>Flecks of sand and salt knocked off the sleeve: they fly out a little, fall, shrink and vanish.</summary>
        static System.Collections.IEnumerator Grit(Vector3 from, Vector3 push, int count, Material material)
        {
            var bits = new Transform[count];
            var speed = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                bits[i] = StoryKit.Shape(PrimitiveType.Cube, "Grit", null, from + Random.insideUnitSphere * 0.012f, Random.rotation,
                    Vector3.one * Random.Range(0.003f, 0.007f), material).transform;
                speed[i] = push * Random.Range(0.4f, 1.4f) + Random.insideUnitSphere * 0.05f;
            }
            for (float k = 0f; k < 0.9f; k += Time.deltaTime)
            {
                for (int i = 0; i < count; i++)
                {
                    if (bits[i] == null) continue;
                    speed[i] += Vector3.down * 5f * Time.deltaTime;
                    bits[i].position += speed[i] * Time.deltaTime;
                    bits[i].localScale *= 1f - Time.deltaTime * 0.9f;
                }
                yield return null;
            }
            for (int i = 0; i < count; i++) if (bits[i] != null) Object.Destroy(bits[i].gameObject);
        }

        static System.Collections.IEnumerator Drop(Transform thing, Vector3 ground)
        {
            Vector3 from = thing.position;
            for (float k = 0f; k < 1f; k += Time.deltaTime / 0.6f)
            {
                thing.position = Vector3.Lerp(from, new Vector3(from.x, ground.y, from.z), k * k);
                yield return null;
            }
            thing.gameObject.SetActive(false);
        }

        void DressPumpOutfall(Transform root, Material rust)
        {
            GameObject box = GameObject.Find("Pump log box");
            if (box == null) return;
            foreach (Renderer r in box.GetComponentsInChildren<Renderer>()) r.enabled = false;
            Pickup pickup = box.GetComponent<Pickup>();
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
            GameObject jerry = StoryKit.Spawn("metal_jerrycan", root, g + tilt * new Vector3(0.75f, 0.18f, 0.45f), tilt * Quaternion.Euler(0f, 70f, 90f));
            if (jerry != null) StoryKit.SitOn(jerry, g.y + 0.18f, 0f);

            if (pickup == null || ammo == null || !StoryKit.Bounds(ammo, out Bounds ab)) return;

            // Aim at the ammo box itself, not the old invisible crate volume on the pad.
            box.transform.SetPositionAndRotation(ab.center, ammo.transform.rotation);
            box.transform.localScale = Vector3.one;
            var col = box.GetComponent<BoxCollider>();
            if (col != null) { col.center = Vector3.zero; col.size = ab.size * 1.08f; }

            // HandSpecs row 3: kneel, unlatch, left holds the lid, right draws the log and reads it.
            Vector3 right = ammo.transform.right;
            Vector3 forward = ammo.transform.forward;
            Vector3 up = Vector3.up;
            float halfW = Mathf.Min(ab.extents.x, 0.16f);
            float halfD = Mathf.Min(ab.extents.z, 0.12f);
            Vector3 topCentre = new Vector3(ab.center.x, ab.max.y, ab.center.z);
            Vector3 hingeAt = topCentre - forward * halfD;   // lid swings open from the far edge

            Material lidMat = StoryKit.Colour(new Color(0.22f, 0.2f, 0.16f), 0.35f, 0.4f);
            Material paperMat = StoryKit.Colour(new Color(0.82f, 0.76f, 0.62f), 0.08f);
            Transform hinge = new GameObject("Ammo lid hinge").transform;
            hinge.SetParent(root, false);
            hinge.SetPositionAndRotation(hingeAt, Quaternion.LookRotation(forward, up));
            GameObject lidPlate = StoryKit.Shape(PrimitiveType.Cube, "Ammo lid", hinge,
                hingeAt + forward * halfD * 0.5f + up * 0.006f, hinge.rotation,
                new Vector3(halfW * 2.05f, 0.012f, halfD * 2.05f), lidMat);
            lidPlate.transform.SetParent(hinge, true);
            // Two latch nubs on the front edge (thumbs go here first).
            Material latchMat = StoryKit.Colour(new Color(0.35f, 0.32f, 0.28f), 0.5f, 0.6f);
            Vector3 latchBase = topCentre + forward * (halfD * 0.92f) + up * 0.01f;
            StoryKit.Shape(PrimitiveType.Cube, "Latch L", root, latchBase - right * halfW * 0.55f, ammo.transform.rotation,
                new Vector3(0.03f, 0.016f, 0.04f), latchMat);
            StoryKit.Shape(PrimitiveType.Cube, "Latch R", root, latchBase + right * halfW * 0.55f, ammo.transform.rotation,
                new Vector3(0.03f, 0.016f, 0.04f), latchMat);

            // The log sheet sits inside until the lid is up.
            GameObject logSheet = StoryKit.Shape(PrimitiveType.Cube, "Pump log pages", root,
                ab.center + up * 0.02f, ammo.transform.rotation,
                new Vector3(0.14f, 0.006f, 0.2f), paperMat);
            logSheet.SetActive(false);
            Vector3 logHome = logSheet.transform.position;

            const float UnlatchEnd = 0.28f, LidEnd = 0.52f, DrawEnd = 0.82f;
            bool latchedClunk = false, lidClunk = false;

            void PoseLid(float open)
            {
                hinge.localRotation = Quaternion.AngleAxis(-110f * open, Vector3.right);
            }

            pickup.interactionPrompt = "Open the ammo box";
            pickup.holdSeconds = 2.6f;
            pickup.shape = HandShape.Pinch;
            pickup.grip = () => latchBase + right * halfW * 0.55f;
            pickup.grip2 = () => latchBase - right * halfW * 0.55f;

            pickup.working = t =>
            {
                float open = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(UnlatchEnd, LidEnd, t));
                PoseLid(open);
                if (t >= UnlatchEnd - 0.02f && !latchedClunk)
                {
                    latchedClunk = true;
                    SynthAudio.At(SynthAudio.LeverClunk, latchBase, 0.3f, 1.8f, 5f);
                }
                if (t >= LidEnd - 0.02f && !lidClunk)
                {
                    lidClunk = true;
                    SynthAudio.At(SynthAudio.LeverClunk, hingeAt, 0.25f, 1.2f, 5f);
                }
                if (t >= LidEnd) logSheet.SetActive(true);
                if (t < DrawEnd || !logSheet.activeSelf) return;
                float lift = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(LidEnd, DrawEnd, t));
                logSheet.transform.position = Vector3.Lerp(logHome, logHome + up * 0.22f + forward * 0.08f, lift);
            };

            // Unlatch → left holds lid → right draws the log (HandSpecs row 3).
            pickup.hands = k =>
            {
                PlayerHands hand = PlayerHands.Active;
                if (hand == null) return;
                Vector3 latchL = latchBase - right * halfW * 0.55f;
                Vector3 latchR = latchBase + right * halfW * 0.55f;
                float flick = Mathf.Sin(Mathf.Clamp01(k / UnlatchEnd) * Mathf.PI) * 0.018f;
                if (k < UnlatchEnd)
                {
                    hand.Hold(true, latchL + up * flick, forward + up * 0.35f, -up, HandShape.Pinch);
                    hand.Hold(false, latchR + up * flick, forward + up * 0.35f, -up, HandShape.Pinch);
                    return;
                }
                Vector3 lidEdge = hinge.TransformPoint(new Vector3(0f, 0f, halfD * 1.05f));
                if (k < LidEnd)
                {
                    float blend = Mathf.InverseLerp(UnlatchEnd, LidEnd, k);
                    Vector3 left = Vector3.Lerp(latchL, lidEdge - right * 0.04f, blend);
                    hand.Hold(true, left, (forward + up * 0.2f).normalized, -up, blend < 0.5f ? HandShape.Pinch : HandShape.Grip);
                    hand.Hold(false, latchR + up * 0.02f, forward + up * 0.2f, -up, HandShape.Pinch);
                    return;
                }
                hand.Hold(true, lidEdge - right * 0.04f, (forward * 0.4f + up).normalized, -forward, HandShape.Grip);
                float draw = Mathf.InverseLerp(LidEnd, DrawEnd, k);
                Vector3 paperAt = logSheet.activeSelf ? logSheet.transform.position : logHome + up * (0.08f + draw * 0.14f);
                if (k < DrawEnd)
                {
                    hand.Hold(false, paperAt + up * 0.01f, -forward + up * 0.3f, -up, HandShape.Pinch);
                    return;
                }
                Vector3 toChest = hand.View != null
                    ? Vector3.Lerp(paperAt, hand.View.position + hand.View.forward * 0.35f - hand.View.up * 0.12f, Mathf.InverseLerp(DrawEnd, 1f, k))
                    : paperAt + up * 0.2f;
                hand.HoldPage(false, toChest, -right * 0.2f + up * 0.3f, hand.View != null ? -hand.View.forward : -forward);
            };

            pickup.readFirst = () =>
            {
                PoseLid(1f);
                logSheet.SetActive(true);
                logSheet.transform.position = logHome + up * 0.25f + forward * 0.1f;
                Readable log = logSheet.GetComponent<Readable>() ?? logSheet.AddComponent<Readable>();
                log.title = "PUMP LOG  No.3";
                log.body = "02:10 pump 2 tripped. 02:40 water rising in service tunnel. 03:15 tunnel " +
                    "behind PUMP DOOR flooded to the roof, impassable. Pumps abandoned. Use the spillway.";
                log.closeVerb = "Keep it";
                log.keep = true;
                return log;
            };
            pickup.collected = () =>
            {
                logSheet.SetActive(false);
                PoseLid(1f);
                SynthAudio.At(World.StoryMoments.Rustle, topCentre, 0.55f, 1f, 6f);
            };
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