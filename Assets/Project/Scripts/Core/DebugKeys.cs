using UnityEngine;

namespace SilentSignal
{
    /// <summary>Test shortcuts so nobody has to replay earlier chapters. Editor and development builds only.
    /// Remove or keep behind Debug.isDebugBuild for the final build (Expo demo can keep them on purpose).</summary>
    public class DebugKeys : MonoBehaviour
    {
        void Update()
        {
            if (!(Application.isEditor || Debug.isDebugBuild)) return;
            if (IslandSurvivalEpisode.IsLoaded) return;

            for (int n = 1; n <= 7; n++)
            {
                if (Inp.FKeyPressed(n))
                {
                    if (n > 1) Inventory.GiveAll();
                    if (n >= 7) NetworkState.RestoreAll();
                    SceneLoader.LoadChapter((ChapterId)n);
                }
            }
            if (Inp.FKeyPressed(8)) { Inventory.GiveAll(); GameEvents.Toast("DEBUG: all items given"); }
            if (Inp.FKeyPressed(9)) { NetworkState.RestoreAll(); GameEvents.Toast("DEBUG: power network restored"); }
        }
    }
}
