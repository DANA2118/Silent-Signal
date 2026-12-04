using UnityEngine;
using UnityEngine.SceneManagement;

namespace SilentSignal
{
    /// <summary>Placeholder menu (OnGUI). Member C replaces it with a proper Canvas menu.</summary>
    [DefaultExecutionOrder(-1000)]
    public class MainMenu : MonoBehaviour
    {
        void Start()
        {
            Scene menuScene = gameObject.scene;
            if (SceneManager.GetActiveScene() != menuScene)
            {
                // The editor can enter Play mode with the menu open beside a chapter.
                // Keep the menu and its camera out of the chapter play session.
                DeactivateSceneRoots(menuScene);
                return;
            }

            // When Play starts from the menu, stop any chapter opened alongside it
            // before its loader can start, lock the cursor, or show the gameplay HUD.
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (scene.isLoaded && scene != menuScene)
                    DeactivateSceneRoots(scene);
            }

            GameHUD.Show = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        static void DeactivateSceneRoots(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
                root.SetActive(false);
        }

        void OnGUI()
        {
            float s = Screen.height / 1080f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            float w = Screen.width / s;

            var title = new GUIStyle(GUI.skin.label) { fontSize = 96, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            title.normal.textColor = Color.white;
            var sub = new GUIStyle(title) { fontSize = 30, fontStyle = FontStyle.Normal };
            sub.normal.textColor = new Color(1f, 1f, 1f, 0.6f);
            var btn = new GUIStyle(GUI.skin.button) { fontSize = 36 };

            GUI.Label(new Rect(0, 240, w, 120), "THE SILENT SIGNAL", title);
            GUI.Label(new Rect(0, 360, w, 50), "You do not fight the island. You listen to it.", sub);

            if (GUI.Button(new Rect(w / 2 - 200, 520, 400, 80), "START", btn))
            {
                GameServices.ResetRun();
                SceneLoader.LoadChapter(ChapterId.Beach);
            }
            if (GUI.Button(new Rect(w / 2 - 200, 620, 400, 80), "ISLAND SURVIVAL", btn))
            {
                GameServices.ResetRun();
                SceneManager.LoadScene(IslandSurvivalEpisode.SceneName, LoadSceneMode.Single);
            }
            if (GUI.Button(new Rect(w / 2 - 200, 720, 400, 80), "QUIT", btn))
            {
                Application.Quit();
            }
        }
    }
}
