using System;
using UnityEngine;

namespace SilentSignal
{
    public enum FallBand { Safe, Hurt, Severe, Fatal, Water }

    /// <summary>Fall damage from the height actually fallen: the highest point of the feet while airborne minus the
    /// ground at the landing point. Not from velocity (the controller's gravity is -20, not 9.81).
    ///
    /// "Airborne" means the controller is not grounded AND there is no ground within a short probe under the feet, so
    /// walking down slopes and steps never counts. A normal jump lands where it took off (height ~0). Teleports,
    /// climbing (FirstPersonBodyFix.Suspended) and slow scripted moves reset the measurement. Water landings are free.
    ///
    /// Also owns the injuries that follow a fall: the limp (slower, no jumping), and after a severe fall no running
    /// until health is full.</summary>
    public class FallDamage : MonoBehaviour
    {
        public static FallDamage Active { get; private set; }

        /// <summary>height, band: for feedback (camera, sound).</summary>
        public event Action<float, FallBand> Landed;

        public bool Limping => limpLeft > 0f;
        /// <summary>0..1: how strongly he limps right now (eases out at the end).</summary>
        public float LimpAmount => Mathf.Clamp01(limpLeft / 2f);
        /// <summary>Running is off after a severe fall until health is full. A plain limp only slows running.</summary>
        public bool RunDisabled => noRunUntilHealed;
        public bool JumpDisabled => Limping;
        public float LastFallHeight { get; private set; }
        /// <summary>How far he has dropped so far in the current fall (0 on the ground).</summary>
        public float CurrentDrop { get; private set; }

        const float GroundProbe = 0.35f;     // ground this close under the feet counts as standing on it
        const float TeleportJump = 4f;       // a move this big in one frame is a teleport, not a fall

        FirstPersonController controller;
        CharacterController body;
        PlayerHealth health;
        bool airborne;
        float peakY, airTime;
        bool touchedWater;
        Vector3 lastPos;
        float limpLeft;
        bool noRunUntilHealed;
        float knockdownLeft;
        readonly RaycastHit[] hits = new RaycastHit[8];
        readonly Collider[] overlaps = new Collider[16];

        static PlayerSurvivalSettings Settings => PlayerSurvivalSettings.Instance;

        void OnEnable() { Active = this; }
        void OnDisable() { if (Active == this) Active = null; if (controller != null) controller.SetMovementModifiers(1f, true, true); }

        void Start()
        {
            controller = GetComponent<FirstPersonController>();
            body = GetComponent<CharacterController>();
            health = GetComponent<PlayerHealth>();
            lastPos = transform.position;
        }

        void LateUpdate()
        {
            if (controller == null) return;
            Vector3 p = transform.position;
            Vector3 moved = p - lastPos;
            lastPos = p;

            TickInjuries();

            if (FirstPersonBodyFix.Suspended || (health != null && health.Dead) || moved.magnitude > TeleportJump)
            {
                airborne = false; // climbing, dead or teleported: start measuring afresh
                CurrentDrop = 0f;
                return;
            }

            bool onGround = controller.IsGrounded | GroundBelow(p, out float groundY);
            if (!onGround)
            {
                if (!airborne) { airborne = true; peakY = p.y; airTime = 0f; touchedWater = false; }
                peakY = Mathf.Max(peakY, p.y);
                airTime += Time.deltaTime;
                if (InWater(p)) touchedWater = true;
                CurrentDrop = peakY - p.y;
                return;
            }
            CurrentDrop = 0f;
            if (!airborne) return;
            airborne = false;

            float landY = GroundBelow(p, out float gy) ? Mathf.Min(p.y, gy) : p.y;
            float height = Mathf.Max(0f, peakY - landY);
            if (touchedWater || InWater(p) || GroundUnderSea(landY)) { Land(height, FallBand.Water); return; }
            // A free fall of this height takes sqrt(2h/g) (plus a jump's rise). Far slower than that is a slide or a
            // scripted move, not a fall.
            float expected = Mathf.Sqrt(2f * height / 20f) + 0.4f;
            if (airTime > expected * 3f + 0.6f) return;
            Land(height, BandFor(height));
        }

