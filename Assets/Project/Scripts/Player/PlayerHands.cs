using UnityEngine;
using UnityEngine.SceneManagement;

namespace SilentSignal
{
    /// <summary>How a hand is shaped while it holds or touches something.</summary>
    public enum HandShape { Open, Flat, Grip, Pinch, Cradle, Paper }

    /// <summary>The survivor's own hands doing the work: whatever he touches, lifts, carries or pulls, his hands go
    /// there (two-bone IK on the body's arms, through ArmRig), shaped to the job, and come back down when he lets go.
    ///
    /// Interactions ask for a hand pose every frame they need it (<see cref="Hold"/>); the hand eases in, follows
    /// the target as it moves (a lid lifting, a lever travelling), and eases out a moment after nobody asks.
    /// Runs after FirstPersonBodyFix (1000) and the climbing hands (1100), so it poses the final body.</summary>
    [DefaultExecutionOrder(1150)]
    public class PlayerHands : MonoBehaviour
    {
        public static PlayerHands Active { get; private set; }

        struct Want
        {
            public bool set;
            public Vector3 pos, fingers, palm;
            public Vector3 raw;       // the point asked for (on the thing), before the wrist offset
            public bool authored;     // from a HandGrip: pos/fingers/palm are the artist's, raw is the palm centre
            public bool anchored;     // the palm (or pinch) must end exactly at anchor
            public Vector3 anchor;
            public HandShape shape;
        }

        /// <summary>One arm: what was asked for this frame, the last pose it held, and how far it is blended in.</summary>
        class Arm
        {
            public ArmRig rig;
            public Want want, last;
            public float weight, waited, dist, since, released;
            public Vector3 uprightShoulder;   // body-local, before the waist bend
            public bool engaged;
        }

        /// <summary>Hand IK only starts once the wrist target is this close to the shoulder (he steps or leans in first).</summary>
        public const float ArmReach = 0.7f;
        const float ApproachDelay = 0.15f;  // E, then the hand starts
        const float ArmIn = 0.25f, ArmOut = 0.25f;
        const float FingersOpen = 0.1f;     // on release the fingers open before the arm leaves
        const float MaxStretch = 0.95f;
        const float Overshoot = 0.008f;
        const float SkinGap = 0.007f;       // contact stays this far off the surface
        const float GripSearch = 0.08f;
        const float GiveUpSeconds = 1.2f;   // blocked from getting closer: reach as far as the arm goes
        const float HandRadius = 0.045f;

        IChapterPlayer player;
        Arm left = new Arm(), right = new Arm();
        Transform spine, neck;
        CharacterController body;
        float lean, leanCore, leanExtra, leanBias;
        /// <summary>A relaxed working reach, shoulder to wrist: lean stops once the nearest hand is this close.</summary>
        public const float ComfortReach = 0.47f;
        bool swapped;                    // both hands asked for, crossed over: each takes the other's spot
        PlayerCrouch crouch;
        /// <summary>A wanted hand can't get there and he is not walking in any more.</summary>
        public bool Struggling { get; private set; }
        readonly RaycastHit[] castHits = new RaycastHit[16];

        /// <summary>The camera the player sees through (hands and held things are placed relative to it).</summary>
        public Transform View { get; private set; }
        public Transform Root => player?.RootTransform;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook() { SceneManager.sceneLoaded += (scene, mode) => Install(); }

        static void Install()
        {
            foreach (FirstPersonController c in Object.FindObjectsByType<FirstPersonController>())
                if (c.GetComponent<PlayerHands>() == null) c.gameObject.AddComponent<PlayerHands>();
            // Bare empties named GripL / GripR count as authored grips too.
            foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
                if ((t.name == "GripL" || t.name == "GripR") && t.GetComponent<HandGrip>() == null) t.gameObject.AddComponent<HandGrip>();
        }

        void OnEnable() { Active = this; }
        void OnDisable() { if (Active == this) Active = null; }

        void Start() => Init();

