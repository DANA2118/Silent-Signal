using System.Collections.Generic;
using UnityEngine;

namespace SilentSignal.Story
{
    /// <summary>Natural-looking route markers and station leftovers built from the kit: stone cairns, old pipes
    /// and cables laid along the ground, fallen logs. Used by NaturalClues, the climb and the dressing.</summary>
    public static class StoryProps
    {
        static readonly string[] CairnStones = { "rock_moss_set_01", "rock_moss_set_02" };

        /// <summary>A hand-built stack of stones: 3 at the base, then 2, then 1, topped with a pale pebble.</summary>
        public static GameObject Cairn(Transform parent, Vector3 ground, int seed, float height = 0.9f, bool topStone = true)
        {
            var root = new GameObject("Cairn");
            root.transform.SetParent(parent, false);
            root.transform.position = ground;
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();
            // Flat, mossy slabs stacked in narrowing courses: a broad base of three, then pairs, then singles.
            int courses = Mathf.Clamp(Mathf.RoundToInt(height / 0.15f), 3, 9);
            float baseSize = 0.42f + height * 0.28f;
            float top = ground.y - 0.06f; // the lowest stones are bedded into the soil
            for (int layer = 0; layer < courses; layer++)
            {
                float f = layer / (float)(courses - 1);
                int count = f < 0.2f ? 3 : f < 0.55f ? 2 : 1;
                float size = baseSize * Mathf.Lerp(1f, 0.5f, f);
                float layerTop = top;
                for (int i = 0; i < count; i++)
                {
                    float a = (i / (float)count + R() * 0.2f) * Mathf.PI * 2f;
                    float ring = count > 1 ? size * 0.3f : size * 0.06f;
                    Vector3 p = new Vector3(ground.x + Mathf.Cos(a) * ring, top, ground.z + Mathf.Sin(a) * ring);
                    string id = CairnStones[rng.Next(CairnStones.Length)];
                    GameObject stone = StoryKit.SpawnVariant(id, rng.Next(16), root.transform, p,
                        Quaternion.Euler(R() * 20f - 10f, R() * 360f, R() * 20f - 10f));
                    if (stone == null) continue;
                    StoryKit.FitLargest(stone, size * (0.85f + R() * 0.3f));
                    StoryKit.SitOn(stone, top, size * 0.12f);
                    if (StoryKit.Bounds(stone, out Bounds b)) layerTop = Mathf.Max(layerTop, b.max.y);
                }
                top = Mathf.Lerp(top, layerTop, 0.85f);
            }
            if (topStone)
            {
                GameObject pale = StoryKit.Spawn("stone_01", root.transform, new Vector3(ground.x, top, ground.z),
                    Quaternion.Euler(0f, R() * 360f, 0f));
                if (pale != null)
                {
                    StoryKit.FitLargest(pale, 0.22f);
                    StoryKit.SitOn(pale, top, 0.03f);
                }
            }
            return root;
        }

