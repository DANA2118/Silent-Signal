using UnityEngine;

namespace SilentSignal
{
    /// <summary>Basic first-person controller: WASD, mouse look, Shift sprint, F flashlight (needs the Flashlight item).
    /// Member A can improve it later; everyone else just uses the Player prefab.</summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour, IChapterPlayer
    {
        public float walkSpeed = 3.5f;
        public float sprintSpeed = 6f;
        public float gravity = -20f;
        public float lookSensitivity = 1.5f;
        public Transform cameraRig;
        public Light flashlight;

        CharacterController cc;
        float pitch, vy;
        bool controlEnabled = true;

        public Transform RootTransform { get { return transform; } }
        public Transform ViewPivot { get { return cameraRig; } }
        public Animator CharacterAnimator { get { return GetComponentInChildren<Animator>(); } }

        void Awake() { cc = GetComponent<CharacterController>(); }

        void Start()
        {
            SetCursorLocked(true);
            if (flashlight != null) flashlight.enabled = false;
        }

        void Update()
        {
            if (!controlEnabled) return;
            if (Inp.PausePressed()) SetCursorLocked(Cursor.lockState != CursorLockMode.Locked);
            if (Cursor.lockState != CursorLockMode.Locked)
            {
                if (Inp.ClickPressed()) SetCursorLocked(true);
                return;
            }

            Vector2 l = Inp.Look() * lookSensitivity;
            transform.Rotate(0f, l.x, 0f);
            pitch = Mathf.Clamp(pitch - l.y, -80f, 80f);
            if (cameraRig != null) cameraRig.localRotation = Quaternion.Euler(pitch, 0f, 0f);

            Vector2 m = Inp.Move();
            Vector3 dir = transform.right * m.x + transform.forward * m.y;
            if (dir.sqrMagnitude > 1f) dir.Normalize();
            float speed = Inp.Sprint() ? sprintSpeed : walkSpeed;

            if (cc.isGrounded && vy < 0f) vy = -2f;
            vy += gravity * Time.deltaTime;
            cc.Move((dir * speed + Vector3.up * vy) * Time.deltaTime);

            if (Inp.FlashlightPressed() && flashlight != null && Inventory.Has(ItemId.Flashlight))
                flashlight.enabled = !flashlight.enabled;
        }

        public void Teleport(Vector3 position, Quaternion rotation)
        {
            cc.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            cc.enabled = true;
            ResetMotion();
            pitch = 0f;
            if (cameraRig != null) cameraRig.localRotation = Quaternion.identity;
        }

        public void ResetMotion() { vy = 0f; }

        public void SetControlEnabled(bool enabled)
        {
            controlEnabled = enabled;
            if (enabled) SetCursorLocked(true);
        }

        static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
