using UnityEngine;
using UnityEngine.SceneManagement;

namespace SilentSignal
{
    /// <summary>Keeps the first-person camera steady and out of the full-body character while it jumps or falls.
    /// Installs itself on any FirstPersonController at scene load (no prefab edits). Delete this file to remove it.
    ///  - While airborne (and briefly after landing) the camera pivot is locked to the player capsule,
    ///    so the Jump/Fall animations cannot swing it upside down or drag it to the ground.
    ///  - Looking up or down no longer changes the jump: the animator's root motion is switched off.
    ///  - The body, arms and hands stay visible. Only the head is hidden so it cannot block the view.
    ///  - The neck is kept below and behind the camera. The jump clip pitches the body ~80 degrees forward
    ///    and the land clip lifts the hips ~2.9 m, which pushed the torso and feet through the camera.
    ///    The hips are shifted after the Animator runs, so the pose is kept and only its position moves.
    ///  - The hips may lean at most maxBodyTilt, so the jump's dive cannot lay the body flat under the camera.
    ///  - If a hand, forearm, foot, shin or the chest still reaches the lens, the body casts shadows only
    ///    until it is clear. Walking, running and idling never come that close.
    ///  - Nothing is touched while another script (WakeUpIntro) has the camera on a different parent.
    ///  - The camera sits at the eyes (about 0.1 m in front of the head bone); a low near clip keeps the chest out of the lens.</summary>
    [DefaultExecutionOrder(1000)]
    public class FirstPersonBodyFix : MonoBehaviour
    {
        public float nearClip = 0.03f;
        [Tooltip("Camera shift along the body's forward (metres). The view pivot sits 0.25 m ahead of the body; -0.17 puts the " +
                 "eyes ~0.1 m in front of the head bone, so held things can be at arm's length rather than past it.")]
        public float lookForward = -0.17f;
        [Tooltip("Camera drop (metres) towards the body's real eye height (the head bone + ~0.09 m).")]
        public float eyeDrop = 0.05f;
        [Tooltip("Where the eyes sit from the top of the neck (up, forward) in metres. Looking down tips the head on the neck, so " +
                 "the eyes move forward and down over the chest instead of staring into the collar.")]
        public Vector2 eyeFromNeck = new Vector2(0.11f, 0.09f);
        [Tooltip("Hide distance for the chest bones, which sit inside the torso (closer than hideDistance is fine).")]
        public float chestHideDistance = 0.18f;
        public float releaseTime = 0.25f;
        public bool hideHead = true;
        public bool disableRootMotion = true;
        [Tooltip("Keep the neck at least this far below the camera (metres).")]
        public float neckBelowCamera = 0.15f;
        [Tooltip("Keep the neck at least this far behind the camera (metres).")]
        public float neckBehindCamera = 0.08f;
        [Tooltip("Keep the neck within this sideways distance of the camera (metres).")]
        public float neckSideways = 0.2f;
        [Tooltip("Largest lean of the hips away from upright (degrees). The jump clip dives ~80 degrees.")]
        public float maxBodyTilt = 25f;
        [Tooltip("If a hand, forearm, foot, shin or the chest comes this close to the camera, the body only casts shadows.")]
        public float hideDistance = 0.3f;

        FirstPersonController player;
        CharacterController body;
        Transform pivot, head, neck, hips;
        Camera cam;
        Transform camBaseParent;
        Vector3 camBaseLocal, groundLocal;
        /// <summary>Set by scripted moves (climbing) that drive the camera and capsule themselves: the jump
        /// camera lock and the head bob stand aside, and the body hides only if it truly touches the lens.</summary>
        public static bool Suspended;
        /// <summary>Extra world-space camera offset from scripted moves (e.g. crouched while climbing over a ledge).</summary>
        public static Vector3 CameraOffset;
        [Header("Head motion")]
        public float bobWalk = 0.022f;
        public float bobRun = 0.04f;
        public float landingDip = 0.11f;

        float airTime, weight, clearTime;
        float bobPhase, bobAmount, dip, dipVelocity, fallSpeed;
        Vector3 headScale = Vector3.one;
        bool ready, bodyHidden;
        Transform[] limbs;
        float[] limbHide;
        Vector3 restEye;
        SkinnedMeshRenderer[] skins;
        UnityEngine.Rendering.ShadowCastingMode[] skinShadows;

