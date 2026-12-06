using UnityEngine;

namespace SilentSignal
{
    /// <summary>Put on any model (needs a non-trigger collider). Pick the ItemId in the Inspector.</summary>
    public class Pickup : MonoBehaviour, IInteractable
    {
        public ItemId item = ItemId.None;
        public string displayName = "Item";
        public bool spin = true;
        public bool keepProp;
        public string interactionPrompt;
        public ItemId requiredItem;

        bool CanCollect => requiredItem == ItemId.None || Inventory.Has(requiredItem);

        public string Prompt
        {
            get
            {
                if (Inventory.Has(item)) return "";
                if (!CanCollect) return "Read the island survey first";
                return string.IsNullOrEmpty(interactionPrompt) ? (keepProp ? "Search " : "Pick up ") + displayName : interactionPrompt;
            }
        }

        void Start()
        {
            // already collected earlier in this run (chapter reloaded)
            if (!keepProp && item != ItemId.None && Inventory.Has(item)) Destroy(gameObject);
        }

        void Update()
        {
            if (spin) transform.Rotate(0f, 45f * Time.deltaTime, 0f, Space.World);
        }

        public void Interact()
        {
            if (Inventory.Has(item) || !CanCollect) return;
            Inventory.Add(item);
            if (!keepProp)
            {
                GameEvents.Toast("Picked up: " + displayName);
                Destroy(gameObject);
            }
        }
    }
}
