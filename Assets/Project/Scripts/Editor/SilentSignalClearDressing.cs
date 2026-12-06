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
    /// <summary>Undoes "6 - Dress Chapters With Models": empties MODELS_GO_HERE in every ChNN_Env scene
    /// and puts the grey placeholder tower back. Nothing else is touched.</summary>
    public static class SilentSignalClearDressing
    {
        const string Root = "Assets/Project";

        [MenuItem("Silent Signal/Setup/7 - Clear Dressing (undo step 6)", false, 7)]
        public static void Clear()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            int removed = 0;

            for (int n = 1; n <= 7; n++)
            {
                string path = Root + "/Scenes/Chapters/Ch" + n.ToString("00") + "_Env.unity";
                if (!File.Exists(path)) continue;
                Scene sc = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);

                bool hasTower = false;
                foreach (GameObject go in sc.GetRootGameObjects())
                {
                    if (go.name == "MODELS_GO_HERE")
                    {
                        for (int i = go.transform.childCount - 1; i >= 0; i--)
                        {
                            Object.DestroyImmediate(go.transform.GetChild(i).gameObject);
                            removed++;
                        }
                    }
                    if (go.name == "Tower_Landmark_Placeholder") hasTower = true;
                }

                if (!hasTower)
                {
                    var tower = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    tower.name = "Tower_Landmark_Placeholder";
                    tower.transform.position = new Vector3(0f, 25f, 170f);
                    tower.transform.localScale = new Vector3(3f, 25f, 3f);
                    Material m = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Art/Materials/M_PH_Tower.mat");
                    if (m != null) tower.GetComponent<Renderer>().sharedMaterial = m;
                }

                EditorSceneManager.MarkSceneDirty(sc);
                EditorSceneManager.SaveScene(sc);
            }

            Debug.Log("[SilentSignal] Clear dressing: removed " + removed + " objects.");
            EditorUtility.DisplayDialog("Silent Signal", "Dressing removed (" + removed + " objects). Env scenes are clean again.", "OK");
        }
    }
}

#endif
