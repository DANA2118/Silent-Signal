using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace SilentSignal
{
    /// <summary>Crouch-walking for getting past animals: hold C or Left Ctrl. He sinks into a low squat (PlayerCrouch
    /// does the body: hips down, feet planted), moves at under half speed and can't run or jump; Wildlife hears and
    /// sees him far less. Also used by the chase reactions to force a short duck (Duck(seconds)).</summary>
    public class PlayerSneak : MonoBehaviour
    {
        public static PlayerSneak Active { get; private set; }
        /// <summary>True while he is crouch-walking (the key held, or a forced duck).</summary>
        public static bool Sneaking => Active != null && Active.isActiveAndEnabled && Active.amount > 0.5f;
        /// <summary>0 standing .. 1 fully down; eases so the camera never pops.</summary>
        public static float Amount => Active != null && Active.isActiveAndEnabled ? Active.amount : 0f;
        /// <summary>Walk speed multiplier FallDamage folds into the controller's modifiers.</summary>
        public static float SpeedScale => Sneaking ? 0.45f : 1f;

        public const float SquatDepth = 0.5f;

        FirstPersonController player;
        float amount, forcedUntil;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded;
        }

        static void OnLoaded(Scene s, LoadSceneMode m)
        {
            foreach (var fpc in Object.FindObjectsByType<FirstPersonController>(FindObjectsInactive.Include))
                if (fpc.GetComponent<PlayerSneak>() == null) fpc.gameObject.AddComponent<PlayerSneak>();
        }

        void OnEnable() { Active = this; }
        void OnDisable() { if (Active == this) Active = null; amount = 0f; }

        /// <summary>Drop low for a moment (diving into cover in a cut-scene beat).</summary>
        public void Duck(float seconds) => forcedUntil = Time.time + seconds;

        void Update()
        {
            if (player == null) player = GetComponent<FirstPersonController>();
            Keyboard k = Keyboard.current;
            bool held = k != null && (k.cKey.isPressed || k.leftCtrlKey.isPressed);
            bool can = player != null && player.ControlEnabled && !FirstPersonBodyFix.Suspended && Cursor.lockState == CursorLockMode.Locked;
            bool want = (held && can) || Time.time < forcedUntil;
            amount = Mathf.MoveTowards(amount, want ? 1f : 0f, Time.deltaTime / 0.22f);
        }
    }
}
