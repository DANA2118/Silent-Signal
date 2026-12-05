using System;
using UnityEngine;

namespace SilentSignal
{
    sealed class IslandStoryInteraction : MonoBehaviour, IInteractable
    {
        Func<string> describe;
        Action use;
        public string Prompt => describe?.Invoke() ?? "";

        public void SetAction(Func<string> description, Action action)
        {
            describe = description;
            use = action;
        }

        public void Interact()
        {
            if (!string.IsNullOrEmpty(Prompt)) use?.Invoke();
        }
    }
}
