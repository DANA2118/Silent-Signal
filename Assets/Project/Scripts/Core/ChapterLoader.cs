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
        public string chapterTitle = "";
        public ObjectiveId startObjective;
        public PlayerController player;
        public string[] layers = { "Env", "Logic", "Puzzle" };

        IEnumerator Start()
        {
            Time.timeScale = 1f;

            foreach (string layer in layers)
            {
                string sceneName = scenePrefix + "_" + layer;
                if (SceneManager.GetSceneByName(sceneName).isLoaded) continue;
                yield return SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
            }

            Scene env = SceneManager.GetSceneByName(scenePrefix + "_Env");
            if (env.isLoaded) SceneManager.SetActiveScene(env);

            PlayerSpawn spawn = FindAnyObjectByType<PlayerSpawn>();
            if (spawn != null && player != null)
                player.Teleport(spawn.transform.position, Quaternion.Euler(0f, spawn.transform.eulerAngles.y, 0f));

            ChapterAtmosphere atmosphere = FindAnyObjectByType<ChapterAtmosphere>();
            if (atmosphere != null) atmosphere.Apply();

            ObjectiveManager.Set(startObjective);
            GameHUD.Show = true;
            GameEvents.ChapterStarted(chapter);
            if (!string.IsNullOrEmpty(chapterTitle)) GameEvents.Toast(chapterTitle);
        }
    }
}