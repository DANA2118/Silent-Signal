using UnityEngine;
using UnityEngine.SceneManagement;

namespace SilentSignal
{
    /// <summary>Opening artwork and controls for the island story.</summary>
    [DefaultExecutionOrder(-1000)]
    public class MainMenu : MonoBehaviour
    {
        [SerializeField] Texture2D openingArtwork;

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

            if (openingArtwork != null)
                DrawOpeningArtwork(w);

            var btn = new GUIStyle(GUI.skin.button) { fontSize = 36 };
            if (GUI.Button(new Rect(w / 2 - 200, 520, 400, 80), "START", btn))
                StartStory();
            if (GUI.Button(new Rect(w / 2 - 200, 620, 400, 80), "QUIT", btn))
            {
                Application.Quit();
            }
        }

        void DrawOpeningArtwork(float width)
        {
            const float height = 1080f;
            float aspectRatio = width / height;
            float artworkAspectRatio = (float)openingArtwork.width / openingArtwork.height;
            float visibleWidth = Mathf.Min(1f, aspectRatio / artworkAspectRatio);
            float visibleHeight = Mathf.Min(1f, artworkAspectRatio / aspectRatio);

            // Give the title more room at the top when a wide window crops the artwork.
            var artworkUV = new Rect((1f - visibleWidth) * 0.5f,
                (1f - visibleHeight) * 0.78f, visibleWidth, visibleHeight);
            GUI.DrawTextureWithTexCoords(new Rect(0, 0, width, height), openingArtwork, artworkUV, false);
        }

        void StartStory()
        {
            GameServices.ResetRun();
            SceneManager.LoadScene(IslandSurvivalEpisode.SceneName, LoadSceneMode.Single);
        }
    }
}
