using UnityEngine;

namespace SilentSignal
{
    /// <summary>Where he comes back after dying: saved whenever the objective changes (and once at the start), taken
    /// the next time he is standing on firm ground, out of the water and not climbing. Restart puts him there with full
    /// health, no injuries and controls back.</summary>
    public class PlayerCheckpoints : MonoBehaviour
    {
        public static PlayerCheckpoints Active { get; private set; }

        public bool HasCheckpoint { get; private set; }
        public Vector3 Position { get; private set; }
        public float Yaw { get; private set; }
        public ObjectiveId Objective { get; private set; }

        FirstPersonController controller;
        bool pending = true;   // the first firm footing after the scene loads is the first checkpoint
        float steady;

        void OnEnable()
        {
            Active = this;
            GameEvents.OnObjectiveChanged += OnObjective;
        }

        void OnDisable()
        {
            GameEvents.OnObjectiveChanged -= OnObjective;
            if (Active == this) Active = null;
        }

        void Start() { controller = GetComponent<FirstPersonController>(); }

        void OnObjective(ObjectiveId id) { pending = true; }

        void Update()
        {
            if (!pending || controller == null) return;
            PlayerHealth h = PlayerHealth.Active;
            bool safe = controller.IsGrounded && !FirstPersonBodyFix.Suspended && (h == null || !h.Dead) &&
                        (FallDamage.Active == null || !FallDamage.Active.Limping);
            var amb = World.IslandAmbience.Active;
            if (amb != null && transform.position.y < amb.SeaLevel - 0.05f) safe = false; // standing in the sea
            steady = safe ? steady + Time.deltaTime : 0f;
            if (steady < 0.5f) return; // half a second of standing: not mid-step off a ledge
            Save();
        }

        /// <summary>Save here, now.</summary>
        public void Save()
        {
            Position = transform.position;
            Yaw = transform.eulerAngles.y;
            Objective = ObjectiveManager.Current;
            HasCheckpoint = true;
            pending = false;
            steady = 0f;
        }

        /// <summary>Back to the last checkpoint: full health, no injuries, screen clear, controls on.</summary>
        public void Restart()
        {
            if (controller == null) controller = GetComponent<FirstPersonController>();
            if (HasCheckpoint) controller.Teleport(Position + Vector3.up * 0.05f, Quaternion.Euler(0f, Yaw, 0f));
            GetComponent<FallDamage>()?.Heal();
            GetComponent<PlayerHealth>()?.Revive();
            GetComponent<InjuryFeedback>()?.Clear();
            controller.SetControlEnabled(true);
        }
    }
}
