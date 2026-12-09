using System.Collections;
using System.Collections.Generic;
using SilentSignal.World;
using UnityEngine;

namespace SilentSignal.Story
{
    /// <summary>The Station Seven team that vanished: their abandoned camp, a locked case opened with a code pieced
    /// together from their three field badges, the two parts missing from the station (main fuse, radio valve), and
    /// the live fallen line guarding the valve. Built at runtime beside the climb route.</summary>
    public class MissingTeam : MonoBehaviour
    {
        public static MissingTeam Active { get; private set; }
        public static bool FuseFitted => Active == null || !Active.built || Active.fuseFitted;
        public static bool ValveFitted => Active == null || !Active.built || Active.valveFitted;

        static readonly int[] Code = { 4, 7, 2 };   // Ines, Tomas, Maren: the order they left
        static readonly Vector2 CampAnchor = new Vector2(10f, -14f), InesAnchor = new Vector2(43f, -27f),
            TomasAnchor = new Vector2(63f, -61f), LineAnchor = new Vector2(-34f, 10f);

        Transform content, player;
        bool built, fuseFitted, valveFitted, locked = true, lineLive = true, foundCamp;
        readonly int[] wheels = new int[3];
        Vector3 camp, line, lineA, lineB;
        Transform door, breakerHandle;
        Light sparkLight;
        float nextSpark, nextHurt, calledAt = -1f;
        Material rust, steel, wood;

        void OnEnable() { Active = this; }
        void OnDisable() { if (Active == this) Active = null; }

        void Update()
        {
            StationSeven station = StationSeven.Active;
            if (!built)
            {
                if (station == null || station.RadioPoint == null || station.PanelPoint == null) return;
                Build(station);
                built = true;
            }
            bool on = StoryKit.Island != null && StoryKit.Island.gameObject.activeInHierarchy;
            if (content.gameObject.activeSelf != on) content.gameObject.SetActive(on);
            if (player == null) player = StoryKit.Player;
            if (player == null || !on || Grotto.InVault) return;   // the vault sits high above these same map points

            if (!foundCamp && StoryKit.Flat(player.position - camp).magnitude < 7f)
            {
                foundCamp = true;
                StoryKit.Think("A camp. The fire's long cold, but nothing's packed. They left in a hurry.");
            }
            Sparks();
            Afterword();
        }

        /// <summary>Where the notebook arrow should point while a part is still missing.</summary>
        public bool TryWaypoint(out Vector3 at, out string label)
        {
            at = default; label = null;
            ObjectiveId now = ObjectiveManager.Current;
            if (!built) return false;
            if (!fuseFitted && now == ObjectiveId.RestoreHubPower && foundCamp == false) { at = camp; label = "SOMEONE'S CAMP"; return true; }
            if (!valveFitted && now == ObjectiveId.TuneRescueWatch && !locked) { at = line; label = "FALLEN LINE"; return true; }
            return false;
        }

        // ------------------------------------------------------------------ build

        void Build(StationSeven station)
        {
            content = new GameObject("Missing team (content)").transform;
            content.SetParent(transform, false);
            rust = StoryKit.Art.rustedMetal != null ? StoryKit.Art.rustedMetal : StoryKit.Colour(new Color(0.3f, 0.18f, 0.1f), 0.2f, 0.5f);
            steel = StoryKit.Art.metalPlate != null ? StoryKit.Art.metalPlate : StoryKit.Colour(new Color(0.35f, 0.37f, 0.36f), 0.35f, 0.7f);
            wood = StoryKit.Art.oldPlanks != null ? StoryKit.Art.oldPlanks : StoryKit.Colour(new Color(0.3f, 0.22f, 0.14f));
            BuildCamp(Flat(CampAnchor));
            BuildBadges(Flat(InesAnchor), Flat(TomasAnchor));
            BuildLine(Flat(LineAnchor));
            BuildSockets(station);
        }

