using UnityEngine;

namespace SilentSignal
{
    /// <summary>Body height for hand work: squats for things under 0.9 m, kneels on the right knee under 0.45 m,
    /// rises a little on the toes for things above 1.6 m. Hips and camera move together and the feet stay planted.
    ///
    /// Runs before FirstPersonBodyFix (1000) so its camera and body checks see the lowered body; PlayerHands calls
    /// <see cref="PlantLegs"/> after the body fix has had its say.</summary>
    [DefaultExecutionOrder(950)]
    public class PlayerCrouch : MonoBehaviour
    {
        public enum Level { Stand, Squat, Kneel }

        const float SquatBelow = 0.9f, KneelBelow = 0.45f, ReachUpAbove = 1.6f;
        const float KneeHeight = 0.075f;      // knee joint above the ground (the flesh around it touches)
        const float ToeAnkleHeight = 0.16f;   // ankle height with the toes tucked under
        const float MaxRise = 0.05f;

        public Level Current { get; private set; }
        /// <summary>How far the hips and eyes are lowered (negative: up on the toes).</summary>
        public float Drop => applied;

        PlayerHands hands;
        Animator anim;
        CharacterController body;
        Transform hips, head, upperArm, lowerArm, wrist, thighL, shinL, footL, thighR, shinR, footR;
        float drop, velocity, applied, kneel;
        bool plant;
        float floorY, baseY;
        Vector3 standL, standR;
        Quaternion rotL, rotR;
        readonly RaycastHit[] hits = new RaycastHit[16];

        void Init()
        {
            hands = GetComponent<PlayerHands>();
            body = GetComponent<CharacterController>();
            anim = (GetComponent<FirstPersonController>() as IChapterPlayer)?.CharacterAnimator;
            if (anim == null || !anim.isHuman) return;
            Transform B(HumanBodyBones b) => anim.GetBoneTransform(b);
            hips = B(HumanBodyBones.Hips); head = B(HumanBodyBones.Head);
            upperArm = B(HumanBodyBones.RightUpperArm); lowerArm = B(HumanBodyBones.RightLowerArm); wrist = B(HumanBodyBones.RightHand);
            thighL = B(HumanBodyBones.LeftUpperLeg); shinL = B(HumanBodyBones.LeftLowerLeg); footL = B(HumanBodyBones.LeftFoot);
            thighR = B(HumanBodyBones.RightUpperLeg); shinR = B(HumanBodyBones.RightLowerLeg); footR = B(HumanBodyBones.RightFoot);
        }

        bool Ready => hips != null && thighL != null && shinL != null && footL != null && thighR != null && shinR != null && footR != null && upperArm != null;

        void LateUpdate()
        {
            plant = false;
            if (!Ready) Init();
            // Climbing owns the camera offset outright (and resets it): stand up without touching it.
            if (FirstPersonBodyFix.Suspended) { drop = velocity = applied = kneel = 0f; Current = Level.Stand; return; }

            float goal = Ready ? Goal() : 0f;
            drop = Mathf.SmoothDamp(drop, goal, ref velocity, 0.1f);
            if (goal == 0f && Mathf.Abs(drop) < 0.003f) { drop = 0f; velocity = 0f; }
            FirstPersonBodyFix.CameraOffset += Vector3.down * (drop - applied);
            applied = drop;
            kneel = Mathf.MoveTowards(kneel, Current == Level.Kneel ? 1f : 0f, Time.deltaTime / 0.35f);

            if (!Ready || Mathf.Abs(drop) < 0.005f) return;
            // Where the animation has the feet: they stay there while the hips go down.
            standL = footL.position; standR = footR.position;
            rotL = footL.rotation; rotR = footR.rotation;
            floorY = Floor();
            baseY = body != null ? body.bounds.min.y : floorY;   // the model stands a skin's width above the ground
            hips.position += Vector3.down * drop;
            plant = true;
        }

        float Goal()
        {
            if (hands == null || !hands.TryWanted(out Vector3 low, out Vector3 high))
            {
                // Crouch-walking past animals: a low squat, eased in and out by PlayerSneak.
                float sneak = PlayerSneak.Amount;
                Current = sneak > 0.5f ? Level.Squat : Level.Stand;
                return sneak * PlayerSneak.SquatDepth;
            }
            float floor = Floor();
            // Judge the height from the ground the thing stands over, if that is near his own level (not a table top).
            if (Cast(low + Vector3.up * 0.05f, Vector3.down, 2f, out RaycastHit under) && Mathf.Abs(under.point.y - floor) < 0.25f)
                floor = under.point.y;
            float h = low.y - floor;
            Level level = h < KneelBelow ? Level.Kneel : h < SquatBelow ? Level.Squat : Level.Stand;
            // Only come up again with some margin, so a target near a threshold doesn't make him bob.
            if (level < Current && h < (Current == Level.Kneel ? KneelBelow : SquatBelow) + 0.06f) level = Current;
            Current = level;

            float thigh = Vector3.Distance(thighL.position, shinL.position);
            float hipHeight = hips.position.y - floor;
            if (level == Level.Kneel)
                return Mathf.Clamp(thighR.position.y - floor - KneeHeight - thigh * 0.97f, 0.45f, 0.65f);

            float arm = lowerArm != null && wrist != null
                ? Vector3.Distance(upperArm.position, lowerArm.position) + Vector3.Distance(lowerArm.position, wrist.position) : 0.55f;
            if (level == Level.Squat)
            {
                // Hips between 0.9 and 0.6 m: only as deep as it takes to bring the shoulder within reach.
                float min = Mathf.Max(0.05f, hipHeight - 0.9f), max = Mathf.Max(min, hipHeight - 0.6f);
                if (hands.Struggling) return max;
                Vector3 to = low - upperArm.position;
                float flat = Mathf.Max(0f, new Vector2(to.x, to.z).magnitude - 0.2f);   // the waist bend covers some
                float vertical = Mathf.Sqrt(Mathf.Max(0f, arm * arm * 0.81f - flat * flat));
                return Mathf.Clamp(-to.y - vertical - 0.1f, min, max);
            }
            if (high.y - floor > ReachUpAbove)
            {
                float over = Vector3.Distance(upperArm.position, high) - arm * 0.95f;
                if (over > 0f) return -Mathf.Min(over, MaxRise);
            }
            return 0f;
        }