        static readonly HumanBodyBones[] LimbBones =
        {
            HumanBodyBones.LeftHand, HumanBodyBones.RightHand,
            HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm,
            HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot,
            HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg,
            HumanBodyBones.Chest, HumanBodyBones.UpperChest
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook() { SceneManager.sceneLoaded += (scene, mode) => Install(); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Suspended = false; CameraOffset = Vector3.zero; }

        static void Install()
        {
            foreach (FirstPersonController c in Object.FindObjectsByType<FirstPersonController>())
                if (c.GetComponent<FirstPersonBodyFix>() == null) c.gameObject.AddComponent<FirstPersonBodyFix>();
        }

        void Awake()
        {
            // Read the camera's resting place now. WakeUpIntro re-parents the camera to the head bone in its
            // Start, so reading it in Start would store the head offset and push the camera 13 cm forward.
            player = GetComponent<FirstPersonController>();
            if (player == null || player.ViewPivot == null) return;
            cam = player.ViewPivot.GetComponentInChildren<Camera>();
            if (cam == null) cam = GetComponentInChildren<Camera>();
            if (cam != null)
            {
                camBaseParent = cam.transform.parent;
                camBaseLocal = cam.transform.localPosition;
            }
        }

        void Start()
        {
            body = GetComponent<CharacterController>();
            if (player == null || body == null || player.ViewPivot == null) { enabled = false; return; }
            pivot = player.ViewPivot;
            Animator anim = player.CharacterAnimator;
            if (anim != null)
            {
                if (disableRootMotion) anim.applyRootMotion = false;
                if (anim.isHuman)
                {
                    head = anim.GetBoneTransform(HumanBodyBones.Head);
                    if (head != null) headScale = head.localScale;
                    neck = anim.GetBoneTransform(HumanBodyBones.Neck);
                    hips = anim.GetBoneTransform(HumanBodyBones.Hips);
                    var found = new System.Collections.Generic.List<Transform>();
                    var hide = new System.Collections.Generic.List<float>();
                    foreach (HumanBodyBones b in LimbBones)
                    {
                        Transform t = anim.GetBoneTransform(b);
                        if (t != null) { found.Add(t); hide.Add(b == HumanBodyBones.Chest || b == HumanBodyBones.UpperChest ? -1f : 1f); }
                    }
                    limbs = found.ToArray();
                    limbHide = hide.ToArray();
                }
                skins = anim.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                skinShadows = new UnityEngine.Rendering.ShadowCastingMode[skins.Length];
                for (int i = 0; i < skins.Length; i++) skinShadows[i] = skins[i].shadowCastingMode;
            }
            if (cam != null) cam.nearClipPlane = nearClip;
            groundLocal = transform.InverseTransformPoint(pivot.position);
            ready = true;
        }

        // True while something else (the wake-up intro) has the camera on another parent.
        bool CameraBorrowed => cam != null && cam.transform.parent != camBaseParent;

        void LateUpdate()
        {
            if (!ready) return;
            bool borrowed = CameraBorrowed;
            // The wake-up intro carries the camera on the head bone; shrinking the head would shrink the
            // camera's offset with it and put the lens inside the neck, so the body showed see-through.
            if (hideHead && head != null) head.localScale = borrowed ? headScale : headScale * 0.001f;

            bool grounded = body.isGrounded;
            airTime = grounded ? 0f : airTime + Time.deltaTime;
            bool air = !borrowed && !Suspended && (body.velocity.y > 0.5f || airTime > 0.15f);

            // While on the ground, remember where the head normally sits. This is what we hold during a jump.
            if (!air && weight <= 0.001f) groundLocal = transform.InverseTransformPoint(pivot.position);

            float speed = air ? 1f / 0.05f : 1f / Mathf.Max(0.01f, releaseTime);
            weight = Mathf.MoveTowards(weight, air ? 1f : 0f, speed * Time.deltaTime);

            if (weight > 0f)
            {
                Vector3 lockedPos = transform.TransformPoint(groundLocal);
                Quaternion lockedRot = transform.rotation * player.ViewLocalRotation;
                pivot.SetPositionAndRotation(
                    Vector3.Lerp(pivot.position, lockedPos, weight),
                    Quaternion.Slerp(pivot.rotation, lockedRot, weight));
            }

            if (cam == null || borrowed) { SetBodyHidden(false); return; }

            cam.transform.localPosition = camBaseLocal;
            cam.transform.position += transform.forward * lookForward - transform.up * eyeDrop;
            restEye = cam.transform.position;
            if (!Suspended)
            {
                // The head turns on the neck: pitching moves the eyes along an arc, not just their direction.
                Vector3 e = new Vector3(0f, eyeFromNeck.x, eyeFromNeck.y);
                Vector3 turned = Quaternion.Euler(player.Pitch, 0f, 0f) * e;
                cam.transform.position += transform.TransformVector(turned - e);
            }
            if (!Suspended) HeadMotion(grounded);
            cam.transform.position += CameraOffset;
            KeepBodyUpright();
            KeepBodyOutOfCamera();
            HideBodyWhenTooClose();
        }

        /// <summary>Limits how far the hips lean from upright, so the jump's dive pose cannot lay the body
        /// flat under the camera. Idle, walk and run lean far less than the limit, so they are untouched.</summary>
        void KeepBodyUpright()
        {
            if (hips == null) return;
            float tilt = Vector3.Angle(hips.up, transform.up);
            if (tilt <= maxBodyTilt) return;
            Vector3 limitedUp = Vector3.Slerp(transform.up, hips.up, maxBodyTilt / tilt);
            hips.rotation = Quaternion.FromToRotation(hips.up, limitedUp) * hips.rotation;
        }

        /// <summary>Last line of defence: if a limb or the chest still reaches the lens (the land clip throws the
        /// arms over the head), the body casts shadows only until it is clear again.</summary>
        void HideBodyWhenTooClose()
        {
            if (limbs == null || skins == null) return;
            Vector3 eye = cam.transform.position;
            bool tooClose = false;
            float limit = Suspended ? 0.12f : hideDistance;
            for (int i = 0; i < limbs.Length; i++)
            {
                float l = limbHide != null && i < limbHide.Length && limbHide[i] < 0f ? Mathf.Min(limit, chestHideDistance) : limit;
                if ((limbs[i].position - eye).sqrMagnitude < l * l) { tooClose = true; break; }
            }
            clearTime = tooClose ? 0f : clearTime + Time.deltaTime;
            if (tooClose) SetBodyHidden(true);
            else if (clearTime > 0.15f) SetBodyHidden(false);
        }

        void SetBodyHidden(bool hidden)
        {
            if (hidden == bodyHidden || skins == null) return;
            bodyHidden = hidden;
            for (int i = 0; i < skins.Length; i++)
                if (skins[i] != null)
                    skins[i].shadowCastingMode = hidden ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : skinShadows[i];
        }

        /// <summary>A walking head is never still: a small bob and sway in step with the stride (stronger when
        /// running), and a dip that springs back after a landing, deeper the harder he lands.</summary>
        void HeadMotion(bool grounded)
        {
            Vector3 v = body.velocity;
            float speed = new Vector3(v.x, 0f, v.z).magnitude;
            if (!grounded) fallSpeed = Mathf.Max(fallSpeed, -v.y);
            else if (fallSpeed > 2f)
            {
                dipVelocity -= Mathf.Clamp01((fallSpeed - 2f) / 8f) * landingDip * 14f;
                fallSpeed = 0f;
            }
            else fallSpeed = 0f;
            // Spring back from the landing dip.
            dipVelocity += (-dip * 90f - dipVelocity * 13f) * Time.deltaTime;
            dip += dipVelocity * Time.deltaTime;

            float run = Mathf.InverseLerp(2.5f, 5.5f, speed);
            float stride = Mathf.Lerp(0.72f, 1.2f, run);
            if (grounded) bobPhase += speed / stride * Mathf.PI * Time.deltaTime;
            float wanted = grounded && speed > 0.3f ? Mathf.Lerp(bobWalk, bobRun, run) * Mathf.Clamp01(speed / 1.5f) : 0f;
            bobAmount = Mathf.MoveTowards(bobAmount, wanted, Time.deltaTime * 0.25f);
            float up = (Mathf.Abs(Mathf.Sin(bobPhase)) - 0.6f) * bobAmount;  // lowest as each foot lands
            float sway = Mathf.Sin(bobPhase) * bobAmount * 0.45f;           // one sway per left-right pair
            cam.transform.position += transform.up * (up + dip) + transform.right * sway;
        }

        /// <summary>Moves the whole skeleton (via the hips) so the neck stays below, behind and level with the
        /// camera. Only acts when the animated pose would break those limits, so walking and idling are untouched.</summary>
        void KeepBodyOutOfCamera()
        {
            if (neck == null || hips == null) return;
            // Measured from the eyes at a level gaze: looking down must not shove the skeleton down.
            Vector3 camLocal = transform.InverseTransformPoint(restEye);
            Vector3 neckLocal = transform.InverseTransformPoint(neck.position);
            Vector3 limited = new Vector3(
                Mathf.Clamp(neckLocal.x, camLocal.x - neckSideways, camLocal.x + neckSideways),
                Mathf.Min(neckLocal.y, camLocal.y - neckBelowCamera),
                Mathf.Min(neckLocal.z, camLocal.z - neckBehindCamera));
            Vector3 shift = limited - neckLocal;
            if (shift.sqrMagnitude > 1e-6f) hips.position += transform.TransformVector(shift);
        }
    }
}