        /// <summary>The flattest clear spot near an anchor on the island.</summary>
        static Vector3 Flat(Vector2 anchor)
        {
            Vector3 best = new Vector3(anchor.x, StoryKit.Height(anchor.x, anchor.y), anchor.y);
            float bestScore = float.MaxValue;
            for (int ring = 0; ring <= 5; ring++)
                for (int k = 0; k < (ring == 0 ? 1 : 12); k++)
                {
                    float a = k * Mathf.PI / 6f;
                    float x = anchor.x + Mathf.Cos(a) * ring * 1.6f, z = anchor.y + Mathf.Sin(a) * ring * 1.6f;
                    if (!StoryKit.Ground(x, z, out RaycastHit h)) continue;
                    float score = (1f - h.normal.y) * 10f + ring * 0.08f;
                    for (int i = 0; i < 4; i++)
                        score += Mathf.Abs(StoryKit.Height(x + (i < 2 ? (i * 3f - 1.5f) : 0f), z + (i >= 2 ? (i * 3f - 7.5f) : 0f), -999f) - h.point.y);
                    foreach (Collider c in Physics.OverlapSphere(h.point + Vector3.up * 1.4f, 1.1f, ~0, QueryTriggerInteraction.Ignore))
                        if (!StoryKit.IsTerrain(c)) score += 3f;
                    if (score < bestScore) { bestScore = score; best = h.point; }
                }
            return best;
        }

        GameObject Prop(string id, Vector3 at, float yaw, float size = 0f, bool solid = true)
        {
            if (StoryKit.Ground(at.x, at.z, out RaycastHit h)) at.y = h.point.y;
            GameObject go = StoryKit.Spawn(id, content, at, Quaternion.Euler(0f, yaw, 0f));
            if (go == null) return null;
            if (size > 0f) StoryKit.FitLargest(go, size);
            StoryKit.SitOn(go, at.y, 0.02f);
            if (solid && StoryKit.Bounds(go, out Bounds b))
            {
                var box = new GameObject(id + " solid");
                box.transform.SetParent(content, false);
                box.transform.position = b.center;
                box.AddComponent<BoxCollider>().size = b.size * 0.8f;
            }
            return go;
        }

        void BuildCamp(Vector3 at)
        {
            camp = at;
            Tent(at + new Vector3(-3.43f, 0f, 2.16f), 120f);
            Prop("stone_fire_pit", at + new Vector3(0.4f, 0f, 0f), 20f, 1.1f, false);
            Prop("Barrel_01", at + new Vector3(2.6f, 0f, 1.7f), 0f);
            Prop("metal_jerrycan", at + new Vector3(2.1f, 0f, 2.2f), 40f);
            Prop("portable_generator", at + new Vector3(2.9f, 0f, -0.2f), 250f);
            Prop("rusted_spade_01", at + new Vector3(-0.8f, 0f, -1.9f), 70f, 0f, false);

            GameObject stump = Prop("tree_stump_01", at + new Vector3(-1.4f, 0f, -0.7f), 0f, 0.8f);
            if (stump != null && StoryKit.Bounds(stump, out Bounds sb))
                StoryKit.Model("axe", content, new Vector3(sb.center.x, sb.max.y - 0.06f, sb.center.z), 40f, 0.6f);

            // Maren's journal and badge on a crate by the fire.
            GameObject table = Prop("old_military_crate", at + new Vector3(0.2f, 0f, 1.7f), 15f);
            float top = table != null && StoryKit.Bounds(table, out Bounds tb) ? tb.max.y : at.y + 0.5f;
            Vector3 on = new Vector3(at.x + 0.2f, top + 0.006f, at.z + 1.7f);
            Page("Maren's journal", on + Vector3.left * 0.12f, new Vector2(0.2f, 0.28f),
                "Oct 11. Channel 09 is repeating us. Tonight it sent Tomas's weather report a full day BEFORE he wrote it.\n" +
                "Oct 13. It read our names. Then it asked who was listening.\n" +
                "I took the radio's valve out so it cannot answer again, and locked the main fuse in the case.\n" +
                "Ines went first, down to the loose stones. Tomas next, back to the stone house. I go last.\n" +
                "The case opens in the order we left. Our numbers are on our badges.", "Oh no. They pulled the radio apart themselves.");
            Part("Knife", on + Vector3.up * 0.02f + Vector3.back * 0.25f, Quaternion.Euler(0f, 70f, 0f), () => true, "the knife");
            Page("Maren's badge", on + Vector3.right * 0.16f, new Vector2(0.09f, 0.13f),
                "STATION SEVEN  -  M. SILVA, radio officer\nLocker number scratched on the back:  " + Code[2], null);
            BuildCase(at + new Vector3(-0.2f, 0f, -1.6f));

            var glow = new GameObject("Camp lantern light").AddComponent<Light>();
            glow.transform.SetParent(content, false);
            glow.transform.position = on + Vector3.up * 0.35f;
            glow.type = LightType.Point; glow.range = 5f; glow.intensity = 1.6f; glow.color = new Color(1f, 0.65f, 0.3f);
            Prop("Lantern_01", at + new Vector3(0.9f, 0f, 1.9f), 0f, 0f, false);
        }

