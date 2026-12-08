using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SilentSignal
{
    /// <summary>How an interaction is driven.
    /// Press: tap E, the hand reaches and does it. Hold: keep E down while the hands do the work (prising a lid,
    /// untying twine); let go early and it eases back. Drag: hold E to take hold, then move the mouse to move the
    /// thing itself (a lever, a dial); the view stays still while you do.</summary>
    public enum UseMode { Press, Hold, Drag }

    /// <summary>Keys for the hands interactions (Input System, like the player controller).</summary>
    public static class HandsInput
    {
        public static bool UsePressed => Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
        public static bool UseHeld => Keyboard.current != null && Keyboard.current.eKey.isPressed;
        public static bool UseReleased => Keyboard.current != null && Keyboard.current.eKey.wasReleasedThisFrame;
        public static bool DropPressed => Keyboard.current != null && Keyboard.current.gKey.wasPressedThisFrame;
        public static bool BackPressed => (Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame) ||
                                          (Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame);
        public static Vector2 MouseDelta => Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero;
        public static float Scroll => Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0f;
    }

    /// <summary>Base for everything the hands can do to the world. The Interactor finds these under the
    /// crosshair, shows "key + verb", and drives them.</summary>
    public abstract class HandsInteractable : MonoBehaviour, IInteractable
    {
        public abstract string Prompt { get; }
        public virtual UseMode Mode => UseMode.Press;
        /// <summary>Offered while something is in the hands (sockets, the beacon).</summary>
        public virtual bool UsableWhileCarrying => false;
        /// <summary>Busy with its own motion (a reach in progress): the Interactor waits.</summary>
        public virtual bool Busy => false;

        public string KeyLabel => Mode switch { UseMode.Hold => "Hold E", UseMode.Drag => "Hold E + move mouse", _ => "E" };

        /// <summary>Press mode, and the start of Hold and Drag.</summary>
        public virtual void Begin() { }
        /// <summary>Hold and Drag, every frame E is down. Return true when finished.</summary>
        public virtual bool Tick(float dt, Vector2 mouse) => true;
        /// <summary>Hold and Drag: E let go (or finished).</summary>
        public virtual void Release() { }
        /// <summary>0..1 shown under the prompt while holding.</summary>
        public virtual float Progress => -1f;

        // Legacy entry (IInteractable): a plain E press.
        public void Interact() => Begin();

        protected static PlayerHands Hands => PlayerHands.Active;

        protected IEnumerator Reach(Func<Vector3> grip, bool leftHand, HandShape shape, float seconds, Action atContact, float linger = 0.18f)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                Hands?.Grab(leftHand, grip(), shape);
                yield return null;
            }
            atContact?.Invoke();
            for (float t = 0f; t < linger; t += Time.deltaTime)
            {
                Hands?.Grab(leftHand, grip(), shape);
                yield return null;
            }
        }
    }

    /// <summary>A configurable hands interaction built by story scripts: press, hold or drag, with the hand(s) on
    /// a grip point that can move as the thing moves.</summary>
    public class HandsUse : HandsInteractable
    {
        public Func<string> prompt;
        public UseMode mode = UseMode.Press;
        public HandShape shape = HandShape.Grip;
        public Func<Vector3> grip;        // where the (right) hand goes; default: this object
        public Func<Vector3> grip2;       // optional left hand
        public bool whileCarrying;
        public bool leftHand;

        // Press
        public Action onUse;
        public float reachSeconds = 0.28f;

        // Hold
        public float seconds = 1.2f;
        public Action<float> progress;    // 0..1 as the hands work
        public Action done;
        public bool easeBack = true;      // let go early and it settles back

        // Drag
        public Func<float> value;         // 0..1
        public Action<float> setValue;
        public Vector2 axis = new Vector2(0f, -1f); // mouse direction that moves value towards 1 (pull down)
        public float gain = 0.0035f;
        public Action<float> released;

        float t;
        bool holding, reaching, finished;

        public override string Prompt => prompt != null ? prompt() : "";
        public override UseMode Mode => mode;
        public override bool UsableWhileCarrying => whileCarrying;
        public override bool Busy => reaching;
        public override float Progress => mode == UseMode.Hold && holding ? t : -1f;

        Vector3 Grip1 => grip != null ? grip() : transform.position;

        public override void Begin()
        {
            finished = false;
            if (mode == UseMode.Press)
            {
                if (!reaching) StartCoroutine(PressRoutine());
                return;
            }
            holding = true;
            if (mode == UseMode.Hold && !easeBack) t = Mathf.Clamp01(t);
        }

        IEnumerator PressRoutine()
        {
            reaching = true;
            yield return Reach(() => Grip1, leftHand, shape, reachSeconds, onUse);
            reaching = false;
        }

        public override bool Tick(float dt, Vector2 mouse)
        {
            if (finished) return true;
            HoldHands();
            if (mode == UseMode.Hold)
            {
                t = Mathf.Clamp01(t + dt / Mathf.Max(0.05f, seconds));
                progress?.Invoke(t);
                if (t >= 1f) { finished = true; holding = false; done?.Invoke(); t = 0f; return true; }
                return false;
            }
            if (mode == UseMode.Drag && value != null && setValue != null)
            {
                float d = Vector2.Dot(mouse, axis.normalized) * gain;
                setValue(Mathf.Clamp01(value() + d));
            }
            return false;
        }

        public override void Release()
        {
            holding = false;
            if (mode == UseMode.Drag && value != null) released?.Invoke(value());
        }

        void HoldHands()
        {
            if (Hands == null || grip == null) return; // hands-free work (e.g. holding a carried lantern to a fire)
            Hands.Grab(leftHand, Grip1, shape);
            if (grip2 != null) Hands.Grab(!leftHand, grip2(), shape);
        }

        void Update()
        {
            // Let go of a hold part-way: it settles back as the hands come away.
            if (mode == UseMode.Hold && !holding && easeBack && t > 0f)
            {
                t = Mathf.Max(0f, t - Time.deltaTime / 0.5f);
                progress?.Invoke(t);
            }
        }

        public static HandsUse Add(GameObject go, Func<string> prompt, UseMode mode, Vector3? box = null)
        {
            if (box.HasValue) go.AddComponent<BoxCollider>().size = box.Value;
            var u = go.AddComponent<HandsUse>();
            u.prompt = prompt;
            u.mode = mode;
            return u;
        }
    }

    /// <summary>Something picked up and carried in the hands: it rides in front of him where the hand holds it,
    /// the hand gripping it, until he puts it down (G), sets it into a <see cref="CarrySocket"/>, or uses it.</summary>
    public class Carryable : HandsInteractable
    {
        public static Carryable Held { get; private set; }

        public string displayName = "it";
        public Func<bool> canTake;
        public Action onTaken, onDropped;
        public bool leftHand;
        public bool canPutDown = true;
        public HandShape shape = HandShape.Grip;
        /// <summary>Grip point in the object's local space (where the fingers close).</summary>
        public Vector3 gripLocal;
        /// <summary>Where the grip rides, relative to the view: right, up, forward.</summary>
        public Vector3 carryOffset = new Vector3(0.22f, -0.36f, 0.48f);
        public Vector3 carryEuler;

        Collider[] colliders;
        bool moving;
        Vector3 reachPoint;
        float reachWeight;

        public override string Prompt => Held == this || Held != null || (canTake != null && !canTake()) ? "" : "Pick up " + displayName;
        public override bool Busy => moving;
        public Vector3 GripWorld => transform.TransformPoint(gripLocal);

        /// <summary>Lean the held thing towards a point this frame (lowering the lantern to the kindling).</summary>
        public void ReachTowards(Vector3 point, float weight) { reachPoint = point; reachWeight = Mathf.Clamp01(weight); }

        public override void Begin()
        {
            if (Held != null || moving || (canTake != null && !canTake())) return;
            StartCoroutine(Take());
        }

        IEnumerator Take()
        {
            moving = true;
            yield return Reach(() => GripWorld, leftHand, shape, 0.3f, null, 0.05f);
            colliders = GetComponentsInChildren<Collider>();
            foreach (Collider c in colliders) c.enabled = false;
            Held = this;
            onTaken?.Invoke();
            Vector3 p0 = transform.position;
            Quaternion r0 = transform.rotation;
            for (float k = 0f; k < 1f; k += Time.deltaTime / 0.35f)
            {
                CarryPose(out Vector3 p, out Quaternion r);
                float e = Mathf.SmoothStep(0f, 1f, k);
                transform.SetPositionAndRotation(Vector3.Lerp(p0, p, e), Quaternion.Slerp(r0, r, e));
                Hands?.Grab(leftHand, GripWorld, shape);
                yield return null;
            }
            moving = false;
        }

        void CarryPose(out Vector3 pos, out Quaternion rot)
        {
            Transform v = Hands != null ? Hands.View : null;
            if (v == null) { pos = transform.position; rot = transform.rotation; return; }
            // Hang from the hand: level with the world rather than glued to the camera's pitch.
            Vector3 flatFwd = Vector3.ProjectOnPlane(v.forward, Vector3.up).normalized;
            Quaternion yaw = Quaternion.LookRotation(flatFwd.sqrMagnitude > 0f ? flatFwd : Vector3.forward, Vector3.up);
            float pitch = Mathf.Clamp(Vector3.SignedAngle(flatFwd, v.forward, v.right), -50f, 50f);
            Vector3 grip = v.position + v.right * carryOffset.x + Vector3.up * carryOffset.y + (Quaternion.AngleAxis(pitch * 0.35f, v.right) * flatFwd) * carryOffset.z;
            if (reachWeight > 0f) grip = Vector3.Lerp(grip, reachPoint, reachWeight);
            rot = yaw * Quaternion.Euler(carryEuler);
            pos = grip - rot * Vector3.Scale(gripLocal, transform.lossyScale);
        }

        void LateUpdate()
        {
            if (Held != this || moving) return;
            CarryPose(out Vector3 p, out Quaternion r);
            transform.SetPositionAndRotation(Vector3.Lerp(transform.position, p, 1f - Mathf.Exp(-18f * Time.deltaTime)),
                Quaternion.Slerp(transform.rotation, r, 1f - Mathf.Exp(-12f * Time.deltaTime)));
            reachWeight = 0f;
        }

        void Update()
        {
            if (Held == this && !moving) Hands?.Grab(leftHand, GripWorld, shape);
        }

        /// <summary>Put it down where he's looking (or at his feet).</summary>
        public void PutDown()
        {
            if (Held != this || moving || !canPutDown) return;
            StartCoroutine(Place());
        }

        IEnumerator Place()
        {
            moving = true;
            Transform v = Hands != null ? Hands.View : null;
            Vector3 target = transform.position + Vector3.down;
            if (v != null)
            {
                Vector3 from = v.position, dir = Vector3.Lerp(v.forward, Vector3.down, 0.35f).normalized;
                if (Physics.Raycast(from, dir, out RaycastHit hit, 2.6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.normal.y > 0.6f)
                    target = hit.point;
                else if (Physics.Raycast(Hands.Root.position + Hands.Root.forward * 0.6f + Vector3.up, Vector3.down, out hit, 3f))
                    target = hit.point;
            }
            Quaternion rot = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            Bounds b = Bounds();
            float lift = transform.position.y - b.min.y;
            Vector3 dest = target + Vector3.up * (lift + 0.005f);
            Vector3 p0 = transform.position;
            Quaternion r0 = transform.rotation;
            for (float k = 0f; k < 1f; k += Time.deltaTime / 0.4f)
            {
                float e = Mathf.SmoothStep(0f, 1f, k);
                transform.SetPositionAndRotation(Vector3.Lerp(p0, dest, e), Quaternion.Slerp(r0, rot, e));
                Hands?.Grab(leftHand, GripWorld, shape);
                yield return null;
            }
            transform.SetPositionAndRotation(dest, rot);
            Let();
            onDropped?.Invoke();
            moving = false;
        }

        Bounds Bounds()
        {
            var rs = GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(transform.position, Vector3.zero);
            Bounds b = rs[0].bounds;
            foreach (Renderer r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        /// <summary>Let go of it where it is (a socket took it, or it was used up).</summary>
        public void Let()
        {
            if (Held == this) Held = null;
            if (colliders != null) foreach (Collider c in colliders) if (c != null) c.enabled = true;
        }

        /// <summary>Move it from the hand into a fixed place over a short insert motion, then call back.</summary>
        public IEnumerator SetInto(Vector3 pos, Quaternion rot, float seconds, Action then)
        {
            moving = true;
            Vector3 p0 = transform.position;
            Quaternion r0 = transform.rotation;
            for (float k = 0f; k < 1f; k += Time.deltaTime / seconds)
            {
                float e = Mathf.SmoothStep(0f, 1f, k);
                transform.SetPositionAndRotation(Vector3.Lerp(p0, pos, e), Quaternion.Slerp(r0, rot, e));
                Hands?.Grab(leftHand, GripWorld, shape);
                yield return null;
            }
            transform.SetPositionAndRotation(pos, rot);
            for (float k = 0f; k < 0.15f; k += Time.deltaTime) { Hands?.Grab(leftHand, GripWorld, shape); yield return null; }
            moving = false;
            then?.Invoke();
        }

        void OnDisable() { if (Held == this) Held = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Held = null; }
    }

    /// <summary>A place a carried thing goes: a plug into its socket, a lantern onto its hook. Shown only while
    /// carrying something it takes.</summary>
    public class CarrySocket : HandsInteractable
    {
        public Func<Carryable, string> prompt;
        public Func<Vector3> slot;               // where the carried thing's grip ends up
        public Func<Quaternion> slotRotation;    // its rotation there (default: as held)
        public float insertSeconds = 0.35f;
        public Action<Carryable> onInsert;

        bool busy;
        public override bool UsableWhileCarrying => true;
        public override bool Busy => busy;
        public override string Prompt => Carryable.Held != null && prompt != null ? prompt(Carryable.Held) : "";

        public override void Begin()
        {
            Carryable item = Carryable.Held;
            if (item == null || busy || string.IsNullOrEmpty(Prompt)) return;
            busy = true;
            Quaternion rot = slotRotation != null ? slotRotation() : item.transform.rotation;
            Vector3 gripTarget = slot != null ? slot() : transform.position;
            Vector3 pos = gripTarget - rot * Vector3.Scale(item.gripLocal, item.transform.lossyScale);
            StartCoroutine(item.SetInto(pos, rot, insertSeconds, () => { busy = false; onInsert?.Invoke(item); }));
        }
    }

    /// <summary>A page, card or note he lifts up to his face and reads, then keeps or puts back.</summary>
    public class Readable : HandsInteractable
    {
        public static Readable Open { get; private set; }

        public string title, body;
        public Func<bool> available;
        public string verb = "Read";
        public string closeVerb = "Put it back";
        public bool keep;                 // goes into his pocket/notebook instead of back where it was
        public Action onClosed;

        Transform parent0;
        Vector3 pos0;
        Quaternion rot0;
        bool moving, reading;
        GUIStyle titleStyle, bodyStyle, hintStyle;
        static Texture2D paperTex;

        public override string Prompt => reading || moving || (available != null && !available()) ? "" : verb + " " + Name;
        public override bool Busy => moving;
        string Name => string.IsNullOrEmpty(title) ? "the note" : "the " + title.ToLowerInvariant();

        public override void Begin()
        {
            if (moving || reading || Open != null || (available != null && !available())) return;
            StartCoroutine(Lift());
        }

        IEnumerator Lift()
        {
            moving = true;
            Open = this;
            parent0 = transform.parent;
            pos0 = transform.position;
            rot0 = transform.rotation;
            yield return Reach(() => transform.position, false, HandShape.Pinch, 0.25f, null, 0.02f);
            IChapterPlayer p = ChapterPlayerLookup.Find();
            p?.SetControlEnabled(false);
            SynthAudio.At(World.StoryMoments.Rustle, transform.position, 0.55f, UnityEngine.Random.Range(0.9f, 1.1f), 5f);
            Vector3 a = transform.position;
            Quaternion ra = transform.rotation;
            for (float k = 0f; k < 1f; k += Time.deltaTime / 0.4f)
            {
                ReadPose(out Vector3 b, out Quaternion rb);
                float e = Mathf.SmoothStep(0f, 1f, k);
                transform.SetPositionAndRotation(Vector3.Lerp(a, b, e), Quaternion.Slerp(ra, rb, e));
                PinchHands();
                yield return null;
            }
            moving = false;
            reading = true;
        }

        void ReadPose(out Vector3 pos, out Quaternion rot)
        {
            Transform v = Hands != null ? Hands.View : Camera.main.transform;
            pos = v.position + v.forward * 0.36f - v.up * 0.05f;
            // The page's face (its thin axis) towards the eyes, upright in the view.
            Vector3 size = LocalSize();
            Vector3 thin = size.x <= size.y && size.x <= size.z ? Vector3.right : size.y <= size.z ? Vector3.up : Vector3.forward;
            Quaternion faceToEyes = Quaternion.LookRotation(-v.forward, v.up);
            Quaternion localThinToZ = Quaternion.FromToRotation(thin, Vector3.forward);
            rot = faceToEyes * localThinToZ;
        }

        Vector3 LocalSize()
        {
            var mf = GetComponent<MeshFilter>();
            return mf != null && mf.sharedMesh != null ? Vector3.Scale(mf.sharedMesh.bounds.size, transform.localScale) : transform.localScale;
        }

        void PinchHands()
        {
            if (Hands == null || Hands.View == null) return;
            Transform v = Hands.View;
            float half = 0.11f;
            Hands.Hold(true, transform.position - v.right * half - v.up * 0.03f + v.forward * 0.01f, v.up, v.forward, HandShape.Pinch);
            Hands.Hold(false, transform.position + v.right * half - v.up * 0.03f + v.forward * 0.01f, v.up, v.forward, HandShape.Pinch);
        }

        void Update()
        {
            if (!reading) return;
            ReadPose(out Vector3 p, out Quaternion r);
            transform.SetPositionAndRotation(p, r);
            PinchHands();
            if (HandsInput.UsePressed || HandsInput.BackPressed) StartCoroutine(Close());
        }

        IEnumerator Close()
        {
            reading = false;
            moving = true;
            SynthAudio.At(World.StoryMoments.Rustle, transform.position, 0.45f, UnityEngine.Random.Range(1f, 1.2f), 5f);
            Vector3 a = transform.position;
            Quaternion ra = transform.rotation;
            Transform v = Hands != null ? Hands.View : null;
            Vector3 b = keep && v != null ? v.position - v.up * 0.7f + v.right * 0.15f : pos0;
            for (float k = 0f; k < 1f; k += Time.deltaTime / 0.35f)
            {
                float e = Mathf.SmoothStep(0f, 1f, k);
                transform.SetPositionAndRotation(Vector3.Lerp(a, b, e), Quaternion.Slerp(ra, keep ? ra : rot0, e));
                if (!keep) Hands?.Grab(false, transform.position, HandShape.Pinch);
                yield return null;
            }
            if (keep) gameObject.SetActive(false);
            else transform.SetPositionAndRotation(pos0, rot0);
            ChapterPlayerLookup.Find()?.SetControlEnabled(true);
            moving = false;
            Open = null;
            onClosed?.Invoke();
        }

        void OnGUI()
        {
            if (!reading) return;
            if (paperTex == null)
            {
                paperTex = new Texture2D(1, 1);
                paperTex.SetPixel(0, 0, new Color(0.86f, 0.82f, 0.71f, 0.97f));
                paperTex.Apply();
            }
            if (titleStyle == null)
            {
                titleStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(16, Screen.height / 34), fontStyle = FontStyle.Bold, wordWrap = true };
                titleStyle.normal.textColor = new Color(0.18f, 0.15f, 0.12f);
                bodyStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(14, Screen.height / 46), wordWrap = true };
                bodyStyle.normal.textColor = new Color(0.16f, 0.14f, 0.12f);
                hintStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(13, Screen.height / 52), alignment = TextAnchor.MiddleCenter };
                hintStyle.normal.textColor = new Color(1f, 1f, 1f, 0.85f);
            }
            float w = Mathf.Min(Screen.width * 0.42f, 620f), h = Mathf.Min(Screen.height * 0.6f, 520f);
            var r = new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f - Screen.height * 0.03f, w, h);
            GUI.DrawTexture(r, paperTex);
            var inner = new Rect(r.x + 28f, r.y + 22f, r.width - 56f, r.height - 44f);
            float th = titleStyle.CalcHeight(new GUIContent(title), inner.width);
            GUI.Label(new Rect(inner.x, inner.y, inner.width, th), title, titleStyle);
            GUI.Label(new Rect(inner.x, inner.y + th + 12f, inner.width, inner.height - th - 12f), body, bodyStyle);
            GUI.Label(new Rect(0f, r.yMax + 14f, Screen.width, 28f), "E   " + closeVerb, hintStyle);
        }

        void OnDisable()
        {
            if (Open != this) return;
            Open = null;
            ChapterPlayerLookup.Find()?.SetControlEnabled(true);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Open = null; }
    }
}
