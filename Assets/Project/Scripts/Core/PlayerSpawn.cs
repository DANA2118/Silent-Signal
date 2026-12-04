using UnityEngine;

namespace SilentSignal
{
    /// <summary>Marks where the player starts in a chapter. Lives in the ChNN_Logic scene. Move/rotate it freely.</summary>
    public class PlayerSpawn : MonoBehaviour
    {
        static readonly Vector3[] Directions = { Vector3.forward, Vector3.back, Vector3.left, Vector3.right };

        public bool TryPlaceOnOpenGround(CharacterController controller, IslandLimit limit)
        {
            Vector3 origin = transform.position;
            Physics.SyncTransforms();
            for (int radius = 0; radius <= 32; radius += 2)
            {
                int samples = radius == 0 ? 1 : 16;
                for (int i = 0; i < samples; i++)
                {
                    float angle = i * (2f * Mathf.PI / samples);
                    Vector3 candidate = origin + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * radius;
                    if (!TryGetGround(candidate, limit, out Vector3 ground)) continue;
                    if (!HasRoomToMove(ground, limit)) continue;

                    Vector3 feet = ground + Vector3.up * 0.15f;
                    Vector3 center = feet + controller.center;
                    float halfSegment = Mathf.Max(0f, controller.height * 0.5f - controller.radius);
                    if (Physics.CheckCapsule(center - Vector3.up * halfSegment, center + Vector3.up * halfSegment,
                            controller.radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                        continue;

                    transform.position = feet;
                    return true;
                }
            }
            return false;
        }

        static bool HasRoomToMove(Vector3 center, IslandLimit limit)
        {
            foreach (Vector3 direction in Directions)
            {
                Vector3 previous = center;
                for (int step = 1; step <= 3; step++)
                {
                    if (!TryGetGround(center + direction * step, limit, out Vector3 next) ||
                        Mathf.Abs(next.y - previous.y) > 0.4f)
                        return false;
                    previous = next;
                }
            }
            return true;
        }

        static bool TryGetGround(Vector3 position, IslandLimit limit, out Vector3 ground)
        {
            ground = default;
            if (limit != null && !limit.Allows(position)) return false;
            if (!Physics.Raycast(position + Vector3.up * 12f, Vector3.down, out RaycastHit hit, 32f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return false;
            if (hit.normal.y < 0.85f) return false;
            ground = hit.point;
            return true;
        }

        void OnDrawGizmos()
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.9f, 0.4f);
            Gizmos.DrawLine(transform.position + Vector3.up * 0.9f, transform.position + Vector3.up * 0.9f + transform.forward * 1.5f);
        }
    }
}
