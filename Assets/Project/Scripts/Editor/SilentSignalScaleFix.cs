using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SilentSignal.EditorTools
{
    /// <summary>Rescales the model prefabs to real-world sizes (1 unit = 1 metre; the player is 1.8 m tall).
    /// Edit the numbers in Targets, then run Silent Signal > Setup > 4. Safe to run again: it measures first.</summary>
    public static class SilentSignalScaleFix
    {
        const string Root = "Assets/Project";

        class T
        {
            public string key;       // part of the prefab file name, lowercase
            public float meters;     // wanted size in metres
            public bool useHeight;   // true = measure height, false = measure the longest side
        }

        // ---- EDIT THESE NUMBERS ------------------------------------------------------------
        static readonly T[] Targets =
        {
            new T { key = "bld_radio",      meters = 40f,   useHeight = true  },  // communications tower
            new T { key = "char_giant",     meters = 4f,    useHeight = true  },  // Hollowback candidate
            new T { key = "env_bridge",     meters = 45f,   useHeight = false },
            new T { key = "env_cave",       meters = 40f,   useHeight = false },
            new T { key = "env_dae",        meters = 80f,   useHeight = false },  // forest diorama
            new T { key = "env_drake",      meters = 250f,  useHeight = false },  // island
            new T { key = "env_uma",        meters = 50f,   useHeight = false },  // sea cave
            new T { key = "plant_monster",  meters = 5f,    useHeight = true  },
            new T { key = "prop_hellraiser",meters = 0.35f, useHeight = false },  // puzzle box
            new T { key = "prop_riddle",    meters = 1.5f,  useHeight = false },
            new T { key = "prop_stranded",  meters = 9f,    useHeight = false },  // fishing boat
            new T { key = "prop_wooden",    meters = 1f,    useHeight = false },  // crate
            new T { key = "eq_map",         meters = 0.8f,  useHeight = false },
            new T { key = "eq_power",       meters = 2f,    useHeight = false },  // cable
            new T { key = "eq_tactical",    meters = 0.3f,  useHeight = false },  // headset
            new T { key = "eq_vintage",     meters = 0.4f,  useHeight = false },  // radio
        };
        // ------------------------------------------------------------------------------------

        static string[] PrefabFolders()
        {
            return new[] { Root + "/Prefabs/Environment", Root + "/Prefabs/Shared" };
        }

        static Bounds MeasureBounds(GameObject go, out bool ok)
        {
            Renderer[] rs = go.GetComponentsInChildren<Renderer>();
            ok = rs.Length > 0;
            if (!ok) return new Bounds();
            Bounds b = rs[0].bounds;
            foreach (Renderer r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        [MenuItem("Silent Signal/Setup/4 - Fix Prefab Scales", false, 4)]
        public static void FixScales()
        {
            var report = new StringBuilder("[SilentSignal] Scale fix report\n");
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", PrefabFolders()))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string name = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                T t = Targets.FirstOrDefault(x => name.Contains(x.key));
                if (t == null) continue;

                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    bool ok;
                    Bounds b = MeasureBounds(root, out ok);
                    if (!ok) { report.AppendLine("  NO MESH: " + name); continue; }

                    float cur = t.useHeight ? b.size.y : Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                    if (cur < 0.0001f) continue;
                    float f = t.meters / cur;
                    if (Mathf.Abs(f - 1f) < 0.02f) { report.AppendLine("  OK    " + name + " (" + cur.ToString("0.0") + " m)"); continue; }

                    root.transform.localScale = root.transform.localScale * f;
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    report.AppendLine("  SCALED " + name + ": " + cur.ToString("0.0") + " m -> " + t.meters.ToString("0.0") + " m (x" + f.ToString("0.000") + ")");
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
            AssetDatabase.SaveAssets();
            Debug.Log(report.ToString());
            EditorUtility.DisplayDialog("Silent Signal", "Prefab scales fixed. See the Console for the report.\nNext: Setup > 5 - Rebuild Showcase From Prefabs.", "OK");
        }

        [MenuItem("Silent Signal/Setup/5 - Rebuild Showcase From Prefabs", false, 5)]
        public static void RebuildShowcase()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string path = Root + "/Scenes/Sandbox/Sandbox_ModelShowcase.unity";
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = new Vector3(80f, 1f, 80f);

            // a 1.8 m reference cube so you can judge scale at a glance
            var player = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            player.name = "REFERENCE_Player_1.8m";
            player.transform.position = new Vector3(-4f, 0.9f, 0f);

            var report = new StringBuilder("[SilentSignal] Showcase (from prefabs), metres\n");
            string lastGroup = "";
            int row = -1;
            float cursorX = 0f;

            var paths = AssetDatabase.FindAssets("t:Prefab", PrefabFolders())
                .Select(g => AssetDatabase.GUIDToAssetPath(g))
                .Where(p => !Path.GetFileNameWithoutExtension(p).Equals("Player"))
                .OrderBy(p => Path.GetFileNameWithoutExtension(p).Split('_')[0])
                .ThenBy(p => p);

            foreach (string p in paths)
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                string nm = Path.GetFileNameWithoutExtension(p);
                string group = nm.Split('_')[0];
                if (group != lastGroup) { row++; cursorX = 0f; lastGroup = group; }

                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                inst.transform.position = Vector3.zero;
                bool ok;
                Bounds b = MeasureBounds(inst, out ok);
                if (!ok) { Object.DestroyImmediate(inst); continue; }

                inst.transform.position = new Vector3(cursorX - b.min.x + 2f, -b.min.y, row * 40f - b.center.z);
                string size = b.size.x.ToString("0.0") + " x " + b.size.y.ToString("0.0") + " x " + b.size.z.ToString("0.0");
                inst.name = nm + " (" + size + " m)";
                report.AppendLine("  " + nm + ": " + size);
                cursorX += b.size.x + 4f;
            }

            EditorSceneManager.SaveScene(scene, path);
            Debug.Log(report.ToString());
        }
    }
}