        void Tent(Vector3 at, float yaw)
        {
            // Pitched where the ground is flattest within a few metres (as anyone pitching a tent would),
            // its floor at the footprint's average height so neither end floats or is buried.
            Vector3 best = at;
            float bestSpread = float.MaxValue, bestY = at.y;
            for (float dx = -4f; dx <= 4f; dx += 1f)
                for (float dz = -4f; dz <= 4f; dz += 1f)
                {
                    float lo = float.MaxValue, hi = float.MinValue, sum = 0f;
                    int n = 0;
                    for (float u = -2.4f; u <= 2.4f; u += 1.2f)
                        for (float w = -2f; w <= 2f; w += 1f)
                            if (StoryKit.Ground(at.x + dx + u, at.z + dz + w, out RaycastHit g))
                            { lo = Mathf.Min(lo, g.point.y); hi = Mathf.Max(hi, g.point.y); sum += g.point.y; n++; }
                    float spread = n < 20 ? float.MaxValue : hi - lo + new Vector2(dx, dz).magnitude * 0.03f;
                    if (spread < bestSpread) { bestSpread = spread; best = new Vector3(at.x + dx, 0f, at.z + dz); bestY = sum / n; }
                }
            at = new Vector3(best.x, bestY - 0.05f, best.z);
            GameObject model = StoryKit.Model("tent", content, at, yaw, 6.5f);
            if (model != null)
            {
                if (StoryKit.Bounds(model, out Bounds tb))
                {
                    model.transform.position += Vector3.up * (at.y - tb.min.y);
                    StoryKit.Bounds(model, out tb);
                    var solid = new GameObject("Tent solid");
                    solid.transform.SetParent(content, false);
                    solid.transform.position = tb.center;
                    solid.AddComponent<BoxCollider>().size = tb.size * 0.6f;
                }
                return;
            }
            var tent = new GameObject("Survey tent").transform;
            tent.SetParent(content, false);
            tent.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            var v = new List<Vector3>(); var t = new List<int>();
            const int N = 8; const float L = 1.2f, W = 1.05f, H = 1.35f;
            // Two sagging canvas slopes, each drawn on both sides.
            for (int side = -1; side <= 1; side += 2)
                for (int face = 0; face < 2; face++)
                {
                    int start = v.Count;
                    for (int i = 0; i <= N; i++)
                        for (int j = 0; j <= N; j++)
                        {
                            float u = i / (float)N, w = j / (float)N;
                            float sag = Mathf.Sin(u * Mathf.PI) * (0.07f * Mathf.Sin(w * Mathf.PI) + 0.05f * (1f - w)) +
                                        Mathf.PerlinNoise(u * 7f + side, w * 7f) * 0.025f;
                            v.Add(new Vector3(side * W * w * (1f - sag * 0.4f), H * (1f - w) - sag * (1f - w * 0.7f), Mathf.Lerp(-L, L, u)));
                        }
                    for (int i = 0; i < N; i++)
                        for (int j = 0; j < N; j++)
                        {
                            int a = start + i * (N + 1) + j, b = a + N + 1;
                            if ((side > 0) == (face == 0)) t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                            else t.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b });
                        }
                }
            int c = v.Count;                       // back wall
            v.Add(new Vector3(0f, H, -L)); v.Add(new Vector3(-W, 0f, -L)); v.Add(new Vector3(W, 0f, -L));
            t.AddRange(new[] { c, c + 1, c + 2, c, c + 2, c + 1 });
            var mesh = new Mesh();
            mesh.SetVertices(v); mesh.SetTriangles(t, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var cloth = new GameObject("Canvas");
            cloth.transform.SetParent(tent, false);
            cloth.AddComponent<MeshFilter>().sharedMesh = mesh;
            cloth.AddComponent<MeshRenderer>().sharedMaterial = StoryKit.Colour(new Color(0.27f, 0.25f, 0.17f), 0.06f);
            for (int end = -1; end <= 1; end += 2)
                StoryKit.Shape(PrimitiveType.Cylinder, "Tent pole", tent, tent.TransformPoint(new Vector3(0f, H * 0.5f, end * L)),
                    tent.rotation, new Vector3(0.05f, H * 0.52f, 0.05f), wood);
            StoryKit.Shape(PrimitiveType.Cube, "Bedroll", tent, tent.TransformPoint(new Vector3(0.35f, 0.1f, -0.2f)),
                tent.rotation, new Vector3(0.55f, 0.12f, 1.6f), StoryKit.Colour(new Color(0.12f, 0.16f, 0.2f), 0.05f));
        }

