using System.Collections.Generic;
using UnityEngine;

namespace SilentSignal
{
    sealed class IslandTunnelRoute
    {
        public static readonly Vector3 Inland = new Vector3(0.755f, 0f, -0.656f).normalized;
        static readonly Vector3 MouthFloor = new Vector3(16.03f, 251.37f, -54.93f);
        static readonly Vector3 ModelMouth = new Vector3(-4.3f, -2.62f, -18f);
        static readonly Vector3 ModelStart = new Vector3(-4.3f, -2.47f, -16.6f);
        // The tunnel climbs under the hill and comes up in the stone house's cellar. He steps out of its east-wall
        // door onto the yard, at ground level (the scan's house roof sits right over the tunnel's outlet).
        // Both measured on the unlevelled scan (read through World.IslandLevel).
        static readonly Vector3 InlandLanding = new Vector3(51.7f, 262.7f, -76.6f);
        static readonly Vector3 ExitFacingOnScan = new Vector3(0.92f, 0f, -0.38f);
        static Vector3 ExitFacing => Vector3.ProjectOnPlane(World.IslandLevel.Rotation * ExitFacingOnScan, Vector3.up);
        const float Tilt = 34f;
        const float Scale = 1.45f;

        readonly GameObject island;
        readonly IslandLimit boundary;
        readonly IChapterPlayer player;
        readonly Transform frame;
        readonly List<Collider> tunnelColliders = new List<Collider>();
        readonly Dictionary<MeshFilter, Mesh> fullMeshes = new Dictionary<MeshFilter, Mesh>();
        readonly Vector3 exitGround;
        readonly bool hasExit;
        Vector3 returnPoint;
        Quaternion returnRotation;

        public bool Inside { get; private set; }
        public bool ReachedInland { get; private set; }

        public IslandTunnelRoute(Transform parent, GameObject model, GameObject island, IslandLimit boundary, IChapterPlayer player)
        {
            this.island = island;
            this.boundary = boundary;
            this.player = player;
            hasExit = FindLanding(island.transform, out exitGround);
            if (model == null || !hasExit) return;

            frame = new GameObject("Bridge tunnel • imported scan").transform;
            frame.SetParent(parent, false);
            Quaternion orientation = Quaternion.LookRotation(Inland + Vector3.up * Mathf.Tan(Tilt * Mathf.Deg2Rad));
            // Measured on the unlevelled scan; World.IslandLevel carries it onto the levelled island.
            frame.SetPositionAndRotation(World.IslandLevel.Map(MouthFloor - orientation * (ModelMouth * Scale)),
                World.IslandLevel.Map(orientation));
            frame.localScale = Vector3.one * Scale;

            var visual = Object.Instantiate(model, frame, false);
            foreach (MeshFilter filter in visual.GetComponentsInChildren<MeshFilter>())
            {
                if (filter.sharedMesh == null) continue;
                fullMeshes.Add(filter, filter.sharedMesh);
                var collider = filter.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh = filter.sharedMesh;
                tunnelColliders.Add(collider);
            }
            frame.gameObject.SetActive(false);
        }

        static bool FindLanding(Transform island, out Vector3 ground)
        {
            ground = default;
            bool found = false;
            Vector3 landing = World.IslandLevel.Map(InlandLanding);
            var origin = new Vector3(landing.x, 0f, landing.z) + Vector3.up * 340f;
            foreach (RaycastHit hit in Physics.RaycastAll(origin, Vector3.down, 110f))
            {
                if (!hit.collider.transform.IsChildOf(island) || hit.normal.y < 0.85f ||
                    (found && hit.point.y <= ground.y)) continue;
                ground = hit.point;
                found = true;
            }
            return found;
        }

        public bool Enter()
        {
            if (frame == null || !hasExit) return false;
            returnPoint = player.RootTransform.position;
            returnRotation = Quaternion.LookRotation(-Inland);
            foreach (var item in fullMeshes) item.Key.sharedMesh = item.Value;
            foreach (Collider collider in tunnelColliders) collider.enabled = true;
            frame.gameObject.SetActive(true);
            // The island scan contains a sealed doorway and solid ground over the tunnel.
            // Show the separate tunnel scan while the player is under that surface.
            island.SetActive(false);
            if (boundary != null) boundary.enabled = false;
            Physics.SyncTransforms();
            player.Teleport(frame.TransformPoint(ModelStart), Quaternion.LookRotation(Inland));
            Inside = true;
            ReachedInland = false;
            return true;
        }

        public bool CheckExit()
        {
            Vector3 local = frame.InverseTransformPoint(player.RootTransform.position);
            if (local.z >= 5.5f)
            {
                RestoreIsland();
                ReachedInland = true;
                frame.gameObject.SetActive(false);
                player.Teleport(exitGround + Vector3.up * 0.12f, Quaternion.LookRotation(ExitFacing));
                return true;
            }
            if (local.z <= -19f || local.y < -5f || Mathf.Abs(local.x + 4.3f) > 3f)
            {
                RestoreIsland();
                frame.gameObject.SetActive(false);
                player.Teleport(returnPoint, returnRotation);
                return true;
            }
            return false;
        }

        public void Dispose()
        {
            RestoreIsland();
        }

        public void RestoreIsland()
        {
            if (!Inside) return;
            foreach (Collider collider in tunnelColliders)
                if (collider != null) collider.enabled = false;
            if (island != null) island.SetActive(true);
            if (boundary != null) boundary.enabled = true;
            Physics.SyncTransforms();
            Inside = false;
        }
    }
}
