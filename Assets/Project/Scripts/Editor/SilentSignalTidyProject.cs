using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SilentSignal.EditorTools
{
    /// <summary>One-click project tidy. Everything is moved with AssetDatabase, so GUIDs and references survive.
    ///  1. Old chapter-layer scenes (Ch01_Root/Logic/Puzzle, Ch02..Ch07) move to Scenes/_Legacy/Chapters.
    ///  2. SampleScene moves to _Legacy. Chapter01/Ch01_Player and your Sandbox scenes are left alone.
    ///  3. Build Settings = MainMenu, IslandSurvival, Ch01_Env (nothing else).
    ///  4. Scripts/Harzards merges into Scripts/Hazards, Prefabs/Environmental into Prefabs/Environment.
    /// A report is printed to the Console.</summary>
    public static class SilentSignalTidyProject
    {
        const string Scenes = "Assets/Project/Scenes";
        const string Legacy = Scenes + "/_Legacy/Chapters";
        static readonly string[] Keep = { "IslandSurvival", "Ch01_Env" };

        [MenuItem("Silent Signal/Project/Tidy Project (move legacy scenes, fix build, merge folders)")]
        static void Tidy()
        {
            if (!EditorUtility.DisplayDialog("Tidy project",
                "This will:\n- move old chapter scenes (Ch01_Root/Logic/Puzzle, Ch02-Ch07) into Scenes/_Legacy\n" +
                "- set Build Settings to MainMenu, IslandSurvival, Ch01_Env\n" +
                "- merge the duplicate Hazards and Environment folders\n\nNothing is deleted. Teammates should pull first and not be editing those scenes.\n\nContinue?",
                "Tidy", "Cancel")) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var log = new List<string>();
            MoveLegacyScenes(log);
            FixBuildSettings(log);
            MergeFolder("Assets/Project/Scripts/Harzards", "Assets/Project/Scripts/Hazards", log);
            MergeFolder("Assets/Project/Prefabs/Environmental", "Assets/Project/Prefabs/Environment", log);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[SilentSignal] Tidy finished:\n" + string.Join("\n", log));
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        static void Move(string from, string to, List<string> log)
        {
            string err = AssetDatabase.MoveAsset(from, to);
            log.Add(string.IsNullOrEmpty(err) ? "moved " + from + " -> " + to : "SKIPPED " + from + ": " + err);
        }

        static void MoveLegacyScenes(List<string> log)
        {
            EnsureFolder(Legacy);
            foreach (string guid in AssetDatabase.FindAssets("t:Scene", new[] { Scenes + "/Chapters" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string name = Path.GetFileNameWithoutExtension(path);
                if (path.Contains("/Chapter01/") || System.Array.IndexOf(Keep, name) >= 0) continue;
                Move(path, Legacy + "/" + name + ".unity", log);
            }
            string sample = Scenes + "/Sandbox/SampleScene.unity";
            if (File.Exists(sample)) Move(sample, Scenes + "/_Legacy/SampleScene.unity", log);
        }

        static void FixBuildSettings(List<string> log)
        {
            string[] paths =
            {
                Scenes + "/Menus/MainMenu.unity",
                Scenes + "/Chapters/IslandSurvival.unity",
                Scenes + "/Chapters/Ch01_Env.unity"
            };
            var list = new List<EditorBuildSettingsScene>();
            foreach (string p in paths)
            {
                if (File.Exists(p)) list.Add(new EditorBuildSettingsScene(p, true));
                else log.Add("MISSING scene for Build Settings: " + p);
            }
            EditorBuildSettings.scenes = list.ToArray();
            log.Add("Build Settings now has " + list.Count + " scenes.");
        }

        static void MergeFolder(string source, string target, List<string> log)
        {
            if (!AssetDatabase.IsValidFolder(source)) { log.Add("(no folder " + source + ")"); return; }
            EnsureFolder(target);
            string disk = Path.Combine(Directory.GetParent(Application.dataPath).FullName, source);
            foreach (string entry in Directory.GetFileSystemEntries(disk))
            {
                if (entry.EndsWith(".meta")) continue;
                string name = Path.GetFileName(entry);
                Move(source + "/" + name, target + "/" + name, log);
            }
            bool empty = true;
            foreach (string entry in Directory.GetFileSystemEntries(disk))
                if (!entry.EndsWith(".meta")) empty = false;
            if (empty && AssetDatabase.DeleteAsset(source)) log.Add("removed empty folder " + source);
            else log.Add("kept " + source + " (still has items listed as SKIPPED)");
        }
    }
}
