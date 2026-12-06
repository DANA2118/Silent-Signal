using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;

namespace SilentSignal.World
{
    /// <summary>The island's shape around the sea, baked once by raycasting the island colliders.
    /// The scan is only a shell: it has no seabed, no cliff faces below its cropped edges and a few holes.
    /// The map fills that in: a seabed that slopes away from every shore (gently below low shores, steeply
    /// below cliffs) and holes patched from the land around them. IslandShoreline turns it into ground, the
    /// ocean shader uses the depth to calm waves in the shallows, and birds, surf and wreckage use it too.
    /// Depth: positive = metres of water, negative = land above the sea.</summary>
    public class ShoreMap
    {
        public const float OpenSea = 60f;

        public Texture2D Texture { get; private set; }
        /// <summary>(minX, minZ, 1/size, 1/size) for the shader.</summary>
        public Vector4 Rect { get; private set; }
        public float SeaLevel { get; private set; }
        public int Resolution => res;
        public float CellSize => size / res;
        public Vector2 Min => min;

        readonly float[] depth;
        /// <summary>World height of the generated ground per texel (just under the scan on land).</summary>
        public readonly float[] Ground;
        /// <summary>True where the island scan itself has a surface.</summary>
        public readonly bool[] Scanned;
        readonly int res;
        readonly Vector2 min;
        readonly float size;

        ShoreMap(Vector2 center, float size, int res, float seaLevel)
        {
            this.size = size;
            this.res = res;
            SeaLevel = seaLevel;
            min = center - Vector2.one * (size * 0.5f);
            depth = new float[res * res];
            Ground = new float[res * res];
            Scanned = new bool[res * res];
            Rect = new Vector4(min.x, min.y, 1f / size, 1f / size);
        }

        public static ShoreMap Bake(Vector2 center, float size, int res, float seaLevel)
        {
            var map = new ShoreMap(center, size, res, seaLevel);
            int count = res * res;
            float top = seaLevel + 500f;
            var commands = new NativeArray<RaycastCommand>(count, Allocator.TempJob);
            var hits = new NativeArray<RaycastHit>(count, Allocator.TempJob);
            var query = new QueryParameters(Physics.DefaultRaycastLayers, false, QueryTriggerInteraction.Ignore, false);
            for (int z = 0; z < res; z++)
            for (int x = 0; x < res; x++)
            {
                Vector2 p = map.TexelCenter(x, z);
                commands[z * res + x] = new RaycastCommand(new Vector3(p.x, top, p.y), Vector3.down, query, 1200f);
            }
            RaycastCommand.ScheduleBatch(commands, hits, 256, 1).Complete();
            var height = new float[count];
            for (int i = 0; i < count; i++)
            {
                RaycastHit h = hits[i];
                map.Scanned[i] = h.collider != null && !h.collider.isTrigger;
                height[i] = map.Scanned[i] ? h.point.y : float.NaN;
            }
            commands.Dispose();
            hits.Dispose();

            map.FillHoles(height);
            map.BuildSeabed(height);

            map.Texture = new Texture2D(res, res, TextureFormat.RFloat, false, true)
            {
                name = "IslandShoreDepth",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };
            map.Texture.SetPixelData(map.depth, 0);
            map.Texture.Apply(false, true);
            return map;
        }

