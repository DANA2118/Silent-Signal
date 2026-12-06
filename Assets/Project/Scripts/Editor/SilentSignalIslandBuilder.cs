#if SILENT_SIGNAL_LEGACY_TOOLS
// Legacy one-time tool. Switched off because IslandSurvivalEpisode relies on fixed island positions.
// To use it again, add SILENT_SIGNAL_LEGACY_TOOLS to Player Settings > Scripting Define Symbols.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace SilentSignal.EditorTools
{
    /// <summary>Builds the Chapter 1 world from the Drake's Island scan:
    /// island at real scale, sea, dawn sky, fog, post-processing, radio tower on the summit, first spawn point.
    /// Plus small tools to place the spawn point and props by aiming the Scene view. Menu: Silent Signal > Island.</summary>
    public static class SilentSignalIslandBuilder
    {
        const string Root = "Assets/Project";

        // The real island is about 400 m long; the scan also includes some sea around it.
        const float IslandLongestSide = 500f;
        const float TowerHeight = 40f;

        // ------------------------------------------------------------ helpers
        static void Dialog(string msg) { EditorUtility.DisplayDialog("Silent Signal", msg, "OK"); }

        static GameObject FindPrefab(string key)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { Root + "/Prefabs/Environment", Root + "/Prefabs/Shared" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(p).ToLowerInvariant().Contains(key))
                    return AssetDatabase.LoadAssetAtPath<GameObject>(p);
            }
            return null;
        }

        static GameObject FindRoot(Scene sc, string name)
        {
            foreach (GameObject go in sc.GetRootGameObjects()) if (go.name == name) return go;
            return null;
        }

        static Bounds Measure(GameObject go)
        {
            Renderer[] rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            Bounds b = rs[0].bounds;
            foreach (Renderer r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        static Scene OpenChapter1()
        {
            string dir = Root + "/Scenes/Chapters/Ch01_";
            EditorSceneManager.OpenScene(dir + "Root.unity", OpenSceneMode.Single);
            Scene env = default(Scene);
            foreach (string layer in new[] { "Env", "Logic", "Puzzle" })
            {
                Scene s = EditorSceneManager.OpenScene(dir + layer + ".unity", OpenSceneMode.Additive);
                if (layer == "Env") env = s;
            }
            SceneManager.SetActiveScene(env);
            return env;
        }

        static Material LitMaterial(string name, Color color, float smoothness)
        {
            string path = Root + "/Art/Materials/" + name + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            Shader sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) sh = Shader.Find("Standard");
            m = new Material(sh);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static Material DawnSky()
        {
            string path = Root + "/Art/Materials/Sky_Dawn.mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            Shader sh = Shader.Find("Skybox/Procedural");
            if (sh == null) return null;
            m = new Material(sh);
            m.SetFloat("_SunSize", 0.05f);
            m.SetFloat("_SunSizeConvergence", 5f);
            m.SetFloat("_AtmosphereThickness", 1.35f);
            m.SetColor("_SkyTint", new Color(0.55f, 0.6f, 0.78f));
            m.SetColor("_GroundColor", new Color(0.35f, 0.38f, 0.42f));
            m.SetFloat("_Exposure", 1.1f);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static VolumeProfile DawnProfile()
        {
            string path = Root + "/Settings/PostFX_Dawn.asset";
            VolumeProfile existing = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (existing != null) return existing;

            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(p, path);

            var bloom = p.Add<Bloom>(true);
            bloom.threshold.Override(0.95f);
            bloom.intensity.Override(0.35f);

            var tone = p.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);

            var vig = p.Add<Vignette>(true);
            vig.intensity.Override(0.28f);
            vig.smoothness.Override(0.45f);

            var col = p.Add<ColorAdjustments>(true);
            col.postExposure.Override(0.1f);
            col.contrast.Override(10f);
            col.saturation.Override(-6f);

            foreach (VolumeComponent c in p.components) AssetDatabase.AddObjectToAsset(c, p);
            EditorUtility.SetDirty(p);
            AssetDatabase.SaveAssets();
            return p;
        }

        static void EnablePostFxOnPlayerPrefab()
        {
            string path = Root + "/Prefabs/Shared/Player.prefab";
            if (!File.Exists(path)) return;
            GameObject c = PrefabUtility.LoadPrefabContents(path);
            try
            {
                Camera cam = c.GetComponentInChildren<Camera>();
                if (cam != null)
                {
                    cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
                    PrefabUtility.SaveAsPrefabAsset(c, path);
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(c); }
        }

        // Shoots a grid of rays down over the island and returns the surface points.
        static List<RaycastHit> SampleSurface(Bounds b, int n)
        {
            var hits = new List<RaycastHit>();
            Physics.SyncTransforms();
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                {
                    float x = Mathf.Lerp(b.min.x, b.max.x, i / (n - 1f));
                    float z = Mathf.Lerp(b.min.z, b.max.z, j / (n - 1f));
                    RaycastHit hit;
                    if (Physics.Raycast(new Vector3(x, b.max.y + 50f, z), Vector3.down, out hit, b.size.y + 200f))
                        hits.Add(hit);
                }
            return hits;
        }

        // ------------------------------------------------------------ 1: build chapter 1
        [MenuItem("Silent Signal/Island/1 - Build Chapter 1 Environment", false, 100)]
        public static void BuildChapter1()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            GameObject islandPrefab = FindPrefab("env_drake");
            if (islandPrefab == null) { Dialog("Island prefab not found (Prefabs/Environment/Env_drakes_island...). Run Setup > 3 - Rebuild Model Prefabs first."); return; }

            Scene env = OpenChapter1();
            GameObject holder = FindRoot(env, "MODELS_GO_HERE");
            if (holder == null) holder = new GameObject("MODELS_GO_HERE");
            if (holder.transform.Find("Island") != null)
            {
                Dialog("The island is already placed in Ch01_Env. To rebuild, delete 'Island', 'Sea', 'Tower' and 'PostFX_Dawn' first.");
                return;
            }

            foreach (GameObject go in env.GetRootGameObjects())
                if (go.name == "Ground_Placeholder" || go.name == "Tower_Landmark_Placeholder") Object.DestroyImmediate(go);

            // --- island at real scale, bottom at y = 0, centred
            var island = (GameObject)PrefabUtility.InstantiatePrefab(islandPrefab, env);
            island.name = "Island";
            island.transform.SetParent(holder.transform, false);
            island.transform.position = Vector3.zero;
            island.transform.rotation = Quaternion.identity;
            Bounds b = Measure(island);
            float f = IslandLongestSide / Mathf.Max(b.size.x, b.size.z);
            island.transform.localScale = island.transform.localScale * f;
            b = Measure(island);
            island.transform.position = new Vector3(-b.center.x, -b.min.y, -b.center.z);
            b = Measure(island);

            // --- surface heights -> sea level guess
            List<RaycastHit> hits = SampleSurface(b, 70);
            if (hits.Count == 0) { Dialog("The island has no colliders, so I can't find the ground. Check Prefabs/Environment/Env_drakes... has MeshColliders."); return; }
            List<float> ys = hits.Select(h => h.point.y).OrderBy(y => y).ToList();
            float seaY = ys[(int)(ys.Count * 0.25f)] + 0.4f;
            Debug.Log("[SilentSignal] Island size " + b.size.x.ToString("0") + " x " + b.size.y.ToString("0") + " x " + b.size.z.ToString("0") +
                " m. Surface heights: lowest " + ys[0].ToString("0.0") + ", median " + ys[ys.Count / 2].ToString("0.0") +
                ", highest " + ys[ys.Count - 1].ToString("0.0") + ". Sea level set to " + seaY.ToString("0.0") + " (move 'Sea' up/down to taste).");

            // --- sea
            var sea = GameObject.CreatePrimitive(PrimitiveType.Plane);
            sea.name = "Sea";
            sea.transform.position = new Vector3(0f, seaY, 0f);
            sea.transform.localScale = new Vector3(600f, 1f, 600f);
            Object.DestroyImmediate(sea.GetComponent<Collider>());
            sea.GetComponent<Renderer>().sharedMaterial = LitMaterial("M_Sea", new Color(0.10f, 0.19f, 0.26f), 0.96f);
            sea.AddComponent<SeaBoundary>();

            // --- tower on the highest point
            RaycastHit top = hits.OrderByDescending(h => h.point.y).First();
            Vector3 summit = top.point;
            GameObject towerPrefab = FindPrefab("bld_radio");
            if (towerPrefab != null)
            {
                var tower = (GameObject)PrefabUtility.InstantiatePrefab(towerPrefab, env);
                tower.name = "Tower";
                tower.transform.SetParent(holder.transform, false);
                tower.transform.position = Vector3.zero;
                Bounds tb = Measure(tower);
                if (tb.size.y > 0.01f) tower.transform.localScale = tower.transform.localScale * (TowerHeight / tb.size.y);
                tb = Measure(tower);
                tower.transform.position = new Vector3(summit.x - tb.center.x, summit.y - tb.min.y - 0.2f, summit.z - tb.center.z);
            }

            // --- dawn atmosphere
            ChapterAtmosphere atm = Object.FindAnyObjectByType<ChapterAtmosphere>();
            if (atm != null)
            {
                atm.solidSky = false;
                atm.sunColor = new Color(1f, 0.72f, 0.52f);
                atm.sunIntensity = 1.1f;
                atm.sunEuler = new Vector3(9f, -70f, 0f);
                atm.fogColor = new Color(0.66f, 0.70f, 0.78f);
                atm.fogDensity = 0.0042f;
                atm.ambient = new Color(0.38f, 0.42f, 0.52f);
                Material sky = DawnSky();
                if (sky != null) RenderSettings.skybox = sky;
                atm.Apply();
                DynamicGI.UpdateEnvironment();
            }

            // --- post-processing
            var volGo = new GameObject("PostFX_Dawn");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = DawnProfile();
            EnablePostFxOnPlayerPrefab();

            // --- first spawn: a gentle spot just above the waterline closest to the island centre, facing the tower
            PlayerSpawn sp = Object.FindAnyObjectByType<PlayerSpawn>();
            if (sp != null)
            {
                Vector3 best = new Vector3(b.center.x, summit.y, b.center.z);
                float bestDist = float.MaxValue;
                foreach (RaycastHit h in hits)
                {
                    if (h.point.y < seaY + 0.25f || h.point.y > seaY + 1.2f || h.normal.y < 0.85f) continue;
                    float d = new Vector2(h.point.x - b.center.x, h.point.z - b.center.z).magnitude;
                    if (d < bestDist) { bestDist = d; best = h.point; }
                }
                sp.transform.position = best + Vector3.up * 0.05f;
                float yaw = Mathf.Atan2(summit.x - best.x, summit.z - best.z) * Mathf.Rad2Deg;
                sp.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            }

            // --- hide the old placeholder gameplay boxes (interactions come later)
            Scene logic = SceneManager.GetSceneByName("Ch01_Logic");
            if (logic.isLoaded)
                foreach (GameObject go in logic.GetRootGameObjects())
                    if (go.name.StartsWith("Pickup_") || go.name == "ChapterExit_Trigger") go.SetActive(false);

            EditorSceneManager.SaveOpenScenes();
            Selection.activeGameObject = island;
            if (SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.FrameSelected();

            Dialog("Chapter 1 world built.\n\nNext:\n1. Press Play to see the first view.\n2. Move 'Sea' up/down until the water meets the sand naturally.\n3. Use Island > 2 to place the spawn exactly where you want.\n\nSee the Console for the measured size and heights.");
        }

        // ------------------------------------------------------------ Scene-view aiming tools
        static bool SceneViewHit(out RaycastHit hit, out float yaw)
        {
            hit = default(RaycastHit);
            yaw = 0f;
            SceneView sv = SceneView.lastActiveSceneView;
            if (sv == null) { Dialog("Open a Scene view window first."); return false; }
            Transform t = sv.camera.transform;
            yaw = t.eulerAngles.y;
            Physics.SyncTransforms();
            return Physics.Raycast(t.position, t.forward, out hit, 5000f);
        }

        [MenuItem("Silent Signal/Island/2 - Place Player Spawn At Scene View Target", false, 102)]
        static void PlaceSpawn()
        {
            RaycastHit hit; float yaw;
            if (!SceneViewHit(out hit, out yaw)) { Dialog("Nothing under the centre of the Scene view. Aim at the ground."); return; }
            PlayerSpawn sp = Object.FindAnyObjectByType<PlayerSpawn>();
            if (sp == null) { Dialog("No PlayerSpawn found. Use Silent Signal > Open Chapter > 1 Beach first."); return; }
            Undo.RecordObject(sp.transform, "Move player spawn");
            sp.transform.position = hit.point + Vector3.up * 0.05f;
            sp.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            EditorSceneManager.MarkSceneDirty(sp.gameObject.scene);
            Debug.Log("[SilentSignal] Spawn moved. He now stands where you aimed, looking the way the Scene view looks.");
        }

        [MenuItem("Silent Signal/Island/3 - Place Selected Prefab At Scene View Target", false, 103)]
        static void PlaceSelected()
        {
            GameObject prefab = Selection.activeObject as GameObject;
            if (prefab == null || !PrefabUtility.IsPartOfPrefabAsset(prefab))
            {
                Dialog("In the Project window, click a prefab first (for example Prefabs/Environment/Prop_wooden...), then run this.");
                return;
            }
            RaycastHit hit; float yaw;
            if (!SceneViewHit(out hit, out yaw)) { Dialog("Nothing under the centre of the Scene view. Aim at the ground."); return; }

            Scene target = SceneManager.GetActiveScene();
            GameObject holder = FindRoot(target, "MODELS_GO_HERE");
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, target);
            if (holder != null) inst.transform.SetParent(holder.transform, true);
            inst.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            inst.transform.position = Vector3.zero;
            Bounds b = Measure(inst);
            inst.transform.position = new Vector3(hit.point.x - b.center.x, hit.point.y - b.min.y, hit.point.z - b.center.z);
            Undo.RegisterCreatedObjectUndo(inst, "Place prefab");
            Selection.activeGameObject = inst;
            EditorSceneManager.MarkSceneDirty(target);
        }

        [MenuItem("Silent Signal/Island/4 - Snap Selected To Ground", false, 104)]
        static void SnapSelected()
        {
            Physics.SyncTransforms();
            foreach (Transform t in Selection.transforms)
            {
                RaycastHit[] hits = Physics.RaycastAll(t.position + Vector3.up * 2f, Vector3.down, 500f);
                float bestY = float.NegativeInfinity;
                bool found = false;
                foreach (RaycastHit h in hits)
                {
                    if (h.transform.IsChildOf(t)) continue;
                    if (h.point.y > bestY) { bestY = h.point.y; found = true; }
                }
                if (!found) continue;
                Undo.RecordObject(t, "Snap to ground");
                Bounds b = Measure(t.gameObject);
                float offset = b.size == Vector3.zero ? 0f : t.position.y - b.min.y;
                t.position = new Vector3(t.position.x, bestY + offset, t.position.z);
            }
        }
    }
}

#endif
