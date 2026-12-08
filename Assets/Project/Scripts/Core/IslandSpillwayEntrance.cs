using UnityEngine;

namespace SilentSignal
{
    /// <summary>The bridge door into the tunnel: an old swollen door he has to put his shoulder into. Hold E with
    /// both palms flat on the planks until it gives.</summary>
    sealed class IslandSpillwayEntrance : HandsInteractable
    {
        public IslandSurvivalEpisode Episode { get; set; }
        const float Seconds = 1.1f;
        float t;
        bool pushing;

        bool Ready => Episode != null && Episode.SpillwayReady;
        public override string Prompt => Episode == null ? "" : Ready ? "Force the bridge door open" : Episode.SpillwayPrompt;
        public override UseMode Mode => Ready ? UseMode.Hold : UseMode.Press;
        public override float Progress => pushing ? t : -1f;

        public override void Begin() { if (Ready) pushing = true; }

        public override bool Tick(float dt, Vector2 mouse)
        {
            if (!pushing) return true;
            t = Mathf.Clamp01(t + dt / Seconds);
            if (Hands != null && Hands.View != null)
            {
                // Palms flat on the planks at chest height, shoving in pulses.
                Vector3 n = -transform.forward;
                if (Vector3.Dot(n, Hands.View.forward) > 0f) n = -n;
                Vector3 chest = transform.position + Vector3.up * 0.1f + n * 0.02f - n * (Mathf.Sin(Time.time * 9f) * 0.015f);
                Vector3 across = Vector3.Cross(Vector3.up, n).normalized;
                Hands.Hold(false, chest + across * 0.22f + n * 0.05f, Vector3.up, -n, HandShape.Flat);
                Hands.Hold(true, chest - across * 0.22f + n * 0.05f, Vector3.up, -n, HandShape.Flat);
            }
            if (t < 1f) return false;
            pushing = false;
            t = 0f;
            Episode.ReachSpillway();
            return true;
        }

        public override void Release() { pushing = false; }

        void Update() { if (!pushing && t > 0f) t = Mathf.Max(0f, t - Time.deltaTime); }
    }
}