        /// <summary>Gaps in the scan that are surrounded by land (not connected to the open sea) become land
        /// at the height of their surroundings, so they do not show the sea far below.</summary>
        void FillHoles(float[] height)
        {
            int n = res * res;
            var open = new bool[n];
            var queue = new Queue<int>();
            for (int i = 0; i < res; i++)
            {
                foreach (int b in new[] { i, (res - 1) * res + i, i * res, i * res + res - 1 })
                    if (float.IsNaN(height[b]) && !open[b]) { open[b] = true; queue.Enqueue(b); }
            }
            while (queue.Count > 0)
            {
                int k = queue.Dequeue();
                int x = k % res, z = k / res;
                if (x > 0) Visit(k - 1);
                if (x < res - 1) Visit(k + 1);
                if (z > 0) Visit(k - res);
                if (z < res - 1) Visit(k + res);
            }
            void Visit(int j)
            {
                if (open[j] || !float.IsNaN(height[j])) return;
                open[j] = true;
                queue.Enqueue(j);
            }

            // Patch holes by repeatedly averaging their known neighbours (grows inwards from the rim).
            for (int pass = 0; pass < 64; pass++)
            {
                bool changed = false;
                for (int z = 1; z < res - 1; z++)
                for (int x = 1; x < res - 1; x++)
                {
                    int i = z * res + x;
                    if (!float.IsNaN(height[i]) || open[i]) continue;
                    float sum = 0; int c = 0;
                    for (int dz = -1; dz <= 1; dz++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        float v = height[i + dz * res + dx];
                        if (!float.IsNaN(v)) { sum += v; c++; }
                    }
                    if (c >= 2) { height[i] = sum / c - 0.2f; changed = true; }
                }
                if (!changed) break;
            }
        }

        /// <summary>Distance from every water texel to the nearest land, and the land height there, decide the
        /// seabed: low shores shelve gently into the sea, cliffs plunge.</summary>
        void BuildSeabed(float[] height)
        {
            int n = res * res;
            float cell = size / res;
            var dist = new float[n];
            var sourceHeight = new float[n];
            var queue = new Queue<int>();
            for (int i = 0; i < n; i++)
            {
                if (float.IsNaN(height[i])) { dist[i] = float.MaxValue; continue; }
                dist[i] = 0f;
                sourceHeight[i] = height[i];
                queue.Enqueue(i);
            }
            // Chamfer-style breadth-first distance (good enough at this scale).
            while (queue.Count > 0)
            {
                int k = queue.Dequeue();
                int x = k % res, z = k / res;
                for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dz == 0) continue;
                    int nx = x + dx, nz = z + dz;
                    if (nx < 0 || nz < 0 || nx >= res || nz >= res) continue;
                    int j = nz * res + nx;
                    float d = dist[k] + ((dx != 0 && dz != 0) ? 1.4142f : 1f) * cell;
                    if (d >= dist[j]) continue;
                    dist[j] = d;
                    sourceHeight[j] = sourceHeight[k];
                    queue.Enqueue(j);
                }
            }

