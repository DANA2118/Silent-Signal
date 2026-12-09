using SilentSignal.World;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SilentSignal.Story
{
    /// <summary>Where Station Seven stands. The environment scene places the fenced radio tower (MODELS_GO_HERE/Tower)
    /// on the wooded hilltop, where the scan's trees and slope run straight through its pad. When Ch01_Env loads, the
    /// tower is moved (runtime only, the scene is not edited) onto the open summit meadow, set level on a concrete pad
    /// cut into the grass, and the hub hut stands beside it outside the fence. Everything else that needs the tower
    /// (the mast beacon, the antenna feed, the notebook's "1" marker) reads it from here.</summary>
    public static class StationSite
    {
        /// <summary>Centre of the fenced pad on the meadow: the flattest 21 m square clear of trees and the scan's ruins.</summary>
        public static readonly Vector2 PadCentre = new Vector2(-42f, 34f);
        /// <summary>The hub hut, just east of the fence, facing the path that comes up from the south.</summary>
        public static readonly Vector2 HubSite = new Vector2(-24f, 35f);

        // The tower model's pad (16 slabs of 5.25 m) relative to its pivot, in the scene's orientation.
        static readonly Vector2 PadOffset = new Vector2(0.15f, -2.1f);
        const float PadHalf = 10.6f;
        const float SlabBottom = -0.16f; // pad slabs' underside relative to the pivot
        const float TopAbovePivot = 36.4f;

        static Vector3 pivot = new Vector3(10.1f, 271.71f, 52.49f);

        public static Vector2 TowerFoot => new Vector2(pivot.x, pivot.z);
        public static Vector3 MastTop => pivot + Vector3.up * TopAbovePivot;
        public static float PadTop => pivot.y + 0.02f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook()
        {
            SceneManager.sceneLoaded += (scene, mode) =>
            {
                if (scene.name != "Ch01_Env") return;
                var settings = IslandAmbienceSettings.Load();
                IslandLevel.Ensure(scene, settings != null && settings.seaLevel > 0f ? settings.seaLevel : 227.4f);
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    if (root.name != "MODELS_GO_HERE") continue;
                    Transform tower = root.transform.Find("Tower");
                    if (tower != null) Place(tower);
                }
            };
        }

        static void Place(Transform tower)
        {
            Physics.SyncTransforms();
            Vector3 centre = new Vector3(PadCentre.x, 0f, PadCentre.y);
            float lo = float.MaxValue, hi = float.MinValue;
            for (float dx = -PadHalf; dx <= PadHalf + 0.01f; dx += 1.5f)
                for (float dz = -PadHalf; dz <= PadHalf + 0.01f; dz += 1.5f)
                {
                    if (!StoryKit.Ground(centre.x + dx, centre.z + dz, out RaycastHit h)) continue;
                    lo = Mathf.Min(lo, h.point.y);
                    hi = Mathf.Max(hi, h.point.y);
                }
            if (lo == float.MaxValue) return;

            // Level pad just above the highest grass under it; on the low side it stands on a concrete plinth.
            pivot = new Vector3(PadCentre.x - PadOffset.x, hi + 0.06f, PadCentre.y - PadOffset.y);
            tower.position = pivot;
            Physics.SyncTransforms();

            Material concrete = StoryKit.Art.concreteWall != null ? StoryKit.Art.concreteWall : StoryKit.Colour(new Color(0.55f, 0.55f, 0.52f));
            float top = pivot.y + SlabBottom + 0.02f;
            float depth = top - lo + 0.4f;
            StoryKit.Slab("Tower pad plinth", tower.parent, new Vector3(PadCentre.x, top - depth * 0.5f, PadCentre.y), Quaternion.identity,
                new Vector3(PadHalf * 2f + 0.3f, depth, PadHalf * 2f + 0.3f), concrete, 2.5f, true);
        }
    }
}
