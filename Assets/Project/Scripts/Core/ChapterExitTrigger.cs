using UnityEngine;

namespace SilentSignal
{
    /// <summary>Trigger volume that moves the player to the next chapter once the requirement is met.</summary>
    [RequireComponent(typeof(Collider))]
    public class ChapterExitTrigger : MonoBehaviour
    {
        public ChapterId current;
        public ItemId requiredItem = ItemId.None;
        public string requiredPuzzleId = "";
        public string blockedMessage = "Something is still missing here.";

        bool used;
        float nextWarning;

        void OnTriggerStay(Collider other)
        {
            if (used || !other.CompareTag("Player")) return;

            bool itemOk = requiredItem == ItemId.None || Inventory.Has(requiredItem);
            bool puzzleOk = string.IsNullOrEmpty(requiredPuzzleId) || PuzzleBase.IsSolved(requiredPuzzleId);

            if (!itemOk || !puzzleOk)
            {
                if (Time.time >= nextWarning)
                {
                    GameEvents.Toast(blockedMessage);
                    nextWarning = Time.time + 3f;
                }
                return;
            }

            used = true;
            SceneLoader.LoadNext(current);
        }
    }
}
