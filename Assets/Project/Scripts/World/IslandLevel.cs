using UnityEngine;
using UnityEngine.SceneManagement;

namespace SilentSignal.World
{
    /// <summary>The island scan was captured tilted: its waterline (where the photogrammetry stops) lies on a plane
    /// that falls 3.55 degrees from the south-east beach (~252 m) to the north-west rocks (~227 m). With a level sea,
    /// half the coast stood on a 25 m shelf above the water. At runtime (the scene is not edited) the Island is
    /// rotated so that plane is level and set just below the sea, so every shore, the beach's shallows included,
    /// meets real water.
    ///
    /// Positions measured on the unlevelled scan (the tunnel mouth, the bridge door) go through <see cref="Map"/>.
    /// Story sites given as x,z are sampled on the levelled ground, so they need nothing.</summary>
    public static class IslandLevel
    {
        // Least-squares fit of the scan's cropped edge (72 bearings, outliers above it dropped): y = A x + B z + C.
        const float A = 0.01418f, B = -0.06044f, C = 240.143f;
        // The fitted waterline goes this far below the sea, so the scan's painted shallows end up just under water.
        const float Submerge = 1.2f;
        static readonly Vector2 PivotXZ = new Vector2(0f, 10f);

        static Quaternion rotation = Quaternion.identity;
        static Vector3 from, to;
        static Scene appliedScene;

        public static bool Applied { get; private set; }
        public static Quaternion Rotation => rotation;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Applied = false; appliedScene = default; rotation = Quaternion.identity; }

        /// <summary>A point measured on the unlevelled scan, where it is after levelling.</summary>
        public static Vector3 Map(Vector3 scanPoint) => Applied ? rotation * (scanPoint - from) + to : scanPoint;

        /// <summary>An orientation measured on the unlevelled scan, after levelling.</summary>
        public static Quaternion Map(Quaternion scanRotation) => Applied ? rotation * scanRotation : scanRotation;

        /// <summary>Level the scene's Island once per load of the environment scene. Safe to call from every
        /// installer that needs the ground; the first one does the work.</summary>
        public static void Ensure(Scene scene, float seaLevel)
        {
            if (!scene.IsValid() || appliedScene == scene) return;
            Transform island = null;
            foreach (GameObject root in scene.GetRootGameObjects())
                if (root.name == "MODELS_GO_HERE") island = root.transform.Find("Island");
            if (island == null) return;

            appliedScene = scene;
            Vector3 normal = new Vector3(-A, 1f, -B).normalized;
            rotation = Quaternion.FromToRotation(normal, Vector3.up);
            from = new Vector3(PivotXZ.x, A * PivotXZ.x + B * PivotXZ.y + C, PivotXZ.y);
            to = new Vector3(PivotXZ.x, seaLevel - Submerge, PivotXZ.y);
            Applied = true;

            island.SetPositionAndRotation(Map(island.position), Map(island.rotation));
            Physics.SyncTransforms();
        }
    }
}