            for (int z = 0; z < res; z++)
            for (int x = 0; x < res; x++)
            {
                int i = z * res + x;
                Vector2 p = TexelCenter(x, z);
                if (!float.IsNaN(height[i]))
                {
                    depth[i] = Mathf.Clamp(SeaLevel - height[i], -300f, OpenSea);
                    Ground[i] = height[i] - (Scanned[i] ? 0.35f : 0f);
                    continue;
                }
                float d = dist[i];
                float shoreHeight = Mathf.Max(0f, sourceHeight[i] - SeaLevel);
                // Cliffs drop into deeper water; low shores shelve out gently, then fall to open-sea depth.
                float bed = 0.25f + shoreHeight * 0.32f + d * 0.22f + Mathf.Max(0f, d - 22f) * 0.85f;
                float rocks = (Mathf.PerlinNoise(p.x * 0.11f, p.y * 0.11f) - 0.5f) * Mathf.Clamp01(d / 6f) * 1.6f;
                bed = Mathf.Clamp(bed + rocks, 0.2f, 45f);
                depth[i] = bed;
                Ground[i] = SeaLevel - bed;
            }
        }

        Vector2 TexelCenter(int x, int z) => min + new Vector2((x + 0.5f) / res * size, (z + 0.5f) / res * size);
        public Vector2 TexelPosition(int x, int z) => TexelCenter(x, z);

        /// <summary>Water depth at a world position (bilinear). Outside the map: open sea.</summary>
        public float Depth(float worldX, float worldZ)
        {
            float u = (worldX - min.x) / size * res - 0.5f;
            float v = (worldZ - min.y) / size * res - 0.5f;
            if (u < 0 || v < 0 || u > res - 1 || v > res - 1) return OpenSea;
            int x = (int)u, z = (int)v;
            int x1 = Mathf.Min(x + 1, res - 1), z1 = Mathf.Min(z + 1, res - 1);
            float fx = u - x, fz = v - z;
            float a = Mathf.Lerp(depth[z * res + x], depth[z * res + x1], fx);
            float b = Mathf.Lerp(depth[z1 * res + x], depth[z1 * res + x1], fx);
            return Mathf.Lerp(a, b, fz);
        }

        public float DepthAtTexel(int x, int z) => x < 0 || z < 0 || x >= res || z >= res ? OpenSea : depth[z * res + x];
        float At(int x, int z) => DepthAtTexel(x, z);

        /// <summary>Water texels that touch land: where waves break. Favours steep rock near the player.</summary>
        public List<Vector3> ShorePoints(Vector2 center, float radius, int maxCount, int seed)
        {
            var candidates = new List<(Vector3 p, float score)>();
            for (int z = 1; z < res - 1; z++)
            for (int x = 1; x < res - 1; x++)
            {
                float d = depth[z * res + x];
                if (d < 0.3f || d > 6f) continue;
                float minN = Mathf.Min(Mathf.Min(At(x + 1, z), At(x - 1, z)), Mathf.Min(At(x, z + 1), At(x, z - 1)));
                if (minN > 0f) continue; // no land next to it
                Vector2 p = TexelCenter(x, z);
                float dist = Vector2.Distance(p, center);
                if (dist > radius) continue;
                float steep = Mathf.Min(-minN, 30f);
                float near = 1f - dist / radius;
                candidates.Add((new Vector3(p.x, SeaLevel, p.y), steep * 0.6f + near * near * 40f + Random.value * 4f));
            }
            candidates.Sort((a, b) => b.score.CompareTo(a.score));
            var picked = new List<Vector3>();
            float spacing = Mathf.Max(8f, radius * 2f / Mathf.Max(1, maxCount) * 0.6f);
            foreach (var c in candidates)
            {
                bool tooClose = false;
                foreach (Vector3 q in picked) if ((q - c.p).sqrMagnitude < spacing * spacing) { tooClose = true; break; }
                if (tooClose) continue;
                picked.Add(c.p);
                if (picked.Count >= maxCount) break;
            }
            return picked;
        }

        /// <summary>Open water near a point, within a depth range.</summary>
        public List<Vector3> WaterPoints(Vector2 center, float minRadius, float maxRadius, float minDepth, float maxDepth, int count, System.Random rng)
        {
            var result = new List<Vector3>();
            for (int tries = 0; tries < count * 60 && result.Count < count; tries++)
            {
                float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                float r = Mathf.Lerp(minRadius, maxRadius, (float)rng.NextDouble());
                Vector2 p = center + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * r;
                float d = Depth(p.x, p.y);
                if (d >= minDepth && d <= maxDepth) result.Add(new Vector3(p.x, SeaLevel, p.y));
            }
            return result;
        }

        /// <summary>Nearest point of water (deeper than minDepth) to a position, searching outward.</summary>
        public bool NearestWater(Vector2 from, float minDepth, float maxRadius, out Vector3 point, out Vector2 seaward)
        {
            for (float r = 2f; r <= maxRadius; r += 2f)
            {
                int steps = Mathf.Max(12, (int)(r * 0.8f));
                for (int i = 0; i < steps; i++)
                {
                    float a = i * Mathf.PI * 2f / steps;
                    var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    Vector2 p = from + dir * r;
                    if (Depth(p.x, p.y) >= minDepth)
                    {
                        point = new Vector3(p.x, SeaLevel, p.y);
                        seaward = dir;
                        return true;
                    }
                }
            }
            point = default;
            seaward = Vector2.up;
            return false;
        }
    }
}