        /// <summary>Find the body's arms. Retried from LateUpdate until it works: the animator can arrive after Start,
        /// and a script reload in Play mode wipes these (non-serialized) references.</summary>
        void Init()
        {
            player = GetComponent<FirstPersonController>() as IChapterPlayer;
            Animator anim = player?.CharacterAnimator;
            if (anim != null && anim.isHuman)
            {
                left.rig = new ArmRig(anim, true);
                right.rig = new ArmRig(anim, false);
                spine = anim.GetBoneTransform(HumanBodyBones.Spine);
                neck = anim.GetBoneTransform(HumanBodyBones.Neck);
            }
            body = GetComponent<CharacterController>();
            crouch = GetComponent<PlayerCrouch>();
            if (crouch == null) crouch = gameObject.AddComponent<PlayerCrouch>();
            Camera cam = GetComponentInChildren<Camera>();
            View = cam != null ? cam.transform : player?.ViewPivot;
        }

        /// <summary>Ask for a hand at pos this frame: fingers pointing along fingers, palm facing palm.</summary>
        public void Hold(bool leftHand, Vector3 pos, Vector3 fingers, Vector3 palm, HandShape shape)
            => Request(leftHand, pos, pos, fingers, palm, shape);

        /// <summary>Hold a sheet of paper at point: thumb pad on the front, straight fingers behind it. front is the
        /// way the written face looks (towards his eyes). Never snapped onto surfaces behind the sheet.</summary>
        public void HoldPage(bool leftHand, Vector3 point, Vector3 fingers, Vector3 front)
        {
            var w = new Want { set = true, raw = point, fingers = fingers.normalized, palm = front.normalized, shape = HandShape.Paper };
            w.pos = point - w.fingers * 0.08f - w.palm * 0.025f;
            w.anchored = true;
            w.anchor = point + w.palm * HandTuning.Get.paperThumbGap;     // where the thumb tip rests
            if (leftHand) left.want = w; else right.want = w;
        }

        /// <summary>A hand gripping a handle at a point, reaching in from the camera: fingers wrap over it.</summary>
        public void Grab(bool leftHand, Vector3 pos, HandShape shape = HandShape.Grip)
        {
            if (View == null) return;
            Vector3 from = (pos - View.position).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, from).normalized * (leftHand ? -1f : 1f);
            Request(leftHand, pos - from * 0.06f, pos, (from + side * 0.25f).normalized, Vector3.Lerp(-View.up, -side, 0.35f), shape);
        }

        void Request(bool leftHand, Vector3 wrist, Vector3 raw, Vector3 fingers, Vector3 palm, HandShape shape)
        {
            var w = new Want { set = true, pos = wrist, raw = raw, fingers = fingers, palm = palm, shape = shape };
            HandGrip g = HandGrip.Find(leftHand, raw, GripSearch);
            if (g != null)
            {
                w.authored = true;
                w.fingers = g.transform.forward;
                w.palm = -g.transform.up;
                w.shape = g.Shape(shape);
                w.raw = g.transform.position;
                w.pos = w.raw - w.fingers * 0.07f - w.palm * 0.016f;
                w.anchored = true;
                w.anchor = w.raw;
            }
            else if ((shape == HandShape.Flat || shape == HandShape.Pinch) && !HeldInView(w, leftHand) && View != null &&
                     Surface(raw, palm.normalized, shape == HandShape.Flat ? 0.35f : 0.15f, out RaycastHit hit))
            {
                // Onto the real surface: palm against it, fingers along it. Done here so stepping and bending aim there.
                w.anchored = true;
                w.anchor = hit.point + hit.normal * SkinGap;
                w.palm = -hit.normal;
                Vector3 along = Vector3.ProjectOnPlane(fingers, hit.normal);
                if (along.sqrMagnitude < 0.01f) along = Vector3.ProjectOnPlane(View.up, hit.normal);
                w.fingers = along.normalized;
                w.pos = w.anchor - w.fingers * 0.07f + hit.normal * 0.016f;
            }
            if (leftHand) left.want = w; else right.want = w;
        }

        /// <summary>The lowest and highest points in the world his hands are being asked to work at this frame. Things
        /// he holds up to his own eyes (carried, being read) don't count: they move with him.</summary>
        public bool TryWanted(out Vector3 low, out Vector3 high)
        {
            low = high = default;
            bool any = false;
            for (int i = 0; i < 2; i++)
            {
                Arm a = i == 0 ? left : right;
                if (!a.want.set || HeldInView(a.want, i == 0)) continue;
                Vector3 p = a.want.raw;
                if (!any || p.y < low.y) low = p;
                if (!any || p.y > high.y) high = p;
                any = true;
            }
            return any;
        }

