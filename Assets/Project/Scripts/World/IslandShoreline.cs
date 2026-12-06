using UnityEngine;
using UnityEngine.Rendering;

namespace SilentSignal.World
{
    /// <summary>Joins the island to the sea. The scan stops at its cropped edges, so this builds the ground it is
    /// missing from the ShoreMap: the beach running down into the water, the seabed under the shallows and
    /// rock faces under every edge, with a collider so the player can walk down the sand into the surf.
    /// It sits just under the scan everywhere the scan exists, so nothing the scan shows is covered.</summary>
    public class IslandShoreline : MonoBehaviour
    {
        Mesh mesh;
        Material material;

        void Start()
        {
            IslandAmbience a = IslandAmbience.Active;
            ShoreMap map = a.Shore;
            Shader shader = a.Settings.Find(a.Settings.shoreShader, "SilentSignal/Island Shore");
            if (shader == null) { enabled = false; return; }

            mesh = BuildMesh(map);
            material = new Material(shader) { name = "Island Shore (runtime)", hideFlags = HideFlags.DontSave };
            material.SetFloat("_SeaLevel", map.SeaLevel);

            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.On;
            gameObject.AddComponent<MeshCollider>().sharedMesh = mesh;

            ExtendIslandLimit(map);
        }

        static Mesh BuildMesh(ShoreMap map)
        {
            int res = map.Resolution;
            var verts = new Vector3[res * res];
            for (int z = 0; z < res; z++)
            for (int x = 0; x < res; x++)
            {
                Vector2 p = map.TexelPosition(x, z);
                verts[z * res + x] = new Vector3(p.x, map.Ground[z * res + x], p.y);
            }

            var tris = new System.Collections.Generic.List<int>(res * res * 2);
            for (int z = 0; z < res - 1; z++)
            for (int x = 0; x < res - 1; x++)
            {
                int i0 = z * res + x, i1 = i0 + 1, i2 = i0 + res, i3 = i2 + 1;
                // The scan covers this quad completely: nothing to add.
                if (map.Scanned[i0] && map.Scanned[i1] && map.Scanned[i2] && map.Scanned[i3]) continue;
                // Deep open water: the sea is opaque there, skip it.
                if (map.DepthAtTexel(x, z) > 30f && map.DepthAtTexel(x + 1, z) > 30f &&
                    map.DepthAtTexel(x, z + 1) > 30f && map.DepthAtTexel(x + 1, z + 1) > 30f) continue;
                tris.Add(i0); tris.Add(i2); tris.Add(i1);
                tris.Add(i1); tris.Add(i2); tris.Add(i3);
            }

            var m = new Mesh { name = "Island Shoreline", indexFormat = IndexFormat.UInt32, hideFlags = HideFlags.DontSave };
            m.SetVertices(verts);
            m.SetTriangles(tris, 0, true);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>The editor-baked walking limit stops short of the old cropped edges. Open it onto the new
        /// low beaches (land up to a few metres above the sea, and the first steps into the water), but never
        /// onto the tops of the cliffs.</summary>
        static void ExtendIslandLimit(ShoreMap map)
        {
            IslandLimit limit = FindAnyObjectByType<IslandLimit>();
            if (limit == null || limit.allowed == null || limit.allowed.Length != limit.n * limit.n) return;
            int opened = 0;
            for (int j = 0; j < limit.n; j++)
            for (int i = 0; i < limit.n; i++)
            {
                int k = j * limit.n + i;
                if (limit.allowed[k]) continue;
                float x = limit.minX + (i + 0.5f) * limit.cell;
                float z = limit.minZ + (j + 0.5f) * limit.cell;
                float d = map.Depth(x, z);
                if (d > -3.5f && d < 0.55f && NearAllowed(limit, i, j))
                {
                    limit.allowed[k] = true;
                    opened++;
                }
            }
            // A second pass lets the beach grow from the cells opened above.
            for (int pass = 0; pass < 12 && opened > 0; pass++)
            {
                int grew = 0;
                for (int j = 0; j < limit.n; j++)
                for (int i = 0; i < limit.n; i++)
                {
                    int k = j * limit.n + i;
                    if (limit.allowed[k]) continue;
                    float d = map.Depth(limit.minX + (i + 0.5f) * limit.cell, limit.minZ + (j + 0.5f) * limit.cell);
                    if (d > -3.5f && d < 0.55f && NearAllowed(limit, i, j)) { limit.allowed[k] = true; grew++; }
                }
                if (grew == 0) break;
            }
        }

        static bool NearAllowed(IslandLimit limit, int i, int j)
        {
            for (int dj = -1; dj <= 1; dj++)
            for (int di = -1; di <= 1; di++)
            {
                int x = i + di, y = j + dj;
                if (x < 0 || y < 0 || x >= limit.n || y >= limit.n) continue;
                if (limit.allowed[y * limit.n + x]) return true;
            }
            return false;
        }

        void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
            if (material != null) Destroy(material);
        }
    }
}
