using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SilentSignal.EditorTools
{
    /// <summary>One-click project basement. Menu: Silent Signal > Setup.
    /// Safe to re-run: existing scenes, prefabs and materials are never overwritten.</summary>
    public static class SilentSignalSetup
    {
        const string Root = "Assets/Project";

        // ---------------------------------------------------------------- data
        static readonly string[] FolderList =
        {
            "Art/Animation", "Art/Materials", "Art/Textures", "Art/VFX",
            "Art/Models/Buildings", "Art/Models/Characters", "Art/Models/Environment",
            "Art/Models/Equipment", "Art/Models/Plants", "Art/Models/Props",
            "Audio/Music", "Audio/SFX", "Audio/VO",
            "Prefabs/Shared", "Prefabs/Environment", "Prefabs/Chapters",
            "Scenes/Chapters", "Scenes/Sandbox", "Scenes/Menus",
            "Scripts/Core", "Scripts/Player", "Scripts/Creature", "Scripts/Hazards",
            "Scripts/Puzzles", "Scripts/UI", "Scripts/Audio", "Scripts/Editor",
            "UI/Fonts", "UI/Sprites", "Settings"
        };

        static readonly Dictionary<string, Color> MatColors = new Dictionary<string, Color>
        {
            { "M_PH_Ground", new Color(0.25f, 0.32f, 0.22f) },
            { "M_PH_Pickup", new Color(0.2f, 0.9f, 1f) },
            { "M_PH_Exit", new Color(1f, 0.55f, 0.1f) },
            { "M_PH_Puzzle", new Color(0.7f, 0.3f, 1f) },
            { "M_PH_Console", new Color(0.2f, 1f, 0.5f) },
            { "M_PH_Tower", new Color(0.55f, 0.55f, 0.6f) },
        };

        class PickupSpec { public ItemId item; public string label; public float x, z; }

        class Spec
        {
            public ChapterId id;
            public string title;
            public ObjectiveId objective;
            public Color sunColor; public float sunIntensity; public Vector3 sunEuler;
            public Color fog; public float fogDensity; public Color ambient;
            public ItemId requiredItem = ItemId.None;
            public string requiredPuzzle = "";
            public string blockedMsg = "";
            public string puzzleId = "", puzzleName = "";
            public ItemId puzzleReward = ItemId.None;
            public bool puzzleRestores;
            public ObjectiveId puzzleObjective = ObjectiveId.None;
            public List<PickupSpec> pickups = new List<PickupSpec>();
        }

        static PickupSpec P(ItemId item, string label, float x, float z)
        {
            return new PickupSpec { item = item, label = label, x = x, z = z };
        }

        static List<Spec> Specs()
        {
            var list = new List<Spec>();

            list.Add(new Spec
            {
                id = ChapterId.Beach, title = "Shipwreck Beach - Dawn", objective = ObjectiveId.FindRouteInland,
                sunColor = new Color(1f, 0.62f, 0.42f), sunIntensity = 0.9f, sunEuler = new Vector3(8, -60, 0),
                fog = new Color(0.62f, 0.66f, 0.78f), fogDensity = 0.012f, ambient = new Color(0.32f, 0.34f, 0.44f),
                requiredItem = ItemId.Receiver, blockedMsg = "Find the receiver before leaving the beach.",
                pickups = { P(ItemId.Flashlight, "Flashlight", 3, 8), P(ItemId.Receiver, "Damaged receiver", -3, 14) }
            });
            list.Add(new Spec
            {
                id = ChapterId.Camp, title = "Abandoned Field Camp - Morning", objective = ObjectiveId.FindMapPiece,
                sunColor = new Color(1f, 0.93f, 0.8f), sunIntensity = 1.1f, sunEuler = new Vector3(38, -40, 0),
                fog = new Color(0.72f, 0.8f, 0.82f), fogDensity = 0.006f, ambient = new Color(0.45f, 0.5f, 0.5f),
                requiredPuzzle = "camp_storage", blockedMsg = "The way is closed. Find the missing map section.",
                puzzleId = "camp_storage", puzzleName = "Field storage box", puzzleReward = ItemId.MapPiece1
            });
            list.Add(new Spec
            {
                id = ChapterId.Valley, title = "The Poisoned Valley - Afternoon", objective = ObjectiveId.CrossValley,
                sunColor = new Color(0.8f, 0.95f, 0.9f), sunIntensity = 1f, sunEuler = new Vector3(55, 20, 0),
                fog = new Color(0.35f, 0.6f, 0.55f), fogDensity = 0.02f, ambient = new Color(0.3f, 0.45f, 0.42f),
                requiredPuzzle = "valley_markers", blockedMsg = "The trail is flooded. Find the route markers.",
                puzzleId = "valley_markers", puzzleName = "Route marker board",
                pickups = { P(ItemId.ProtectiveGear, "Protective gear", 2, 6) }
            });
            list.Add(new Spec
            {
                id = ChapterId.Forest, title = "Something in the Forest - Late afternoon", objective = ObjectiveId.ReachLab,
                sunColor = new Color(1f, 0.68f, 0.38f), sunIntensity = 0.6f, sunEuler = new Vector3(20, 60, 0),
                fog = new Color(0.18f, 0.26f, 0.2f), fogDensity = 0.03f, ambient = new Color(0.18f, 0.24f, 0.2f),
                pickups = { P(ItemId.RadioComponent1, "Radio component (fuse)", 5, 25) }
            });
            list.Add(new Spec
            {
                id = ChapterId.Lab, title = "The Forgotten Research - Evening", objective = ObjectiveId.RecoverMapAndCard,
                sunColor = new Color(0.9f, 0.5f, 0.35f), sunIntensity = 0.45f, sunEuler = new Vector3(6, 100, 0),
                fog = new Color(0.26f, 0.2f, 0.3f), fogDensity = 0.015f, ambient = new Color(0.22f, 0.18f, 0.26f),
                requiredItem = ItemId.AccessCard, blockedMsg = "You need the base access card.",
                puzzleId = "lab_archive", puzzleName = "Archive terminal", puzzleReward = ItemId.AccessCard,
                pickups =
                {
                    P(ItemId.PowerReference, "Power-system reference", 3, 8),
                    P(ItemId.RadioComponent2, "Radio component (antenna part)", -4, 15),
                    P(ItemId.RadioComponent3, "Radio component (battery)", 6, 18)
                }
            });
            list.Add(new Spec
            {
                id = ChapterId.PowerStation, title = "Bringing the Island Back to Life - Dusk", objective = ObjectiveId.RestorePower,
                sunColor = new Color(0.5f, 0.4f, 0.75f), sunIntensity = 0.3f, sunEuler = new Vector3(3, 140, 0),
                fog = new Color(0.12f, 0.12f, 0.2f), fogDensity = 0.02f, ambient = new Color(0.12f, 0.12f, 0.2f),
                requiredPuzzle = "power_routing", blockedMsg = "Restore the power network first.",
                puzzleId = "power_routing", puzzleName = "Power control screen",
                puzzleRestores = true, puzzleObjective = ObjectiveId.ReachBase
            });
            list.Add(new Spec
            {
                id = ChapterId.CommBase, title = "The Final Signal - Night", objective = ObjectiveId.SendDistress,
                sunColor = new Color(0.35f, 0.45f, 0.85f), sunIntensity = 0.25f, sunEuler = new Vector3(35, 200, 0),
                fog = new Color(0.04f, 0.05f, 0.1f), fogDensity = 0.03f, ambient = new Color(0.06f, 0.07f, 0.14f),
                puzzleId = "signal_matching", puzzleName = "Signal matching panel"
            });
            return list;
        }

        // ---------------------------------------------------------------- menu
        [MenuItem("Silent Signal/Setup/1 - Install Packages (then wait)", false, 1)]
        public static void InstallPackages()
        {
            Client.AddAndRemove(new[]
            {
                "com.unity.inputsystem", "com.unity.cinemachine", "com.unity.timeline",
                "com.unity.ai.navigation", "com.unity.probuilder"
            }, null);
            Debug.Log("[SilentSignal] Installing packages... Unity will reload when done. Then run Setup > 2.");
        }

        [MenuItem("Silent Signal/Setup/2 - Run Everything (Lead, once)", false, 2)]
        public static void RunEverything()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            ApplyEditorSettings();
            CreateFolders();
            CreateMaterials();
            GameObject player = CreatePlayerPrefab();
            BuildScenes(player);
            int prefabs = CreateModelPrefabs();
            BuildShowcase();
            OpenChapter(1);
            EditorUtility.DisplayDialog("Silent Signal",
                "Basement ready.\n\n- Folders, materials, Player prefab\n- MainMenu + 7 chapters (Root/Env/Logic/Puzzle)\n- " +
                prefabs + " model prefabs\n- Sandbox_ModelShowcase scene\n\nPress Play to test chapter 1. Then commit in GitHub Desktop.", "OK");
        }

        [MenuItem("Silent Signal/Setup/3 - Rebuild Model Prefabs + Showcase", false, 3)]
        public static void RebuildModels()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            int n = CreateModelPrefabs();
            BuildShowcase();
            Debug.Log("[SilentSignal] Created " + n + " new model prefabs. Open Scenes/Sandbox/Sandbox_ModelShowcase to inspect sizes.");
        }

        [MenuItem("Silent Signal/Open Chapter/MainMenu", false, 20)] static void OpenMenu() { OpenScene(Root + "/Scenes/Menus/MainMenu.unity"); }
        [MenuItem("Silent Signal/Open Chapter/1 Beach", false, 21)] static void Open1() { OpenChapter(1); }
        [MenuItem("Silent Signal/Open Chapter/2 Camp", false, 22)] static void Open2() { OpenChapter(2); }
        [MenuItem("Silent Signal/Open Chapter/3 Valley", false, 23)] static void Open3() { OpenChapter(3); }
        [MenuItem("Silent Signal/Open Chapter/4 Forest", false, 24)] static void Open4() { OpenChapter(4); }
        [MenuItem("Silent Signal/Open Chapter/5 Lab", false, 25)] static void Open5() { OpenChapter(5); }
        [MenuItem("Silent Signal/Open Chapter/6 Power Station", false, 26)] static void Open6() { OpenChapter(6); }
        [MenuItem("Silent Signal/Open Chapter/7 Comm Base", false, 27)] static void Open7() { OpenChapter(7); }

        // ---------------------------------------------------------------- step: settings, folders
        static void ApplyEditorSettings()
        {
            Object[] all = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/EditorSettings.asset");
            if (all == null || all.Length == 0) return;
            var so = new SerializedObject(all[0]);
            SerializedProperty vc = so.FindProperty("m_ExternalVersionControlSupport");
            if (vc != null) vc.stringValue = "Visible Meta Files";
            SerializedProperty ser = so.FindProperty("m_SerializationMode");
            if (ser != null) ser.intValue = 2; // Force Text
            so.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();
        }

        static void CreateFolders()
        {
            foreach (string rel in FolderList)
                Directory.CreateDirectory(Path.Combine(Application.dataPath, "Project/" + rel));
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "ThirdParty"));
            AssetDatabase.Refresh();

            // move the template SampleScene out of the way
            const string sample = "Assets/Scenes/SampleScene.unity";
            if (File.Exists(sample))
            {
                string err = AssetDatabase.MoveAsset(sample, Root + "/Scenes/Sandbox/SampleScene.unity");
                if (!string.IsNullOrEmpty(err)) Debug.LogWarning("[SilentSignal] " + err);
                else if (Directory.Exists("Assets/Scenes") && Directory.GetFileSystemEntries("Assets/Scenes").Length == 0)
                    AssetDatabase.DeleteAsset("Assets/Scenes");
            }

            WriteGitKeeps();
            AssetDatabase.Refresh();
        }

        // Git ignores empty folders; a .gitkeep file inside keeps them. Unity ignores files starting with a dot.
        static void WriteGitKeeps()
        {
            int n = 0;
            foreach (string dir in Directory.GetDirectories(Application.dataPath, "*", SearchOption.AllDirectories))
            {
                bool hasContent = Directory.GetDirectories(dir).Length > 0 ||
                    Directory.GetFiles(dir).Any(f => !f.EndsWith(".meta") && Path.GetFileName(f) != ".gitkeep");
                string keep = Path.Combine(dir, ".gitkeep");
                if (!hasContent && !File.Exists(keep)) { File.WriteAllText(keep, ""); n++; }
            }
            Debug.Log("[SilentSignal] .gitkeep added to " + n + " empty folders.");
        }

        // ---------------------------------------------------------------- step: materials, player
        static Material GetMat(string name)
        {
            string path = Root + "/Art/Materials/" + name + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;

            Shader sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) sh = Shader.Find("Standard");
            m = new Material(sh);
            Color c = MatColors.ContainsKey(name) ? MatColors[name] : Color.gray;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static void CreateMaterials()
        {
            foreach (string key in MatColors.Keys) GetMat(key);
            AssetDatabase.SaveAssets();
        }

        static GameObject CreatePlayerPrefab()
        {
            string path = Root + "/Prefabs/Shared/Player.prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null) return existing;

            var go = new GameObject("Player");
            go.tag = "Player";
            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.8f; cc.radius = 0.3f; cc.center = new Vector3(0f, 0.9f, 0f);

            var rig = new GameObject("CameraRig");
            rig.transform.SetParent(go.transform, false);
            rig.transform.localPosition = new Vector3(0f, 1.6f, 0f);

            var camGo = new GameObject("Camera");
            camGo.transform.SetParent(rig.transform, false);
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f; cam.farClipPlane = 800f;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<Interactor>();

            var flGo = new GameObject("Flashlight");
            flGo.transform.SetParent(rig.transform, false);
            var light = flGo.AddComponent<Light>();
            light.type = LightType.Spot; light.range = 35f; light.spotAngle = 55f; light.intensity = 6f;
            light.enabled = false;

            var pc = go.AddComponent<PlayerController>();
            pc.cameraRig = rig.transform;
            pc.flashlight = light;

            PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        // ---------------------------------------------------------------- step: scenes
        static bool MakeScene(string path, System.Action build)
        {
            if (File.Exists(path)) { Debug.Log("[SilentSignal] Skipped (exists): " + path); return false; }
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            build();
            EditorSceneManager.SaveScene(scene, path);
            return true;
        }

        static void BuildScenes(GameObject player)
        {
            MakeScene(Root + "/Scenes/Menus/MainMenu.unity", () =>
            {
                var camGo = new GameObject("Menu Camera");
                camGo.tag = "MainCamera";
                var cam = camGo.AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.02f, 0.03f, 0.05f);
                camGo.AddComponent<AudioListener>();
                new GameObject("MainMenu").AddComponent<MainMenu>();
            });

            foreach (Spec s in Specs()) BuildChapter(s, player);
            SetBuildSettings();
            AssetDatabase.SaveAssets();
        }

        static string ScenePath(string prefix, string layer)
        {
            return Root + "/Scenes/Chapters/" + prefix + "_" + layer + ".unity";
        }

        static void BuildChapter(Spec s, GameObject player)
        {
            string prefix = "Ch" + ((int)s.id).ToString("00");

            // ROOT: loader + player
            MakeScene(ScenePath(prefix, "Root"), () =>
            {
                var loader = new GameObject("ChapterLoader").AddComponent<ChapterLoader>();
                loader.chapter = s.id;
                loader.scenePrefix = prefix;
                loader.startObjective = s.objective;
                loader.chapterTitle = "Chapter " + (int)s.id + ": " + s.title;
                var p = (GameObject)PrefabUtility.InstantiatePrefab(player);
                p.transform.position = new Vector3(0f, 0.1f, 0f);
                loader.player = p.GetComponent<PlayerController>();
            });

            // ENV: owner = Member B (chapters 1-4) / C (chapters 5-7)
            MakeScene(ScenePath(prefix, "Env"), () =>
            {
                var sunGo = new GameObject("Sun");
                var sun = sunGo.AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.shadows = LightShadows.Soft;

                var atm = new GameObject("ChapterAtmosphere").AddComponent<ChapterAtmosphere>();
                atm.sun = sun;
                atm.sunColor = s.sunColor; atm.sunIntensity = s.sunIntensity; atm.sunEuler = s.sunEuler;
                atm.fogColor = s.fog; atm.fogDensity = s.fogDensity; atm.ambient = s.ambient;
                atm.Apply();

                var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
                ground.name = "Ground_Placeholder";
                ground.transform.localScale = new Vector3(50f, 1f, 50f);
                ground.GetComponent<Renderer>().sharedMaterial = GetMat("M_PH_Ground");

                var tower = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                tower.name = "Tower_Landmark_Placeholder";
                tower.transform.position = new Vector3(0f, 25f, 170f);
                tower.transform.localScale = new Vector3(3f, 25f, 3f);
                tower.GetComponent<Renderer>().sharedMaterial = GetMat("M_PH_Tower");

                new GameObject("MODELS_GO_HERE");
            });

            // LOGIC: owner = Member A
            MakeScene(ScenePath(prefix, "Logic"), () =>
            {
                new GameObject("PlayerSpawn").AddComponent<PlayerSpawn>();

                if (s.id != ChapterId.CommBase)
                {
                    var exit = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    exit.name = "ChapterExit_Trigger";
                    exit.transform.position = new Vector3(0f, 1.5f, 60f);
                    exit.transform.localScale = new Vector3(8f, 3f, 2f);
                    exit.GetComponent<Collider>().isTrigger = true;
                    exit.GetComponent<Renderer>().sharedMaterial = GetMat("M_PH_Exit");
                    var trig = exit.AddComponent<ChapterExitTrigger>();
                    trig.current = s.id;
                    trig.requiredItem = s.requiredItem;
                    trig.requiredPuzzleId = s.requiredPuzzle;
                    trig.blockedMessage = s.blockedMsg;
                }
                else
                {
                    var console = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    console.name = "FinalConsole_Placeholder";
                    console.transform.position = new Vector3(0f, 0.6f, 30f);
                    console.transform.localScale = new Vector3(2.5f, 1.2f, 1f);
                    console.GetComponent<Renderer>().sharedMaterial = GetMat("M_PH_Console");
                    console.AddComponent<FinalConsole>();
                }

                foreach (PickupSpec p in s.pickups)
                {
                    var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    cube.name = "Pickup_" + p.item;
                    cube.transform.position = new Vector3(p.x, 0.5f, p.z);
                    cube.transform.localScale = Vector3.one * 0.4f;
                    cube.GetComponent<Renderer>().sharedMaterial = GetMat("M_PH_Pickup");
                    var pk = cube.AddComponent<Pickup>();
                    pk.item = p.item;
                    pk.displayName = p.label;
                }
            });

            // PUZZLE: owner = Member C
            MakeScene(ScenePath(prefix, "Puzzle"), () =>
            {
                if (!string.IsNullOrEmpty(s.puzzleId))
                {
                    var t = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    t.name = "Puzzle_" + s.puzzleId + "_Placeholder";
                    t.transform.position = new Vector3(8f, 1f, 25f);
                    t.transform.localScale = new Vector3(1.2f, 2f, 0.6f);
                    t.GetComponent<Renderer>().sharedMaterial = GetMat("M_PH_Puzzle");
                    var pt = t.AddComponent<PuzzleTerminal>();
                    pt.puzzleId = s.puzzleId;
                    pt.displayName = s.puzzleName;
                    pt.rewardItem = s.puzzleReward;
                    pt.restoresNetwork = s.puzzleRestores;
                    pt.objectiveAfterSolve = s.puzzleObjective;
                }
                new GameObject("AUDIO_SOURCES_GO_HERE");
            });
        }

        static void SetBuildSettings()
        {
            var list = new List<EditorBuildSettingsScene>();
            AddIfExists(list, Root + "/Scenes/Menus/MainMenu.unity");
            foreach (Spec s in Specs())
            {
                string prefix = "Ch" + ((int)s.id).ToString("00");
                foreach (string layer in new[] { "Root", "Env", "Logic", "Puzzle" })
                    AddIfExists(list, ScenePath(prefix, layer));
            }
            EditorBuildSettings.scenes = list.ToArray();
        }

        static void AddIfExists(List<EditorBuildSettingsScene> list, string path)
        {
            if (File.Exists(path)) list.Add(new EditorBuildSettingsScene(path, true));
        }

        // ---------------------------------------------------------------- open scenes
        static void OpenScene(string path)
        {
            if (!File.Exists(path)) { EditorUtility.DisplayDialog("Not built yet", "Run Silent Signal > Setup > 2 first.", "OK"); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        }

        /// <summary>Opens Root + Env + Logic + Puzzle together, with Env active. Edit all layers, press Play.</summary>
        static void OpenChapter(int n)
        {
            string prefix = "Ch" + n.ToString("00");
            if (!File.Exists(ScenePath(prefix, "Root")))
            {
                EditorUtility.DisplayDialog("Not built yet", "Run Silent Signal > Setup > 2 first.", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath(prefix, "Root"), OpenSceneMode.Single);
            Scene env = default(Scene);
            foreach (string layer in new[] { "Env", "Logic", "Puzzle" })
            {
                Scene sc = EditorSceneManager.OpenScene(ScenePath(prefix, layer), OpenSceneMode.Additive);
                if (layer == "Env") env = sc;
            }
            if (env.IsValid()) SceneManager.SetActiveScene(env);
        }

        // ---------------------------------------------------------------- models -> prefabs
        static List<string> ModelPaths()
        {
            var result = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:GameObject", new[] { Root + "/Art/Models" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (p.EndsWith(".prefab") || result.Contains(p)) continue;
                result.Add(p);
            }
            return result;
        }

        static string Category(string path) { return Path.GetFileName(Path.GetDirectoryName(path)); }

        static string Prefix(string cat)
        {
            switch (cat)
            {
                case "Buildings": return "Bld_";
                case "Characters": return "Char_";
                case "Environment": return "Env_";
                case "Equipment": return "Eq_";
                case "Plants": return "Plant_";
                default: return "Prop_";
            }
        }

        static string Clean(string n)
        {
            string c = Regex.Replace(n, "[^A-Za-z0-9_]", "_");
            return c.Length > 32 ? c.Substring(0, 32) : c;
        }

        static void AddColliders(GameObject inst, string cat)
        {
            if (cat == "Environment" || cat == "Buildings")
            {
                foreach (MeshFilter mf in inst.GetComponentsInChildren<MeshFilter>())
                    if (mf.sharedMesh != null && mf.GetComponent<Collider>() == null)
                        mf.gameObject.AddComponent<MeshCollider>();
                return;
            }
            Renderer[] rs = inst.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return;
            Bounds b = rs[0].bounds;
            foreach (Renderer r in rs) b.Encapsulate(r.bounds);
            var bc = inst.AddComponent<BoxCollider>();
            bc.center = inst.transform.InverseTransformPoint(b.center);
            bc.size = b.size;
        }

        static int CreateModelPrefabs()
        {
            Scene preview = EditorSceneManager.NewPreviewScene();
            int made = 0;
            foreach (string path in ModelPaths())
            {
                GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (asset == null) continue;
                string cat = Category(path);
                string outDir = (cat == "Equipment" || cat == "Characters") ? Root + "/Prefabs/Shared" : Root + "/Prefabs/Environment";
                string outPath = outDir + "/" + Prefix(cat) + Clean(Path.GetFileNameWithoutExtension(path)) + ".prefab";
                if (File.Exists(outPath)) continue;

                var inst = (GameObject)PrefabUtility.InstantiatePrefab(asset, preview);
                inst.transform.position = Vector3.zero;
                AddColliders(inst, cat);
                PrefabUtility.SaveAsPrefabAsset(inst, outPath);
                Object.DestroyImmediate(inst);
                made++;
            }
            EditorSceneManager.ClosePreviewScene(preview);
            AssetDatabase.SaveAssets();
            return made;
        }

        // ---------------------------------------------------------------- showcase scene
        static void BuildShowcase()
        {
            string path = Root + "/Scenes/Sandbox/Sandbox_ModelShowcase.unity";
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = new Vector3(80f, 1f, 80f);
            ground.GetComponent<Renderer>().sharedMaterial = GetMat("M_PH_Ground");

            var report = new StringBuilder("[SilentSignal] Model size report (metres, 1 unit = 1 m)\n");
            string lastCat = "";
            int row = -1;
            float cursorX = 0f;

            foreach (string p in ModelPaths().OrderBy(x => Category(x)).ThenBy(x => x))
            {
                GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                if (asset == null) continue;
                string cat = Category(p);
                if (cat != lastCat) { row++; cursorX = 0f; lastCat = cat; }

                var inst = (GameObject)PrefabUtility.InstantiatePrefab(asset);
                inst.transform.position = Vector3.zero;
                Renderer[] rs = inst.GetComponentsInChildren<Renderer>();
                if (rs.Length == 0) { Object.DestroyImmediate(inst); report.AppendLine("  NO MESH: " + p); continue; }

                Bounds b = rs[0].bounds;
                foreach (Renderer r in rs) b.Encapsulate(r.bounds);
                inst.transform.position = new Vector3(cursorX - b.min.x, -b.min.y, row * 60f - b.center.z);

                string nm = Path.GetFileNameWithoutExtension(p);
                inst.name = nm + " (" + b.size.x.ToString("0.0") + " x " + b.size.y.ToString("0.0") + " x " + b.size.z.ToString("0.0") + " m)";
                float max = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                string flag = max > 150f ? "  <-- VERY BIG, check scale" : (max < 0.2f ? "  <-- VERY SMALL, check scale" : "");
                report.AppendLine("  " + cat + "/" + nm + ": " + b.size.x.ToString("0.0") + " x " + b.size.y.ToString("0.0") + " x " + b.size.z.ToString("0.0") + flag);

                cursorX += b.size.x + 5f;
            }

            EditorSceneManager.SaveScene(scene, path);
            Debug.Log(report.ToString());
        }
    }
}
