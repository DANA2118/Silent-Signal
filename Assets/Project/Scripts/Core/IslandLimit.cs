using UnityEngine;

namespace SilentSignal
{
    /// <summary>Keeps the player on the walkable part of the island (a mask baked by the editor tool),
    /// so he never reaches the cut edges of the scan. He slides along the limit instead of stopping dead.</summary>
    public class IslandLimit : MonoBehaviour
    {
        public float minX, minZ, cell;
        public int n;
        public bool[] allowed;

        IChapterPlayer player;
        Vector3 last;
        bool has;

        bool Ok(float x, float z)
        {
            int i = Mathf.FloorToInt((x - minX) / cell);
            int j = Mathf.FloorToInt((z - minZ) / cell);
            if (i < 0 || j < 0 || i >= n || j >= n) return false;
            return allowed[j * n + i];
        }

        public bool Allows(Vector3 position)
        {
            return allowed == null || allowed.Length != n * n || !isActiveAndEnabled || Ok(position.x, position.z);
        }

        void LateUpdate()
        {
            if (allowed == null || allowed.Length != n * n) return;
            if (player == null)
            {
                player = ChapterPlayerLookup.Find();
                if (player == null) return;
            }

            Vector3 p = player.RootTransform.position;
            if (Ok(p.x, p.z)) { last = p; has = true; return; }
            if (!has) return;

            Vector3 q;
            if (Ok(p.x, last.z)) q = new Vector3(p.x, p.y, last.z);
            else if (Ok(last.x, p.z)) q = new Vector3(last.x, p.y, p.z);
            else q = new Vector3(last.x, p.y, last.z);
            Transform root = player.RootTransform;
            if (root.TryGetComponent(out CharacterController controller) && controller.enabled)
            {
                // Correct the boundary position without resetting the player's look or movement.
                controller.enabled = false;
                root.position = q;
                controller.enabled = true;
            }
            else
            {
                player.Teleport(q, root.rotation);
            }
        }
    }
}