        public static FallBand BandFor(float height)
        {
            PlayerSurvivalSettings s = Settings;
            if (height >= s.deathHeight) return FallBand.Fatal;
            if (height >= s.severeHeight) return FallBand.Severe;
            if (height >= s.hurtHeight) return FallBand.Hurt;
            return FallBand.Safe;
        }

        void Land(float height, FallBand band)
        {
            PlayerSurvivalSettings s = Settings;
            LastFallHeight = height;
            switch (band)
            {
                case FallBand.Hurt:
                {
                    float k = Mathf.InverseLerp(s.hurtHeight, s.severeHeight, height);
                    limpLeft = Mathf.Max(limpLeft, Mathf.Lerp(s.hurtLimpSeconds.x, s.hurtLimpSeconds.y, k));
                    health?.Damage(Mathf.Lerp(s.hurtDamage.x, s.hurtDamage.y, k), "You didn't survive the fall");
                    break;
                }
                case FallBand.Severe:
                {
                    float k = Mathf.InverseLerp(s.severeHeight, s.deathHeight, height);
                    limpLeft = Mathf.Max(limpLeft, Mathf.Lerp(s.severeLimpSeconds.x, s.severeLimpSeconds.y, k));
                    noRunUntilHealed = true;
                    knockdownLeft = s.severeDownSeconds;
                    health?.Damage(Mathf.Lerp(s.severeDamage.x, s.severeDamage.y, k), "You didn't survive the fall");
                    if (health == null || !health.Dead) controller.SetControlEnabled(false); // down on the ground
                    break;
                }
                case FallBand.Fatal:
                    health?.Kill("You didn't survive the fall");
                    break;
            }
            Landed?.Invoke(height, band);
        }

        void TickInjuries()
        {
            float dt = Time.deltaTime;
            if (knockdownLeft > 0f)
            {
                knockdownLeft -= dt;
                if (knockdownLeft <= 0f && (health == null || !health.Dead)) controller.SetControlEnabled(true);
            }
            if (limpLeft > 0f) limpLeft = Mathf.Max(0f, limpLeft - dt);
            if (noRunUntilHealed && health != null && health.Current >= health.Max - 0.01f) noRunUntilHealed = false;

            float speed = Limping ? Mathf.Lerp(1f, Settings.limpSpeed, Mathf.Clamp01(limpLeft / 1.5f)) : 1f;
            bool sneaking = PlayerSneak.Sneaking;
            controller.SetMovementModifiers(speed * PlayerSneak.SpeedScale, !RunDisabled && !sneaking, !JumpDisabled && !sneaking);
        }

        /// <summary>Back on his feet with no injuries (restart from a checkpoint).</summary>
        public void Heal()
        {
            limpLeft = 0f;
            noRunUntilHealed = false;
            knockdownLeft = 0f;
            airborne = false;
            lastPos = transform.position;
            if (controller != null) controller.SetMovementModifiers(1f, true, true);
        }

        bool GroundBelow(Vector3 feet, out float groundY)
        {
            groundY = feet.y;
            float r = body != null ? body.radius * 0.9f : 0.3f;
            Vector3 origin = feet + Vector3.up * (r + 0.1f);
            int n = Physics.SphereCastNonAlloc(origin, r, Vector3.down, hits, 0.1f + GroundProbe, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            bool found = false;
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                if (hits[i].collider.transform.IsChildOf(transform) || hits[i].distance <= 0f) continue;
                if (hits[i].distance < best) { best = hits[i].distance; groundY = hits[i].point.y; found = true; }
            }
            return found;
        }

        /// <summary>The ground he landed on is under the sea surface (the transform itself sits a little above the ground).</summary>
        static bool GroundUnderSea(float groundY)
        {
            var amb = World.IslandAmbience.Active;
            return amb != null && groundY < amb.SeaLevel - 0.03f;
        }

        bool InWater(Vector3 feet)
        {
            var amb = World.IslandAmbience.Active;
            if (amb != null && feet.y < amb.SeaLevel) return true; // feet under the surface
            int n = Physics.OverlapSphereNonAlloc(feet + Vector3.up * 0.4f, 0.6f, overlaps, Physics.AllLayers, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
                if (overlaps[i].isTrigger && overlaps[i].tag == "Water") return true;
            return false;
        }
    }
}
