#if SILENT_SIGNAL_LEGACY_TOOLS
// Legacy one-time tool. Switched off because IslandSurvivalEpisode relies on fixed island positions.
// To use it again, add SILENT_SIGNAL_LEGACY_TOOLS to Player Settings > Scripting Define Symbols.
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SilentSignal.EditorTools
{
    /// <summary>After you rotate the Island by hand: sinks it into the sea, centres it,
    /// puts the tower on its summit and the player spawn on the beach. Safe to run again.</summary>
    public static class SilentSignalIslandReseat
    {
        // How far the island's lowest point sits below the water line. Bigger = more of the island hidden.
        const float SinkBelowSea = 2.5f;

        static Bounds Measure(GameObject go)
        {
            Renderer[] rs = go.GetComponentsInChildren<Renderer>();
            Bounds b = rs[0].bounds;
            foreach (Renderer r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        static GameObject Find(string name)
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
                foreach (GameObject root in SceneManager.GetSceneAt(i).GetRootGameObjects())
                {
                    if (root.name == name) return root;
                    Transform t = root.transform.Find(name);
                    if (t != null) return t.gameObject;
                    foreach (Transform c in root.GetComponentsInChildren<Transform>(true))
                        if (c.name == name) return c.gameObject;
                }
            return null;
        }

        [MenuItem("Silent Signal/Island/5 - Re-seat Island, Tower And Spawn (after rotating)", false, 105)]
        static void Reseat()
        {
            GameObject island = Find("Island");
            GameObject sea = Find("Sea");
            GameObject tower = Find("Tower");
            if (island == null || sea == null)
            {
                EditorUtility.DisplayDialog("Silent Signal", "Open Chapter 1 (all four scenes) with Island and Sea in Ch01_Env first.", "OK");
                return;
            }

            // 1) sink + centre the island
            Undo.RecordObject(island.transform, "Reseat island");
            Bounds b = Measure(island);
            Vector3 p = island.transform.position;
            p.x += -b.center.x;
            p.z += -b.center.z;
            p.y += (sea.transform.position.y - SinkBelowSea) - b.min.y;
            island.transform.position = p;
            Physics.SyncTransforms();
            b = Measure(island);

            // 2) sample the surface ABOVE the water
            float seaY = sea.transform.position.y;
            var hits = new List<RaycastHit>();
            const int n = 80;
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                {
                    float x = Mathf.Lerp(b.min.x, b.max.x, i / (n - 1f));
                    float z = Mathf.Lerp(b.min.z, b.max.z, j / (n - 1f));
                    RaycastHit h;
                    if (Physics.Raycast(new Vector3(x, b.max.y + 50f, z), Vector3.down, out h, b.size.y + 200f)
                        && h.collider.transform.IsChildOf(island.transform))
                        hits.Add(h);
                }
            if (hits.Count == 0)
            {
                EditorUtility.DisplayDialog("Silent Signal", "No collider hit on the island. Does it have MeshColliders?", "OK");
                return;
            }
            RaycastHit top = hits.OrderByDescending(h => h.point.y).First();
            float landFrac = hits.Count(h => h.point.y > seaY) / (float)hits.Count;

            // 3) tower on the summit
            if (tower != null)
            {
                Undo.RecordObject(tower.transform, "Reseat tower");
                tower.transform.position = Vector3.zero;
                Bounds tb = Measure(tower);
                tower.transform.position = new Vector3(top.point.x - tb.center.x, top.point.y - tb.min.y - 0.2f, top.point.z - tb.center.z);
            }

            // 4) spawn: gentle ground just above the waterline, nearest the island centre
            PlayerSpawn sp = Object.FindAnyObjectByType<PlayerSpawn>();
            if (sp != null)
            {
                Vector3 best = top.point;
                float bestD = float.MaxValue;
                foreach (RaycastHit h in hits)
                {
                    if (h.point.y < seaY + 0.5f || h.point.y > seaY + 3f || h.normal.y < 0.85f) continue;
                    float d = new Vector2(h.point.x - b.center.x, h.point.z - b.center.z).magnitude;
                    if (d < bestD) { bestD = d; best = h.point; }
                }
                Undo.RecordObject(sp.transform, "Reseat spawn");
                sp.transform.position = best + Vector3.up * 0.05f;
                float yaw = Mathf.Atan2(top.point.x - best.x, top.point.z - best.z) * Mathf.Rad2Deg;
                sp.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            }

            for (int i = 0; i < SceneManager.sceneCount; i++) EditorSceneManager.MarkSceneDirty(SceneManager.GetSceneAt(i));
            Debug.Log("[SilentSignal] Reseat done. Island size " + b.size.x.ToString("0") + " x " + b.size.y.ToString("0") + " x " + b.size.z.ToString("0") +
                " m. Sea Y " + seaY.ToString("0.0") + ". Summit Y " + top.point.y.ToString("0.0") +
                ". " + (landFrac * 100f).ToString("0") + "% of the island is above water. If that is under ~40%, raise Island Y a little; if the sliced edges still show, lower it.");
            if (SceneView.lastActiveSceneView != null) { Selection.activeGameObject = island; SceneView.lastActiveSceneView.FrameSelected(); }
        }
    }
}

#endif