        static bool HeldInView(in Want w, bool leftHand)
        {
            if (Readable.Open != null && !Readable.Open.Busy) return true;
            Carryable held = Carryable.Held;
            return held != null && !held.Busy && held.leftHand == leftHand && (held.GripWorld - w.raw).sqrMagnitude < 0.0025f;
        }

        /// <summary>Where a hand rests in front of the body when carrying something light in it.</summary>
        public Vector3 CarryPoint(bool leftHand, float forward = 0.42f, float down = 0.34f, float side = 0.2f)
        {
            if (View == null) return transform.position;
            return View.position + View.forward * forward - View.up * down + View.right * (leftHand ? -side : side);
        }

        public float Weight(bool leftHand) => (leftHand ? left : right).weight;

        /// <summary>The hand is on its target (in reach and blended in): interactions wait for this before acting.</summary>
        public bool Reached(bool leftHand)
        {
            Arm a = leftHand ? left : right;
            return a.rig == null || !a.rig.Valid || (a.engaged && a.weight >= 0.95f);
        }

        Vector3 backFrom;
        float backClearance;

        /// <summary>Step back this frame until he stands at least clearance (flat) from point: a page taken off the
        /// wall is read with room in front of him, not with his knuckles in the plaster.</summary>
        public void BackAway(Vector3 point, float clearance) { backFrom = point; backClearance = clearance; }

        void StepBack()
        {
            float clear = backClearance;
            backClearance = 0f;
            if (clear <= 0f || body == null || !body.enabled || FirstPersonBodyFix.Suspended) return;
            Vector3 flat = transform.position - backFrom;
            flat.y = 0f;
            float gap = clear - flat.magnitude;
            if (gap <= 0.01f || flat.sqrMagnitude < 1e-4f) return;
            body.Move(flat.normalized * Mathf.Min(gap, 0.9f * Time.deltaTime) + Vector3.down * 0.02f);
        }

        /// <summary>Extra bend at the waist this frame, in degrees (leaning into a lever).</summary>
        public void LeanInto(float degrees) { leanBias = degrees; }

        void LateUpdate()
        {
            if (left.rig == null || player == null) Init();
            bool any = left.want.set || right.want.set;
            Uncross();
            Vector3 target = left.want.set && right.want.set ? (left.want.pos + right.want.pos) * 0.5f : left.want.set ? left.want.pos : right.want.pos;
            bool stepping = any && StepIn(target);
            StepBack();
            Struggling = !stepping && ((left.want.set && !left.engaged) || (right.want.set && !right.engaged));
            if (crouch != null) crouch.PlantLegs(); // the body's height was set earlier in the frame
            if (left.rig != null && left.rig.Valid) left.uprightShoulder = transform.InverseTransformPoint(left.rig.upper.position);
            if (right.rig != null && right.rig.Valid) right.uprightShoulder = transform.InverseTransformPoint(right.rig.upper.position);
            Lean(any, stepping);
            Pose(left);
            Pose(right);
        }

        /// <summary>Two hands asked for with the left target right of the right one (a door seen from the other
        /// side, a box turned round): swap them so the arms never cross. Hysteresis keeps it from flickering.</summary>
        void Uncross()
        {
            if (!left.want.set || !right.want.set || View == null || left.want.authored || right.want.authored) { swapped = false; return; }
            float d = Vector3.Dot(left.want.pos - right.want.pos, View.right);
            if (d > 0.03f) swapped = true;
            else if (d < -0.03f) swapped = false;
            if (!swapped) return;
            (left.want.pos, right.want.pos) = (right.want.pos, left.want.pos);
            (left.want.raw, right.want.raw) = (right.want.raw, left.want.raw);
            (left.want.anchor, right.want.anchor) = (right.want.anchor, left.want.anchor);
        }