        /// <summary>Ground points every step metres along a polyline of x,z waypoints.</summary>
        public static List<Vector3> Drape(IList<Vector2> path, float step, float lift)
        {
            var pts = new List<Vector3>();
            for (int i = 0; i < path.Count - 1; i++)
            {
                Vector2 a = path[i], b = path[i + 1];
                int n = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / step));
                for (int k = 0; k < n; k++)
                {
                    Vector2 p = Vector2.Lerp(a, b, k / (float)n);
                    if (StoryKit.Ground(p.x, p.y, out RaycastHit hit)) pts.Add(hit.point + Vector3.up * lift);
                }
            }
            Vector2 last = path[path.Count - 1];
            if (StoryKit.Ground(last.x, last.y, out RaycastHit end)) pts.Add(end.point + Vector3.up * lift);
            return pts;
        }

        /// <summary>A tube along points (pipe or cable), broken into pieces with gaps where breakChance hits.</summary>
        public static GameObject Tube(string name, Transform parent, List<Vector3> pts, float radius, Material mat,
            int seed = 0, float breakChance = 0f, float flangeEvery = 0f)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            var rng = new System.Random(seed);
            var piece = new List<Vector3>();
            float sinceFlange = 0f;
            for (int i = 0; i < pts.Count; i++)
            {
                piece.Add(pts[i]);
                bool brk = i > 2 && i < pts.Count - 3 && rng.NextDouble() < breakChance;
                if (brk || i == pts.Count - 1)
                {
                    if (piece.Count > 1) TubePiece(root.transform, piece, radius, mat);
                    piece.Clear();
                    if (brk) i++; // leave a gap
                }
                if (flangeEvery > 0f && i > 0 && i < pts.Count)
                {
                    sinceFlange += Vector3.Distance(pts[i], pts[Mathf.Max(0, i - 1)]);
                    if (sinceFlange > flangeEvery && i < pts.Count - 1)
                    {
                        sinceFlange = 0f;
                        Vector3 dir = (pts[Mathf.Min(i + 1, pts.Count - 1)] - pts[i - 1]).normalized;
                        StoryKit.Shape(PrimitiveType.Cylinder, "Flange", root.transform, pts[i],
                            Quaternion.FromToRotation(Vector3.up, dir), new Vector3(radius * 2.7f, 0.035f, radius * 2.7f), mat);
                    }
                }
            }
            return root;
        }

        static void TubePiece(Transform parent, List<Vector3> pts, float radius, Material mat)
        {
            const int sides = 10;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            float along = 0f;
            Vector3 prevRight = Vector3.zero;
            for (int i = 0; i < pts.Count; i++)
            {
                Vector3 fwd = (pts[Mathf.Min(i + 1, pts.Count - 1)] - pts[Mathf.Max(i - 1, 0)]).normalized;
                Vector3 right = Vector3.Cross(Vector3.up, fwd);
                if (right.sqrMagnitude < 1e-4f) right = prevRight == Vector3.zero ? Vector3.right : prevRight;
                right.Normalize();
                prevRight = right;
                Vector3 up = Vector3.Cross(fwd, right);
                if (i > 0) along += Vector3.Distance(pts[i], pts[i - 1]);
                for (int s = 0; s <= sides; s++)
                {
                    float a = s / (float)sides * Mathf.PI * 2f;
                    Vector3 dir = right * Mathf.Cos(a) + up * Mathf.Sin(a);
                    v.Add(parent.InverseTransformPoint(pts[i] + dir * radius));
                    n.Add(parent.InverseTransformDirection(dir));
                    uv.Add(new Vector2(s / (float)sides, along / (radius * 12f)));
                }
                if (i == 0) continue;
                int r0 = (i - 1) * (sides + 1), r1 = i * (sides + 1);
                for (int s = 0; s < sides; s++)
                {
                    tris.Add(r0 + s); tris.Add(r1 + s); tris.Add(r0 + s + 1);
                    tris.Add(r0 + s + 1); tris.Add(r1 + s); tris.Add(r1 + s + 1);
                }
            }
            var mesh = new Mesh { name = "Tube" };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            var go = new GameObject("Tube piece");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        // ------------------------------------------------------------------ bones

        static Material boneMat;

        /// <summary>Sun-bleached bone: a generated albedo with pitting, hairline cracks and a green-brown tide stain.</summary>
        public static Material Bone
        {
            get
            {
                if (boneMat != null) return boneMat;
                const int n = 256;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "Bone albedo", wrapMode = TextureWrapMode.Repeat };
                var px = new Color[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float u = x / (float)n, v = y / (float)n;
                        float grain = Mathf.PerlinNoise(u * 40f, v * 9f) * 0.5f + Mathf.PerlinNoise(u * 90f, v * 70f) * 0.5f;
                        float stain = Mathf.Clamp01(Mathf.PerlinNoise(u * 5f + 3f, v * 3f) * 1.6f - 0.75f);
                        float crack = Mathf.Abs(Mathf.PerlinNoise(u * 14f, v * 3f) - 0.5f) < 0.012f ? 0.55f : 1f;
                        Color c = Color.Lerp(new Color(0.78f, 0.76f, 0.7f), new Color(0.64f, 0.61f, 0.55f), grain);
                        c = Color.Lerp(c, new Color(0.45f, 0.43f, 0.32f), stain * 0.7f) * crack;
                        c.a = 1f;
                        px[y * n + x] = c;
                    }
                tex.SetPixels(px);
                tex.Apply(true);
                boneMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Weathered bone", enableInstancing = true };
                boneMat.SetTexture("_BaseMap", tex);
                boneMat.SetColor("_BaseColor", new Color(1f, 0.95f, 0.86f));
                boneMat.SetFloat("_Smoothness", 0.22f);
                return boneMat;
            }
        }

        /// <summary>A tapered tube along pts (radius r0 at the start to r1 at the end): ribs, jaw bones, limb bones.</summary>
        public static GameObject TaperedBone(string name, Transform parent, List<Vector3> pts, float r0, float r1, Material mat)
        {
            const int sides = 9;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            float total = 0f;
            for (int i = 1; i < pts.Count; i++) total += Vector3.Distance(pts[i], pts[i - 1]);
            float along = 0f;
            Vector3 prevRight = Vector3.right;
            for (int i = 0; i < pts.Count; i++)
            {
                Vector3 fwd = (pts[Mathf.Min(i + 1, pts.Count - 1)] - pts[Mathf.Max(i - 1, 0)]).normalized;
                Vector3 right = Vector3.Cross(Vector3.up, fwd);
                if (right.sqrMagnitude < 1e-4f) right = prevRight;
                right.Normalize();
                prevRight = right;
                Vector3 up = Vector3.Cross(fwd, right);
                if (i > 0) along += Vector3.Distance(pts[i], pts[i - 1]);
                float k = total > 0f ? along / total : 0f;
                float r = Mathf.Lerp(r0, r1, k) * (1f + 0.25f * Mathf.Exp(-k * 30f)); // knobbly joint at the root
                for (int s = 0; s <= sides; s++)
                {
                    float a = s / (float)sides * Mathf.PI * 2f;
                    Vector3 dir = right * Mathf.Cos(a) * 1.25f + up * Mathf.Sin(a) * 0.8f; // ribs are flattened
                    v.Add(parent.InverseTransformPoint(pts[i] + dir * r));
                    n.Add(parent.InverseTransformDirection(dir.normalized));
                    uv.Add(new Vector2(s / (float)sides, along * 0.8f));
                }
                if (i == 0) continue;
                int a0 = (i - 1) * (sides + 1), a1 = i * (sides + 1);
                for (int s = 0; s < sides; s++)
                {
                    tris.Add(a0 + s); tris.Add(a0 + s + 1); tris.Add(a1 + s);
                    tris.Add(a0 + s + 1); tris.Add(a1 + s + 1); tris.Add(a1 + s);
                }
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        /// <summary>A beached whale (or, scaled down, seal) skeleton half sunk in the ground at centre, spine along
        /// heading: an arc of rib pairs, a line of vertebrae, the two great jaw bones and a broken skull plate.
        /// Seeded so some ribs are snapped or fallen.</summary>
        public static GameObject Skeleton(Transform parent, Vector3 centre, Vector3 heading, float length, int seed)
        {
            var root = new GameObject(length > 6f ? "Whale skeleton" : "Seal skeleton").transform;
            root.SetParent(parent, false);
            root.position = centre;
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();
            Material bone = Bone;
            heading.y = 0f;
            heading.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, heading);
            float scale = length / 14f;

            float GroundAt(Vector3 p) => StoryKit.Height(p.x, p.z, centre.y);

            // Spine: vertebrae from tail to head, the sand covering the tail end.
            int vertebrae = 22;
            for (int i = 0; i < vertebrae; i++)
            {
                float k = i / (float)(vertebrae - 1);
                Vector3 p = centre + heading * (k - 0.5f) * length;
                p.y = GroundAt(p) + scale * Mathf.Lerp(-0.15f, 0.25f, Mathf.Sin(k * Mathf.PI));
                float r = scale * Mathf.Lerp(0.09f, 0.24f, Mathf.Sin(Mathf.Clamp01(k * 1.3f) * Mathf.PI * 0.5f));
                var body = StoryKit.Shape(PrimitiveType.Cylinder, "Vertebra", root, p, Quaternion.LookRotation(Vector3.up, heading) * Quaternion.Euler(90f, 0f, 0f),
                    new Vector3(r * 2f, scale * 0.13f, r * 2f), bone);
                body.transform.rotation = Quaternion.LookRotation(heading) * Quaternion.Euler(90f, 0f, R() * 10f - 5f);
                // spinous process
                StoryKit.Shape(PrimitiveType.Cube, "Process", root, p + Vector3.up * r * 1.6f, Quaternion.LookRotation(heading) * Quaternion.Euler(-15f, 0f, R() * 12f - 6f),
                    new Vector3(r * 0.35f, r * 2.2f, r * 0.9f), bone);
            }

            // Ribs: pairs over the front two thirds, arching up and over, settling outward with age.
            int pairs = 12;
            for (int i = 0; i < pairs; i++)
            {
                float k = 0.32f + i / (float)pairs * 0.55f;
                Vector3 spine = centre + heading * (k - 0.5f) * length;
                spine.y = GroundAt(spine) + scale * 0.2f;
                float span = scale * Mathf.Lerp(2.6f, 1.6f, Mathf.Abs(k - 0.6f) * 2.2f);
                for (int s = -1; s <= 1; s += 2)
                {
                    if (R() < 0.12f) continue; // carried off by the sea
                    bool fallen = R() < 0.25f;
                    float snap = R() < 0.25f ? 0.55f + R() * 0.3f : 1f;
                    var pts = new List<Vector3>();
                    int seg = 12;
                    float lean = fallen ? 0.25f : 0.75f + R() * 0.25f; // how upright the arch still stands
                    for (int j = 0; j <= Mathf.RoundToInt(seg * snap); j++)
                    {
                        float t = j / (float)seg;
                        float th = t * Mathf.PI * 0.92f;
                        float half = span * 0.5f;
                        // an arch from the spine, up and over, down to the sand on that side
                        Vector3 off = side * s * half * (1f - Mathf.Cos(th)) * (1.15f - lean * 0.3f)
                                      + Vector3.up * half * Mathf.Sin(th) * lean * 1.3f
                                      + heading * (-t * 0.45f * scale);
                        Vector3 q = spine + off;
                        float g = GroundAt(q);
                        if (q.y < g - scale * 0.1f) q.y = g - scale * 0.1f; // ribs bed into the ground, not through it
                        pts.Add(q);
                    }
                    if (pts.Count > 2) TaperedBone("Rib", root, pts, scale * 0.14f, scale * 0.06f, bone);
                }
            }

            // Jaw bones: two long bowed bones lying apart in front of the skull.
            Vector3 head = centre + heading * length * 0.52f;
            for (int s = -1; s <= 1; s += 2)
            {
                var pts = new List<Vector3>();
                for (int j = 0; j <= 10; j++)
                {
                    float t = j / 10f;
                    Vector3 q = head + heading * t * length * 0.33f + side * s * (scale * 0.9f + Mathf.Sin(t * Mathf.PI) * scale * 0.7f + t * scale * 0.6f * R());
                    q.y = GroundAt(q) + scale * 0.06f;
                    pts.Add(q);
                }
                TaperedBone("Jaw bone", root, pts, scale * 0.2f, scale * 0.08f, bone);
            }
            // Skull: a cracked dome, mostly buried.
            Vector3 skull = head + heading * scale * 0.4f;
            skull.y = GroundAt(skull);
            StoryKit.Shape(PrimitiveType.Sphere, "Skull", root, skull, Quaternion.LookRotation(heading) * Quaternion.Euler(-8f, 0f, 6f),
                new Vector3(scale * 2.1f, scale * 0.9f, scale * 2.9f), bone);
            return root.gameObject;
        }

        /// <summary>A kit log (long axis X in the source) laid from a to b.</summary>
        public static GameObject Log(string id, Transform parent, Vector3 a, Vector3 b, float thickness)
        {
            Vector3 dir = b - a;
            GameObject log = StoryKit.Spawn(id, parent, (a + b) * 0.5f, Quaternion.identity);
            if (log == null || !StoryKit.Bounds(log, out Bounds pb)) return log;
            // measured unrotated: the source's length runs along X
            float srcLen = Mathf.Max(pb.size.x, 0.01f), srcThick = Mathf.Max(pb.size.y, pb.size.z, 0.01f);
            float len = dir.magnitude;
            log.transform.localScale = Vector3.Scale(log.transform.localScale,
                new Vector3(len / srcLen, thickness / srcThick, thickness / srcThick));
            // rotate about the bounds centre so the X axis follows a->b
            Quaternion rot = Quaternion.LookRotation(dir) * Quaternion.Euler(0f, 90f, 0f);
            log.transform.rotation = rot;
            // centre the log between the points (the source pivot may sit at one end)
            if (StoryKit.Bounds(log, out Bounds nb)) log.transform.position += (a + b) * 0.5f - nb.center;
            return log;
        }
    }
}
