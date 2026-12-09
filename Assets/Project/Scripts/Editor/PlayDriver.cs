using UnityEditor;
using UnityEngine;

namespace SilentSignal.EditorTools
{
    /// <summary>Test helper for scripted play-throughs: holds E on one interactable, one tick per rendered frame,
    /// optionally pausing at a progress fraction so the hands can be inspected.</summary>
    public static class PlayDriver
    {
        static HandsInteractable target;
        static Interactor interactor;
        static int lastFrame;
        public static float PauseAt = 2f;
        public static string Status = "idle";

        public static void Face(Vector3 at, float distance, float pitch)
        {
            Transform me = PlayerHands.Active.transform;
            Vector3 d = at - me.position; d.y = 0f;
            if (d.sqrMagnitude < 0.001f) d = me.forward;
            Vector3 stand = at - d.normalized * distance;
            if (Physics.Raycast(stand + Vector3.up * 3f, Vector3.down, out RaycastHit h, 10f, ~0, QueryTriggerInteraction.Ignore)) stand = h.point;
            ChapterPlayerLookup.Find().Teleport(stand + Vector3.up * 0.05f, Quaternion.LookRotation(d.normalized));
            Object.FindFirstObjectByType<FirstPersonController>().SetPitch(pitch);
        }

        public static string Hold(GameObject go, float pauseAt = 2f)
        {
            Stop();
            target = go.GetComponentInChildren<HandsInteractable>();
            if (target == null) return "no interactable on " + go.name;
            interactor = Object.FindFirstObjectByType<Interactor>();
            if (interactor != null) interactor.enabled = false;
            PauseAt = pauseAt;
            string prompt = target.Prompt;
            target.Begin();
            Status = "holding " + go.name;
            EditorApplication.update += Step;
            return prompt;
        }

        public static void Resume(float pauseAt = 2f) => PauseAt = pauseAt;

        static void Step()
        {
            if (!EditorApplication.isPlaying || target == null) { Stop(); return; }
            if (Time.frameCount == lastFrame) return;
            lastFrame = Time.frameCount;
            bool paused = target.Progress >= PauseAt;
            if (paused) Status = "paused at " + target.Progress.ToString("F2");
            if (target.Tick(paused ? 0f : 1f / 30f, Vector2.zero)) { Status = "done"; Stop(); }
        }

        public static void Stop()
        {
            EditorApplication.update -= Step;
            if (target != null && Status != "done") target.Release();
            target = null;
            if (interactor != null) interactor.enabled = true;
        }
    }
}
