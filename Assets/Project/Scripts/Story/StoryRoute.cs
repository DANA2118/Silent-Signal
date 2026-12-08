using System.Collections.Generic;
using UnityEngine;

namespace SilentSignal.Story
{
    /// <summary>Slope-aware A* over the island scan's surface (sampled by raycasts), used once at development time
    /// to find walkable routes (landing to summit, summit to the cove). The results are baked into the story
    /// scripts as waypoints, so nothing heavy runs in the game.</summary>
    public static class StoryRoute
    {
        public static List<Vector2> Find(Vector2 from, Vector2 to, float cell = 2f, float maxStep = 1.1f, float margin = 40f)
        {
            Vector2 min = Vector2.Min(from, to) - Vector2.one * margin;
            Vector2 max = Vector2.Max(from, to) + Vector2.one * margin;
            int w = Mathf.CeilToInt((max.x - min.x) / cell) + 1, h = Mathf.CeilToInt((max.y - min.y) / cell) + 1;
            var height = new float[w * h];
            var ok = new bool[w * h];
            var limit = Object.FindAnyObjectByType<IslandLimit>();
            float sea = StoryKit.SeaLevel;
            for (int j = 0; j < h; j++)
                for (int i = 0; i < w; i++)
                {
                    float x = min.x + i * cell, z = min.y + j * cell;
                    int k = j * w + i;
                    if (!StoryKit.Ground(x, z, out RaycastHit hit)) continue;
                    height[k] = hit.point.y;
                    // Scanned trees are solid blobs: anything with a surface hanging over it is not walkable.
                    bool clear = !Physics.Raycast(new Vector3(x, hit.point.y + 2.2f, z), Vector3.up, 60f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && !Overhang(x, z, hit.point.y);
                    ok[k] = clear && hit.normal.y > 0.6f && hit.point.y > sea + 0.6f &&
                            (limit == null || limit.Allows(new Vector3(x, 0f, z)));
                }
            int Index(Vector2 p) => Mathf.Clamp(Mathf.RoundToInt((p.y - min.y) / cell), 0, h - 1) * w +
                                    Mathf.Clamp(Mathf.RoundToInt((p.x - min.x) / cell), 0, w - 1);
            int start = Index(from), goal = Index(to);
            var g = new Dictionary<int, float> { [start] = 0f };
            var came = new Dictionary<int, int>();
            var open = new SortedSet<(float f, int k)> { (0f, start) };
            var closed = new HashSet<int>();
            int[] dx = { 1, -1, 0, 0, 1, 1, -1, -1 }, dz = { 0, 0, 1, -1, 1, -1, 1, -1 };
            while (open.Count > 0)
            {
                var cur = open.Min;
                open.Remove(cur);
                int k = cur.k;
                if (k == goal) break;
                if (!closed.Add(k)) continue;
                int ci = k % w, cj = k / w;
                for (int d = 0; d < 8; d++)
                {
                    int ni = ci + dx[d], nj = cj + dz[d];
                    if (ni < 0 || nj < 0 || ni >= w || nj >= h) continue;
                    int nk = nj * w + ni;
                    if (!ok[nk] && nk != goal) continue;
                    float run = d < 4 ? cell : cell * 1.4142f;
                    float signed = height[nk] - height[k];
                    float rise = Mathf.Abs(signed);
                    // Climbing is limited by maxStep; stepping down can be twice as steep (he can hop down).
                    if (signed > maxStep * (run / cell) || -signed > maxStep * 2.2f * (run / cell)) continue;
                    float slope = rise / run;
                    float cost = run * (1f + slope * slope * 6f);
                    float ng = g[k] + cost;
                    if (g.TryGetValue(nk, out float old) && old <= ng) continue;
                    g[nk] = ng;
                    came[nk] = k;
                    float hx = (ni - goal % w) * cell, hz = (nj - goal / w) * cell;
                    open.Add((ng + Mathf.Sqrt(hx * hx + hz * hz), nk));
                }
            }
            var path = new List<Vector2>();
            if (!came.ContainsKey(goal)) return path;
            for (int k = goal; ; k = came[k])
            {
                path.Add(new Vector2(min.x + (k % w) * cell, min.y + (k / w) * cell));
                if (k == start) break;
            }
            path.Reverse();
            return Simplify(path, 1.2f);
        }

        /// <summary>True when the top surface is a canopy or ledge: another surface lies more than 1.5 m below it.</summary>
        public static bool Overhang(float x, float z, float top)
        {
            foreach (RaycastHit h in Physics.RaycastAll(new Vector3(x, top - 0.05f, z), Vector3.down, 40f,
                         Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if (StoryKit.IsTerrain(h.collider) && top - h.point.y > 1.5f) return true;
            return false;
        }

        /// <summary>Douglas-Peucker in x,z.</summary>
        public static List<Vector2> Simplify(List<Vector2> pts, float tolerance)
        {
            if (pts.Count < 3) return pts;
            var keep = new bool[pts.Count];
            keep[0] = keep[pts.Count - 1] = true;
            void Rec(int a, int b)
            {
                float worst = 0f; int idx = -1;
                for (int i = a + 1; i < b; i++)
                {
                    float d = DistanceToSegment(pts[i], pts[a], pts[b]);
                    if (d > worst) { worst = d; idx = i; }
                }
                if (idx >= 0 && worst > tolerance) { keep[idx] = true; Rec(a, idx); Rec(idx, b); }
            }
            Rec(0, pts.Count - 1);
            var res = new List<Vector2>();
            for (int i = 0; i < pts.Count; i++) if (keep[i]) res.Add(pts[i]);
            return res;
        }

        static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = ab.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            return Vector2.Distance(p, a + ab * t);
        }

        public static string Describe(List<Vector2> path)
        {
            var sb = new System.Text.StringBuilder();
            foreach (Vector2 p in path) sb.Append($"new Vector2({p.x:0.#}f, {p.y:0.#}f), ");
            return sb.ToString();
        }
    }
}
