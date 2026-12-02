using UnityEngine;

namespace SilentSignal
{
    /// <summary>Sits on the player camera. Looks 3 m ahead for an IInteractable and calls Interact() on E.</summary>
    public class Interactor : MonoBehaviour
    {
        public static string CurrentPrompt = "";
        public float range = 3f;

        void Update()
        {
            CurrentPrompt = "";
            if (Cursor.lockState != CursorLockMode.Locked) return;

            RaycastHit hit;
            if (!Physics.Raycast(transform.position, transform.forward, out hit, range, ~0, QueryTriggerInteraction.Ignore)) return;

            IInteractable target = hit.collider.GetComponentInParent<IInteractable>();
            if (target == null) return;

            CurrentPrompt = target.Prompt;
            if (Inp.InteractPressed()) target.Interact();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { CurrentPrompt = ""; }
    }
}