        void Page(string title, Vector3 at, Vector2 size, string body, string thought)
        {
            GameObject page = StoryKit.Shape(PrimitiveType.Cube, title, content, at, Quaternion.Euler(0f, Random.Range(-20f, 20f), 0f),
                new Vector3(size.x, 0.006f, size.y), StoryKit.Colour(new Color(0.76f, 0.7f, 0.55f), 0.08f));
            page.AddComponent<BoxCollider>().size = new Vector3(1.4f, 12f, 1.3f);
            var r = page.AddComponent<Readable>();
            r.title = title;
            r.body = body;
            bool seen = false;
            r.onClosed = () =>
            {
                if (seen) return;
                seen = true;
                IslandSurveyNotebook.StationPages.Add((title, body));
                GameEvents.Toast(title + " added to your notebook [M]");
                if (thought != null) StoryKit.Think(thought);
            };
        }

        void BuildBadges(Vector3 ines, Vector3 tomas)
        {
            Badge("Ines's badge", ines, "STATION SEVEN  -  I. ROCHA, botany\nLocker number scratched on the back:  " + Code[0] +
                "\n\nUnder it, in pencil: 'The plants all lean toward the mast.'");
            Badge("Tomas's badge", tomas, "STATION SEVEN  -  T. WEBER, engineer\nLocker number scratched on the back:  " + Code[1] +
                "\n\nUnder it, in pencil: 'Cut the pole box before you touch that line.'");
        }

        /// <summary>A dropped badge on a flat rock, a strip of orange survey tape flagging it.</summary>
        void Badge(string title, Vector3 at, string body)
        {
            GameObject rock = Prop("stone_01", at, 30f, 0.7f);
            float top = rock != null && StoryKit.Bounds(rock, out Bounds b) ? b.max.y : at.y;
            Page(title, new Vector3(at.x, top + 0.008f, at.z), new Vector2(0.09f, 0.13f), body, null);
            StoryKit.Shape(PrimitiveType.Cylinder, "Survey stake", content, new Vector3(at.x + 0.45f, at.y + 0.4f, at.z),
                Quaternion.Euler(4f, 0f, 7f), new Vector3(0.04f, 0.4f, 0.04f), wood);
            StoryKit.Shape(PrimitiveType.Cube, "Survey tape", content, new Vector3(at.x + 0.5f, at.y + 0.74f, at.z + 0.06f),
                Quaternion.Euler(12f, 25f, 20f), new Vector3(0.012f, 0.05f, 0.2f), StoryKit.Colour(new Color(0.95f, 0.35f, 0.04f), 0.2f));
        }