        /// <summary>Reaching for something a pace away: he steps in to it rather than stretching from where he
        /// stood (the prompt shows from 3 m; arms are not that long). Stops once the hands are in reach.</summary>
        /// <returns>True while he is actually walking in (not yet blocked or arrived).</returns>
        bool StepIn(Vector3 target)
        {
            if (body == null || !body.enabled || FirstPersonBodyFix.Suspended) return false;
            bool inReach = (!left.want.set || left.engaged) && (!right.want.set || right.engaged);
            if (inReach) return false;
            Vector3 flat = target - transform.position;
            flat.y = 0f;
            float gap = flat.magnitude - 0.32f;   // the body (controller) stops him earlier against a crate or wall
            if (gap <= 0.02f || flat.magnitude > 3.2f) return false; // only what he reached for from where he stood
            Vector3 before = transform.position;
            float step = Mathf.Min(gap, 1.3f * Time.deltaTime);
            body.Move(flat.normalized * step + Vector3.down * 0.02f);
            Vector3 moved = transform.position - before;
            moved.y = 0f;
            return moved.magnitude > step * 0.3f;
        }

        /// <summary>Bend at the waist towards what the hands are working on, so the shoulders come over it. Settles
        /// at the bend that brings the nearest working hand to a comfortable reach (measured after the bend, last
        /// frame), plus any lean asked for (into a lever). Upright while walking in.</summary>
        void Lean(bool any, bool stepping)
        {
            float d = float.MaxValue;
            if (left.want.set && left.rig != null && left.rig.Valid) d = Mathf.Min(d, left.dist > 0f ? left.dist : Vector3.Distance(left.rig.upper.position, left.want.pos));
            if (right.want.set && right.rig != null && right.rig.Valid) d = Mathf.Min(d, right.dist > 0f ? right.dist : Vector3.Distance(right.rig.upper.position, right.want.pos));
            float coreWant = 0f;
            if (any && View != null && d < 1.5f) // something he is actually reaching for, not a target across the room
                coreWant = Mathf.Clamp(leanCore + (d - ComfortReach) * 40f, 0f, stepping ? 12f : 40f);
            if (leanBias < 0f) coreWant = leanCore;   // pulling back on something: don't bend in to make it up
            leanCore = Mathf.MoveTowards(leanCore, coreWant, Time.deltaTime * 60f);
            leanExtra = Mathf.MoveTowards(leanExtra, any ? leanBias : 0f, Time.deltaTime * 40f);
            leanBias = 0f;
            lean = Mathf.Clamp(leanCore + leanExtra, -8f, 45f);
            if (spine == null || Mathf.Abs(lean) < 0.05f || View == null) return;
            Vector3 axis = Vector3.ProjectOnPlane(View.right, Vector3.up).normalized;
            if (axis.sqrMagnitude < 1e-4f) return;
            Vector3 neckBefore = neck != null ? neck.position : Vector3.zero;
            spine.rotation = Quaternion.AngleAxis(lean, axis) * spine.rotation;
            // His head goes with his shoulders; left behind, the eyes would be looking at his own back. Standing, a
            // slight bend leaves them be; crouched, they follow all of it. (FirstPersonBodyFix resets the camera.)
            if (neck != null && !FirstPersonBodyFix.Suspended)
            {
                Vector3 moved = neck.position - neckBefore;
                float far = moved.magnitude;
                if (far > 1e-4f)
                {
                    float slack = 0.03f * (1f - Mathf.Clamp01((crouch != null ? crouch.Drop : 0f) / 0.25f));
                    View.position += moved * (Mathf.Max(0f, far - slack) / far);
                }
            }
        }

        /// <summary>Where a shoulder is when he stands upright (the bend at the waist taken out), for placing held and
        /// carried things within reach. Measured upright so the bend it causes doesn't push the thing farther away.</summary>
        public Vector3 Shoulder(bool leftHand)
        {
            Arm a = leftHand ? left : right;
            if (a.rig == null || !a.rig.Valid) return View != null ? View.position : transform.position;
            // Cached each frame before the lean is applied; relative to the body so it follows him between frames.
            return transform.TransformPoint(a.uprightShoulder);
        }

