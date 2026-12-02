using UnityEngine;

namespace SilentSignal
{
    /// <summary>Put on any model (needs a non-trigger collider). Pick the ItemId in the Inspector.</summary>
    public class Pickup : MonoBehaviour, IInteractable
    {
        public ItemId item = ItemId.None;
        public string displayName = "Item";
        public bool spin = true;

        public string Prompt { get { return "Pick up " + displayName; } }

        void Start()
        {
            // already collected earlier in this run (chapter reloaded)
            if (item != ItemId.None && Inventory.Has(item)) Destroy(gameObject);
        }

        void Update()
        {
            if (spin) transform.Rotate(0f, 45f * Time.deltaTime, 0f, Space.World);
        }

        public void Interact()
        {
            Inventory.Add(item);
            GameEvents.Toast("Picked up: " + displayName);
            Destroy(gameObject);
        }
    }
}
