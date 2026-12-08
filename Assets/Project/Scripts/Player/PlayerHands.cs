using UnityEngine;
using UnityEngine.SceneManagement;

namespace SilentSignal
{
    /// <summary>How a hand is shaped while it holds or touches something.</summary>
    public enum HandShape { Open, Flat, Grip, Pinch, Cradle }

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
            public HandShape shape;
        }

        IChapterPlayer player;
        ArmRig left, right;
        Transform spine;
        CharacterController body;
        float lean;
        Want wantL, wantR, lastL, lastR;
        float weightL, weightR;
        float crouch, crouchApplied;     // how far he sinks (knees bent) to reach something low

        /// <summary>The camera the player sees through (hands and held things are placed relative to it).</summary>
        public Transform View { get; private set; }
        public Transform Root => player?.RootTransform;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook() { SceneManager.sceneLoaded += (scene, mode) => Install(); }

        static void Install()
        {
            foreach (FirstPersonController c in Object.FindObjectsByType<FirstPersonController>())
                if (c.GetComponent<PlayerHands>() == null) c.gameObject.AddComponent<PlayerHands>();
        }

        void OnEnable() { Active = this; }
        void OnDisable() { if (Active == this) Active = null; }

        void Start()
        {
            player = GetComponent<FirstPersonController>() as IChapterPlayer;
            Animator anim = player?.CharacterAnimator;
            if (anim != null && anim.isHuman)
            {
                left = new ArmRig(anim, true);
                right = new ArmRig(anim, false);
                spine = anim.GetBoneTransform(HumanBodyBones.Spine);
            }
            body = GetComponent<CharacterController>();
            Camera cam = GetComponentInChildren<Camera>();
            View = cam != null ? cam.transform : player?.ViewPivot;
        }

        /// <summary>Ask for a hand at pos this frame: fingers pointing along fingers, palm facing palm.</summary>
        public void Hold(bool leftHand, Vector3 pos, Vector3 fingers, Vector3 palm, HandShape shape)
        {
            var w = new Want { set = true, pos = pos, fingers = fingers, palm = palm, shape = shape };
            if (leftHand) wantL = w; else wantR = w;
        }

        /// <summary>A hand gripping a handle at a point, reaching in from the camera: fingers wrap over it.</summary>
        public void Grab(bool leftHand, Vector3 pos, HandShape shape = HandShape.Grip)
        {
            if (View == null) return;
            Vector3 from = (pos - View.position).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, from).normalized * (leftHand ? -1f : 1f);
            Hold(leftHand, pos - from * 0.06f, (from + side * 0.25f).normalized, Vector3.Lerp(-View.up, -side, 0.35f), shape);
        }

        /// <summary>Where a hand rests in front of the body when carrying something light in it.</summary>
        public Vector3 CarryPoint(bool leftHand, float forward = 0.42f, float down = 0.34f, float side = 0.2f)
        {
            if (View == null) return transform.position;
            return View.position + View.forward * forward - View.up * down + View.right * (leftHand ? -side : side);
        }

        public float Weight(bool leftHand) => leftHand ? weightL : weightR;

        void LateUpdate()
        {
            bool any = wantL.set || wantR.set;
            Vector3 target = wantL.set && wantR.set ? (wantL.pos + wantR.pos) * 0.5f : wantL.set ? wantL.pos : wantR.pos;
            if (any) StepIn(target);
            Crouch();
            Lean(any, target);
            Pose(left, ref wantL, ref lastL, ref weightL);
            Pose(right, ref wantR, ref lastR, ref weightR);
        }

        /// <summary>Something low (a box on the ground, kindling) is out of a standing man's reach: he goes down on
        /// his haunches. The camera drops and FirstPersonBodyFix carries the body down under it.</summary>
        void Crouch()
        {
            // Climbing owns the camera offset outright (and resets it): stand back up without touching it.
            if (FirstPersonBodyFix.Suspended) { crouch = 0f; crouchApplied = 0f; return; }
            float want = 0f;
            if (View != null && !FirstPersonBodyFix.Suspended)
            {
                float lowest = float.MaxValue;
                if (wantL.set) lowest = Mathf.Min(lowest, wantL.pos.y);
                if (wantR.set) lowest = Mathf.Min(lowest, wantR.pos.y);
                if (lowest < float.MaxValue) want = Mathf.Clamp(View.position.y + crouchApplied - lowest - 0.75f, 0f, 0.8f);
            }
            crouch = Mathf.MoveTowards(crouch, want, Time.deltaTime * (want > crouch ? 1.6f : 1.1f));
            float eased = Mathf.SmoothStep(0f, 0.8f, crouch / 0.8f);
            FirstPersonBodyFix.CameraOffset += Vector3.down * (eased - crouchApplied);
            crouchApplied = eased;
        }

        /// <summary>Reaching for something a pace away: he steps in to it rather than stretching from where he
        /// stood (the prompt shows from 3 m; arms are not that long).</summary>
        void StepIn(Vector3 target)
        {
            if (body == null || !body.enabled || FirstPersonBodyFix.Suspended) return;
            Vector3 flat = target - transform.position;
            flat.y = 0f;
            float gap = flat.magnitude - 0.68f;
            if (gap <= 0.02f || flat.magnitude > 3.2f) return; // only what he reached for from where he stood
            body.Move(flat.normalized * Mathf.Min(gap, 1.3f * Time.deltaTime) + Vector3.down * 0.02f);
        }

        /// <summary>Bend at the waist towards what the hands are working on, so the shoulders come over it.</summary>
        void Lean(bool any, Vector3 target)
        {
            float want = 0f;
            if (any && left != null && left.Valid && right != null && right.Valid && View != null)
            {
                Vector3 shoulders = (left.upper.position + right.upper.position) * 0.5f;
                float d = Vector3.Distance(shoulders, target);
                want = Mathf.Clamp((d - 0.42f) * 80f, 0f, 38f);
            }
            lean = Mathf.MoveTowards(lean, want, Time.deltaTime * 70f);
            if (spine == null || lean < 0.05f || View == null) return;
            Vector3 axis = Vector3.ProjectOnPlane(View.right, Vector3.up).normalized;
            if (axis.sqrMagnitude < 1e-4f) return;
            spine.rotation = Quaternion.AngleAxis(lean, axis) * spine.rotation;
        }

        void OnDestroy()
        {
            FirstPersonBodyFix.CameraOffset -= Vector3.down * crouchApplied;
            crouchApplied = 0f;
        }

        void Pose(ArmRig arm, ref Want want, ref Want last, ref float weight)
        {
            float target = want.set ? 1f : 0f;
            weight = Mathf.MoveTowards(weight, target, Time.deltaTime * (want.set ? 4.5f : 3f));
            if (want.set) last = want;
            want.set = false;
            if (arm == null || !arm.Valid || weight <= 0.001f || View == null) return;

            float w = Mathf.SmoothStep(0f, 1f, weight);
            arm.Capture();
            Vector3 side = View.right * (arm.left ? -1f : 1f);
            // Elbow down and out, a little back: how arms hang when the hands work in front of the chest.
            Vector3 pole = arm.upper.position - View.up * 0.45f + side * 0.35f - View.forward * 0.15f;
            arm.Reach(last.pos, pole);
            arm.Orient(last.fingers.normalized, last.palm.normalized);
            switch (last.shape)
            {
                case HandShape.Open: arm.Curl(6f, 8f, 6f, 3f, 10f); break;
                case HandShape.Flat: arm.Curl(2f, 3f, 2f, 1f, 5f); break;
                case HandShape.Grip: arm.Curl(42f, 44f, 34f, 1f, 40f); break;
                case HandShape.Pinch: arm.Curl(22f, 26f, 18f, 2f, 38f); break;
                case HandShape.Cradle: arm.Curl(28f, 32f, 24f, 3f, 25f); break;
            }
            arm.Blend(w);
        }
    }
}