        /// <summary>A steel case on a stand with three number wheels in its door; the main fuse inside.</summary>
        void BuildCase(Vector3 at)
        {
            if (StoryKit.Ground(at.x, at.z, out RaycastHit h)) at.y = h.point.y;
            var root = new GameObject("Locked case").transform;
            root.SetParent(content, false);
            root.SetPositionAndRotation(at, Quaternion.LookRotation(StoryKit.Flat(camp - at).normalized));
            void Box(string n, Vector3 p, Vector3 s, Material m) =>
                StoryKit.Slab(n, root, root.TransformPoint(p), root.rotation, s, m, 0.5f);
            Box("Stand", new Vector3(0f, 0.38f, 0f), new Vector3(0.62f, 0.76f, 0.38f), wood);
            // A steel cabinet is what the case stands on (the plain box stays as its collider).
            GameObject cabinet = StoryKit.Model("cabinet", root, at, root.eulerAngles.y, 0.76f);
            if (cabinet != null) root.Find("Stand").GetComponent<Renderer>().enabled = false;
            Box("Case floor", new Vector3(0f, 0.775f, 0f), new Vector3(0.6f, 0.03f, 0.34f), rust);
            Box("Case lid", new Vector3(0f, 1.145f, 0f), new Vector3(0.6f, 0.03f, 0.34f), rust);
            Box("Case back", new Vector3(0f, 0.96f, -0.155f), new Vector3(0.6f, 0.34f, 0.03f), rust);
            Box("Case left", new Vector3(-0.285f, 0.96f, 0f), new Vector3(0.03f, 0.34f, 0.34f), rust);
            Box("Case right", new Vector3(0.285f, 0.96f, 0f), new Vector3(0.03f, 0.34f, 0.34f), rust);

            door = new GameObject("Case door hinge").transform;
            door.SetParent(root, false);
            door.localPosition = new Vector3(-0.3f, 0.96f, 0.17f);
            StoryKit.Shape(PrimitiveType.Cube, "Case door", door, door.TransformPoint(new Vector3(0.3f, 0f, 0f)), root.rotation,
                new Vector3(0.6f, 0.36f, 0.02f), steel);
            for (int i = 0; i < 3; i++)
            {
                int n = i;
                Vector3 w = door.TransformPoint(new Vector3(0.17f + i * 0.13f, 0f, 0.025f));
                StoryKit.Shape(PrimitiveType.Cylinder, "Wheel", door, w, root.rotation * Quaternion.Euler(90f, 0f, 0f),
                    new Vector3(0.085f, 0.014f, 0.085f), StoryKit.Colour(new Color(0.06f, 0.06f, 0.06f), 0.5f, 0.6f));
                var digit = new GameObject("Digit");
                digit.transform.SetParent(door, false);
                digit.transform.SetPositionAndRotation(w + root.forward * 0.016f, root.rotation * Quaternion.Euler(0f, 180f, 0f));
                IslandSurvivalEpisode.WriteSign(digit, "0", 0.012f);
                var hit = new GameObject("Wheel " + (i + 1));
                hit.transform.SetParent(door, false);
                hit.transform.SetPositionAndRotation(w + root.forward * 0.02f, root.rotation);
                var use = HandsUse.Add(hit, () => locked ? $"Turn wheel {n + 1}  ({wheels[n]})" : "", UseMode.Press, new Vector3(0.11f, 0.11f, 0.05f));
                use.shape = HandShape.Pinch;
                use.reachSeconds = 0.18f;
                use.onUse = () => Turn(n, digit.GetComponent<TextMesh>());
            }
            Part("Main fuse", root.TransformPoint(new Vector3(0f, 0.815f, 0.03f)), root.rotation, () => !locked, "the main fuse");
        }

        void Turn(int i, TextMesh digit)
        {
            if (!locked) return;
            wheels[i] = (wheels[i] + 1) % 10;
            digit.text = wheels[i].ToString();
            SynthAudio.At(SynthAudio.RelayClick, digit.transform.position, 0.35f, 1.6f + i * 0.1f, 6f);
            if (wheels[0] != Code[0] || wheels[1] != Code[1] || wheels[2] != Code[2]) return;
            locked = false;
            SynthAudio.At(SynthAudio.LeverClunk, digit.transform.position, 0.8f);
            foreach (Collider c in door.GetComponentsInChildren<Collider>()) c.enabled = false;
            StartCoroutine(Open());
        }