        float Floor()
        {
            float bottom = body != null ? body.bounds.min.y : transform.position.y;
            return Cast(new Vector3(transform.position.x, bottom + 0.4f, transform.position.z), Vector3.down, 1.2f, out RaycastHit h)
                ? h.point.y : bottom;
        }

        bool Cast(Vector3 from, Vector3 dir, float length, out RaycastHit best)
        {
            best = default;
            float near = float.MaxValue;
            int n = Physics.RaycastNonAlloc(from, dir, hits, length, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (hits[i].collider.transform.IsChildOf(transform) || hits[i].distance >= near) continue;
                near = hits[i].distance;
                best = hits[i];
            }
            return near < float.MaxValue;
        }

        /// <summary>Bend the legs so the feet stay on the ground under the moved hips.</summary>
        public void PlantLegs()
        {
            if (!plant) return;
            plant = false;
            Vector3 fwd = transform.forward;
            float floor = floorY;
            if (drop < 0f)
            {
                // Up on the toes: heels lift, chin lifts.
                float k = Mathf.Clamp01(-drop / MaxRise);
                Quaternion heels = Quaternion.AngleAxis(22f * k, transform.right);
                Leg(thighL, shinL, footL, standL - Vector3.up * drop, thighL.position + fwd, heels * rotL);
                Leg(thighR, shinR, footR, standR - Vector3.up * drop, thighR.position + fwd, heels * rotR);
                if (head != null) head.rotation = Quaternion.AngleAxis(-8f * k, transform.right) * head.rotation;
                return;
            }

            float k2 = Mathf.SmoothStep(0f, 1f, kneel);
            // Each foot on whatever is under it.
            Vector3 squatL = OnGround(standL, floor), squatR = OnGround(standR, floor);

            // Left foot forward with the shin near upright (short of whatever he is kneeling at).
            float thighLength = Vector3.Distance(thighL.position, shinL.position);
            float ahead = thighLength * 0.95f;
            Vector3 probe = new Vector3(thighL.position.x, floor + 0.2f, thighL.position.z);
            if (Cast(probe, fwd, ahead + 0.14f, out RaycastHit wall)) ahead = Mathf.Max(0.08f, wall.distance - 0.14f);
            Vector3 frontFoot = OnGround(new Vector3(thighL.position.x, standL.y, thighL.position.z) + fwd * ahead, floor);

            // Right knee down just ahead of its hip, shin back, toes tucked.
            Vector3 hip = thighR.position;
            float t = Vector3.Distance(thighR.position, shinR.position), s = Vector3.Distance(shinR.position, footR.position);
            float dy = Mathf.Min(t, hip.y - (GroundAt(hip + fwd * 0.12f, floor) + KneeHeight));
            Vector3 knee = hip + Vector3.down * dy + fwd * Mathf.Sqrt(Mathf.Max(0f, t * t - dy * dy));
            dy = Mathf.Min(t, hip.y - (GroundAt(knee, floor) + KneeHeight));   // again, on the ground it really lands on
            knee = hip + Vector3.down * dy + fwd * Mathf.Sqrt(Mathf.Max(0f, t * t - dy * dy));
            float rise = GroundAt(knee - fwd * s, floor) + ToeAnkleHeight - knee.y;   // ground slopes
            Vector3 backFoot = knee + Vector3.up * rise - fwd * Mathf.Sqrt(Mathf.Max(0f, s * s - rise * rise));

            Leg(thighL, shinL, footL, Vector3.Lerp(squatL, frontFoot, k2), thighL.position + fwd + Vector3.up * 0.3f, rotL);
            Leg(thighR, shinR, footR, Vector3.Lerp(squatR, backFoot, k2), Vector3.Lerp(hip + fwd, knee, k2),
                Quaternion.AngleAxis(65f * k2, transform.right) * rotR);
        }

        float GroundAt(Vector3 p, float floor) =>
            Cast(new Vector3(p.x, floor + 0.35f, p.z), Vector3.down, 0.7f, out RaycastHit h) ? h.point.y : floor;

        /// <summary>The animated foot moved onto the ground under it: the sole settles onto the ground as he goes down.</summary>
        Vector3 OnGround(Vector3 stand, float floor)
        {
            float height = Mathf.Lerp(stand.y - floor, stand.y - baseY, Mathf.Clamp01(drop / 0.15f));
            // Whichever is higher under the heel or the toes, so rough ground doesn't swallow them.
            stand.y = Mathf.Max(GroundAt(stand, floor), GroundAt(stand + transform.forward * 0.14f, floor)) + height;
            return stand;
        }

        static void Leg(Transform thigh, Transform shin, Transform foot, Vector3 target, Vector3 kneeTowards, Quaternion footRotation)
        {
            ArmRig.TwoBone(thigh, shin, foot, target, kneeTowards, 0.999f);
            foot.rotation = footRotation;
        }

        void OnDestroy()
        {
            FirstPersonBodyFix.CameraOffset -= Vector3.down * applied;
            applied = 0f;
        }
    }
}
