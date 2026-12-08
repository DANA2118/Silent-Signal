using System;
using System.Collections;
using UnityEngine;

namespace SilentSignal
{
    /// <summary>Put on any model (needs a non-trigger collider). Pick the ItemId in the Inspector.
    /// The hands do the taking: with holdSeconds 0 a tap of E reaches out and takes it; otherwise E is held while
    /// both hands work at it (prising a crate, untying twine), and letting go early stops.</summary>
    public class Pickup : HandsInteractable
    {
        public ItemId item = ItemId.None;
        public string displayName = "Item";
        public bool spin = true;
        public bool keepProp;
        public string interactionPrompt;
        public ItemId requiredItem;
        /// <summary>Seconds of hands-on work (hold E). 0: a single reach (tap E).</summary>
        public float holdSeconds;
        public HandShape shape = HandShape.Grip;
        /// <summary>Where the hands go (default: the top of the object). Second point: the other hand, if any.</summary>
        public Func<Vector3> grip, grip2;
        public Action<float> working;
        public Action collected;

        float t;
        bool holding, reaching;

        bool CanCollect => requiredItem == ItemId.None || Inventory.Has(requiredItem);

        public override UseMode Mode => holdSeconds > 0f && CanCollect ? UseMode.Hold : UseMode.Press;
        public override bool Busy => reaching;
        public override float Progress => holding ? t : -1f;

        public override string Prompt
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
            if (!holding && t > 0f)
            {
                t = Mathf.Max(0f, t - Time.deltaTime / 0.6f);
                working?.Invoke(t);
            }
        }

        Vector3 Top()
        {
            if (grip != null) return grip();
            var rs = GetComponentsInChildren<Renderer>();
            Bounds b = new Bounds(transform.position, Vector3.zero);
            bool any = false;
            foreach (Renderer r in rs) if (r.enabled) { if (!any) b = r.bounds; else b.Encapsulate(r.bounds); any = true; }
            if (!any) foreach (Collider c in GetComponentsInChildren<Collider>()) { b = c.bounds; break; }
            return new Vector3(b.center.x, b.max.y, b.center.z);
        }

        public override void Begin()
        {
            if (Inventory.Has(item) || !CanCollect || reaching) return;
            if (Mode == UseMode.Hold) { holding = true; return; }
            StartCoroutine(Take());
        }

        IEnumerator Take()
        {
            reaching = true;
            yield return Reach(Top, false, shape, 0.3f, Collect, keepProp ? 0.2f : 0.05f);
            reaching = false;
        }

        public override bool Tick(float dt, Vector2 mouse)
        {
            if (!holding) return true;
            HoldHands();
            t = Mathf.Clamp01(t + dt / holdSeconds);
            working?.Invoke(t);
            if (t < 1f) return false;
            holding = false;
            t = 0f;
            Collect();
            return true;
        }

        public override void Release() { holding = false; }

        void HoldHands()
        {
            if (Hands == null || Hands.View == null) return;
            // The hands work, not freeze: a small rhythm as they prise or pick at it.
            Vector3 jiggle = Hands.View.up * (Mathf.Sin(Time.time * 11f) * 0.012f);
            Vector3 a = Top();
            if (grip2 != null)
            {
                Hands.Grab(false, a + jiggle, shape);
                Hands.Grab(true, grip2() - jiggle, shape);
                return;
            }
            // On the default grip (the top), take hold a little past the near edge, where he can see his hands.
            Vector3 fwd = Vector3.ProjectOnPlane(Hands.View.forward, Vector3.up).normalized;
            if (grip == null) a += fwd * 0.12f;
            Vector3 side = Hands.View.right * 0.16f;
            Hands.Grab(false, a + side + jiggle, shape);
            Hands.Grab(true, a - side - jiggle, shape);
        }

        void Collect()
        {
            if (Inventory.Has(item) || !CanCollect) return;
            Inventory.Add(item);
            collected?.Invoke();
            if (!keepProp)
            {
                GameEvents.Toast("Picked up: " + displayName);
                Destroy(gameObject);
            }
        }
    }
}
