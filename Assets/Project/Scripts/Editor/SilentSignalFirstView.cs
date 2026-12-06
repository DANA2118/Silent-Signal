#if SILENT_SIGNAL_LEGACY_TOOLS
// Legacy one-time tool. Switched off because IslandSurvivalEpisode relies on fixed island positions.
// To use it again, add SILENT_SIGNAL_LEGACY_TOOLS to Player Settings > Scripting Define Symbols.
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SilentSignal.EditorTools
{
    /// <summary>One click for the Chapter 1 first view: water ripples, fog, a good wake-up spot (facing the tower,
    /// away from the scan's cut edges), the shore props, the waking-up intro, and a walk limit.
    /// Safe to run again: it replaces its own Props, IslandLimit and spawn.</summary>
    public static class SilentSignalFirstView
    {
        const string Root = "Assets/Project";

        class P { public string key; public float size, right, fwd, yaw; }

        // right/fwd are metres from the spawn point (fwd = the way he looks). size = longest side in metres.
        static readonly P[] Layout =
        {
            new P { key = "driftwood",    size = 3f,    right =  4.5f, fwd =  8f,  yaw = 20f },
            new P { key = "wooden_crate", size = 1f,    right = -5f,   fwd =  9f,  yaw = 15f },
            new P { key = "wooden_crate", size = 1f,    right = -6.3f, fwd =  9.7f,yaw = 48f },
            new P { key = "lifebuoy",     size = 0.75f, right = -2.5f, fwd =  4f,  yaw = 0f  },
            new P { key = "fishingboat",  size = 4.5f,  right = 13f,   fwd = 15f,  yaw = 35f },
            new P { key = "small_wreck",  size = 7f,    right = -17f,  fwd = 26f,  yaw = -30f },
            new P { key = "stranded",     size = 9f,    right = 24f,   fwd = 40f,  yaw = 70f },
        };

        // ------------------------------------------------------------ helpers
        static GameObject FindInScenes(string name)
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
                foreach (GameObject root in SceneManager.GetSceneAt(i).GetRootGameObjects())
                    foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                        if (t.name == name) return t.gameObject;
            return null;
        }

        static Bounds Measure(GameObject go)
        {
            Bounds b = new Bounds(go.transform.position, Vector3.zero);
            bool first = true;
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled) continue;
                if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
            }
            return b;
        }

        static GameObject FindModel(string key)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { Root + "/Prefabs/Environment", Root + "/Prefabs/Shared" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(p).ToLowerInvariant().Contains(key))
                    return AssetDatabase.LoadAssetAtPath<GameObject>(p);
            }
            foreach (string guid in AssetDatabase.FindAssets("t:GameObject", new[] { Root + "/Art/Models" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                string ext = Path.GetExtension(p).ToLowerInvariant();
                if ((ext == ".glb" || ext == ".gltf") && Path.GetFileNameWithoutExtension(p).ToLowerInvariant().Contains(key))
                    return AssetDatabase.LoadAssetAtPath<GameObject>(p);
            }
            return null;
        }

        static bool GroundAt(Transform island, float x, float z, float topY, out float y, out Vector3 normal)
        {
            y = 0f; normal = Vector3.up;
            bool found = false;
            float best = float.NegativeInfinity;
            foreach (RaycastHit h in Physics.RaycastAll(new Vector3(x, topY, z), Vector3.down, 3000f))
                if (h.collider.transform.IsChildOf(island) && h.point.y > best)
                {
                    best = h.point.y; y = h.point.y; normal = h.normal; found = true;
                }
            return found;
        }

        // ------------------------------------------------------------ main
        [MenuItem("Silent Signal/Island/10 - Build First View (spawn, props, intro, limits)", false, 110)]
        static void Build()
        {
            GameObject islandGo = FindInScenes("Island");
            GameObject seaGo = FindInScenes("Sea");
            GameObject towerGo = FindInScenes("Tower");
            GameObject holder = FindInScenes("MODELS_GO_HERE");
            ChapterAtmosphere atm = Object.FindAnyObjectByType<ChapterAtmosphere>();
            PlayerSpawn spawn = Object.FindAnyObjectByType<PlayerSpawn>();
            if (islandGo == null || seaGo == null || towerGo == null || holder == null || atm == null || spawn == null)
            {
                EditorUtility.DisplayDialog("Silent Signal", "Open Chapter 1 (all four layers) with Island, Sea and Tower in place first.", "OK");
                return;
            }
            Transform island = islandGo.transform;
            var report = new StringBuilder("[SilentSignal] First view\n");

            // 1) water look + thinner fog
            SilentSignalWorldPolish.ApplyWater();
            atm.fogDensity = 0.002f;
            atm.Apply();
            EditorUtility.SetDirty(atm);

            // 2) sample the island ground
            Physics.SyncTransforms();
            float seaY = seaGo.transform.position.y;
            Bounds ib = Measure(islandGo);
            const int N = 110;
            float cell = Mathf.Max(ib.size.x, ib.size.z) / N;
            float minX = ib.center.x - N * cell * 0.5f, minZ = ib.center.z - N * cell * 0.5f;
            float topY = ib.max.y + 50f;

            var has = new bool[N * N];
            var gy = new float[N * N];
            var nrm = new Vector3[N * N];
            for (int j = 0; j < N; j++)
                for (int i = 0; i < N; i++)
                {
                    float y; Vector3 nn;
                    if (GroundAt(island, minX + (i + 0.5f) * cell, minZ + (j + 0.5f) * cell, topY, out y, out nn))
                    { has[j * N + i] = true; gy[j * N + i] = y; nrm[j * N + i] = nn; }
                }

            // walkable = above (almost) the waterline and at least ~3 cells away from the scan's edge
            const int R = 2;
            var allowed = new bool[N * N];
            int allowedCount = 0;
            for (int j = 0; j < N; j++)
                for (int i = 0; i < N; i++)
                {
                    int idx = j * N + i;
                    if (!has[idx] || gy[idx] < seaY - 0.45f) continue;
                    bool ok = true;
                    for (int dj = -R; dj <= R && ok; dj++)
                        for (int di = -R; di <= R; di++)
                        {
                            int a = i + di, b = j + dj;
                            if (a < 0 || b < 0 || a >= N || b >= N || !has[b * N + a]) { ok = false; break; }
                        }
                    if (ok) { allowed[idx] = true; allowedCount++; }
                }
            if (allowedCount == 0) { EditorUtility.DisplayDialog("Silent Signal", "Found no walkable ground. Is the island above the sea and does it have colliders?", "OK"); return; }
            float hMin = float.MaxValue, hMax = float.MinValue;
            for (int q = 0; q < N * N; q++) if (allowed[q]) { hMin = Mathf.Min(hMin, gy[q] - seaY); hMax = Mathf.Max(hMax, gy[q] - seaY); }
            report.AppendLine("  walkable ground is " + hMin.ToString("0.0") + " to " + hMax.ToString("0.0") + " m above the sea");
            report.AppendLine("  walkable cells: " + allowedCount + " of " + N * N + " (cell " + cell.ToString("0.0") + " m)");

            System.Func<float, float, bool> okAt = (x, z) =>
            {
                int i = Mathf.FloorToInt((x - minX) / cell), j = Mathf.FloorToInt((z - minZ) / cell);
                return i >= 0 && j >= 0 && i < N && j < N && allowed[j * N + i];
            };

            // 3) pick the wake-up spot
            Bounds tb = Measure(towerGo);
            Vector3 tc = tb.center;
            float bestScore = float.NegativeInfinity;
            Vector3 bestPos = Vector3.zero;
            float bestYaw = 0f;
            bool bestLos = false;
            for (int pass = 0; pass < 4 && bestScore == float.NegativeInfinity; pass++)
            {
                float maxH = pass == 0 ? 3f : (pass == 1 ? 10f : (pass == 2 ? 30f : 1000f));
                for (int j = 0; j < N; j++)
                    for (int i = 0; i < N; i++)
                    {
                        int idx = j * N + i;
                        if (!allowed[idx]) continue;
                        float h = gy[idx] - seaY;
                        if (h < 0.4f || h > maxH) continue;
                        if (pass == 0 && nrm[idx].y < 0.92f) continue;
                        float x = minX + (i + 0.5f) * cell, z = minZ + (j + 0.5f) * cell;
                        float dx = tc.x - x, dz = tc.z - z;
                        float d = Mathf.Sqrt(dx * dx + dz * dz);
                        if (d < (pass < 3 ? 45f : 12f)) continue;
                        float yaw = Mathf.Atan2(dx, dz) * Mathf.Rad2Deg;
                        float fx = x + Mathf.Sin(yaw * Mathf.Deg2Rad) * 20f, fz = z + Mathf.Cos(yaw * Mathf.Deg2Rad) * 20f;
                        bool fwdOk = okAt(fx, fz);
                        RaycastHit hit;
                        bool los = true;
                        if (Physics.Linecast(new Vector3(x, gy[idx] + 1.7f, z), tc, out hit) && hit.collider.transform.IsChildOf(island)) los = false;
                        float score = (los ? 40f : 0f) + (fwdOk ? 20f : 0f) - Mathf.Abs(d - 110f) * 0.15f - h * 3f;
                        if (score > bestScore) { bestScore = score; bestPos = new Vector3(x, gy[idx], z); bestYaw = yaw; bestLos = los; }
                    }
            }
            if (bestScore == float.NegativeInfinity) { EditorUtility.DisplayDialog("Silent Signal", "No good spawn spot found.\nWalkable ground is " + hMin.ToString("0.0") + " to " + hMax.ToString("0.0") + " m above the sea.\nTell me these numbers, or place it by hand with Island > 2.", "OK"); return; }

            Undo.RecordObject(spawn.transform, "First view spawn");
            spawn.transform.position = bestPos + Vector3.up * 0.05f;
            spawn.transform.rotation = Quaternion.Euler(0f, bestYaw, 0f);
            report.AppendLine("  spawn at " + bestPos.ToString("0.0") + ", facing the tower" + (bestLos ? "" : " (view partly blocked by terrain)"));

            // 4) props
            Transform old = holder.transform.Find("Props");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var props = new GameObject("Props").transform;
            props.SetParent(holder.transform, false);

            float sy = Mathf.Sin(bestYaw * Mathf.Deg2Rad), cy = Mathf.Cos(bestYaw * Mathf.Deg2Rad);
            Vector3 fwd = new Vector3(sy, 0f, cy), right = new Vector3(cy, 0f, -sy);
            var skipped = new List<string>();
            foreach (P pr in Layout)
            {
                GameObject prefab = FindModel(pr.key);
                if (prefab == null) { skipped.Add(pr.key + " (file not found)"); continue; }

                Vector3 target = bestPos + fwd * pr.fwd + right * pr.right;
                bool placed = false; float gyv = 0f, tx = 0f, tz = 0f;
                for (int k = 0; k < 12 && !placed; k++)
                {
                    float ang = k * 60f * Mathf.Deg2Rad, rad = k == 0 ? 0f : 2f + k * 0.6f;
                    tx = target.x + Mathf.Cos(ang) * rad; tz = target.z + Mathf.Sin(ang) * rad;
                    Vector3 nn;
                    if (GroundAt(island, tx, tz, topY, out gyv, out nn) && gyv > seaY + 0.15f && nn.y > 0.7f && okAt(tx, tz)) placed = true;
                }
                if (!placed) { skipped.Add(pr.key + " (no flat dry ground nearby)"); continue; }

                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, holder.scene);
                inst.transform.SetParent(props, false);
                inst.name = pr.key;
                inst.transform.position = Vector3.zero;
                inst.transform.rotation = Quaternion.identity;

                // hide a big flat scanned ground sheet, if the model has one as a separate mesh
                Renderer[] rends = inst.GetComponentsInChildren<Renderer>();
                int hidden = 0;
                if (rends.Length > 1)
                {
                    Bounds b0 = Measure(inst);
                    float foot = Mathf.Max(b0.size.x, b0.size.z);
                    foreach (Renderer r in rends)
                    {
                        Vector3 sz = r.bounds.size;
                        float wide = Mathf.Max(sz.x, sz.z);
                        if (sz.y < 0.12f * wide && wide > 0.5f * foot && pr.key != "lifebuoy")
                        {
                            r.enabled = false;
                            Collider cc = r.GetComponent<Collider>();
                            if (cc != null) cc.enabled = false;
                            hidden++;
                        }
                    }
                }

                Bounds b = Measure(inst);
                float longest = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                if (longest > 0.0001f) inst.transform.localScale *= pr.size / longest;
                b = Measure(inst);

                if (inst.GetComponentsInChildren<Collider>().Length == 0)
                {
                    float s = inst.transform.lossyScale.x;
                    var box = inst.AddComponent<BoxCollider>();
                    box.center = inst.transform.InverseTransformPoint(b.center);
                    box.size = b.size / Mathf.Max(s, 0.0001f);
                }

                // a flat sheet standing on its edge: lay it down (smallest side becomes vertical)
                Quaternion baseRot = Quaternion.identity;
                float dx0 = b.size.x, dy0 = b.size.y, dz0 = b.size.z;
                float mn = Mathf.Min(dx0, Mathf.Min(dy0, dz0));
                float mid = dx0 + dy0 + dz0 - mn - Mathf.Max(dx0, Mathf.Max(dy0, dz0));
                bool laid = false;
                if (pr.key != "wooden_crate" && mn < 0.2f * mid && dy0 > mn + 0.0001f)
                {
                    baseRot = dx0 <= dz0 ? Quaternion.Euler(0f, 0f, 90f) : Quaternion.Euler(90f, 0f, 0f);
                    laid = true;
                }

                inst.transform.rotation = Quaternion.Euler(0f, pr.yaw + bestYaw, 0f) * baseRot;
                b = Measure(inst);

                // lowest ground under the footprint, so the prop never hovers on a slope (higher ground just covers its edge)
                float low = gyv;
                float[] ox = { -0.35f, 0.35f, -0.35f, 0.35f }, oz = { -0.35f, -0.35f, 0.35f, 0.35f };
                for (int q = 0; q < 4; q++)
                {
                    float yy; Vector3 n2;
                    if (GroundAt(island, tx + ox[q] * b.size.x, tz + oz[q] * b.size.z, topY, out yy, out n2)) low = Mathf.Min(low, yy);
                }
                inst.transform.position = new Vector3(tx - b.center.x, low - b.min.y - 0.02f, tz - b.center.z);
                b = Measure(inst);
                report.AppendLine("    " + pr.key + ": " + b.size.x.ToString("0.0") + " x " + b.size.y.ToString("0.0") + " x " + b.size.z.ToString("0.0") +
                    " m" + (hidden > 0 ? ", hid " + hidden + " flat sheet(s)" : "") + (laid ? ", laid flat" : ""));
            }
            report.AppendLine("  props placed: " + props.childCount + (skipped.Count > 0 ? "   skipped: " + string.Join(", ", skipped) : ""));

            // 5) walk limit
            GameObject limitGo = FindInScenes("IslandLimit");
            if (limitGo != null) Object.DestroyImmediate(limitGo);
            limitGo = new GameObject("IslandLimit");
            SceneManager.MoveGameObjectToScene(limitGo, holder.scene);
            var lim = limitGo.AddComponent<IslandLimit>();
            lim.minX = minX; lim.minZ = minZ; lim.cell = cell; lim.n = N; lim.allowed = allowed;

            // 6) waking-up intro
            if (Object.FindAnyObjectByType<WakeUpIntro>() == null)
            {
                var intro = new GameObject("WakeUpIntro");
                SceneManager.MoveGameObjectToScene(intro, holder.scene);
                intro.AddComponent<WakeUpIntro>();
            }

            Physics.SyncTransforms();
            for (int i = 0; i < SceneManager.sceneCount; i++) EditorSceneManager.MarkSceneDirty(SceneManager.GetSceneAt(i));
            EditorSceneManager.SaveOpenScenes();
            Debug.Log(report.ToString());
            EditorUtility.DisplayDialog("Silent Signal", "First view built and scenes saved.\nPress Play: black screen, two blinks, then he rises and looks at the tower.\nSee the Console for the report.", "OK");
        }

        [MenuItem("Silent Signal/Island/11 - Remove Props (clean first view)", false, 111)]
        static void RemoveProps()
        {
            GameObject holder = FindInScenes("MODELS_GO_HERE");
            Transform p = holder != null ? holder.transform.Find("Props") : null;
            if (p == null) { EditorUtility.DisplayDialog("Silent Signal", "There is no 'Props' object to remove.", "OK"); return; }
            Object.DestroyImmediate(p.gameObject);
            for (int i = 0; i < SceneManager.sceneCount; i++) EditorSceneManager.MarkSceneDirty(SceneManager.GetSceneAt(i));
            EditorSceneManager.SaveOpenScenes();
            Debug.Log("[SilentSignal] Props removed. The spawn, intro and walk limit are kept.");
        }
    }
}
#endif
