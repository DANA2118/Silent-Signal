using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace SilentSignal
{
    /// <summary>Climbing onto ledges with the hands. Facing a rock step or wall top between knee and full-reach
    /// height, the player sees "SPACE  Climb up"; pressing Space (or jumping at it while holding W) makes the
    /// survivor reach up, plant both hands on the edge, haul himself up onto a knee and stand on top.
    /// The hands are posed on the real ledge (ArmRig), the camera follows a body's path (looks at the edge, rises,
    /// tips forward over the top, crouches, stands). Only climbs where there is solid footing, headroom and the
    /// island limit allows. Installs itself on the FirstPersonController at scene load.</summary>
    [DefaultExecutionOrder(-50)] // before the controller, so Space climbs instead of jumping
    public class PlayerMantle : MonoBehaviour
    {
        public float minHeight = 0.55f;
        public float maxHeight = 2.2f;
        public float reach = 0.75f;

        static readonly FieldInfo ControlField =
            typeof(FirstPersonController).GetField("controlEnabled", BindingFlags.NonPublic | BindingFlags.Instance);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook() { SceneManager.sceneLoaded += (scene, mode) => Install(); }

        static void Install()
        {
            foreach (FirstPersonController c in Object.FindObjectsByType<FirstPersonController>())
                if (c.GetComponent<PlayerMantle>() == null) c.gameObject.AddComponent<PlayerMantle>();
        }

        struct Ledge
        {
            public Vector3 edge;     // on the lip, where the hands go
            public Vector3 stand;    // where he ends up standing
            public Vector3 forward;
            public float wallDistance, lipDistance, height;
        }

        FirstPersonController fpc;
        IChapterPlayer player;
        CharacterController cc;
        Transform root, pivot;
        ArmRig leftArm, rightArm;
        PlayerFootsteps sounds;
        IslandLimit limit;

        Ledge ledge, seen;
        bool active, hasSeen, sfxHands, sfxEffort, sfxKnee, sfxFeet;
        float t, duration, pitch0, pitchEdge, cooldown;
        Vector3 start, gripL, gripR;
        float pushBack;
        GUIStyle hintStyle;

        void Start()
        {
            fpc = GetComponent<FirstPersonController>();
            player = fpc;
            cc = GetComponent<CharacterController>();
            if (fpc == null || cc == null || fpc.ViewPivot == null) { enabled = false; return; }
            root = player.RootTransform;
            pivot = player.ViewPivot;
            sounds = GetComponent<PlayerFootsteps>();
            Animator anim = player.CharacterAnimator;
            if (anim != null && anim.isHuman)
            {
                leftArm = new ArmRig(anim, true);
                rightArm = new ArmRig(anim, false);
            }
            limit = FindAnyObjectByType<IslandLimit>();
            if (GetComponent<PlayerMantleHands>() == null) gameObject.AddComponent<PlayerMantleHands>();
        }

        bool ControlOn => ControlField == null || (bool)ControlField.GetValue(fpc);

        void Update()
        {
            if (active) { Advance(); return; }
            cooldown -= Time.deltaTime;
            hasSeen = false;
            if (!cc.enabled || !ControlOn || Cursor.lockState != CursorLockMode.Locked || cooldown > 0f) return;

            bool grounded = cc.isGrounded;
            Keyboard kb = Keyboard.current;
            if (kb == null) return;
            if (!FindLedge(out Ledge found)) return;
            hasSeen = grounded && found.height > 0.85f;
            seen = found;

            bool jumpPressed = kb.spaceKey.wasPressedThisFrame;
            bool pushingIn = kb.wKey.isPressed || kb.upArrowKey.isPressed;
            if ((grounded && jumpPressed) || (!grounded && pushingIn && cc.velocity.y < 4f))
                Begin(found);
        }

        bool FindLedge(out Ledge l)
        {
            l = default;
            Vector3 up = Vector3.up;
            Vector3 f = Vector3.ProjectOnPlane(root.forward, up).normalized;
            Vector3 feet = root.position;
            float rad = cc.radius;
            int mask = Physics.DefaultRaycastLayers;

            // A wall in front, somewhere between the knees and the chest.
            bool wall = false;
            float wallDist = 0f;
            for (float h = 0.4f; h <= 1.6f; h += 0.2f)
            {
                if (Physics.Raycast(feet + up * h, f, out RaycastHit w, rad + reach, mask, QueryTriggerInteraction.Ignore)
                    && w.normal.y < 0.6f && !w.collider.transform.IsChildOf(root))
                {
                    wall = true;
                    wallDist = w.distance;
                    break;
                }
            }
            if (!wall) return false;

            // Its top: solid, flat enough to stand on, within reach.
            Vector3 above = feet + up * (maxHeight + 0.45f) + f * (wallDist + 0.35f);
            if (Physics.CheckSphere(above, 0.12f, mask, QueryTriggerInteraction.Ignore)) return false;
            if (!Physics.Raycast(above, Vector3.down, out RaycastHit top, maxHeight + 0.45f - minHeight + 0.05f, mask, QueryTriggerInteraction.Ignore))
                return false;
            if (top.normal.y < 0.72f || top.collider.transform.IsChildOf(root)) return false;
            float height = top.point.y - feet.y;
            if (height < minHeight || height > maxHeight) return false;

            // Room to stand up there, and to rise straight up in front of the wall.
            Vector3 stand = top.point + f * 0.32f + up * 0.03f;
            float ch = cc.height;
            if (Physics.CheckCapsule(stand + up * (rad + 0.05f), stand + up * (ch - rad), rad * 0.9f, mask, QueryTriggerInteraction.Ignore)) return false;
            Vector3 riseTop = new Vector3(feet.x, top.point.y, feet.z);
            if (Physics.CheckCapsule(riseTop + up * (rad + 0.1f), riseTop + up * (ch - rad), rad * 0.85f, mask, QueryTriggerInteraction.Ignore)) return false;
            if (limit != null && !limit.Allows(stand)) return false;

            // The lip: walking out from the body, the first point where the ground reaches the top's height.
            // (Rock steps are often sloped, so the wall hit and the top can be well apart.)
            Vector3 edge = top.point;
            float lipDist = wallDist + 0.35f;
            for (float d = rad; d <= wallDist + 0.4f; d += 0.04f)
            {
                Vector3 from = new Vector3(feet.x, top.point.y + 0.35f, feet.z) + f * d;
                if (Physics.Raycast(from, Vector3.down, out RaycastHit h, 0.5f, mask, QueryTriggerInteraction.Ignore)
                    && h.point.y > top.point.y - 0.12f && !h.collider.transform.IsChildOf(root))
                {
                    edge = h.point;
                    lipDist = d;
                    break;
                }
            }

            l = new Ledge { edge = edge, stand = stand, forward = f, wallDistance = wallDist, lipDistance = lipDist, height = height };
            return true;
        }

        void Begin(Ledge l)
        {
            ledge = l;
            active = true;
            t = 0f;
            pushBack = 0f;
            sfxHands = sfxEffort = sfxKnee = sfxFeet = false;
            bool low = l.height < 1.1f;
            duration = low ? 0.95f : Mathf.Lerp(1.35f, 1.75f, Mathf.InverseLerp(1.1f, maxHeight, l.height));
            start = root.position;
            float p = pivot.localEulerAngles.x;
            pitch0 = p > 180f ? p - 360f : p;
            Vector3 eye = pivot.position;
            Vector3 toEdge = l.edge - eye;
            pitchEdge = Mathf.Clamp(-Mathf.Atan2(toEdge.y, new Vector2(toEdge.x, toEdge.z).magnitude) * Mathf.Rad2Deg + 12f, -40f, 35f);
            Vector3 right = Vector3.Cross(Vector3.up, l.forward);
            gripL = GripPoint(l.edge - right * 0.24f + l.forward * 0.06f);
            gripR = GripPoint(l.edge + right * 0.24f + l.forward * 0.06f);

            player.SetControlEnabled(false);
            cc.enabled = false;
            FirstPersonBodyFix.Suspended = true;
        }

        /// <summary>The rock surface under a point near the lip (hands rest on the real surface, not in the air).</summary>
        Vector3 GripPoint(Vector3 near)
        {
            if (Physics.Raycast(near + Vector3.up * 0.3f, Vector3.down, out RaycastHit h, 0.6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && !h.collider.transform.IsChildOf(root))
                return h.point + Vector3.up * 0.03f;
            return near + Vector3.up * 0.03f;
        }

        static float Ease(float a, float b, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));

        void Advance()
        {
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / duration);
            Vector3 f = ledge.forward;

            // Body path, as a person mantles:
            //  1. step in until the shoulders can reach the lip (the camera is kept off the rock),
            //  2. haul and press up on straight arms until the shoulders are over the hands,
            //  3. swing a knee onto the top and come forward over it (crouched),
            //  4. stand up.
            float pre = Mathf.Max(0f, ledge.lipDistance - 0.38f);
            float total = Vector3.Distance(new Vector3(start.x, 0, start.z), new Vector3(ledge.stand.x, 0, ledge.stand.z));
            float pressY = Mathf.Max(start.y, ledge.stand.y - 0.85f);
            float y = Mathf.Lerp(start.y, pressY, Mathf.SmoothStep(0f, 1f, Mathf.Pow(Mathf.InverseLerp(0.14f, 0.55f, u), 1.2f)));
            y = Mathf.Lerp(y, ledge.stand.y, Ease(0.5f, 0.78f, u));
            float along = Ease(0.04f, 0.2f, u) * pre + Ease(0.55f, 0.88f, u) * Mathf.Max(0f, total - pre);
            root.position = new Vector3(start.x, y, start.z) + f * along;

            // Where he looks: at the edge, then down onto the top as he comes up, then ahead.
            float pitch = Mathf.Lerp(pitch0, pitchEdge, Ease(0f, 0.16f, u));
            pitch = Mathf.Lerp(pitch, 50f, Ease(0.18f, 0.42f, u));   // down at his hands as he presses up
            pitch = Mathf.Lerp(pitch, 20f, Ease(0.55f, 0.75f, u));   // over the top
            pitch = Mathf.Lerp(pitch, pitch0, Ease(0.78f, 1f, u));
            float strain = Mathf.Sin(Mathf.InverseLerp(0.2f, 0.65f, u) * Mathf.PI);
            float roll = Mathf.Sin(t * 9f) * 2.5f * strain;
            float shake = (Mathf.PerlinNoise(t * 8f, 0.4f) - 0.5f) * 2f * strain;
            pivot.localRotation = Quaternion.Euler(pitch + shake, 0f, roll);
            // Up onto one knee, then stand.
            float crouch = Ease(0.5f, 0.7f, u) * (1f - Ease(0.82f, 1f, u));
            // Keep the eyes off the rock face while hauling up (the lens would otherwise pass into the wall).
            Vector3 eye = pivot.position - FirstPersonBodyFix.CameraOffset;
            float wanted = 0f;
            if (u < 0.7f && Physics.SphereCast(eye - f * 0.6f, 0.08f, f, out RaycastHit wallHit, 1.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && !wallHit.collider.transform.IsChildOf(root))
                wanted = Mathf.Max(0f, 0.3f - (wallHit.distance - 0.6f));
            pushBack = Mathf.MoveTowards(pushBack, wanted, Time.deltaTime * 2.5f);
            // While pressing up, the head is back behind the hands (arms straight in front), not over them.
            float press = Ease(0.22f, 0.4f, u) * (1f - Ease(0.55f, 0.72f, u));
            FirstPersonBodyFix.CameraOffset = Vector3.up * (-0.5f * crouch) - f * (0.25f * press) - f * pushBack;

            // Sounds of the climb.
            if (!sfxHands && u > 0.15f) { sfxHands = true; sounds?.PlayHand(0.7f); Invoke(nameof(SecondHand), 0.06f); }
            if (!sfxEffort && u > 0.3f) { sfxEffort = true; sounds?.PlayEffort(0.5f); }
            if (!sfxKnee && u > 0.62f) { sfxKnee = true; sounds?.PlayScuff(0.45f); }
            if (!sfxFeet && u > 0.93f) { sfxFeet = true; sounds?.PlayScuff(0.6f); }

            if (u >= 1f) End();
        }

        void SecondHand() => sounds?.PlayHand(0.55f);

        /// <summary>Called by PlayerMantleHands after FirstPersonBodyFix has finished moving the body, so the hands
        /// land exactly on the ledge.</summary>
        public void PoseHands()
        {
            if (!active) return;
            float u = Mathf.Clamp01(t / duration);
            // Hands go up to the lip, stay planted while he hauls up, and let go once he is over.
            float wl = Ease(0f, 0.15f, u) * (1f - Ease(0.66f, 0.8f, u));
            float wr = Ease(0.03f, 0.17f, u) * (1f - Ease(0.7f, 0.85f, u));
            Grip(leftArm, gripL, wl);
            Grip(rightArm, gripR, wr);
        }

        void Grip(ArmRig arm, Vector3 grip, float weight)
        {
            if (arm == null || !arm.Valid || weight <= 0.001f) return;
            arm.Capture();
            Vector3 f = ledge.forward;
            Vector3 right = Vector3.Cross(Vector3.up, f);
            float side = arm.left ? -1f : 1f;
            Vector3 pole = arm.upper.position - f * 0.35f + right * (side * 0.45f) - Vector3.up * 0.25f;
            arm.Reach(grip, pole);
            // Palm flat on top, fingers over the lip and curled round it.
            arm.Orient((f + right * (side * 0.15f)).normalized, Vector3.down);
            arm.Curl(22f, 38f, 28f, 4f, 30f);
            arm.Blend(weight);
        }

        void End()
        {
            active = false;
            root.position = ledge.stand;
            pivot.localRotation = Quaternion.Euler(pitch0, 0f, 0f);
            FirstPersonBodyFix.CameraOffset = Vector3.zero;
            FirstPersonBodyFix.Suspended = false;
            cc.enabled = true;
            player.ResetMotion();
            player.SetControlEnabled(true);
            cooldown = 0.4f;
        }

        void OnDisable()
        {
            if (!active) return;
            FirstPersonBodyFix.CameraOffset = Vector3.zero;
            FirstPersonBodyFix.Suspended = false;
            if (cc != null) cc.enabled = true;
        }

        void OnGUI()
        {
            if (active || !hasSeen) return;
            if (hintStyle == null)
            {
                hintStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.Max(14, Screen.height / 48) };
                hintStyle.normal.textColor = new Color(1f, 1f, 1f, 0.85f);
            }
            var r = new Rect(0f, Screen.height * 0.62f, Screen.width, 30f);
            var shadow = new GUIStyle(hintStyle);
            shadow.normal.textColor = new Color(0f, 0f, 0f, 0.6f);
            GUI.Label(new Rect(r.x + 1, r.y + 1, r.width, r.height), "SPACE   Climb up", shadow);
            GUI.Label(r, "SPACE   Climb up", hintStyle);
        }
    }

    /// <summary>Runs after FirstPersonBodyFix (which shifts the hips to keep the body out of the lens) so the climbing
    /// hands are posed on the final body.</summary>
    [DefaultExecutionOrder(1100)]
    public class PlayerMantleHands : MonoBehaviour
    {
        PlayerMantle mantle;
        void Awake() { mantle = GetComponent<PlayerMantle>(); }
        void LateUpdate() { if (mantle != null) mantle.PoseHands(); }
    }
}
