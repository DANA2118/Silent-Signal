using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SilentSignal.EditorTools
{
    /// <summary>Keeps the project unambiguous for everyone (people and AI assistants):
    ///  - Play always starts from the real game, whatever scene happens to be open (toggle in the menu).
    ///  - One click opens the real game for editing: IslandSurvival + Ch01_Env.
    ///  - Switches off the one-time island builder tools. IslandSurvivalEpisode uses fixed world positions
    ///    (wake-up spot, crate, survey post, bridge door), so moving or rebuilding the island would break the story.</summary>
    [InitializeOnLoad]
    public static class SilentSignalProjectTools
    {
        const string MenuScene = "Assets/Project/Scenes/Menus/MainMenu.unity";
        const string GameScene = "Assets/Project/Scenes/Chapters/IslandSurvival.unity";
        const string EnvScene = "Assets/Project/Scenes/Chapters/Ch01_Env.unity";
        const string ModeKey = "SilentSignal.PlayMode";   // 0 = main menu, 1 = IslandSurvival directly, 2 = whatever is open
        const string Path0 = "Silent Signal/Project/Play Mode/Start From Main Menu (recommended)";
        const string Path1 = "Silent Signal/Project/Play Mode/Start Directly In IslandSurvival";
        const string Path2 = "Silent Signal/Project/Play Mode/Play The Open Scene (old behaviour)";

        static readonly string[] LegacyTools =
        {
            "SilentSignalIslandBuilder.cs", "SilentSignalIslandReseat.cs", "SilentSignalIslandSwap8K.cs",
            "SilentSignalFirstView.cs", "SilentSignalClearDressing.cs", "SilentSignalWorldPolish.cs"
        };

        static int Mode { get { return EditorPrefs.GetInt(ModeKey, 0); } }

        static SilentSignalProjectTools() { EditorApplication.delayCall += Apply; }

        static void Apply()
        {
            string path = Mode == 0 ? MenuScene : (Mode == 1 ? GameScene : null);
            EditorSceneManager.playModeStartScene = path == null ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
        }

        static void SetMode(int m) { EditorPrefs.SetInt(ModeKey, m); Apply(); }

        [MenuItem(Path0)] static void M0() { SetMode(0); }
        [MenuItem(Path1)] static void M1() { SetMode(1); }
        [MenuItem(Path2)] static void M2() { SetMode(2); }
        [MenuItem(Path0, true)] static bool V0() { Menu.SetChecked(Path0, Mode == 0); return true; }
        [MenuItem(Path1, true)] static bool V1() { Menu.SetChecked(Path1, Mode == 1); return true; }
        [MenuItem(Path2, true)] static bool V2() { Menu.SetChecked(Path2, Mode == 2); return true; }

        [MenuItem("Silent Signal/Project/Open Game For Editing (IslandSurvival + Ch01_Env)")]
        static void OpenGame()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(GameScene, OpenSceneMode.Single);
            EditorSceneManager.OpenScene(EnvScene, OpenSceneMode.Additive);
        }

        [MenuItem("Silent Signal/Project/Switch Off Legacy Island Tools (run once)")]
        static void DisableLegacy()
        {
            if (!EditorUtility.DisplayDialog("Switch off legacy island tools",
                "This wraps the one-time island builder scripts in '#if SILENT_SIGNAL_LEGACY_TOOLS', so their menus disappear and they cannot move the island by accident.\n" +
                "The story code uses fixed positions on the island. Nothing is deleted.\n\nContinue?", "Continue", "Cancel")) return;

            int changed = 0;
            foreach (string name in LegacyTools)
                foreach (string file in Directory.GetFiles(Application.dataPath, name, SearchOption.AllDirectories))
                {
                    string text = File.ReadAllText(file);
                    if (text.StartsWith("#if SILENT_SIGNAL_LEGACY_TOOLS")) continue;
                    File.WriteAllText(file, "#if SILENT_SIGNAL_LEGACY_TOOLS\n" +
                        "// Legacy one-time tool. Switched off because IslandSurvivalEpisode relies on fixed island positions.\n" +
                        "// To use it again, add SILENT_SIGNAL_LEGACY_TOOLS to Player Settings > Scripting Define Symbols.\n" +
                        text + "\n#endif\n");
                    changed++;
                }
            AssetDatabase.Refresh();
            Debug.Log("[SilentSignal] Legacy island tools switched off in " + changed + " file(s).");
        }
    }
}
