using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SilentSignal
{
    /// <summary>Lives in ChNN_Root. Loads the Env, Logic and Puzzle layer scenes additively, so three people can
    /// edit one chapter at the same time without touching the same scene file.
    /// If you already opened the layers in the editor, it simply uses them.</summary>
    public class ChapterLoader : MonoBehaviour
    {
        public ChapterId chapter;
        public string scenePrefix = "Ch01";
        [SerializeField] string environmentScene;
        public string chapterTitle = "";
        public ObjectiveId startObjective;
        public MonoBehaviour player;
        public string[] layers = { "Env", "Logic", "Puzzle" };

        IEnumerator Start()
        {
            Time.timeScale = 1f;
            IChapterPlayer controlledPlayer = ChapterPlayerLookup.From(player);
            if (controlledPlayer != null) controlledPlayer.SetControlEnabled(false);

            string environment = string.IsNullOrEmpty(environmentScene) ? scenePrefix + "_Env" : environmentScene;
            foreach (string layer in layers)
            {
                string sceneName = layer == "Env" ? environment : scenePrefix + "_" + layer;
                if (SceneManager.GetSceneByName(sceneName).isLoaded) continue;
                yield return SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
            }

            Scene env = SceneManager.GetSceneByName(environment);
            if (env.isLoaded) SceneManager.SetActiveScene(env);

            if (controlledPlayer == null)
            {
                player = ChapterPlayerLookup.FindComponent();
                controlledPlayer = ChapterPlayerLookup.From(player);
            }

            PlayerSpawn spawn = FindAnyObjectByType<PlayerSpawn>();
            if (spawn == null || controlledPlayer == null)
            {
                Debug.LogError("ChapterLoader could not find both a PlayerSpawn and a supported player. Player controls remain disabled.");
                yield break;
            }

            if (chapter == ChapterId.Beach && player.TryGetComponent(out CharacterController controller) &&
                !spawn.TryPlaceOnOpenGround(controller, FindAnyObjectByType<IslandLimit>()))
                Debug.LogWarning("No clear ground found near the beach spawn. Using the authored spawn.");

            controlledPlayer.Teleport(spawn.transform.position, Quaternion.Euler(0f, spawn.transform.eulerAngles.y, 0f));

            ChapterAtmosphere atmosphere = FindAnyObjectByType<ChapterAtmosphere>();
            if (atmosphere != null) atmosphere.Apply();

            ObjectiveManager.Set(startObjective);
            GameHUD.Show = true;
            controlledPlayer.SetControlEnabled(true);
            GameEvents.ChapterStarted(chapter);
            if (!string.IsNullOrEmpty(chapterTitle)) GameEvents.Toast(chapterTitle);
        }
    }
}
