using UnityEngine;

namespace SilentSignal
{
    /// <summary>Put on the Sea plane. If the player wades too deep, he is carried back to the spawn point.
    /// This keeps the island a closed world without invisible walls.</summary>
    public class SeaBoundary : MonoBehaviour
    {
        public float depthLimit = 0.6f;

        PlayerController player;
        PlayerSpawn spawn;

        void Update()
        {
            if (player == null) player = FindAnyObjectByType<PlayerController>();
            if (player == null) return;

            if (player.transform.position.y < transform.position.y - depthLimit)
            {
                if (spawn == null) spawn = FindAnyObjectByType<PlayerSpawn>();
                Vector3 p = spawn != null ? spawn.transform.position : Vector3.up * 3f;
                Quaternion r = spawn != null ? Quaternion.Euler(0f, spawn.transform.eulerAngles.y, 0f) : Quaternion.identity;
                player.Teleport(p, r);
                GameEvents.Toast("The water is too deep. You struggle back to the sand.");
            }
        }
    }
}
