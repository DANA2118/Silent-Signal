using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace SilentSignal.EditorTools
{
    /// <summary>Turns every imported nature/prop kit (Art/Models/Nature/*/id) into a game-ready prefab next to it:
    /// meshes are decimated to a triangle budget with Unity's mesh LOD generator (scanned Poly Haven assets come
    /// with 10-200k triangles each), get runtime mesh LODs, and multi-variant packs (rock sets, plant packs) have
    /// each variant moved to the origin so StoryKit can pick one. Run Link Story Art afterwards.</summary>
    public static class SilentSignalKitOptimiser
    {
        const string NatureRoot = "Assets/Project/Art/Models/Nature";

        /// <summary>Packs whose root children are alternative variants rather than parts of one object.</summary>
        static readonly HashSet<string> VariantPacks = new HashSet<string>
        {
            "rock_moss_set_01", "rock_moss_set_02", "fern_02", "shrub_02", "shrub_03", "shrub_04", "shrub_sorrel_01",
            "grass_bermuda_01", "weed_plant_02", "nettle_plant", "moss_01", "dry_branches_medium_01",
        };

        /// <summary>Per-mesh triangle budget; anything not listed gets Default.</summary>
        static readonly Dictionary<string, int> Budget = new Dictionary<string, int>
        {
            { "stone_01", 900 }, { "rock_07", 1200 }, { "rock_09", 900 }, { "lambis_shell", 1200 },
            { "rock_moss_set_01", 3500 }, { "rock_moss_set_02", 3500 }, { "boulder_01", 6000 },
            { "dead_tree_trunk", 6000 }, { "dead_tree_trunk_02", 8000 }, { "root_cluster_01", 9000 },
            { "tree_stump_01", 5000 }, { "tree_stump_02", 5000 },
            { "Lantern_01", 8000 }, { "vintage_radio_transceiver", 6000 }, { "caged_hanging_light", 4000 },
            { "metal_jerrycan", 4000 }, { "old_military_crate", 3000 }, { "portable_generator", 6000 },
            { "nettle_plant", 3000 }, { "shrub_02", 4000 }, { "shrub_04", 4000 }, { "shrub_03", 3000 },
            { "portable_searchlight", 4000 }, { "modular_electric_cables", 600 }, { "modular_industrial_pipes_01", 2500 },
        };
        const int Default = 3000;

        [MenuItem("Silent Signal/Story/Optimise Nature Kit")]
        public static string OptimiseAll()
        {
            var log = new System.Text.StringBuilder();
            foreach (string kit in AssetDatabase.GetSubFolders(NatureRoot))
            foreach (string folder in AssetDatabase.GetSubFolders(kit))
                log.AppendLine(Optimise(folder));
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            string s = log.ToString();
            Debug.Log("[KitOptimiser]\n" + s);
            return s;
        }

        public static string Optimise(string folder)
        {
            string id = Path.GetFileName(folder);
            GameObject source = null;
            foreach (string guid in AssetDatabase.FindAssets("t:GameObject", new[] { folder }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                string ext = Path.GetExtension(p).ToLowerInvariant();
                if (ext == ".gltf" || ext == ".glb" || ext == ".fbx") { source = AssetDatabase.LoadAssetAtPath<GameObject>(p); break; }
            }
            if (source == null) return id + ": no model";

            int budget = Budget.TryGetValue(id, out int b) ? b : Default;
            string meshAsset = $"{folder}/{id}_meshes.asset";
            AssetDatabase.DeleteAsset(meshAsset);
            bool created = false;

            GameObject copy = (GameObject)PrefabUtility.InstantiatePrefab(source);
            PrefabUtility.UnpackPrefabInstance(copy, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            copy.name = id;
            int before = 0, after = 0;
            var done = new Dictionary<Mesh, Mesh>();
            foreach (MeshFilter mf in copy.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh m = mf.sharedMesh;
                if (m == null) continue;
                before += Tris(m);
                if (!done.TryGetValue(m, out Mesh reduced))
                {
                    reduced = Reduce(m, budget);
                    reduced.name = m.name;
                    if (!created) { AssetDatabase.CreateAsset(reduced, meshAsset); created = true; }
                    else AssetDatabase.AddObjectToAsset(reduced, meshAsset);
                    done[m] = reduced;
                }
                mf.sharedMesh = reduced;
                after += Tris(reduced);
                if (mf.TryGetComponent(out MeshRenderer mr))
                {
                    mr.shadowCastingMode = ShadowCastingMode.On;
                    mr.meshLodSelectionBias = 0f;
                }
            }

            if (VariantPacks.Contains(id))
                foreach (Transform child in copy.transform)
                    child.localPosition = new Vector3(0f, child.localPosition.y, 0f);

            string prefabPath = $"{folder}/{id}.prefab";
            PrefabUtility.SaveAsPrefabAsset(copy, prefabPath);
            Object.DestroyImmediate(copy);
            return $"{id}: {before} -> {after} tris{(VariantPacks.Contains(id) ? " (variants)" : "")}";
        }

        static int Tris(Mesh m)
        {
            long n = 0;
            for (int s = 0; s < m.subMeshCount; s++) n += m.GetIndexCount(s);
            return (int)(n / 3);
        }

        /// <summary>Copy of m whose triangles are its first generated LOD within budget, with runtime LODs.</summary>
        static Mesh Reduce(Mesh source, int budget)
        {
            Mesh work = Object.Instantiate(source);
            if (Tris(work) > budget)
            {
                MeshLodUtility.GenerateMeshLods(work);
                int pick = work.lodCount - 1;
                for (int l = 0; l < work.lodCount; l++)
                {
                    long count = 0;
                    for (int s = 0; s < work.subMeshCount; s++) count += work.GetLod(s, l).indexCount;
                    if (count / 3 <= budget) { pick = l; break; }
                }
                Mesh outMesh = new Mesh { indexFormat = work.vertexCount > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                outMesh.SetVertices(work.vertices);
                if (work.normals.Length > 0) outMesh.SetNormals(work.normals);
                if (work.tangents.Length > 0) outMesh.SetTangents(work.tangents);
                if (work.colors.Length > 0) outMesh.SetColors(work.colors);
                var uv = new List<Vector2>();
                for (int ch = 0; ch < 4; ch++) { uv.Clear(); work.GetUVs(ch, uv); if (uv.Count > 0) outMesh.SetUVs(ch, uv); }
                outMesh.subMeshCount = work.subMeshCount;
                int[] buffer = ReadIndexBuffer(work);
                for (int s = 0; s < work.subMeshCount; s++)
                {
                    MeshLodRange r = work.GetLod(s, pick);
                    var tri = new int[r.indexCount];
                    int baseVertex = (int)work.GetBaseVertex(s);
                    for (int i = 0; i < tri.Length; i++) tri[i] = buffer[r.indexStart + i] + baseVertex;
                    outMesh.SetTriangles(tri, s, false);
                }
                outMesh.RecalculateBounds();
                Object.DestroyImmediate(work);
                work = outMesh;
            }
            if (Tris(work) > 300) MeshLodUtility.GenerateMeshLods(work, 4);
            return work;
        }

        /// <summary>The raw index buffer (all submeshes, all LOD ranges) of a readable mesh.</summary>
        static int[] ReadIndexBuffer(Mesh m)
        {
            using (Mesh.MeshDataArray data = Mesh.AcquireReadOnlyMeshData(m))
            {
                Mesh.MeshData md = data[0];
                int count = 0;
                // total index count = max end over all submeshes and lods
                for (int s = 0; s < m.subMeshCount; s++)
                    for (int l = 0; l < m.lodCount; l++)
                    {
                        MeshLodRange r = m.GetLod(s, l);
                        count = Mathf.Max(count, (int)(r.indexStart + r.indexCount));
                    }
                var result = new int[count];
                if (md.indexFormat == IndexFormat.UInt16)
                {
                    var a = md.GetIndexData<ushort>();
                    for (int i = 0; i < count && i < a.Length; i++) result[i] = a[i];
                }
                else
                {
                    var a = md.GetIndexData<int>();
                    for (int i = 0; i < count && i < a.Length; i++) result[i] = a[i];
                }
                return result;
            }
        }
    }
}
