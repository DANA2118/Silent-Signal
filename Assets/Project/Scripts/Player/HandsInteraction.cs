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
        /// <summary>Hold and Drag: the hands are on it (in reach, blended in). Progress and dragging wait for this.</summary>
        public virtual bool Engaged => true;

        // Legacy entry (IInteractable): a plain E press.
        public void Interact() => Begin();

        protected static PlayerHands Hands => PlayerHands.Active;

        /// <summary>An authored grip point: an empty child named "GripL" / "GripR" placed where that hand goes.</summary>
        protected Transform GripMarker(bool leftHand)
        {
            Transform t = transform.Find(leftHand ? "GripL" : "GripR");
            if (t != null) return t;
            foreach (Transform c in GetComponentsInChildren<Transform>(true))
                if (c.name == (leftHand ? "GripL" : "GripR")) return c;
            return null;
        }

        protected bool BothReached => Hands == null || (Hands.Reached(true) && Hands.Reached(false));

        /// <summary>Put a hand on grip; atContact fires once the hand is actually there (he steps/leans in first),
        /// never sooner than seconds, and gives up waiting after a few seconds.</summary>
        protected IEnumerator Reach(Func<Vector3> grip, bool leftHand, HandShape shape, float seconds, Action atContact, float linger = 0.18f)
        {
            for (float t = 0f; t < seconds || (Hands != null && !Hands.Reached(leftHand) && t < seconds + 2.5f); t += Time.deltaTime)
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
        public Func<float> lean;
        /// <summary>Small things on the ground: his body ignores their colliders (only the look ray finds them),
        /// so stepping in to reach them never walks him up onto them.</summary>
        public bool walkThrough;          // extra bend at the waist while working it (degrees), e.g. into a lever

        float t;
        bool holding, reaching, finished;

        public override string Prompt => prompt != null ? prompt() : "";
        public override UseMode Mode => mode;
        public override bool UsableWhileCarrying => whileCarrying;
        public override bool Busy => reaching;
        public override float Progress => mode == UseMode.Hold && holding ? t : -1f;
        public override bool Engaged => grip == null || Hands == null ||
                                        (Hands.Reached(leftHand) && (grip2 == null || Hands.Reached(!leftHand)));

        Vector3 Grip1 => grip != null ? grip() : transform.position;

        public override void Begin()
        {
            finished = false;
            if (walkThrough && Hands != null)
            {
                CharacterController body = Hands.GetComponentInParent<CharacterController>();
                if (body != null) foreach (Collider c in GetComponentsInChildren<Collider>()) Physics.IgnoreCollision(body, c);
            }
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
            if (!Engaged) return false; // still stepping in / reaching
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
            if (lean != null) Hands.LeanInto(lean());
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
            // The camera sits well in front of the shoulders: keep the hand within a relaxed reach of its shoulder
            // (pull the grip back towards him), but never behind the near edge of the view.
            Vector3 shoulder = Hands.Shoulder(leftHand);
            float maxReach = PlayerHands.ComfortReach + 0.03f;
            for (int i = 0; i < 4 && Vector3.Distance(grip, shoulder) > maxReach; i++)
            {
                float ahead = Vector3.Dot(grip - v.position, flatFwd);
                if (ahead <= 0.16f) break;
                grip -= flatFwd * Mathf.Min(ahead - 0.16f, Vector3.Distance(grip, shoulder) - maxReach);
            }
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
            Vector3 normal = Vector3.up;
            if (v != null)
            {
                Vector3 from = v.position, dir = Vector3.Lerp(v.forward, Vector3.down, 0.35f).normalized;
                if (Surface(from, dir, 2.6f, out RaycastHit hit) && hit.normal.y > 0.6f)
                { target = hit.point; normal = hit.normal; }
                else if (Surface(Hands.Root.position + Hands.Root.forward * 0.6f + Vector3.up, Vector3.down, 3f, out hit))
                { target = hit.point; normal = hit.normal.y > 0.6f ? hit.normal : Vector3.up; }
            }
            // Upright, settled onto the surface's slope (a little: things don't stand on a 30 degree tilt).
            Quaternion rot = Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, normal, 0.6f)) *
                             Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            // Measure how far the pivot sits above its lowest point in the pose it will land in, not the carried one,
            // so it rests on the surface instead of floating or sinking into it.
            Vector3 p0 = transform.position;
            Quaternion r0 = transform.rotation;
            transform.rotation = rot;
            Bounds b = Bounds();
            float lift = transform.position.y - b.min.y;
            transform.rotation = r0;
            Vector3 dest = target + Vector3.up * (lift + 0.003f);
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

        static readonly RaycastHit[] surfaceHits = new RaycastHit[12];

        /// <summary>The nearest solid surface along the ray that isn't the player or the carried thing itself.</summary>
        bool Surface(Vector3 from, Vector3 dir, float length, out RaycastHit best)
        {
            best = default;
            float near = float.MaxValue;
            Transform me = Hands != null ? Hands.Root : null;
            int n = Physics.RaycastNonAlloc(from, dir, surfaceHits, length, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Transform t = surfaceHits[i].collider.transform;
                if (surfaceHits[i].collider is CharacterController || (me != null && t.IsChildOf(me)) || t.IsChildOf(transform)) continue;
                if (surfaceHits[i].distance >= near) continue;
                near = surfaceHits[i].distance;
                best = surfaceHits[i];
            }
            return near < float.MaxValue;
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

    /// <summary>A page, card or note: he takes it in his hands, brings it up to chest height to read, and the text
    /// appears on a close-up model of the paper.</summary>
    public class Readable : HandsInteractable
    {
        public static Readable Open { get; private set; }

        public string title, body;
        public Func<bool> available;
        public string verb = "Read";
        public string closeVerb = "Put it back";
        public bool keep;                 // goes into his pocket/notebook instead of back where it was
        public Action onClosed;

        /// <summary>Held page: this far from the eyes, and this far below them (chest height), face tilted to the eyes.</summary>
        static float ReadDistance => HandTuning.Get.readDistance;
        static float ReadDrop => HandTuning.Get.readDrop;
        /// <summary>Most of the view the held page may cover (its larger side, as a fraction of the view height).</summary>
        const float MaxViewFraction = 0.4f;
        /// <summary>After taking it, he stands back this far (flat) from where it was, to read it.</summary>
        const float BackClearance = 0.85f;
        /// <summary>Nearest (level, in front of the eyes) the page is ever held.</summary>
        const float MinAhead = 0.16f;
        float heldDistance = 0.45f;

        Vector3 pos0, scale0;
        Quaternion rot0;
        bool moving, reading;
        Renderer[] renderers;
        GUIStyle titleStyle, bodyStyle, hintStyle;
        static Texture2D paperTex;
        ReadingPaper readingPaper;
        static readonly RaycastHit[] wallHits = new RaycastHit[8];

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
            pos0 = transform.position;
            rot0 = transform.rotation;
            scale0 = transform.localScale;
            if (keep) ReadingPaper.Dress(gameObject);
            renderers = GetComponentsInChildren<Renderer>();
            // One hand takes it off the wall / out of the box (waits until the hand is really on it).
            for (float t = 0f; t < 0.25f || (Hands != null && !Hands.Reached(false) && t < 2.75f); t += Time.deltaTime)
            {
                PinchHands(false);     // the right hand takes it by its side edge
                yield return null;
            }
            IChapterPlayer p = ChapterPlayerLookup.Find();
            p?.SetControlEnabled(false);
            lookStart = (p as FirstPersonController)?.Pitch ?? 0f;
            SynthAudio.At(World.StoryMoments.Rustle, transform.position, 0.55f, UnityEngine.Random.Range(0.9f, 1.1f), 5f);
            Vector3 a = transform.position;
            Quaternion ra = transform.rotation;
            for (float k = 0f; k < 1f; k += Time.deltaTime / 0.45f)
            {
                ReadPose(out Vector3 b, out Quaternion rb);
                float e = Mathf.SmoothStep(0f, 1f, k);
                transform.SetPositionAndRotation(Vector3.Lerp(a, b, e), Quaternion.Slerp(ra, rb, e));
                transform.localScale = Vector3.Lerp(scale0, ReadScale(), e);
                Hands?.BackAway(pos0, BackClearance);
                PinchHands();
                LookAtPage(p);
                yield return null;
            }
            // A moment with the page in both hands, then show the close-up reading model.
            for (float k = 0f; k < HandTuning.Get.readPause; k += Time.deltaTime) { Hands?.BackAway(pos0, BackClearance); HoldAtChest(); LookAtPage(p); yield return null; }
            Show(false);
            readingPaper = ReadingPaper.Create(Camera.main, title, body);
            moving = false;
            reading = true;
        }

        float lookStart;

        /// <summary>The eyes go down to the page as it comes up: eases the view's pitch toward it, at most 20 degrees
        /// further down than he was looking (and never up).</summary>
        void LookAtPage(IChapterPlayer player)
        {
            if (!(player is FirstPersonController fpc) || player.ViewPivot == null) return;
            Vector3 to = transform.position - player.ViewPivot.position;
            float want = -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg; // + = down
            float target = Mathf.Clamp(want, lookStart, lookStart + 20f);
            fpc.SetPitch(Mathf.MoveTowards(fpc.Pitch, target, 45f * Time.deltaTime));
        }

        void HoldAtChest()
        {
            ReadPose(out Vector3 p, out Quaternion r);
            transform.SetPositionAndRotation(p, r);
            PinchHands();
        }

        void Show(bool on)
        {
            if (renderers == null) return;
            foreach (Renderer r in renderers) if (r != null) r.enabled = on;
        }

        /// <summary>Chest height in front of him, face tilted up to the eyes. Placed from the body (level forward,
        /// world down), not the camera's pitch: looking down at a table must not pull the page into his chest.</summary>
        void ReadPose(out Vector3 pos, out Quaternion rot)
        {
            Transform v = Hands != null ? Hands.View : Camera.main.transform;
            Vector3 flat = Vector3.ProjectOnPlane(v.forward, Vector3.up);
            if (flat.sqrMagnitude < 1e-4f) flat = Vector3.ProjectOnPlane(v.up, Vector3.up);
            flat.Normalize();
            float ahead = Mathf.Sqrt(ReadDistance * ReadDistance - ReadDrop * ReadDrop);
            Vector3 chest = v.position - Vector3.up * ReadDrop;
            // No farther than his hands reach comfortably: the view sits well in front of the shoulders, so up to
            // 0.45 m from the eyes where the arms allow it, never nearer than MinAhead.
            if (Hands != null)
            {
                Vector3 mid = (Hands.Shoulder(true) + Hands.Shoulder(false)) * 0.5f;
                while (ahead > MinAhead && Vector3.Distance(mid, chest + flat * ahead - Vector3.up * 0.12f) > PlayerHands.ComfortReach + 0.08f)
                    ahead -= 0.01f;
            }
            // Standing at the wall he took it from: hold it closer rather than into the wall.
            int n = Physics.SphereCastNonAlloc(chest - flat * 0.1f, 0.08f, flat, wallHits, ahead + 0.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider c = wallHits[i].collider;
                if (c.transform.IsChildOf(transform) || (Hands != null && Hands.Root != null && c.transform.IsChildOf(Hands.Root))) continue;
                ahead = Mathf.Max(MinAhead, Mathf.Min(ahead, wallHits[i].distance - 0.1f - 0.04f));
            }
            pos = chest + flat * ahead;
            heldDistance = Vector3.Distance(pos, v.position);
            Vector3 toEyes = (v.position - pos).normalized;
            Quaternion faceToEyes = Quaternion.LookRotation(toEyes, Vector3.ProjectOnPlane(Vector3.up, toEyes));
            rot = faceToEyes * Quaternion.FromToRotation(ThinAxis(), Vector3.forward);
        }

        Vector3 ThinAxis()
        {
            Vector3 size = LocalSize();
            return size.x <= size.y && size.x <= size.z ? Vector3.right : size.y <= size.z ? Vector3.up : Vector3.forward;
        }

        /// <summary>Shrink a big sheet (the wall diagram) so the held page stays well under half the view.</summary>
        Vector3 ReadScale()
        {
            Camera cam = Camera.main;
            float viewH = 2f * heldDistance * Mathf.Tan((cam != null ? cam.fieldOfView : 60f) * 0.5f * Mathf.Deg2Rad);
            Vector3 size = LocalSize();
            float largest = Mathf.Max(size.x, size.y, size.z);
            float k = Mathf.Min(1f, MaxViewFraction * viewH / Mathf.Max(0.01f, largest));
            return scale0 * k;
        }

        Vector3 LocalSize()
        {
            var mf = GetComponent<MeshFilter>();
            return mf != null && mf.sharedMesh != null ? Vector3.Scale(mf.sharedMesh.bounds.size, scale0) : scale0;
        }

        /// <summary>The way a person holds a sheet: thumbs on the front at the side margins, below the middle, fingers
        /// behind it, wrists out to each side.</summary>
        void PinchHands(bool both = true)
        {
            if (Hands == null || Hands.View == null) return;
            Transform v = Hands.View;
            var mf = GetComponent<MeshFilter>();
            Vector3 size = mf != null && mf.sharedMesh != null ? Vector3.Scale(mf.sharedMesh.bounds.size, transform.lossyScale) : transform.lossyScale;
            Vector3 toEyes = (v.position - transform.position).normalized;
            Vector3 up = Vector3.ProjectOnPlane(Vector3.up, toEyes).normalized;
            Vector3 across = Vector3.Cross(toEyes, up).normalized; // view-right in the page's plane
            float halfW = 0f, halfH = 0f;
            for (int i = 0; i < 3; i++)
            {
                Vector3 ax = transform.rotation * (i == 0 ? Vector3.right : i == 1 ? Vector3.up : Vector3.forward) * size[i] * 0.5f;
                halfW += Mathf.Abs(Vector3.Dot(ax, across));
                halfH += Mathf.Abs(Vector3.Dot(ax, up));
            }
            Vector3 mid = transform.position - up * (halfH * HandTuning.Get.paperGripLow);
            float inset = Mathf.Max(0.02f, halfW - HandTuning.Get.paperEdgeInset);
            if (both) Hands.HoldPage(true, mid - across * inset, across + up * HandTuning.Get.paperFingerTilt, toEyes);
            Hands.HoldPage(false, mid + across * inset, -across + up * HandTuning.Get.paperFingerTilt, toEyes);
        }

        void Update()
        {
            if (!reading) return;
            ReadPose(out Vector3 p, out Quaternion r);
            transform.SetPositionAndRotation(p, r);
            Hands?.BackAway(pos0, BackClearance);
            if (HandsInput.UsePressed || HandsInput.BackPressed) StartCoroutine(Close());
        }

        IEnumerator Close()
        {
            reading = false;
            moving = true;
            // Bring the hands back to the page before returning from the close-up.
            showPanel = true;
            for (float k = 0f; k < 1f && Hands != null && !(Hands.Reached(true) && Hands.Reached(false)); k += Time.deltaTime) { HoldAtChest(); yield return null; }
            showPanel = false;
            HideReadingPaper();
            Show(true);
            SynthAudio.At(World.StoryMoments.Rustle, transform.position, 0.45f, UnityEngine.Random.Range(1f, 1.2f), 5f);
            Vector3 a = transform.position;
            Quaternion ra = transform.rotation;
            Vector3 sa = transform.localScale;
            Transform v = Hands != null ? Hands.View : null;
            Vector3 b = keep && v != null ? v.position - v.up * 0.7f + v.right * 0.15f : pos0;
            for (float k = 0f; k < 1f; k += Time.deltaTime / 0.4f)
            {
                float e = Mathf.SmoothStep(0f, 1f, k);
                transform.SetPositionAndRotation(Vector3.Lerp(a, b, e), Quaternion.Slerp(ra, keep ? ra : rot0, e));
                transform.localScale = Vector3.Lerp(sa, scale0, e);
                if (keep || e < 0.6f) PinchHands();
                else Hands?.Grab(false, transform.position, HandShape.Pinch); // one hand pins it back
                yield return null;
            }
            if (keep) gameObject.SetActive(false);
            else transform.SetPositionAndRotation(pos0, rot0);
            transform.localScale = scale0;
            ChapterPlayerLookup.Find()?.SetControlEnabled(true);
            moving = false;
            Open = null;
            onClosed?.Invoke();
        }

        bool showPanel;

        void HideReadingPaper()
        {
            if (readingPaper == null) return;
            readingPaper.gameObject.SetActive(false);
            Destroy(readingPaper.gameObject);
            readingPaper = null;
        }

        void OnGUI()
        {
            if (!reading && !showPanel) return;
            if (hintStyle == null)
            {
                hintStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(13, Screen.height / 52), alignment = TextAnchor.MiddleCenter };
                hintStyle.normal.textColor = new Color(1f, 1f, 1f, 0.85f);
            }
            if (readingPaper != null)
            {
                if (reading)
                {
                    float hintY = Mathf.Min(Screen.height * 0.93f, Screen.height - 28f);
                    GUI.Label(new Rect(0f, hintY, Screen.width, 28f), "E   " + closeVerb, hintStyle);
                }
                return;
            }
            if (paperTex == null)
            {
                paperTex = new Texture2D(1, 1);
                paperTex.SetPixel(0, 0, new Color(0.86f, 0.82f, 0.71f, 1f)); // opaque: nothing behind shows through
                paperTex.Apply();
            }
            if (titleStyle == null)
            {
                titleStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(16, Screen.height / 34), fontStyle = FontStyle.Bold, wordWrap = true };
                titleStyle.normal.textColor = new Color(0.18f, 0.15f, 0.12f);
                bodyStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(14, Screen.height / 46), wordWrap = true };
                bodyStyle.normal.textColor = new Color(0.16f, 0.14f, 0.12f);
            }
            // Handwriting on title and body alike (re-stamped each frame: the styles are cached, and a font that
            // was missing at first creation must not leave the note in the default font for good).
            titleStyle.font = bodyStyle.font = IslandSurveyNotebook.HandFont;
            float w = Mathf.Min(Screen.width * 0.42f, 620f), h = Mathf.Min(Screen.height * 0.66f, 560f);
            var r = new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f - Screen.height * 0.03f, w, h);
            GUI.DrawTexture(r, paperTex);
            var inner = new Rect(r.x + 28f, r.y + 22f, r.width - 56f, r.height - 44f);
            float th = titleStyle.CalcHeight(new GUIContent(title), inner.width);
            // Shrink the writing until the whole body fits the sheet instead of running off its bottom edge
            // (the Handlee line height is taller than the default font's at the same size).
            float availH = inner.height - th - 12f;
            int fitSize = Mathf.Max(14, Screen.height / 46);
            bodyStyle.fontSize = fitSize;
            while (fitSize > 12 && bodyStyle.CalcHeight(new GUIContent(body), inner.width) > availH)
                bodyStyle.fontSize = --fitSize;
            GUI.Label(new Rect(inner.x, inner.y, inner.width, th), title, titleStyle);
            GUI.Label(new Rect(inner.x, inner.y + th + 12f, inner.width, inner.height - th - 12f), body, bodyStyle);
            if (reading) GUI.Label(new Rect(0f, r.yMax + 14f, Screen.width, 28f), "E   " + closeVerb, hintStyle);
        }

        void OnDisable()
        {
            // Hidden mid-read (the hub hidden, a scene change): coroutines stop here, so put the page back and
            // reset, or it would stay "moving" with no prompt.
            HideReadingPaper();
            Show(true);
            if (moving || reading || showPanel)
            {
                if (scale0 != Vector3.zero) { transform.SetPositionAndRotation(pos0, rot0); transform.localScale = scale0; }
                moving = reading = showPanel = false;
            }
            if (Open != this) return;
            Open = null;
            ChapterPlayerLookup.Find()?.SetControlEnabled(true);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Open = null; }
    }
}
