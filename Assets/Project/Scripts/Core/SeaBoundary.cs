using UnityEngine;

namespace SilentSignal
{
    /// <summary>Put on the Sea plane. If the player wades too deep, he is carried back to the last place he stood
    /// safely on land (or the spawn point). This keeps the island a closed world without invisible walls.</summary>
    public class SeaBoundary : MonoBehaviour
    {
        public float depthLimit = 0.6f;
        [Tooltip("Only ground at least this high above the sea counts as a safe place to return to.")]
        public float safeHeight = 1.5f;

        IChapterPlayer player;
        PlayerSpawn spawn;
        Vector3 lastSafe;
        Quaternion lastSafeRot;
        bool hasSafe;
        float safeTimer;

        void Update()
        {
            if (player == null) player = ChapterPlayerLookup.Find();
            if (player == null) return;

            Transform t = player.RootTransform;
            float sea = transform.position.y;

            // Remember solid ground the player has stood on for a moment (not mid-slide down a cliff).
            bool grounded = t.TryGetComponent(out CharacterController body) && body.isGrounded;
            if (grounded && t.position.y > sea + safeHeight)
            {
                safeTimer += Time.deltaTime;
                if (safeTimer > 0.5f)
                {
                    lastSafe = t.position;
                    lastSafeRot = Quaternion.Euler(0f, t.eulerAngles.y, 0f);
                    hasSafe = true;
                }
            }
            else safeTimer = 0f;

            if (t.position.y < sea - depthLimit)
            {
                Vector3 p;
                Quaternion r;
                if (hasSafe)
                {
                    p = lastSafe + Vector3.up * 0.1f;
                    r = lastSafeRot;
                }
                else
                {
                    if (spawn == null) spawn = FindAnyObjectByType<PlayerSpawn>();
                    p = spawn != null ? spawn.transform.position : Vector3.up * 3f;
                    r = spawn != null ? Quaternion.Euler(0f, spawn.transform.eulerAngles.y, 0f) : Quaternion.identity;
                }
                safeTimer = 0f;
                player.Teleport(p, r);
                GameEvents.Toast("The water is too deep. You struggle back to the shore.");
            }
        }
    }
}
