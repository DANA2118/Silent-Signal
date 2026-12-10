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
        /// <summary>Optional: poses the hands itself for this much of the work (0..1), instead of the default grips.</summary>
        public Action<float> hands;
        public Action collected;
        /// <summary>Optional: a page he reads once the work is done; putting it away is what collects it.</summary>
        public Func<Readable> readFirst;
        bool readingFirst;

        float t;
        bool holding, reaching;

        bool CanCollect => requiredItem == ItemId.None || Inventory.Has(requiredItem);

        public override UseMode Mode => holdSeconds > 0f && CanCollect ? UseMode.Hold : UseMode.Press;
        public override bool Busy => reaching;
        public override float Progress => holding ? t : -1f;
        public override bool Engaged => BothReached;

        public override string Prompt
        {
            get
            {
                if (Inventory.Has(item) || readingFirst) return "";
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
            Bounds b = PropBounds();
            return new Vector3(b.center.x, b.max.y, b.center.z);
        }

        Bounds PropBounds()
        {
            var rs = GetComponentsInChildren<Renderer>();
            Bounds b = new Bounds(transform.position, Vector3.zero);
            bool any = false;
            foreach (Renderer r in rs) if (r.enabled) { if (!any) b = r.bounds; else b.Encapsulate(r.bounds); any = true; }
            if (!any) foreach (Collider c in GetComponentsInChildren<Collider>()) { b = c.bounds; break; }
            return b;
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
            if (!Engaged) return false;   // stepping in / reaching down to it
            t = Mathf.Clamp01(t + dt / holdSeconds);
            working?.Invoke(t);
            if (t < 1f) return false;
            holding = false;
            t = 0f;
            Collect();
            return true;
        }

        public override void Release() { holding = false; }

        protected virtual void HoldHands()
        {
            if (Hands == null || Hands.View == null) return;
            if (hands != null) { hands(Mathf.Max(0f, t)); return; }
            // The hands work, not freeze: a small rhythm as they prise or pick at it.
            Vector3 jiggle = Engaged ? Hands.View.up * (Mathf.Sin(Time.time * 11f) * 0.012f) : Vector3.zero;
            Transform gl = GripMarker(true), gr = GripMarker(false);
            if (gl != null && gr != null)
            {
                Hands.Grab(true, gl.position + jiggle, shape);
                Hands.Grab(false, gr.position - jiggle, shape);
                return;
            }
            Vector3 a = Top();
            if (grip2 != null)
            {
                Hands.Grab(false, a + jiggle, shape);   // PlayerHands swaps them if these end up crossed
                Hands.Grab(true, grip2() - jiggle, shape);
                return;
            }
            Vector3 side = Hands.View.right * 0.16f;
            if (grip == null)
            {
                // Both hands on the lid's near edge, shoulder-width apart, where he can see them (the middle of a
                // wide lid is out of reach from where he stands).
                Bounds b = PropBounds();
                Vector3 right = Vector3.ProjectOnPlane(Hands.View.right, Vector3.up).normalized;
                Vector3 fwd = Vector3.ProjectOnPlane(Hands.View.forward, Vector3.up).normalized;
                float halfAcross = b.extents.x * Mathf.Abs(right.x) + b.extents.z * Mathf.Abs(right.z);
                float halfDeep = b.extents.x * Mathf.Abs(fwd.x) + b.extents.z * Mathf.Abs(fwd.z);
                side = right * Mathf.Clamp(halfAcross - 0.03f, 0.08f, 0.3f);
                a -= fwd * Mathf.Max(0f, halfDeep - 0.07f);
            }
            Hands.Grab(false, a + side + jiggle, shape);
            Hands.Grab(true, a - side - jiggle, shape);
        }

        protected virtual void Collect()
        {
            if (Inventory.Has(item) || !CanCollect) return;
            Readable page = readFirst?.Invoke();
            readFirst = null;
            if (page != null)
            {
                readingFirst = true;
                page.onClosed = () => { readingFirst = false; Collect(); };
                page.Begin();
                return;
            }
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
