#if SILENT_SIGNAL_LEGACY_TOOLS
// Legacy one-time tool. Switched off because IslandSurvivalEpisode relies on fixed island positions.
// To use it again, add SILENT_SIGNAL_LEGACY_TOOLS to Player Settings > Scripting Define Symbols.
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SilentSignal.EditorTools
{
    /// <summary>Replaces the 'Island' in the open Chapter 1 scene with the 8K prefab,
    /// keeping the position, rotation and size you already set. Then run Island > 5 (re-seat).</summary>
    public static class SilentSignalIslandSwap8K
    {
        const string Root = "Assets/Project";

        static Bounds Measure(GameObject go)
        {
            Renderer[] rs = go.GetComponentsInChildren<Renderer>();
            Bounds b = rs[0].bounds;
            foreach (Renderer r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        static GameObject Find8KPrefab()
        {
            // 1) a prefab made by Setup > 3
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { Root + "/Prefabs/Environment" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                string n = Path.GetFileNameWithoutExtension(p).ToLowerInvariant();
                if (n.Contains("drake") && n.Contains("8k")) return AssetDatabase.LoadAssetAtPath<GameObject>(p);
            }
            // 2) the imported glb itself, straight from Art/Models
            foreach (string guid in AssetDatabase.FindAssets("t:GameObject", new[] { Root + "/Art/Models" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                string n = Path.GetFileNameWithoutExtension(p).ToLowerInvariant();
                string ext = Path.GetExtension(p).ToLowerInvariant();
                if (n.Contains("drake") && n.Contains("8k") && (ext == ".glb" || ext == ".gltf"))
                    return AssetDatabase.LoadAssetAtPath<GameObject>(p);
            }
            return null;
        }

        [MenuItem("Silent Signal/Island/6 - Swap Island To 8K Version", false, 106)]
        static void Swap()
        {
            GameObject prefab = Find8KPrefab();
            if (prefab == null)
            {
                EditorUtility.DisplayDialog("Silent Signal",
                    "Could not find the 8K island under Assets/Project/Art/Models.\nIts file name must contain 'drake' and '8k' (for example drakes_island_in_plymouth_sound_uk_8k.glb).", "OK");
                return;
            }

            GameObject old = null;
            foreach (GameObject go in Resources.FindObjectsOfTypeAll<GameObject>())
                if (go.name == "Island" && go.scene.IsValid() && go.scene.isLoaded) { old = go; break; }
            if (old == null) { EditorUtility.DisplayDialog("Silent Signal", "No 'Island' in the open scenes. Open Chapter 1 (all layers) first.", "OK"); return; }

            Bounds ob = Measure(old);
            Transform parent = old.transform.parent;
            Scene scene = old.scene;

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            inst.name = "Island";
            if (parent != null) inst.transform.SetParent(parent, true);
            inst.transform.position = old.transform.position;
            inst.transform.rotation = old.transform.rotation;
            inst.transform.localScale = old.transform.localScale;

            Bounds nb = Measure(inst);
            float f = Mathf.Max(ob.size.x, ob.size.y, ob.size.z) / Mathf.Max(nb.size.x, nb.size.y, nb.size.z);
            if (Mathf.Abs(f - 1f) > 0.01f) inst.transform.localScale *= f;
            nb = Measure(inst);
            inst.transform.position += ob.center - nb.center;

            if (inst.GetComponentsInChildren<MeshCollider>().Length == 0)
                foreach (MeshFilter mf in inst.GetComponentsInChildren<MeshFilter>())
                    if (mf.sharedMesh != null && mf.GetComponent<MeshCollider>() == null)
                        mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
            int colliders = inst.GetComponentsInChildren<MeshCollider>().Length;
            Object.DestroyImmediate(old);
            Physics.SyncTransforms();
            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = inst;

            Debug.Log("[SilentSignal] Island swapped to 8K. Scale factor applied: " + f.ToString("0.000") + ". MeshColliders: " + colliders +
                (colliders == 0 ? "  (NONE: the player would fall through, tell me)" : "") +
                ". Now run Island > 5 - Re-seat.");
        }
    }
}
#endif
