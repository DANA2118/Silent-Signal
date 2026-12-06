using UnityEngine;

namespace SilentSignal
{
    sealed class IslandSpillwayEntrance : MonoBehaviour, IInteractable
    {
        public IslandSurvivalEpisode Episode { get; set; }

        public string Prompt => Episode.SpillwayPrompt;

        public void Interact()
        {
            Episode.ReachSpillway();
        }
    }
}
