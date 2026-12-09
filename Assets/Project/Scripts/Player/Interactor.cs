using UnityEngine;

namespace SilentSignal
{
    /// <summary>Sits on the player camera. Looks 3 m ahead for something to touch and drives it the way modern
    /// first-person games do:
    ///   E (tap)              reach and do it (pick up, open, read)
    ///   E (hold)             keep the hands working (prise, untie, lift a lid); let go early and it eases back
    ///   E (hold) + mouse     take hold and move the thing itself (levers, dials); the view stays still meanwhile
    ///   G                    put down what you are carrying
    ///   right mouse / Q      put a page back, step back from a hold
    /// Old IInteractable objects still work as a plain tap.</summary>
    public class Interactor : MonoBehaviour
    {
        public static string CurrentPrompt = "";
        public static string CurrentKey = "E";
        public static string CarryHint = "";
        /// <summary>0..1 while a Hold interaction is under way; negative otherwise.</summary>
        public static float CurrentProgress = -1f;

        public float range = 3f;
        readonly RaycastHit[] hits = new RaycastHit[16];
        Transform playerRoot;
        HandsInteractable using_;
        bool lookFrozen;

        void Awake()
        {
            var controller = GetComponentInParent<CharacterController>();
            if (controller != null) playerRoot = controller.transform;
        }

        void Update()
        {
            CurrentPrompt = "";
            CurrentKey = "E";
            CarryHint = "";
            CurrentProgress = -1f;

            // An interaction in progress keeps the hands until E is let go (or it finishes).
            if (using_ != null)
            {
                bool held = HandsInput.UseHeld && !HandsInput.BackPressed && using_.isActiveAndEnabled;
                bool finished = held && using_.Tick(Time.deltaTime, HandsInput.MouseDelta);
                if (!held || finished)
                {
                    using_.Release();
                    using_ = null;
                    FreezeLook(false);
                }
                else
                {
                    // A drag takes the mouse only once the hand is on the thing (he steps in first, view free).
                    if (!lookFrozen && using_.Mode == UseMode.Drag && using_.Engaged) FreezeLook(true);
                    CurrentPrompt = using_.Prompt;
                    CurrentKey = using_.KeyLabel;
                    CurrentProgress = using_.Progress;
                    return;
                }
            }

            if (Readable.Open != null || Cursor.lockState != CursorLockMode.Locked) return;

            Carryable held_ = Carryable.Held;
            if (held_ != null)
            {
                CarryHint = held_.canPutDown ? "G   Put down " + held_.displayName : "";
                if (HandsInput.DropPressed && held_.canPutDown) { held_.PutDown(); return; }
            }

            IInteractable target = Look();
            if (target == null) return;

            var hands = target as HandsInteractable;
            if (held_ != null && (hands == null || !hands.UsableWhileCarrying)) return; // hands are full
            string prompt = target.Prompt;
            if (string.IsNullOrEmpty(prompt) || (hands != null && hands.Busy)) return;

            CurrentPrompt = prompt;
            CurrentKey = hands != null ? hands.KeyLabel : "E";
            if (!Inp.InteractPressed()) return;

            if (hands == null) { target.Interact(); return; }
            hands.Begin();
            if (hands.Mode != UseMode.Press)
            {
                using_ = hands;
                FreezeLook(hands.Mode == UseMode.Drag && hands.Engaged);
            }
        }

        IInteractable Look()
        {
            Collider closest = null;
            float nearest = float.PositiveInfinity;
            int count = Physics.RaycastNonAlloc(transform.position, transform.forward, hits, range, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.distance >= nearest || (playerRoot != null && hit.collider.transform.IsChildOf(playerRoot))) continue;
                if (Carryable.Held != null && hit.collider.transform.IsChildOf(Carryable.Held.transform)) continue;
                closest = hit.collider;
                nearest = hit.distance;
            }
            return closest != null ? closest.GetComponentInParent<IInteractable>() : null;
        }

        /// <summary>While dragging a lever or dial the mouse moves the thing, not the view (and he stands still).</summary>
        void FreezeLook(bool on)
        {
            if (on == lookFrozen) return;
            lookFrozen = on;
            ChapterPlayerLookup.Find()?.SetControlEnabled(!on);
        }

        void OnDisable() { if (lookFrozen) FreezeLook(false); using_ = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { CurrentPrompt = ""; CurrentKey = "E"; CarryHint = ""; CurrentProgress = -1f; }
    }
}