        void Pose(Arm a)
        {
            ArmRig arm = a.rig;
            bool wants = a.want.set;
            if (wants) a.last = a.want;
            a.want.set = false;
            if (arm == null || !arm.Valid || View == null) { a.weight = 0f; a.engaged = false; return; }
            float dt = Time.deltaTime;

            // Reach: the IK only takes the hand once the target is within arm's length of the shoulder (after the
            // lean above). Until then he steps/leans in; if something stops him, after a moment he reaches anyway.
            float dist = a.dist = Vector3.Distance(arm.upper.position, a.last.pos);
            float reach = Mathf.Min(ArmReach, arm.Length + 0.04f);
            if (wants)
            {
                a.since += dt;
                a.waited += dt;
                a.released = 0f;
                a.engaged = a.since >= ApproachDelay &&
                    (a.engaged ? dist <= reach + 0.18f : dist <= reach || (a.waited > GiveUpSeconds && dist <= reach + 0.35f));
                a.weight = Mathf.MoveTowards(a.weight, a.engaged ? 1f : 0f, dt / (a.engaged ? ArmIn : ArmOut));
            }
            else
            {
                a.waited = 0f;
                a.engaged = false;
                a.released += dt;
                if (a.released > FingersOpen) a.weight = Mathf.MoveTowards(a.weight, 0f, dt / ArmOut);
            }
            if (a.weight <= 0.001f) { if (!wants) a.since = 0f; arm.ResetCurl(); return; }

            // Arriving: fast out, soft landing. Leaving: eased both ends.
            float inv = 1f - a.weight;
            float w = wants ? 1f - inv * inv * inv : Mathf.SmoothStep(0f, 1f, a.weight);
            arm.Capture();

            Vector3 side = View.right * (arm.left ? -1f : 1f);
            // Elbow down and out, a little back: how arms hang when the hands work in front of the chest.
            Vector3 pole = arm.upper.position - View.up * 0.45f + side * 0.35f - View.forward * 0.15f;
            Vector3 fingers = a.last.fingers.normalized, palm = a.last.palm.normalized, wrist = a.last.pos;
            HandShape shape = a.last.shape;

            // Where the hand's contact (palm, or the pinch between thumb and index) must end up, if anywhere exact.
            bool anchored = a.last.anchored;
            Vector3 anchor = a.last.anchor;

            Vector3 free = shape == HandShape.Paper ? wrist : Unclip(arm.upper.position, wrist);
            if ((free - wrist).sqrMagnitude > 1e-6f) { wrist = free; anchored = false; } // something in the way

            wrist = ClearOfFace(wrist, side);
            if (wants && a.weight > 0.6f)
                wrist += (wrist - arm.upper.position).normalized * (Overshoot * Mathf.Sin(Mathf.PI * Mathf.Clamp01((a.weight - 0.6f) / 0.4f)));

            // At the end of his reach the shoulder comes forward too, rather than the elbow locking straight.
            float shortBy = Vector3.Distance(arm.upper.position, wrist) - arm.Length * MaxStretch;
            if (shortBy > 0f) arm.Protract(wrist, Mathf.Min(18f, shortBy * 400f) * w);
            Solve(arm, wrist, ref pole, side, fingers, palm);
            // Quick to close on the way in; unhurried once there, so a small shift of the hand doesn't make them twitch.
            float step = dt / (a.weight < 1f || !wants ? ArmIn / 2.5f : 0.35f);
            arm.Shape(shape, true, !wants, transform, step);
            if (anchored)
            {
                for (int i = 0; i < 2; i++)
                {
                    wrist += anchor - (shape == HandShape.Paper ? arm.Tip(4) : shape == HandShape.Pinch ? arm.PinchPoint : arm.PalmPoint);
                    Solve(arm, wrist, ref pole, side, fingers, palm);
                    arm.Shape(shape, false, !wants, transform, 0f);
                }
                float sunk = shape == HandShape.Flat ? Sunk(arm, -palm) : 0f;
                if (sunk > 0.002f)
                {
                    wrist -= palm * sunk;
                    Solve(arm, wrist, ref pole, side, fingers, palm);
                    arm.Shape(shape, false, !wants, transform, 0f);
                }
            }
            if (shape == HandShape.Paper) arm.TuckBehind(a.last.raw, palm, 0.018f);
            arm.Blend(w, Mathf.Clamp01(a.weight * 3f));
        }

        /// <summary>A flat hand on a rough surface rests on its high spots: how far the heel, palm or any fingertip is
        /// under it, which is how far the whole hand has to come back.</summary>
        float Sunk(ArmRig arm, Vector3 normal)
        {
            float under = 0f;
            for (int i = 0; i < 6; i++)
            {
                Vector3 p = i < 4 ? arm.Tip(i) : i == 4 ? arm.HeelPoint : arm.PalmPoint;
                float skin = i < 4 ? 0.012f : SkinGap;     // a fingertip is thicker than its bone line
                if (SurfaceAlong(p, -normal, 0.1f, out RaycastHit h)) under = Mathf.Max(under, skin - Vector3.Dot(p - h.point, normal));
            }
            return Mathf.Min(under, 0.025f);
        }

