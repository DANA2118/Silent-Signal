using UnityEditor;
using UnityEngine;

namespace SilentSignal.EditorTools
{
    /// <summary>Play-mode test: lifts the player straight up so the fall-damage bands can be checked
    /// (3 m hurt, 7 m severe, 12 m fatal).</summary>
    static class SilentSignalFallTest
    {
        [MenuItem("Silent Signal/Test/Drop Player 3m")] static void Drop3() => Drop(3f);
        [MenuItem("Silent Signal/Test/Drop Player 7m")] static void Drop7() => Drop(7f);
        [MenuItem("Silent Signal/Test/Drop Player 12m")] static void Drop12() => Drop(12f);

        [MenuItem("Silent Signal/Test/Drop Player 3m", true)]
        [MenuItem("Silent Signal/Test/Drop Player 7m", true)]
        [MenuItem("Silent Signal/Test/Drop Player 12m", true)]
        static bool CanDrop() => Application.isPlaying && Object.FindAnyObjectByType<FirstPersonController>() != null;

        /// <summary>Puts the player's feet <paramref name="metres"/> above the ground under him.</summary>
        public static void Drop(float metres)
        {
            var player = Object.FindAnyObjectByType<FirstPersonController>();
            if (player == null) { Debug.LogWarning("[FallTest] No player in the scene."); return; }
            Transform t = player.RootTransform;
            Vector3 feet = t.position;
            float ground = feet.y;
            foreach (RaycastHit h in Physics.RaycastAll(feet + Vector3.up * 0.5f, Vector3.down, 5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if (!h.collider.transform.IsChildOf(t) && h.point.y < feet.y + 0.5f) ground = Mathf.Min(ground, h.point.y);
            player.Teleport(new Vector3(feet.x, ground + metres, feet.z), Quaternion.Euler(0f, t.eulerAngles.y, 0f));
            player.SetControlEnabled(true);
            Debug.Log($"[FallTest] Dropping the player from {metres:0.#} m (band: {FallDamage.BandFor(metres)}).");
        }
    }
}
