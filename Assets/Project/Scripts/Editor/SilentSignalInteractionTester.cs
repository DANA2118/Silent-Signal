using System.IO;
using UnityEditor;
using UnityEngine;

namespace SilentSignal
{
    /// <summary>While playing: jump to any hands interaction, slow time down, and edit the hand numbers.</summary>
    public class SilentSignalInteractionTester : EditorWindow
    {
        const string AssetPath = "Assets/Project/Settings/Resources/HandTuning.asset";
        Vector2 scroll;
        float distance = 1.2f;

        [MenuItem("Silent Signal/Hands/Interaction Tester")]
        static void Open() => GetWindow<SilentSignalInteractionTester>("Interaction Tester");

        void OnGUI()
        {
            if (GUILayout.Button("Edit hand settings")) SelectTuning();
            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox("Press Play, start the game, then pick an interaction here.", MessageType.Info);
                return;
            }
            Time.timeScale = EditorGUILayout.Slider("Game speed", Time.timeScale, 0f, 1f);
            distance = EditorGUILayout.Slider("Stand distance", distance, 0.6f, 2.5f);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            foreach (HandsInteractable item in FindObjectsByType<HandsInteractable>(FindObjectsInactive.Exclude))
            {
                EditorGUILayout.BeginHorizontal();
                GUILayout.Label(item.name + " (" + item.GetType().Name + ")");
                if (GUILayout.Button("Go", GUILayout.Width(40))) Go(item.transform);
                if (GUILayout.Button("Select", GUILayout.Width(55))) Selection.activeGameObject = item.gameObject;
                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.EndScrollView();
        }

        void Go(Transform target)
        {
            var player = FindAnyObjectByType<FirstPersonController>();
            if (player == null) return;
            Vector3 away = Vector3.ProjectOnPlane(player.transform.position - target.position, Vector3.up);
            if (away.sqrMagnitude < 0.01f) away = Vector3.ProjectOnPlane(target.forward, Vector3.up);
            Vector3 at = target.position + away.normalized * distance;
            var body = player.GetComponent<CharacterController>();
            if (body != null) body.enabled = false;
            if (Physics.Raycast(at + Vector3.up * 1.5f, Vector3.down, out RaycastHit hit, 8f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) at.y = hit.point.y + 0.05f;
            player.transform.SetPositionAndRotation(at, Quaternion.LookRotation(-away.normalized));
            player.SetPitch(30f);
            if (body != null) body.enabled = true;
        }

        static void SelectTuning()
        {
            var asset = AssetDatabase.LoadAssetAtPath<HandTuning>(AssetPath);
            if (asset == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(AssetPath));
                AssetDatabase.Refresh();
                asset = CreateInstance<HandTuning>();
                AssetDatabase.CreateAsset(asset, AssetPath);
                AssetDatabase.SaveAssets();
            }
            Selection.activeObject = asset;
        }
    }
}