        void Solve(ArmRig arm, Vector3 wrist, ref Vector3 pole, Vector3 side, Vector3 fingers, Vector3 palm)
        {
            arm.Reach(wrist, pole, MaxStretch);
            // An elbow up by the face fills the view: swing it further out and down.
            Vector3 elbow = arm.lower.position - View.position;
            float ahead = Vector3.Dot(elbow, View.forward);
            if (ahead > -0.05f && (elbow - View.forward * ahead).magnitude < 0.18f)
            {
                pole = arm.upper.position - View.up * 0.8f + side * 0.65f - View.forward * 0.15f;
                arm.Reach(wrist, pole, MaxStretch);
            }
            arm.Orient(fingers, palm);
        }

        /// <summary>No hand across the eyes: push it down and out of a small space straight ahead of them.</summary>
        Vector3 ClearOfFace(Vector3 wrist, Vector3 side)
        {
            const float Radius = 0.13f;
            Vector3 d = wrist - View.position;
            float along = Mathf.Clamp(Vector3.Dot(d, View.forward), 0f, 0.35f);
            Vector3 nearest = View.position + View.forward * along;
            float gap = Vector3.Distance(wrist, nearest);
            if (gap >= Radius) return wrist;
            return wrist + (-View.up + side * 0.6f).normalized * (Radius - gap);
        }

        /// <summary>The real surface under a contact: looked for along the way the palm faces, then along the line of
        /// sight, from 15 cm short of the point to past beyond it (a palm pushing a door looks further).</summary>
        bool Surface(Vector3 point, Vector3 palm, float past, out RaycastHit best)
        {
            if (SurfaceAlong(point, palm, past, out best)) return true;
            return SurfaceAlong(point, (point - View.position).normalized, past, out best);
        }

        bool SurfaceAlong(Vector3 point, Vector3 dir, float past, out RaycastHit best)
        {
            best = default;
            float near = float.MaxValue;
            int n = Physics.RaycastNonAlloc(point - dir * 0.15f, dir, castHits, 0.15f + past, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider c = castHits[i].collider;
                if (c.transform.IsChildOf(transform) || IsHeld(c) || ArmRig.IsGrabBox(c) || castHits[i].distance >= near) continue;
                near = castHits[i].distance;
                best = castHits[i];
            }
            return near < float.MaxValue;
        }

        /// <summary>Keep the hand out of walls and props: a short spherecast from the shoulder to the target. Whatever
        /// is hit clearly before the target stops the hand there. The thing being held is not an obstacle (its
        /// collider contains the grip, or the hit is the grip surface itself).</summary>
        Vector3 Unclip(Vector3 shoulder, Vector3 target)
        {
            Vector3 d = target - shoulder;
            float len = d.magnitude;
            if (len < 0.1f) return target;
            d /= len;
            int n = Physics.SphereCastNonAlloc(shoulder, HandRadius, d, castHits, len, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = len;
            for (int i = 0; i < n; i++)
            {
                RaycastHit h = castHits[i];
                Collider c = h.collider;
                if (h.distance <= 0f || h.distance >= len - 0.08f) continue; // started inside (own body) / the grip surface
                if (c.transform.IsChildOf(transform) || IsHeld(c) || ArmRig.IsGrabBox(c) || Contains(c, target)) continue;
                best = Mathf.Min(best, h.distance);
            }
            return best >= len ? target : shoulder + d * Mathf.Max(0.15f, best);
        }

        static bool IsHeld(Collider c)
        {
            if (Carryable.Held != null && c.transform.IsChildOf(Carryable.Held.transform)) return true;
            return Readable.Open != null && c.transform.IsChildOf(Readable.Open.transform);
        }

        /// <summary>The collider of the thing being worked (a lever's grab box, a crate) wraps the grip point.
        /// Only interactables count: a wall that the target has ended up inside is still a wall.</summary>
        static bool Contains(Collider c, Vector3 p)
        {
            if (c.GetComponentInParent<IInteractable>() == null) return false;
            if (c is MeshCollider mc && !mc.convex) return false;
            if (c is TerrainCollider) return false;
            return (c.ClosestPoint(p) - p).sqrMagnitude < 0.0004f;
        }
    }
}
