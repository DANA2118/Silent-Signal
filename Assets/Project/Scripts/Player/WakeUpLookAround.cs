using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace SilentSignal
{
    /// <summary>The moments after the survivor gets to his feet (after WakeUpIntro). Before the player takes over he:
    ///  1. looks down at his trembling hands, palms first, then turns them over,
    ///  2. turns to stare at the open sea he washed out of,
    ///  3. turns back to the wrecked boat and the crate on the rocks above.
    /// The arms are posed with a small two-bone IK on top of the animation, so the real body is used.
    /// Installs itself on the FirstPersonController at scene load and runs once, only when WakeUpIntro takes the
    /// camera. Any key after the first second skips it. Delete this file to remove it.</summary>
    [DefaultExecutionOrder(900)] // after the Animator and the controller, before FirstPersonBodyFix
    public class WakeUpLookAround : MonoBehaviour
    {
        public float handsPitch = 50f;
        public float seaLookPitch = -2f;
        public string afterThought = "The boat... Maybe something from it washed up too.";

        static bool played;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatic() { played = false; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook() { SceneManager.sceneLoaded += (scene, mode) => Install(); }

        static void Install()
        {
            foreach (FirstPersonController c in Object.FindObjectsByType<FirstPersonController>())
                if (c.GetComponent<WakeUpLookAround>() == null) c.gameObject.AddComponent<WakeUpLookAround>();
        }

        IChapterPlayer player;
        Transform pivot, root, camBaseParent;
        ArmRig leftArm, rightArm;
        enum Phase { Waiting, IntroRunning, Playing, Done }

        /// <summary>Time the wake-up look-around finished (-1 until then). Story thoughts wait for it.</summary>
        public static float FinishedAt { get; private set; } = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { FinishedAt = -1f; }
        Phase phase;
        float t, startYaw, seaYaw, wreckYaw, wreckPitch = 4f;
        bool skipping;
        const float Length = 10.6f;

        void Awake()
        {
            player = GetComponent<FirstPersonController>();
            if (player?.ViewPivot == null) { enabled = false; return; }
            pivot = player.ViewPivot;
            root = player.RootTransform;
            camBaseParent = pivot.parent;
            Animator anim = player.CharacterAnimator;
            if (anim != null && anim.isHuman)
            {
                leftArm = new ArmRig(anim, true);
                rightArm = new ArmRig(anim, false);
            }
        }

        void LateUpdate()
        {
            switch (phase)
            {
                case Phase.Waiting:
                    // WakeUpIntro parents the camera to the head bone while the survivor gets up.
                    if (!played && pivot.parent != camBaseParent) phase = Phase.IntroRunning;
                    break;
                case Phase.IntroRunning:
                    if (pivot.parent == camBaseParent) Begin();
                    break;
                case Phase.Playing:
                    Play();
                    break;
            }
        }

        void Begin()
        {
            played = true;
            phase = Phase.Playing;
            t = 0f;
            player.SetControlEnabled(false);
            // The controller isn't moving the body now, so the body fix would think he is airborne and lock the view.
            FirstPersonBodyFix.Suspended = true;
            startYaw = root.eulerAngles.y;
            seaYaw = startYaw + 150f;
            wreckYaw = startYaw;
            // Find the boat the episode placed and look straight at it at the end.
            GameObject boat = GameObject.Find("Stranded boat");
            if (boat != null)
            {
                Bounds b = new Bounds(boat.transform.position, Vector3.zero);
                foreach (Renderer r in boat.GetComponentsInChildren<Renderer>()) if (r.enabled) b.Encapsulate(r.bounds);
                Vector3 d = b.center - pivot.position;
                wreckYaw = startYaw + Mathf.Clamp(Mathf.DeltaAngle(startYaw, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg), -60f, 60f);
                wreckPitch = Mathf.Clamp(-Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg, -20f, 20f);
            }
            var ambience = World.IslandAmbience.Active;
            if (ambience != null && ambience.Shore != null &&
                ambience.Shore.NearestWater(new Vector2(root.position.x, root.position.z), 2f, 60f, out _, out Vector2 seaward))
            {
                // Look out across the open water, a little beyond the nearest wave.
                float yaw = Mathf.Atan2(seaward.x, seaward.y) * Mathf.Rad2Deg;
                seaYaw = startYaw + Mathf.Clamp(Mathf.DeltaAngle(startYaw, yaw), -165f, 165f);
            }
        }

        void OnDisable() { if (phase == Phase.Playing) FirstPersonBodyFix.Suspended = false; }

        static float Ease(float a, float b, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));

        void Play()
        {
            t += Time.deltaTime;
            if (!skipping && t > 1f && Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame)
                skipping = true;
            if (skipping) t += Time.deltaTime * 6f; // hurry through the rest

            // ---- where he looks
            float pitch =
                Ease(0f, 1.3f, t) * handsPitch                      // down to his hands
                - Ease(4.2f, 5.1f, t) * (handsPitch - 8f)          // lift the head
                - Ease(5.0f, 7.0f, t) * (8f - seaLookPitch)        // out to the horizon
                + Ease(8.0f, 9.8f, t) * (wreckPitch - seaLookPitch) // to the wreck
                - Ease(9.8f, Length, t) * wreckPitch;              // and level
            // Out to sea, back round to the wreck, then settle facing the way the story set him.
            float yaw = Mathf.LerpAngle(startYaw, seaYaw, Ease(5.0f, 7.2f, t));
            yaw = Mathf.LerpAngle(yaw, wreckYaw, Ease(8.0f, 10.0f, t));
            yaw = Mathf.LerpAngle(yaw, startYaw, Ease(10.0f, Length, t));

            // Shaky, breathing head: strongest while he looks at his hands.
            float shake = Mathf.Lerp(0.15f, 0.55f, Ease(0.5f, 1.5f, t) - Ease(4f, 5f, t)) * (1f - Ease(9.5f, Length, t));
            float breathe = Mathf.Sin(t * 1.9f) * 0.6f * (1f - Ease(9.5f, Length, t));
            float nx = (Mathf.PerlinNoise(t * 2.1f, 0.3f) - 0.5f) * shake * 3f;
            float ny = (Mathf.PerlinNoise(0.7f, t * 1.7f) - 0.5f) * shake * 3f;

            // He studies one hand, then the other.
            float glance = (Ease(1.4f, 1.9f, t) - Ease(2.1f, 2.6f, t) * 2f + Ease(3.5f, 4.0f, t)) * 5f;
            root.rotation = Quaternion.Euler(0f, yaw + ny + glance, 0f);
            pivot.localRotation = Quaternion.Euler(pitch + breathe + nx, 0f, nx * 0.4f);

            // ---- his hands: the right comes up a moment before the left
            float handsR = Ease(0.3f, 1.3f, t) * (1f - Ease(4.1f, 4.9f, t));
            float handsL = Ease(0.55f, 1.55f, t) * (1f - Ease(4.15f, 4.95f, t));
            PoseHand(rightArm, handsR, Ease(2.55f, 3.25f, t));
            PoseHand(leftArm, handsL, Ease(2.75f, 3.45f, t));

            if (t >= Length) Finish();
        }

        void PoseHand(ArmRig arm, float weight, float turnOver)
        {
            if (arm == null || !arm.Valid || weight <= 0.001f) return;
            arm.Capture();
            Transform cam = pivot;
            float side = arm.left ? -1f : 1f;
            float shake = 0.004f + 0.003f * Mathf.Sin(t * 21f + (arm.left ? 0f : 1.7f));
            Vector3 noise = new Vector3(
                Mathf.PerlinNoise(t * 6f, arm.left ? 1f : 5f) - 0.5f,
                Mathf.PerlinNoise(arm.left ? 2f : 6f, t * 6f) - 0.5f,
                Mathf.PerlinNoise(t * 4f, arm.left ? 9f : 3f) - 0.5f) * shake * 2f;
            // Held in front of the chest, a forearm's length from the eyes, the studied hand a little closer.
            float closer = arm.left ? Ease(2.1f, 2.6f, t) - Ease(3.5f, 4f, t) : Ease(1.4f, 1.9f, t) - Ease(2.1f, 2.6f, t);
            Vector3 target = cam.position + cam.forward * (0.38f - closer * 0.05f) + cam.right * (side * 0.11f)
                             - cam.up * 0.07f + cam.TransformVector(noise);
            // Turning the hands over is done by the whole arm: the forearm rolls (ArmTwist spreads it along the
            // skin) and the elbows swing out and lift, as they do when someone looks at the backs of their hands.
            float turn = Mathf.SmoothStep(0f, 1f, turnOver);
            Vector3 pole = arm.upper.position - root.up * Mathf.Lerp(0.6f, 0.3f, turn)
                           + cam.right * (side * Mathf.Lerp(0.45f, 0.75f, turn)) - root.forward * 0.05f;
            target += cam.right * (side * 0.025f * turn) - cam.up * (0.02f * turn);
            arm.Reach(target, pole);

            // Wrist close to straight: fingers carry on from the forearm, tipped up towards the face.
            Vector3 forearm = (arm.hand.position - arm.lower.position).normalized;
            Vector3 fingersTo = (forearm * 0.7f + cam.up * 0.45f - cam.right * (side * 0.08f)).normalized;
            // Palm towards his eyes, then turned over (thumb rolling outwards) to look at the backs.
            Vector3 palmFacing = (-cam.forward - cam.right * (side * 0.3f)).normalized;
            float rollDegrees = 178f * Mathf.SmoothStep(0f, 1f, turnOver) * side;
            Vector3 palmTo = Quaternion.AngleAxis(rollDegrees, fingersTo) * palmFacing;
            arm.Orient(fingersTo, palmTo);
            // A wrist cannot turn half a turn on its own: the forearm and the upper arm carry most of it (ArmTwist
            // then spreads that over the skin), so the whole arm rolls over, not just the hand.
            arm.ShareRoll(rollDegrees);

            // Fingers: relaxed, flexing slowly while he checks them, spread, then a loose fist.
            float flex = Mathf.Sin(Mathf.Clamp01((t - 1.5f) / 1.0f) * Mathf.PI) * 18f;
            float fist = Ease(3.55f, 3.85f, t) * (1f - Ease(3.95f, 4.3f, t));
            // Fingers fan out as he looks, and stay a little apart in the fist: drawing them together while they
            // curl tears the skin between them on this model.
            float spread = Ease(3.25f, 3.5f, t) * 9f * (1f - fist) + fist * 3f;
            float tremor = Mathf.Sin(t * 17f + side) * 2f;
            // A loose fist bends mostly at the middle and end joints; the knuckles stay under ~45 degrees.
            arm.Curl(14f + flex + fist * 30f + tremor, 20f + flex + fist * 72f, 12f + flex * 0.6f + fist * 50f, spread, 12f + fist * 25f);

            arm.Blend(weight);
        }

        void Finish()
        {
            phase = Phase.Done;
            FinishedAt = Time.time;
            FirstPersonBodyFix.Suspended = false;
            root.rotation = Quaternion.Euler(0f, startYaw, 0f);
            pivot.localRotation = Quaternion.identity;
            player.ResetMotion();
            player.SetControlEnabled(true);
            if (!string.IsNullOrEmpty(afterThought)) GameEvents.Subtitle(afterThought, 4f);
        }
    }
}