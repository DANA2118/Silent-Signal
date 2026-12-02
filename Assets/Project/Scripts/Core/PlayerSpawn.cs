using UnityEngine;

namespace SilentSignal
{
    /// <summary>Marks where the player starts in a chapter. Lives in the ChNN_Logic scene. Move/rotate it freely.</summary>
    public class PlayerSpawn : MonoBehaviour
    {
        void OnDrawGizmos()
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.9f, 0.4f);
            Gizmos.DrawLine(transform.position + Vector3.up * 0.9f, transform.position + Vector3.up * 0.9f + transform.forward * 1.5f);
        }
    }
}
