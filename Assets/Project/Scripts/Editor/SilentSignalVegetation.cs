using UnityEditor;
using UnityEngine;

namespace SilentSignal.EditorTools
{
    /// <summary>Re-runs the island dressing with its vegetation rules (IslandDressing + IslandVegetation). The dressing is
    /// built at runtime, so this works in Play mode; the counts go to the console.</summary>
    static class SilentSignalVegetation
    {
        [MenuItem("Silent Signal/Island/Re-run Vegetation Placement (Play mode)", false, 120)]
        static void Rerun()
        {
            if (Story.IslandDressing.Rebuild())
                Debug.Log("[SilentSignal] Island dressing is being rebuilt; the vegetation counts follow when it is done.");
            else
                Debug.LogWarning("[SilentSignal] The island dressing has not been built yet (enter Play mode in IslandSurvival and wait for the island).");
        }

        [MenuItem("Silent Signal/Island/Re-run Vegetation Placement (Play mode)", true)]
        static bool CanRerun() => Application.isPlaying;

        [MenuItem("Silent Signal/Island/Show Last Vegetation Report", false, 121)]
        static void Report() => Debug.Log("[SilentSignal] " + Story.IslandDressing.LastVegetation);
    }
}
