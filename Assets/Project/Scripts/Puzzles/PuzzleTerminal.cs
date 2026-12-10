using UnityEngine;

namespace SilentSignal
{
    /// <summary>PLACEHOLDER puzzle: solves on E so the whole game can be played start to finish today.
    /// Member C replaces it with the real puzzle (derive from PuzzleBase, keep the same puzzleId).</summary>
    public class PuzzleTerminal : PuzzleBase, IInteractable
    {
        public string displayName = "Puzzle terminal";
        [SerializeField] string interactionPrompt;
        public ItemId rewardItem = ItemId.None;
        public bool restoresNetwork;
        public ObjectiveId objectiveAfterSolve = ObjectiveId.None;

        public string Prompt
        {
            get
            {
                if (Solved) return displayName + " (done)";
                return string.IsNullOrEmpty(interactionPrompt) ? "Use " + displayName : interactionPrompt;
            }
        }

        public void Interact()
        {
            if (Solved) return;
            MarkSolved();
            Inventory.Add(rewardItem);
            if (restoresNetwork) NetworkState.RestoreAll();
            if (objectiveAfterSolve != ObjectiveId.None) ObjectiveManager.Advance(objectiveAfterSolve);
            GameEvents.Toast("Solved: " + displayName);
        }
    }
}
