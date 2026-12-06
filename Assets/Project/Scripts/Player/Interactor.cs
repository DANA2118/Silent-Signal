using UnityEngine;

namespace SilentSignal
{
    /// <summary>Sits on the player camera. Looks 3 m ahead for an IInteractable and calls Interact() on E.</summary>
    public class Interactor : MonoBehaviour
    {
        public static string CurrentPrompt = "";
        public float range = 3f;
        readonly RaycastHit[] hits = new RaycastHit[16];
        Transform playerRoot;

        void Awake()
        {
            var controller = GetComponentInParent<CharacterController>();
            if (controller != null) playerRoot = controller.transform;
        }

        void Update()
        {
            CurrentPrompt = "";
            if (Cursor.lockState != CursorLockMode.Locked) return;

            Collider closest = null;
            float nearest = float.PositiveInfinity;
            int count = Physics.RaycastNonAlloc(transform.position, transform.forward, hits, range, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.distance >= nearest || (playerRoot != null && hit.collider.transform.IsChildOf(playerRoot))) continue;
                closest = hit.collider;
                nearest = hit.distance;
            }
            if (closest == null) return;

            IInteractable target = closest.GetComponentInParent<IInteractable>();
            if (target == null) return;

            CurrentPrompt = target.Prompt;
            if (Inp.InteractPressed()) target.Interact();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { CurrentPrompt = ""; }
    }
}