        IEnumerator Open()
        {
            Quaternion from = door.localRotation, to = from * Quaternion.Euler(0f, -115f, 0f);
            for (float k = 0f; k < 1f; k += Time.deltaTime / 0.9f)
            {
                door.localRotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0f, 1f, k));
                yield return null;
            }
            door.localRotation = to;
            StoryKit.Think("It opened. A main fuse... that goes in the station's power panel.");
        }

        /// <summary>A carryable station part: the ceramic fuse or the glass radio valve.</summary>
        void Part(string name, Vector3 at, Quaternion facing, System.Func<bool> canTake, string label)
        {
            var root = new GameObject(name);
            root.transform.SetParent(content, false);
            root.transform.SetPositionAndRotation(at, facing);
            Material brass = StoryKit.Colour(new Color(0.72f, 0.55f, 0.22f), 0.6f, 0.9f);
            void Piece(PrimitiveType type, Vector3 p, Vector3 euler, Vector3 s, Material m) =>
                StoryKit.Shape(type, name + " piece", root.transform, root.transform.TransformPoint(p), facing * Quaternion.Euler(euler), s, m);
            if (name == "Knife" && StoryKit.Model("knife", root.transform, at, facing.eulerAngles.y, 0.26f, false) != null)
            {
                // The handle end (the baked model's -X) is where the hand closes.
                var grip = new GameObject("GripR").transform;
                grip.SetParent(root.transform, false);
                grip.localPosition = new Vector3(-0.07f, 0.01f, 0f);
                grip.localRotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);
            }
            else if (name == "Knife")
            {
                Piece(PrimitiveType.Cube, new Vector3(0.1f, 0f, 0f), Vector3.zero, new Vector3(0.17f, 0.004f, 0.026f), StoryKit.Colour(new Color(0.72f, 0.74f, 0.76f), 0.75f, 0.9f));
                Piece(PrimitiveType.Cylinder, new Vector3(-0.045f, 0f, 0f), new Vector3(0f, 0f, 90f), new Vector3(0.026f, 0.05f, 0.026f), StoryKit.Colour(new Color(0.16f, 0.09f, 0.05f), 0.3f));
            }
            else if (name == "Main fuse" && StoryKit.Model("fuse", root.transform, at + Vector3.down * 0.025f, facing.eulerAngles.y, 0.14f, false) != null) { }
            else if (name == "Main fuse")
            {
                Piece(PrimitiveType.Cylinder, Vector3.zero, new Vector3(0f, 0f, 90f), new Vector3(0.045f, 0.055f, 0.045f),
                    StoryKit.Colour(new Color(0.85f, 0.83f, 0.76f), 0.55f));
                for (int s = -1; s <= 1; s += 2)
                    Piece(PrimitiveType.Cylinder, new Vector3(s * 0.062f, 0f, 0f), new Vector3(0f, 0f, 90f), new Vector3(0.052f, 0.014f, 0.052f), brass);
            }
            else
            {
                Piece(PrimitiveType.Cylinder, new Vector3(0f, 0.015f, 0f), Vector3.zero, new Vector3(0.05f, 0.016f, 0.05f),
                    StoryKit.Colour(new Color(0.07f, 0.05f, 0.04f), 0.4f));
                Piece(PrimitiveType.Capsule, new Vector3(0f, 0.075f, 0f), Vector3.zero, new Vector3(0.048f, 0.048f, 0.048f),
                    StoryKit.Glass(new Color(0.75f, 0.85f, 0.9f, 0.28f)));
                Piece(PrimitiveType.Cube, new Vector3(0f, 0.07f, 0f), Vector3.zero, new Vector3(0.016f, 0.05f, 0.004f), brass);
            }
            var box = root.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.04f, 0f);
            box.size = new Vector3(0.17f, 0.12f, 0.1f);
            var carry = root.AddComponent<Carryable>();
            carry.displayName = label;
            carry.canTake = canTake;
            carry.shape = name == "Knife" ? HandShape.Grip : HandShape.Pinch;
            carry.carryOffset = new Vector3(0.18f, -0.24f, 0.4f);
            if (name == "Knife") { carry.gripLocal = new Vector3(-0.045f, 0f, 0f); carry.carryEuler = new Vector3(0f, 90f, 0f); carry.carryOffset = new Vector3(0.2f, -0.28f, 0.42f); }
            carry.onTaken = () => SynthAudio.At(SynthAudio.PlugClick, root.transform.position, 0.3f, 1.3f);
        }

        // ------------------------------------------------------------------ fallen line

        void BuildLine(Vector3 at)
        {
            line = at;
            Material cable = StoryKit.Colour(new Color(0.05f, 0.05f, 0.05f), 0.3f, 0.1f);
            // The pole stands on ground level with the line, so its switch can be reached without a climb.
            Vector3 foot = at + new Vector3(3.2f, 0f, 1.6f);
            float off = float.MaxValue;
            for (int k = 0; k < 12; k++)
            {
                Vector3 p = at + Quaternion.Euler(0f, k * 30f, 0f) * Vector3.forward * 3.4f;
                float rise = Mathf.Abs(StoryKit.Height(p.x, p.z, -999f) - at.y);
                if (rise < off) { off = rise; foot = p; }
            }
            foot.y = StoryKit.Height(foot.x, foot.z, at.y);
            GameObject pole = StoryKit.Shape(PrimitiveType.Cylinder, "Broken pole", content, foot + Vector3.up * 1.4f, Quaternion.identity,
                new Vector3(0.2f, 1.5f, 0.2f), wood, true);
            if (StoryKit.Model("pole", content, foot, 0f, 4.2f, true, new Vector2(0.081f, 0f)) != null)
                pole.GetComponent<Renderer>().enabled = false;
            // The line snapped off the pole and lies across the approach to the valve case.
            lineA = new Vector3(at.x - 1.6f, 0f, at.z + 1.3f);
            lineB = new Vector3(at.x + 1.8f, 0f, at.z - 0.4f);
            lineA.y = StoryKit.Height(lineA.x, lineA.z, at.y) + 0.05f;
            lineB.y = StoryKit.Height(lineB.x, lineB.z, at.y) + 0.05f;
            var pts = new List<Vector3> { foot + new Vector3(-0.2f, 2.8f, 0f), Vector3.Lerp(foot, lineB, 0.5f) + Vector3.up * 0.7f };
            for (int i = 0; i <= 12; i++)
            {
                Vector3 p = Vector3.Lerp(lineB, lineA, i / 12f);
                p.y = StoryKit.Height(p.x, p.z, p.y) + 0.04f + (i % 3) * 0.012f;
                pts.Add(p);
            }
            StoryProps.Tube("Fallen line", content, pts, 0.022f, cable);

            sparkLight = new GameObject("Arc light").AddComponent<Light>();
            sparkLight.transform.SetParent(content, false);
            sparkLight.type = LightType.Point; sparkLight.range = 6f; sparkLight.color = new Color(0.55f, 0.7f, 1f);
            sparkLight.intensity = 0f;

            // Isolator box on the pole, with its handle up (live).
            Vector3 boxAt = foot + new Vector3(0.02f, 1.2f, -0.17f);
            GameObject plainBox = StoryKit.Slab("Isolator box", content, boxAt, Quaternion.identity, new Vector3(0.28f, 0.36f, 0.12f), rust, 0.4f);
            if (StoryKit.Model("junction_box", content, boxAt + Vector3.down * 0.2f, 90f, 0.42f) != null)
                plainBox.GetComponent<Renderer>().enabled = false;
            breakerHandle = new GameObject("Isolator handle").transform;
            breakerHandle.SetParent(content, false);
            breakerHandle.SetPositionAndRotation(boxAt + new Vector3(0f, 0f, -0.08f), Quaternion.Euler(-45f, 0f, 0f));
            StoryKit.Shape(PrimitiveType.Cylinder, "Handle bar", breakerHandle, breakerHandle.TransformPoint(new Vector3(0f, 0f, -0.07f)),
                breakerHandle.rotation * Quaternion.Euler(90f, 0f, 0f), new Vector3(0.025f, 0.07f, 0.025f), steel);
            var knob = StoryKit.Shape(PrimitiveType.Sphere, "Handle knob", breakerHandle, breakerHandle.TransformPoint(new Vector3(0f, 0f, -0.15f)),
                Quaternion.identity, Vector3.one * 0.055f, StoryKit.Colour(new Color(0.6f, 0.07f, 0.04f), 0.5f));
            var pull = HandsUse.Add(breakerHandle.gameObject, () => lineLive ? "Pull down the isolator" : "", UseMode.Hold);
            var grab = breakerHandle.gameObject.AddComponent<BoxCollider>();
            grab.center = new Vector3(0f, 0f, -0.09f);
            grab.size = new Vector3(0.18f, 0.18f, 0.2f);
            pull.grip = () => knob.transform.position;
            pull.seconds = 1.4f;
            float pulled = 0f;
            pull.lean = () => CapturedMotion.LeverLean(pulled);
            pull.progress = k => { pulled = k; breakerHandle.rotation = Quaternion.Euler(Mathf.Lerp(-45f, 45f, k), 0f, 0f); };
            pull.done = () =>
            {
                lineLive = false;
                sparkLight.intensity = 0f;
                breakerHandle.rotation = Quaternion.Euler(45f, 0f, 0f);
                SynthAudio.At(SynthAudio.LeverClunk, boxAt, 1f);
                StoryKit.Think("The arcing's stopped. Safe to cross.");
            };

            // The valve, in an open crate on the far side of the line.
            Vector3 cache = at + new Vector3(-0.2f, 0f, 1.9f);
            GameObject crate = Prop("old_military_crate", cache, -20f);
            float top = crate != null && StoryKit.Bounds(crate, out Bounds b) ? b.max.y : at.y + 0.5f;
            Part("Radio valve", new Vector3(cache.x, top + 0.005f, cache.z), Quaternion.identity, () => !lineLive, "the radio valve");
        }

        void Sparks()
        {
            if (!lineLive) return;
            if (sparkLight.intensity > 0f) sparkLight.intensity = Mathf.MoveTowards(sparkLight.intensity, 0f, Time.deltaTime * 30f);
            Vector3 ab = lineB - lineA;
            if (Time.time > nextSpark && (player.position - line).sqrMagnitude < 900f)
            {
                nextSpark = Time.time + Random.Range(0.25f, 1.6f);
                Vector3 p = lineA + ab * Random.value;
                sparkLight.transform.position = p + Vector3.up * 0.15f;
                sparkLight.intensity = Random.Range(3f, 7f);
                SynthAudio.At(SynthAudio.Spark, p, 0.55f, Random.Range(0.8f, 1.3f), 18f);
            }
            Vector3 feet = player.position;
            Vector3 near = lineA + ab * Mathf.Clamp01(Vector3.Dot(feet - lineA, ab) / ab.sqrMagnitude);
            if (Time.time < nextHurt || StoryKit.Flat(feet - near).magnitude > 0.7f || Mathf.Abs(feet.y - near.y) > 1.5f) return;
            nextHurt = Time.time + 1.2f;
            SynthAudio.At(SynthAudio.Spark, near, 1f);
            sparkLight.transform.position = near + Vector3.up * 0.3f;
            sparkLight.intensity = 9f;
            player.GetComponent<PlayerHealth>()?.Damage(22f, "The live line threw you");
            Vector3 away = StoryKit.Flat(feet - near).normalized;
            player.GetComponent<CharacterController>()?.Move(away * 1.3f + Vector3.up * 0.2f);
            StoryKit.Think("Agh! That line's still live. There must be a way to cut it.");
        }

        // ------------------------------------------------------------------ station sockets and the ending

        void BuildSockets(StationSeven station)
        {
            Socket("Main fuse holder", station.PanelPoint, new Vector3(0f, -0.52f, -0.12f), "Main fuse", "Fit the main fuse", () => !fuseFitted,
                () => { fuseFitted = true; StoryKit.Think("Fuse is in. Now the panel should hold."); });
            Socket("Valve socket", station.RadioPoint, new Vector3(0f, 0.12f, 0f), "Radio valve", "Seat the radio valve", () => !valveFitted,
                () => { valveFitted = true; station.SetDisplay(); StoryKit.Think("The valve's glowing. She took it out to keep something quiet..."); });
        }

        void Socket(string name, Transform parent, Vector3 local, string part, string verb, System.Func<bool> open, System.Action fitted)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.AddComponent<BoxCollider>().size = new Vector3(0.24f, 0.2f, 0.24f);
            var socket = go.AddComponent<CarrySocket>();
            socket.prompt = item => open() && item.gameObject.name == part ? verb : "";
            socket.onInsert = item =>
            {
                item.Let();
                foreach (Collider c in item.GetComponentsInChildren<Collider>()) c.enabled = false;
                go.GetComponent<Collider>().enabled = false;
                SynthAudio.At(SynthAudio.PlugClick, go.transform.position, 0.9f);
                fitted();
            };
        }

        /// <summary>The last word on the radio, once rescue is on the way.</summary>
        void Afterword()
        {
            if (calledAt == float.MaxValue) return;
            if (calledAt < 0f) { if (ObjectiveManager.Current == ObjectiveId.ReturnToCove) calledAt = Time.time; return; }
            if (Time.time - calledAt < 14f) return;
            calledAt = float.MaxValue;
            GameEvents.Subtitle("RESCUE WATCH: \"Station Seven... we logged this same call three nights ago. In your voice. Who was that?\"", 8f);
        }
    }
}
